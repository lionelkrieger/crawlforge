using System.Collections.Concurrent;
using CrawlForge.Contracts.Crawl;

namespace CrawlForge.Crawler.Politeness;

/// <summary>
/// Local configuration of the per-host robots cache (FS-CRAWL-001 §4.4).
/// </summary>
public sealed record RobotsCacheOptions
{
    /// <summary>Lifetime of a successfully fetched (or definitively absent) robots document.</summary>
    public TimeSpan Ttl { get; init; } = TimeSpan.FromHours(24);

    /// <summary>Lifetime of a permissive fallback cached after a transient fetch failure.</summary>
    public TimeSpan NegativeTtl { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Lifetime of an unreachable outcome (§4.4.1 item 6): while unreachable, robots.txt is
    /// retried at most once per 60 seconds per host.
    /// </summary>
    public TimeSpan UnreachableTtl { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Bounded pre-crawl back-off delays between robots.txt attempts (§4.4.1 item 1):
    /// exponential 1 s, 2 s, 4 s, total added pre-crawl latency at most 7 s per host.
    /// The final delay is the per-delay cap (4 s): a Retry-After hint can shorten a
    /// delay but never extends it beyond this bounded schedule.
    /// </summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    /// <summary>Scheme used to fetch <c>/robots.txt</c> from each host.</summary>
    public string Scheme { get; init; } = "https";

    /// <summary>Crawler user-agent token used for group selection and crawl-delay lookup.</summary>
    public string CrawlerUserAgent { get; init; } = "CrawlForge";
}

/// <summary>
/// Per-host robots.txt cache (FS-CRAWL-001 §4.4): fetches each host's robots
/// document once per TTL through the locked <see cref="IHttpFetcher"/>, parses
/// it with the locked <see cref="IRobotsTxtParser"/>, and serves allow/disallow
/// and crawl-delay decisions from cache. Virtual robots overrides take
/// precedence over fetched documents and never alter limits resolution.
/// A 404/410 means "no restrictions"; transient failures cache a permissive
/// fallback for the shorter negative TTL (local implementation choice).
/// </summary>
public sealed class RobotsCache : ICrawlDelaySource
{
    private readonly IHttpFetcher _fetcher;
    private readonly IRobotsTxtParser _parser;
    private readonly VirtualRobotsStore? _virtualRobots;
    private readonly RobotsCacheOptions _options;
    private readonly TimeProvider _time;
    private readonly IRobotsLastGoodStore? _lastGoodStore;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, OutcomeEntry> _outcomeCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _firstUnreachable = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates the cache over the locked fetching and parsing contracts.</summary>
    /// <param name="fetcher">HTTP fetcher used to retrieve robots documents.</param>
    /// <param name="parser">Robots parser used for fetched and virtual bodies.</param>
    /// <param name="virtualRobots">Optional user-local virtual robots overrides.</param>
    /// <param name="options">Cache options; null uses the baseline defaults.</param>
    /// <param name="timeProvider">Clock for TTL expiry; null uses the system clock.</param>
    /// <param name="lastGoodStore">Optional last-good robots lookup for unreachable hosts (§4.4.1).</param>
    /// <param name="delayAsync">Optional back-off delay hook (tests); null uses <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.</param>
    public RobotsCache(
        IHttpFetcher fetcher,
        IRobotsTxtParser parser,
        VirtualRobotsStore? virtualRobots = null,
        RobotsCacheOptions? options = null,
        TimeProvider? timeProvider = null,
        IRobotsLastGoodStore? lastGoodStore = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null)
    {
        ArgumentNullException.ThrowIfNull(fetcher);
        ArgumentNullException.ThrowIfNull(parser);
        _fetcher = fetcher;
        _parser = parser;
        _virtualRobots = virtualRobots;
        _options = options ?? new RobotsCacheOptions();
        _time = timeProvider ?? TimeProvider.System;
        _lastGoodStore = lastGoodStore;
        _delayAsync = delayAsync ?? ((delay, token) => Task.Delay(delay, token));
    }

    /// <summary>
    /// Returns the effective robots document for a host: the virtual override
    /// when present, otherwise the cached document, fetching and caching on
    /// first use or TTL expiry.
    /// </summary>
    /// <param name="host">Target host.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The effective robots document.</returns>
    public async Task<RobotsDocument> GetDocumentAsync(string host, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var normalized = Normalize(host);

        if (_virtualRobots is not null && _virtualRobots.TryGet(normalized, out var virtualBody) && virtualBody is not null)
        {
            return _parser.Parse(virtualBody);
        }

        var now = _time.GetUtcNow();
        if (_cache.TryGetValue(normalized, out var entry) && now < entry.ExpiresAt)
        {
            return entry.Document;
        }

        RobotsDocument document;
        TimeSpan ttl;
        var url = string.Concat(_options.Scheme, "://", normalized, "/robots.txt");
        try
        {
            var request = new HttpFetchRequest(url, Method: "GET", FollowRedirects: true);
            var response = await _fetcher.FetchAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == 200)
            {
                document = _parser.Parse(System.Text.Encoding.UTF8.GetString(response.Body.Span));
                ttl = _options.Ttl;
            }
            else if (response.StatusCode is 404 or 410)
            {
                document = EmptyDocument();
                ttl = _options.Ttl;
            }
            else
            {
                document = EmptyDocument();
                ttl = _options.NegativeTtl;
            }
        }
        catch (HttpRequestException)
        {
            document = EmptyDocument();
            ttl = _options.NegativeTtl;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            document = EmptyDocument();
            ttl = _options.NegativeTtl;
        }

        _cache[normalized] = new CacheEntry(document, now + ttl);
        return document;
    }

    /// <summary>
    /// Resolves the robots outcome for a host under §4.4.1: classifies the fetch
    /// (fetched / absent / unreachable), retries unreachable documents up to the
    /// bounded exponential back-off (honouring Retry-After on 429), tracks the
    /// first-unreachable timestamp, and attaches the last-good copy from an
    /// earlier audit of the same project when it is within the 30-day window.
    /// Never represents an unreachable host as a permissive empty document
    /// without recording the unreachable state.
    /// </summary>
    /// <param name="host">Target host.</param>
    /// <param name="currentAuditId">Audit being executed, for the last-good project lookup.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The classified outcome.</returns>
    public async Task<RobotsFetchOutcome> GetOutcomeAsync(
        string host,
        long? currentAuditId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var normalized = Normalize(host);
        var now = _time.GetUtcNow();

        if (_virtualRobots is not null && _virtualRobots.TryGet(normalized, out var virtualBody) && virtualBody is not null)
        {
            return new RobotsFetchOutcome(normalized, RobotsFetchStatus.Fetched, _parser.Parse(virtualBody), now);
        }

        if (_outcomeCache.TryGetValue(normalized, out var cached) && now < cached.ExpiresAt)
        {
            return cached.Outcome;
        }

        var url = string.Concat(_options.Scheme, "://", normalized, "/robots.txt");
        var delays = _options.RetryDelays;
        var attempts = 0;
        int? statusCode = null;
        string? error = null;
        TimeSpan? observedRetryAfter = null;
        RobotsDocument? fetchedDocument = null;
        var absent = false;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempts++;
            statusCode = null;
            error = null;
            try
            {
                var request = new HttpFetchRequest(url, Method: "GET", FollowRedirects: true);
                var response = await _fetcher.FetchAsync(request, cancellationToken).ConfigureAwait(false);
                statusCode = response.StatusCode;
                if (response.StatusCode == 200)
                {
                    fetchedDocument = _parser.Parse(System.Text.Encoding.UTF8.GetString(response.Body.Span));
                    break;
                }

                if (response.StatusCode is >= 400 and < 500 and not 429)
                {
                    absent = true;
                    break;
                }

                if (response.StatusCode == 429 && TryGetRetryAfter(response.Headers, now, out var hinted))
                {
                    observedRetryAfter = hinted;
                }
            }
            catch (HttpRequestException ex)
            {
                error = ex.Message;
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                error = "timeout";
            }

            if (attempts > delays.Count)
            {
                break;
            }

            var baseDelay = delays[attempts - 1];
            var delay = observedRetryAfter is { } hint && hint < baseDelay ? hint : baseDelay;
            if (delay < TimeSpan.Zero)
            {
                delay = TimeSpan.Zero;
            }

            await _delayAsync(delay, cancellationToken).ConfigureAwait(false);
            now = _time.GetUtcNow();
        }

        now = _time.GetUtcNow();
        RobotsFetchOutcome outcome;
        TimeSpan ttl;
        if (fetchedDocument is not null)
        {
            _firstUnreachable.TryRemove(normalized, out _);
            outcome = new RobotsFetchOutcome(normalized, RobotsFetchStatus.Fetched, fetchedDocument, now, statusCode, Attempts: attempts, RetryAfter: observedRetryAfter);
            ttl = _options.Ttl;
        }
        else if (absent)
        {
            _firstUnreachable.TryRemove(normalized, out _);
            outcome = new RobotsFetchOutcome(normalized, RobotsFetchStatus.Absent, EmptyDocument(), now, statusCode, Attempts: attempts, RetryAfter: observedRetryAfter);
            ttl = _options.Ttl;
        }
        else
        {
            var firstUnreachable = _firstUnreachable.GetOrAdd(normalized, now);
            RobotsDocument? lastGood = null;
            DateTimeOffset? lastGoodAt = null;
            if (_lastGoodStore is not null && currentAuditId is { } auditId)
            {
                var copy = await _lastGoodStore.FindAsync(auditId, normalized, cancellationToken).ConfigureAwait(false);
                if (copy is not null && RobotsLastGoodPolicy.IsFresh(copy.FetchedAt, now))
                {
                    lastGood = _parser.Parse(copy.Body);
                    lastGoodAt = copy.FetchedAt;
                }
            }

            outcome = new RobotsFetchOutcome(
                normalized,
                RobotsFetchStatus.Unreachable,
                EmptyDocument(),
                now,
                statusCode,
                error,
                firstUnreachable,
                lastGood,
                lastGoodAt,
                attempts,
                observedRetryAfter);
            ttl = _options.UnreachableTtl;
        }

        _outcomeCache[normalized] = new OutcomeEntry(outcome, now + ttl);
        return outcome;
    }

