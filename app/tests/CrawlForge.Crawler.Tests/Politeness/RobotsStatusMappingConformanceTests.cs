using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Politeness;
using CrawlForge.Crawler.Tests.Limits;
using Xunit;

namespace CrawlForge.Crawler.Tests.Politeness;

/// <summary>
/// Contract-conformance for §4.4.1 robots fetch status mapping and the
/// unreachable policy (CR-032/D-041): the real producer
/// (<see cref="RobotsCache.GetOutcomeAsync"/>, <see cref="RobotsTxtParser"/>)
/// feeds the real consumers (<see cref="RobotsUnreachableDecision"/>,
/// <see cref="RobotsUnreachableFindingFactory"/>, <see cref="RobotsPolicyReader"/>).
/// </summary>
public sealed class RobotsStatusMappingConformanceTests
{
    private const string Host = "down.example";
    private const string RobotsUrl = "https://down.example/robots.txt";
    private const long AuditId = 42;

    [Fact]
    public async Task Fetched200_ReturnsParsedDocument()
    {
        var fetcher = new SequenceFetcher().Then(200, "User-agent: *\nDisallow: /private");
        var cache = CreateCache(fetcher);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);

        Assert.Equal(RobotsFetchStatus.Fetched, outcome.Status);
        Assert.Equal(200, outcome.StatusCode);
        Assert.Equal(1, outcome.Attempts);
        Assert.Null(outcome.FirstUnreachableAt);
        Assert.False(new RobotsTxtParser().Evaluate(outcome.Document, "https://down.example/private/x", "CrawlForge").Allowed);
    }

    [Theory]
    [InlineData(404)]
    [InlineData(410)]
    public async Task ClientErrorWithout429_IsAbsent_NoRestrictionsWithPositiveTtl(int statusCode)
    {
        var fetcher = new SequenceFetcher().Then(statusCode);
        var cache = CreateCache(fetcher);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);
        var second = await cache.GetOutcomeAsync(Host, AuditId);

        Assert.Equal(RobotsFetchStatus.Absent, outcome.Status);
        Assert.Empty(outcome.Document.Groups);
        Assert.True(new RobotsTxtParser().Evaluate(outcome.Document, "https://down.example/page", "CrawlForge").Allowed);
        Assert.Single(fetcher.Requests);
        Assert.Equal(outcome.Status, second.Status);
    }

    [Fact]
    public async Task ServerError_IsUnreachable_NeverPermissiveEmpty_WithBoundedBackOff()
    {
        var fetcher = new SequenceFetcher().Then(503);
        var delays = new List<TimeSpan>();
        var cache = CreateCache(fetcher, delays: delays);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);

        Assert.Equal(RobotsFetchStatus.Unreachable, outcome.Status);
        Assert.Equal(503, outcome.StatusCode);
        Assert.Equal(4, outcome.Attempts);
        Assert.Equal(4, fetcher.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, delays);
        Assert.NotNull(outcome.FirstUnreachableAt);

        var decision = RobotsUnreachableDecision.Decide(outcome);
        Assert.True(decision.MayCrawl);
        Assert.True(decision.RunWithoutRobotsRules);
        Assert.False(decision.UsedLastGood);

        var finding = RobotsUnreachableFindingFactory.Create(outcome, decision, RobotsUrl, urlId: 7);
        Assert.Equal("indexability.robots-unreachable", finding.RuleKey);
        Assert.Equal(FindingSeverity.Error, finding.Severity); // Critical maps to Error
        Assert.Equal(7, finding.UrlId);
        Assert.Contains("\"statusCode\":503", finding.EvidenceJson);
        Assert.Contains("firstUnreachableAt", finding.EvidenceJson);
    }

    [Fact]
    public async Task RateLimit429_HonoursRetryAfterWithinBounds()
    {
        var fetcher = new SequenceFetcher()
            .Then(429, headers: Headers(("Retry-After", "1")))
            .Then(200, "User-agent: *\nDisallow: /x");
        var delays = new List<TimeSpan>();
        var cache = CreateCache(fetcher, delays: delays);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);

        Assert.Equal(RobotsFetchStatus.Fetched, outcome.Status);
        Assert.Equal(2, outcome.Attempts);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1) }, delays);
        Assert.Equal(TimeSpan.FromSeconds(1), outcome.RetryAfter);
    }

    [Fact]
    public async Task RateLimit429_LongRetryAfterIsCappedByTheBoundedSchedule()
    {
        var fetcher = new SequenceFetcher()
            .Then(429, headers: Headers(("Retry-After", "120")))
            .Then(503);
        var delays = new List<TimeSpan>();
        var cache = CreateCache(fetcher, delays: delays);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);

        // The schedule's 7 s total budget wins over a longer server hint.
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, delays);
        Assert.Equal(RobotsFetchStatus.Unreachable, outcome.Status);
        Assert.Equal(TimeSpan.FromSeconds(120), outcome.RetryAfter);
    }

    [Fact]
    public async Task NetworkError_IsUnreachableWithErrorDetail()
    {
        var fetcher = new SequenceFetcher().ThenThrow(new HttpRequestException("connection refused"));
        var cache = CreateCache(fetcher);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);

        Assert.Equal(RobotsFetchStatus.Unreachable, outcome.Status);
        Assert.Null(outcome.StatusCode);
        Assert.Contains("connection refused", outcome.Error);
    }

    [Fact]
    public async Task FirstUnreachableTimestamp_PersistsAcrossProbesAndClearsOnRecovery()
    {
        var time = new ManualTimeProvider();
        var fetcher = new SequenceFetcher().Then(503);
        var cache = CreateCache(fetcher, time: time);

        var first = await cache.GetOutcomeAsync(Host, AuditId);
        time.Advance(TimeSpan.FromSeconds(60));
        var second = await cache.GetOutcomeAsync(Host, AuditId);

        Assert.Equal(first.FirstUnreachableAt, second.FirstUnreachableAt);

        fetcher.Then(200, "User-agent: *\nAllow: /");
        time.Advance(TimeSpan.FromSeconds(60));
        var recovered = await cache.GetOutcomeAsync(Host, AuditId);
        Assert.Equal(RobotsFetchStatus.Fetched, recovered.Status);
        Assert.Null(recovered.FirstUnreachableAt);

        fetcher.Then(500);
        time.Advance(TimeSpan.FromHours(25));
        var again = await cache.GetOutcomeAsync(Host, AuditId);
        Assert.Equal(RobotsFetchStatus.Unreachable, again.Status);
        Assert.True(again.FirstUnreachableAt > first.FirstUnreachableAt);
    }

    [Fact]
    public async Task UnreachableOutcome_IsCachedForTheRecoveryProbeInterval()
    {
        var time = new ManualTimeProvider();
        var fetcher = new SequenceFetcher().Then(503);
        var cache = CreateCache(fetcher, time: time);

        await cache.GetOutcomeAsync(Host, AuditId);
        var requestsAfterFirst = fetcher.Requests.Count;
        await cache.GetOutcomeAsync(Host, AuditId);
        Assert.Equal(requestsAfterFirst, fetcher.Requests.Count);

        time.Advance(TimeSpan.FromSeconds(61));
        await cache.GetOutcomeAsync(Host, AuditId);
        Assert.True(fetcher.Requests.Count > requestsAfterFirst);
    }

    [Fact]
    public async Task LastGoodWithinThirtyDays_IsAppliedByTheDecision()
    {
        var time = new ManualTimeProvider();
        var now = time.GetUtcNow();
        var lastGood = new RobotsLastGood(Host, "User-agent: *\nDisallow: /stale", now.AddDays(-10), AuditId: 7, RobotsUrlId: 70);
        var fetcher = new SequenceFetcher().Then(503);
        var cache = CreateCache(fetcher, time: time, lastGoodStore: new FixedLastGoodStore(lastGood));

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);
        var decision = RobotsUnreachableDecision.Decide(outcome, RobotsUnreachablePolicy.CrawlAndFlag);

        Assert.Equal(RobotsFetchStatus.Unreachable, outcome.Status);
        Assert.NotNull(outcome.LastGoodDocument);
        Assert.Equal(lastGood.FetchedAt, outcome.LastGoodFetchedAt);
        Assert.True(decision.MayCrawl);
        Assert.True(decision.UsedLastGood);
        Assert.False(decision.RunWithoutRobotsRules);
        Assert.False(new RobotsTxtParser().Evaluate(decision.Rules, "https://down.example/stale/x", "CrawlForge").Allowed);

        var finding = RobotsUnreachableFindingFactory.Create(outcome, decision, RobotsUrl);
        Assert.Contains("lastGoodFetchedAt", finding.EvidenceJson);
    }

    [Fact]
    public async Task LastGoodOlderThanThirtyDays_IsIgnoredAndAuditRunsWithoutRules()
    {
        var time = new ManualTimeProvider();
        var stale = new RobotsLastGood(Host, "User-agent: *\nDisallow: /", time.GetUtcNow().AddDays(-31), AuditId: 7, RobotsUrlId: 70);
        var fetcher = new SequenceFetcher().Then(503);
        var cache = CreateCache(fetcher, time: time, lastGoodStore: new FixedLastGoodStore(stale));

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);
        var decision = RobotsUnreachableDecision.Decide(outcome);

        Assert.Null(outcome.LastGoodDocument);
        Assert.Null(outcome.LastGoodFetchedAt);
        Assert.True(decision.RunWithoutRobotsRules);
    }

    [Fact]
    public async Task SkipHostPolicy_DoesNotCrawlWhileUnreachable()
    {
        var fetcher = new SequenceFetcher().Then(503);
        var cache = CreateCache(fetcher);

        var outcome = await cache.GetOutcomeAsync(Host, AuditId);
        var decision = RobotsUnreachableDecision.Decide(outcome, RobotsUnreachablePolicy.SkipHost);

        Assert.False(decision.MayCrawl);
        Assert.False(decision.UsedLastGood);
        Assert.Equal("skip-host", decision.Reason);
        Assert.Equal(RobotsUnreachablePolicy.SkipHost, decision.Policy);
    }

    [Theory]
    [InlineData(null, RobotsUnreachablePolicy.CrawlAndFlag)]
    [InlineData("{}", RobotsUnreachablePolicy.CrawlAndFlag)]
    [InlineData("{\"robotsPolicy\":\"crawl-and-flag\"}", RobotsUnreachablePolicy.CrawlAndFlag)]
    [InlineData("{\"robotsPolicy\":\"skip-host\"}", RobotsUnreachablePolicy.SkipHost)]
    [InlineData("{\"robotsPolicy\":\"not-a-policy\"}", RobotsUnreachablePolicy.CrawlAndFlag)]
    [InlineData("{\"robotsPolicy\":null}", RobotsUnreachablePolicy.CrawlAndFlag)]
    [InlineData("not json", RobotsUnreachablePolicy.CrawlAndFlag)]
    public void PolicyReader_MapsBehaviourDocumentMemberWithDefault(string? json, RobotsUnreachablePolicy expected)
    {
        Assert.Equal(expected, RobotsPolicyReader.Read(json));
    }

    private static RobotsCache CreateCache(
        SequenceFetcher fetcher,
        List<TimeSpan>? delays = null,
        ManualTimeProvider? time = null,
        IRobotsLastGoodStore? lastGoodStore = null)
    {
        delays ??= [];
        return new RobotsCache(
            fetcher,
            new RobotsTxtParser(),
            options: new RobotsCacheOptions(),
            timeProvider: time ?? new ManualTimeProvider(),
            lastGoodStore: lastGoodStore,
            delayAsync: (delay, _) =>
            {
                delays.Add(delay);
                return Task.CompletedTask;
            });
    }

    private static IReadOnlyDictionary<string, string> Headers(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    private sealed class FixedLastGoodStore(RobotsLastGood copy) : IRobotsLastGoodStore
    {
        public Task<RobotsLastGood?> FindAsync(long currentAuditId, string host, CancellationToken cancellationToken = default) =>
            Task.FromResult<RobotsLastGood?>(copy);
    }

    private sealed class SequenceFetcher : IHttpFetcher
    {
        private readonly List<Func<HttpFetchResult>> _steps = [];

        public List<HttpFetchRequest> Requests { get; } = [];

        public SequenceFetcher Then(int statusCode, string body = "", IReadOnlyDictionary<string, string>? headers = null)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(body);
            _steps.Add(() => new HttpFetchResult(
                RobotsUrl,
                statusCode,
                headers ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                new ReadOnlyMemory<byte>(bytes),
                TimeSpan.Zero,
                TimeSpan.Zero));
            return this;
        }

        public SequenceFetcher ThenThrow(Exception exception)
        {
            _steps.Add(() => throw exception);
            return this;
        }

        public Task<HttpFetchResult> FetchAsync(HttpFetchRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            var index = Math.Min(Requests.Count - 1, _steps.Count - 1);
            return Task.FromResult(_steps[index]());
        }
    }
}
