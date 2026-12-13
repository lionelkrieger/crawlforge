using System.Globalization;
using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Performance;

/// <summary>
/// One render-blocking resource detected in the document (FS-CRAWL-001 §7.11
/// checklist row 90): an external stylesheet, or an external script without
/// <c>async</c>/<c>defer</c> (module scripts are deferred by default).
/// </summary>
/// <param name="Url">Resource URL as declared.</param>
/// <param name="Kind">Resource kind: "stylesheet" or "script".</param>
/// <param name="Reason">Why the resource blocks rendering.</param>
public sealed record RenderBlockingResource(string Url, string Kind, string Reason);

/// <summary>
/// Page-level resource measurements derived from the stored network waterfall
/// plus the fetch and document (FS-CRAWL-001 §7.11; checklist rows 86, 87, 90,
/// 95, 96, 97). All byte counts are transferred bytes; 0 means not measured.
/// </summary>
/// <param name="ResourceCount">Waterfall entries excluding the document.</param>
/// <param name="ResourceBytes">Total transferred subresource bytes.</param>
/// <param name="DocumentBytes">Document body bytes (fetch, else waterfall).</param>
/// <param name="PageWeightBytes">Document plus transferred subresources.</param>
/// <param name="ScriptBytes">Transferred script bytes.</param>
/// <param name="StylesheetBytes">Transferred stylesheet bytes.</param>
/// <param name="ImageBytes">Transferred image bytes.</param>
/// <param name="FontBytes">Transferred font bytes.</param>
/// <param name="MediaBytes">Transferred audio/video bytes.</param>
/// <param name="RenderBlockingCount">Render-blocking scripts/stylesheets.</param>
/// <param name="LargeImageBytes">Image bytes above the large-image threshold.</param>
/// <param name="SlowestResponseMs">Slowest observed response time, when measured.</param>
/// <param name="UncompressedTextBytes">Text-like response bytes served uncompressed.</param>
public sealed record ResourceWaterfallMetrics(
    long ResourceCount,
    long ResourceBytes,
    long DocumentBytes,
    long PageWeightBytes,
    long ScriptBytes,
    long StylesheetBytes,
    long ImageBytes,
    long FontBytes,
    long MediaBytes,
    int RenderBlockingCount,
    long LargeImageBytes,
    double? SlowestResponseMs,
    long UncompressedTextBytes);

/// <summary>
/// Resource-waterfall analysis result: measurements for metric_summaries plus
/// the associated findings (large images, render-blocking resources, slow
/// responses, compression and caching checks).
/// </summary>
/// <param name="Metrics">Page-level resource measurements.</param>
/// <param name="Findings">Resource findings.</param>
public sealed record ResourceWaterfallAnalysis(ResourceWaterfallMetrics Metrics, IReadOnlyList<FindingDraft> Findings);

/// <summary>
/// Resource waterfall analyzer (FS-CRAWL-001 §7.11): reuses the per-request
/// network timing captured in the rendering network-waterfall artifact
/// (§5.6.2) for page weight, resource counts, slow-server detection and large
/// image detection; detects render-blocking scripts/stylesheets from the
/// effective document; and evaluates compression/caching policy from the
/// fetched document response headers. Offline: the waterfall artifact was
/// persisted by THIS audit's capture phase; nothing is fetched at runtime.
/// </summary>
/// <remarks>
/// The stored <see cref="RenderedNetworkEntry"/> shape carries transferred
/// bytes and CDP resource timing but no response headers, so compression and
/// caching are evaluated for the document response (the only response whose
/// headers the locked context exposes). Subresource header visibility is a
/// recorded contract gap (handoff), not silently reported as a pass.
/// </remarks>
public sealed class ResourceWaterfallAnalyzer
{
    private const int MaxEvidenceEntries = 10;