    /// <summary>
    /// Reads the effective document without fetching: virtual override first,
    /// then a non-expired cache entry.
    /// </summary>
    /// <param name="host">Target host.</param>
    /// <param name="document">The effective document, when known.</param>
    /// <returns>True when a document is available without a fetch.</returns>
    public bool TryGetCached(string host, out RobotsDocument? document)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var normalized = Normalize(host);

        if (_virtualRobots is not null && _virtualRobots.TryGet(normalized, out var virtualBody) && virtualBody is not null)
        {
            document = _parser.Parse(virtualBody);
            return true;
        }

        if (_cache.TryGetValue(normalized, out var entry) && _time.GetUtcNow() < entry.ExpiresAt)
        {
            document = entry.Document;
            return true;
        }

        document = null;
        return false;
    }

    /// <inheritdoc/>
    public double? GetCrawlDelaySeconds(string host)
    {
        return TryGetCached(host, out var document) && document is not null
            ? RobotsTxtParser.SelectGroup(document, _options.CrawlerUserAgent)?.CrawlDelaySeconds
            : null;
    }

    /// <summary>Drops the cached document and outcome for one host.</summary>
    /// <param name="host">Target host.</param>
    public void Invalidate(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var normalized = Normalize(host);
        _cache.TryRemove(normalized, out _);
        _outcomeCache.TryRemove(normalized, out _);
    }

    /// <summary>Drops every cached document and outcome.</summary>
    public void Clear()
    {
        _cache.Clear();
        _outcomeCache.Clear();
        _firstUnreachable.Clear();
    }

    private static bool TryGetRetryAfter(
        IReadOnlyDictionary<string, string> headers,
        DateTimeOffset now,
        out TimeSpan retryAfter)
    {
        retryAfter = default;
        string? raw = null;
        foreach (var header in headers)
        {
            if (string.Equals(header.Key, "retry-after", StringComparison.OrdinalIgnoreCase))
            {
                raw = header.Value;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        if (double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var seconds))
        {
            retryAfter = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return true;
        }

        if (DateTimeOffset.TryParse(
                raw,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal,
                out var at))
        {
            retryAfter = at - now > TimeSpan.Zero ? at - now : TimeSpan.Zero;
            return true;
        }

        return false;
    }

    private static RobotsDocument EmptyDocument() => new([], []);

    private static string Normalize(string host)
    {
        var trimmed = host.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return uri.Host;
        }

        return trimmed;
    }

    private sealed record CacheEntry(RobotsDocument Document, DateTimeOffset ExpiresAt);

    private sealed record OutcomeEntry(RobotsFetchOutcome Outcome, DateTimeOffset ExpiresAt);
}