    private static readonly JsonSerializerOptions WaterfallJson = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly HashSet<string> TextLikeMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "text/html",
        "text/css",
        "text/plain",
        "text/xml",
        "text/javascript",
        "text/markdown",
        "application/javascript",
        "application/x-javascript",
        "application/ecmascript",
        "application/json",
        "application/ld+json",
        "application/xml",
        "application/xhtml+xml",
        "application/svg+xml",
        "image/svg+xml",
    };

    private readonly PerformanceAnalyzerOptions _options;
    private readonly IReadRepository<ContentArtifactDto>? _artifacts;
    private readonly IContentStore? _contentStore;

    /// <summary>Creates the analyzer.</summary>
    /// <param name="options">Local options; null uses documented defaults.</param>
    /// <param name="artifacts">Content-artifact read repository used to locate the URL's NetworkWaterfall artifact; null disables waterfall measurement.</param>
    /// <param name="contentStore">Content store used to read waterfall payloads; null disables waterfall measurement.</param>
    public ResourceWaterfallAnalyzer(
        PerformanceAnalyzerOptions? options = null,
        IReadRepository<ContentArtifactDto>? artifacts = null,
        IContentStore? contentStore = null)
    {
        _options = options ?? new PerformanceAnalyzerOptions();
        _artifacts = artifacts;
        _contentStore = contentStore;
    }

    /// <summary>
    /// Measures the page's resource waterfall and produces its findings.
    /// </summary>
    /// <param name="context">Page audit context.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Measurements and findings.</returns>
    public async Task<ResourceWaterfallAnalysis> AnalyzeAsync(
        PageAuditContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var findings = new List<FindingDraft>();
        var renderingEnabled = context.Configuration.RenderingMode != RenderMode.None;
        var entries = await LoadWaterfallEntriesAsync(context.AuditId, context.Url.Id, cancellationToken).ConfigureAwait(false);

        // FS-CRAWL-001 §7.11: the per-request network facts are reused from the
        // rendering network-waterfall capture (§5.6). With no captured waterfall
        // there is no page-weight measurement, so the document/page-weight bytes
        // stay 0 (not measured) rather than being invented from the fetch body.
        var documentBytes = entries.Count > 0 ? context.Fetch?.Body.Length ?? 0 : 0;
        var document = context.RenderedDocument ?? context.Document;

        var metrics = ComputeMetrics(documentBytes, entries, document, _options);

        var largeImages = FindLargeImages(entries, _options.LargeImageThresholdBytes);
        if (largeImages.Count > 0)
        {
            metrics = metrics with
            {
                LargeImageBytes = (long)largeImages.Sum(entry => (double)Math.Max(0, entry.TransferredBytes)),
            };
            findings.Add(LargeImageFinding(context.Url.Id, largeImages, _options.LargeImageThresholdBytes));
        }

        if (metrics.SlowestResponseMs is { } slowest && slowest > _options.SlowResponseThresholdMs)
        {
            findings.Add(SlowResponseFinding(context.Url.Id, slowest, _options.SlowResponseThresholdMs));
        }

        if (document is not null && metrics.RenderBlockingCount > 0)
        {
            findings.Add(RenderBlockingFinding(context.Url.Id, DetectRenderBlocking(document)));
        }

        if (context.Fetch is { } fetch)
        {
            var compression = CompressionFinding(context.Url.Id, fetch, _options);
            if (compression is not null)
            {
                findings.Add(compression);
                metrics = metrics with { UncompressedTextBytes = fetch.Body.Length };
            }

            var caching = CachingFinding(context.Url.Id, fetch, _options);
            if (caching is not null)
            {
                findings.Add(caching);
            }
        }

        if (!renderingEnabled)
        {
            findings.Add(PerformanceFindingFactory.RequiresRenderingNotice(
                context.Url.Id, "resource-waterfall", renderingEnabled));
        }

        return new ResourceWaterfallAnalysis(metrics, findings);
    }

    /// <summary>
    /// Pure measurement core: aggregates the waterfall into page-level metrics.
    /// Exposed for tests and for offline re-aggregation.
    /// </summary>
    /// <param name="documentBytes">Document body bytes (0 when unknown).</param>
    /// <param name="entries">Waterfall entries.</param>
    /// <param name="document">Effective document, when available.</param>
    /// <param name="options">Local options.</param>
    /// <returns>The aggregated metrics.</returns>
    public static ResourceWaterfallMetrics ComputeMetrics(
        long documentBytes,
        IReadOnlyList<RenderedNetworkEntry> entries,
        DomDocument? document,
        PerformanceAnalyzerOptions options)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(options);

        long resourceBytes = 0;
        long scriptBytes = 0;
        long stylesheetBytes = 0;
        long imageBytes = 0;
        long fontBytes = 0;
        long mediaBytes = 0;
        long largeImageBytes = 0;
        double? slowestResponseMs = null;
        var resourceCount = 0;

        foreach (var entry in entries)
        {
            var type = entry.ResourceType ?? string.Empty;
            if (type.Equals("document", StringComparison.OrdinalIgnoreCase))
            {
                if (documentBytes <= 0)
                {
                    documentBytes = Math.Max(0, entry.TransferredBytes);
                }

                continue;
            }

            resourceCount++;
            var bytes = Math.Max(0, entry.TransferredBytes);
            resourceBytes += bytes;

            if (type.Equals("script", StringComparison.OrdinalIgnoreCase))
            {
                scriptBytes += bytes;
            }
            else if (type.Equals("stylesheet", StringComparison.OrdinalIgnoreCase))
            {
                stylesheetBytes += bytes;
            }
            else if (type.Equals("image", StringComparison.OrdinalIgnoreCase))
            {
                imageBytes += bytes;
                if (bytes > options.LargeImageThresholdBytes)
                {
                    largeImageBytes += bytes;
                }
            }
            else if (type.Equals("font", StringComparison.OrdinalIgnoreCase))
            {
                fontBytes += bytes;
            }
            else if (type.Equals("media", StringComparison.OrdinalIgnoreCase))
            {
                mediaBytes += bytes;
            }

            var responseMs = ParseResponseTimingMs(entry.TimingJson);
            if (responseMs is > 0 && (slowestResponseMs is null || responseMs > slowestResponseMs))
            {
                slowestResponseMs = responseMs;
            }
        }

        var renderBlockingCount = document is null ? 0 : DetectRenderBlocking(document).Count;

        return new ResourceWaterfallMetrics(
            resourceCount,
            resourceBytes,
            documentBytes,
            documentBytes + resourceBytes,
            scriptBytes,
            stylesheetBytes,
            imageBytes,
            fontBytes,
            mediaBytes,
            renderBlockingCount,
            largeImageBytes,
            slowestResponseMs,
            UncompressedTextBytes: 0);
    }

    /// <summary>
    /// Detects render-blocking resources in the document: external stylesheets
    /// (except print media) and external scripts without async/defer (module
    /// scripts are deferred by default). One entry per unique URL and kind.
    /// </summary>
    /// <param name="document">The effective document tree.</param>
    /// <returns>Render-blocking resources in document order.</returns>
    public static IReadOnlyList<RenderBlockingResource> DetectRenderBlocking(DomDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var results = new List<RenderBlockingResource>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Visit(document.Root, results, seen);
        return results;
    }

    /// <summary>
    /// Selects image entries whose transferred bytes exceed the threshold.
    /// </summary>
    /// <param name="entries">Waterfall entries.</param>
    /// <param name="thresholdBytes">Large-image threshold.</param>
    /// <returns>The oversized image entries.</returns>
    public static IReadOnlyList<RenderedNetworkEntry> FindLargeImages(
        IReadOnlyList<RenderedNetworkEntry> entries,
        long thresholdBytes)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var result = new List<RenderedNetworkEntry>();
        foreach (var entry in entries)
        {
            if (string.Equals(entry.ResourceType ?? string.Empty, "image", StringComparison.OrdinalIgnoreCase)
                && entry.TransferredBytes > thresholdBytes)
            {
                result.Add(entry);
            }
        }

        return result;
    }

    /// <summary>
    /// Parses a CDP resource-timing payload for the response time in
    /// milliseconds: <c>receiveHeadersEnd</c> (time to response headers) when
    /// present, else <c>responseEnd</c>. Returns null when not derivable.
    /// </summary>
    /// <param name="timingJson">CDP <c>Network.Response.timing</c> payload.</param>
    /// <returns>Response time in milliseconds, or null.</returns>
    public static double? ParseResponseTimingMs(string? timingJson)
    {
        if (string.IsNullOrWhiteSpace(timingJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(timingJson);
            var root = document.RootElement;
            foreach (var name in new[] { "receiveHeadersEnd", "responseEnd" })
            {
                if (root.TryGetProperty(name, out var value)
                    && value.ValueKind == JsonValueKind.Number
                    && value.TryGetDouble(out var milliseconds)
                    && milliseconds > 0)
                {
                    return milliseconds;
                }
            }
        }
        catch (JsonException)
        {
            // Malformed local timing payload: not measured.
        }

        return null;
    }

    private static void Visit(
        DomNode node,
        List<RenderBlockingResource> results,
        HashSet<string> seen)
    {
        if (string.Equals(node.TagName, "link", StringComparison.OrdinalIgnoreCase))
        {
            var rel = Attribute(node, "rel");
            var href = Attribute(node, "href");
            if (!string.IsNullOrWhiteSpace(href)
                && rel is not null
                && rel.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(token => token.Equals("stylesheet", StringComparison.OrdinalIgnoreCase)))
            {
                var media = Attribute(node, "media");
                var blocks = string.IsNullOrWhiteSpace(media)
                    || media.Equals("all", StringComparison.OrdinalIgnoreCase)
                    || media.Equals("screen", StringComparison.OrdinalIgnoreCase);
                if (blocks && seen.Add("stylesheet:" + href))
                {
                    results.Add(new RenderBlockingResource(
                        href,
                        "stylesheet",
                        "An external stylesheet blocks rendering until it is fetched and applied."));
                }
            }
        }

        if (string.Equals(node.TagName, "script", StringComparison.OrdinalIgnoreCase))
        {
            var src = Attribute(node, "src");
            if (!string.IsNullOrWhiteSpace(src))
            {
                var type = Attribute(node, "type");
                var isModule = type is not null && type.Equals("module", StringComparison.OrdinalIgnoreCase);
                var isAsync = HasAttribute(node, "async");
                var isDefer = HasAttribute(node, "defer");
                if (!isModule && !isAsync && !isDefer && seen.Add("script:" + src))
                {
                    results.Add(new RenderBlockingResource(
                        src,
                        "script",
                        "An external script without async/defer blocks HTML parsing."));
                }
            }
        }

        foreach (var child in node.Children)
        {
            Visit(child, results, seen);
        }
    }

    private static string? Attribute(DomNode node, string name)
    {
        foreach (var (key, value) in node.Attributes)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private static bool HasAttribute(DomNode node, string name) => Attribute(node, name) is not null;

    private static FindingDraft LargeImageFinding(
        long urlId,
        IReadOnlyList<RenderedNetworkEntry> images,
        long threshold)
    {
        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["threshold"] = threshold.ToString(CultureInfo.InvariantCulture),
            ["count"] = images.Count.ToString(CultureInfo.InvariantCulture),
        };

        for (var i = 0; i < Math.Min(images.Count, MaxEvidenceEntries); i++)
        {
            details[$"resource[{i}].url"] = images[i].Url;
            details[$"resource[{i}].bytes"] = images[i].TransferredBytes.ToString(CultureInfo.InvariantCulture);
        }

        return PerformanceFindingFactory.Create(
            PerformanceRuleKeys.LargeImage,
            FindingSeverity.Warning,
            urlId,
            new PerformanceEvidence(
                PerformanceRuleKeys.LargeImage,
                PerformanceMetricKeys.LargeImageBytes,
                images.Sum(entry => (double)Math.Max(0, entry.TransferredBytes)),
                threshold,
                Band: null,
                $"{images.Count} image(s) exceeded the large-image threshold of {threshold} bytes.",
                details));
    }

    private static FindingDraft SlowResponseFinding(long urlId, double slowestMs, double thresholdMs)
    {
        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["threshold"] = thresholdMs.ToString(CultureInfo.InvariantCulture),
            ["slowest"] = slowestMs.ToString(CultureInfo.InvariantCulture),
        };

        return PerformanceFindingFactory.Create(
            PerformanceRuleKeys.SlowResponse,
            FindingSeverity.Warning,
            urlId,
            new PerformanceEvidence(
                PerformanceRuleKeys.SlowResponse,
                PerformanceMetricKeys.SlowestResponseMs,
                slowestMs,
                thresholdMs,
                Band: null,
                $"The slowest observed response took {slowestMs.ToString("0.###", CultureInfo.InvariantCulture)} ms "
                    + $"(threshold {thresholdMs.ToString("0.###", CultureInfo.InvariantCulture)} ms).",
                details));
    }

    private static FindingDraft RenderBlockingFinding(
        long urlId,
        IReadOnlyList<RenderBlockingResource> resources)
    {
        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["count"] = resources.Count.ToString(CultureInfo.InvariantCulture),
        };

        for (var i = 0; i < Math.Min(resources.Count, MaxEvidenceEntries); i++)
        {
            details[$"resource[{i}].url"] = resources[i].Url;
            details[$"resource[{i}].kind"] = resources[i].Kind;
            details[$"resource[{i}].reason"] = resources[i].Reason;
        }

        return PerformanceFindingFactory.Create(
            PerformanceRuleKeys.RenderBlocking,
            FindingSeverity.Warning,
            urlId,
            new PerformanceEvidence(
                PerformanceRuleKeys.RenderBlocking,
                PerformanceMetricKeys.RenderBlockingCount,
                resources.Count,
                Threshold: 0,
                Band: null,
                $"{resources.Count} render-blocking resource(s) delay first paint.",
                details));
    }

    private static FindingDraft? CompressionFinding(
        long urlId,
        HttpFetchResult fetch,
        PerformanceAnalyzerOptions options)
    {
        if (!options.CheckCompression)
        {
            return null;
        }

        var contentType = Header(fetch.Headers, "content-type");
        if (string.IsNullOrWhiteSpace(contentType) || !IsTextLike(contentType))
        {
            return null;
        }

        var encoding = Header(fetch.Headers, "content-encoding");
        if (!string.IsNullOrWhiteSpace(encoding) && !encoding.Equals("identity", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["contentType"] = contentType,
            ["contentEncoding"] = string.IsNullOrWhiteSpace(encoding) ? "none" : encoding,
            ["bytes"] = fetch.Body.Length.ToString(CultureInfo.InvariantCulture),
        };

        return PerformanceFindingFactory.Create(
            PerformanceRuleKeys.CompressionMissing,
            FindingSeverity.Warning,
            urlId,
            new PerformanceEvidence(
                PerformanceRuleKeys.CompressionMissing,
                PerformanceMetricKeys.UncompressedTextBytes,
                fetch.Body.Length,
                Threshold: null,
                Band: null,
                $"The text response ({contentType}) was served without compression.",
                details));
    }

    private static FindingDraft? CachingFinding(
        long urlId,
        HttpFetchResult fetch,
        PerformanceAnalyzerOptions options)
    {
        if (!options.CheckCaching)
        {
            return null;
        }

        var cacheControl = Header(fetch.Headers, "cache-control");
        var expires = Header(fetch.Headers, "expires");
        var etag = Header(fetch.Headers, "etag");
        var lastModified = Header(fetch.Headers, "last-modified");

        var hasMaxAge = !string.IsNullOrWhiteSpace(cacheControl)
            && (cacheControl.Contains("max-age", StringComparison.OrdinalIgnoreCase)
                || cacheControl.Contains("s-maxage", StringComparison.OrdinalIgnoreCase));
        var hasNoStore = !string.IsNullOrWhiteSpace(cacheControl)
            && (cacheControl.Contains("no-store", StringComparison.OrdinalIgnoreCase)
                || cacheControl.Contains("no-cache", StringComparison.OrdinalIgnoreCase));
        var hasExpires = !string.IsNullOrWhiteSpace(expires);
        var hasValidator = !string.IsNullOrWhiteSpace(etag) || !string.IsNullOrWhiteSpace(lastModified);
        if (hasMaxAge || hasNoStore || hasExpires || hasValidator)
        {
            return null;
        }

        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["cacheControl"] = cacheControl ?? "none",
            ["expires"] = expires ?? "none",
            ["etag"] = etag ?? "none",
            ["lastModified"] = lastModified ?? "none",
        };

        return PerformanceFindingFactory.Create(
            PerformanceRuleKeys.CachingMissing,
            FindingSeverity.Notice,
            urlId,
            new PerformanceEvidence(
                PerformanceRuleKeys.CachingMissing,
                Metric: null,
                Value: null,
                Threshold: null,
                Band: null,
                "The document response carries no caching policy (Cache-Control, Expires, ETag or Last-Modified).",
                details));
    }

    private static bool IsTextLike(string contentType)
    {
        var mime = contentType.Split(';')[0].Trim();
        return TextLikeMimeTypes.Contains(mime) || mime.StartsWith("text/", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Header(IReadOnlyDictionary<string, string> headers, string name)
    {
        if (headers.TryGetValue(name, out var value))
        {
            return value;
        }

        foreach (var (key, headerValue) in headers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return headerValue;
            }
        }

        return null;
    }

    private async Task<IReadOnlyList<RenderedNetworkEntry>> LoadWaterfallEntriesAsync(
        long auditId,
        long urlId,
        CancellationToken cancellationToken)
    {
        var entries = new List<RenderedNetworkEntry>();
        if (_artifacts is null || _contentStore is null)
        {
            return entries;
        }

        var offset = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var query = new ListQuery(
                Offset: offset,
                Limit: 50,
                Filters: new Dictionary<string, string>
                {
                    ["auditId"] = auditId.ToString(CultureInfo.InvariantCulture),
                    ["urlId"] = urlId.ToString(CultureInfo.InvariantCulture),
                    ["kind"] = ((int)ContentArtifactKind.NetworkWaterfall).ToString(CultureInfo.InvariantCulture),
                });
            var page = await _artifacts.ListAsync(query, cancellationToken).ConfigureAwait(false);
            if (page.Items.Count == 0)
            {
                break;
            }

            foreach (var artifact in page.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await using var stream = await _contentStore.OpenReadAsync(artifact.StorageKey, cancellationToken).ConfigureAwait(false);
                if (stream is null)
                {
                    continue;
                }

                entries.AddRange(await ReadWaterfallEntriesAsync(stream, cancellationToken).ConfigureAwait(false));
            }

            offset += page.Items.Count;
            if (offset >= page.TotalCount)
            {
                break;
            }
        }

        return entries;
    }

    private static async Task<IReadOnlyList<RenderedNetworkEntry>> ReadWaterfallEntriesAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return [];
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var wrapper in new[] { "networkWaterfall", "entries" })
                {
                    if (root.TryGetProperty(wrapper, out var wrapped) && wrapped.ValueKind == JsonValueKind.Array)
                    {
                        root = wrapped;
                        break;
                    }
                }
            }

            if (root.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            try
            {
                return root.Deserialize<List<RenderedNetworkEntry>>(WaterfallJson) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }
    }
}
