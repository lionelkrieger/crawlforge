using System.Text;
using System.Text.Json;
using CrawlForge.Audit.Performance;
using CrawlForge.Audit.Tests.Performance.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Performance;

/// <summary>
/// Resource-waterfall analyzer tests (FS-CRAWL-001 §7.11; CAP-C-086/087/090/091/
/// 092/095/096/097): page weight, resource counts and bytes by type, slow-server
/// detection, large images, render-blocking detection, compression and caching
/// checks, and the waterfall artifact reader.
/// </summary>
public sealed class ResourceWaterfallAnalyzerTests
{
    private static RenderedNetworkEntry Entry(
        string url,
        string type,
        long bytes,
        string? mimeType = null,
        string? timingJson = null) =>
        new(url, type, "GET", 200, mimeType, bytes, bytes, timingJson, FromCache: false, FromServiceWorker: false);

    private const string RenderBlockingHtml = """
        <html><head>
          <link rel="stylesheet" href="/site.css">
          <link rel="stylesheet" href="/print.css" media="print">
          <script src="/blocking.js"></script>
          <script src="/deferred.js" defer></script>
          <script src="/async.js" async></script>
          <script type="module" src="/module.js"></script>
        </head><body><p>x</p></body></html>
        """;

    [Fact]
    public void ComputeMetrics_AggregatesCountsBytesAndPageWeight()
    {
        var entries = new[]
        {
            Entry("https://target.test/", "document", 2048, "text/html"),
            Entry("https://target.test/app.js", "script", 1000, "application/javascript"),
            Entry("https://target.test/site.css", "stylesheet", 500, "text/css"),
            Entry("https://target.test/logo.png", "image", 300, "image/png"),
            Entry("https://target.test/font.woff2", "font", 200, "font/woff2"),
            Entry("https://target.test/clip.mp4", "media", 400, "video/mp4"),
            Entry("https://target.test/api", "fetch", 120, "application/json"),
        };

        var metrics = ResourceWaterfallAnalyzer.ComputeMetrics(
            documentBytes: 2048, entries: entries, document: null, options: new PerformanceAnalyzerOptions());

        Assert.Equal(6, metrics.ResourceCount);          // document excluded
        Assert.Equal(2520, metrics.ResourceBytes);       // 1000+500+300+200+400+120
        Assert.Equal(2048, metrics.DocumentBytes);
        Assert.Equal(4568, metrics.PageWeightBytes);     // document + subresources
        Assert.Equal(1000, metrics.ScriptBytes);
        Assert.Equal(500, metrics.StylesheetBytes);
        Assert.Equal(300, metrics.ImageBytes);
        Assert.Equal(200, metrics.FontBytes);
        Assert.Equal(400, metrics.MediaBytes);
    }

    [Fact]
    public void ComputeMetrics_InfersDocumentBytesFromWaterfallWhenFetchMissing()
    {
        var entries = new[] { Entry("https://target.test/", "document", 4096, "text/html") };

        var metrics = ResourceWaterfallAnalyzer.ComputeMetrics(
            documentBytes: 0, entries: entries, document: null, options: new PerformanceAnalyzerOptions());

        Assert.Equal(4096, metrics.DocumentBytes);
        Assert.Equal(4096, metrics.PageWeightBytes);
        Assert.Equal(0, metrics.ResourceCount);
    }

    [Fact]
    public void ComputeMetrics_SlowestResponse_ReadsReceiveHeadersEnd()
    {
        const string timing = """{"requestTime":0,"receiveHeadersEnd":742.5,"responseEnd":900}""";
        var entries = new[] { Entry("https://target.test/app.js", "script", 10, timingJson: timing) };

        var metrics = ResourceWaterfallAnalyzer.ComputeMetrics(
            documentBytes: 100, entries: entries, document: null, options: new PerformanceAnalyzerOptions());

        Assert.Equal(742.5, metrics.SlowestResponseMs);
    }

    [Fact]
    public void ComputeMetrics_LargeImageBytes_RespectsThreshold()
    {
        var entries = new[]
        {
            Entry("https://target.test/small.png", "image", 1000, "image/png"),
            Entry("https://target.test/big.png", "image", 5000, "image/png"),
        };

        var metrics = ResourceWaterfallAnalyzer.ComputeMetrics(
            documentBytes: 10, entries: entries, document: null, options: new PerformanceAnalyzerOptions
            {
                LargeImageThresholdBytes = 2000,
            });

        Assert.Equal(5000, metrics.LargeImageBytes);
    }

    [Fact]
    public void DetectRenderBlocking_FindsExternalStylesheetAndPlainScriptOnly()
    {
        var document = PerformanceContexts.Parse(RenderBlockingHtml);

        var blocking = ResourceWaterfallAnalyzer.DetectRenderBlocking(document);

        Assert.Equal(2, blocking.Count);
        Assert.Contains(blocking, resource => resource.Kind == "stylesheet" && resource.Url == "/site.css");
        Assert.Contains(blocking, resource => resource.Kind == "script" && resource.Url == "/blocking.js");
        Assert.DoesNotContain(blocking, resource => resource.Url is "/print.css" or "/deferred.js" or "/async.js" or "/module.js");
    }

    [Fact]
    public void FindLargeImages_SelectsImagesAboveThreshold()
    {
        var small = Entry("https://target.test/small.png", "image", 10, "image/png");
        var big = Entry("https://target.test/big.png", "image", 10_000, "image/png");
        var script = Entry("https://target.test/app.js", "script", 99_000, "application/javascript");

        var large = ResourceWaterfallAnalyzer.FindLargeImages(new[] { small, big, script }, 2000);

        var entry = Assert.Single(large);
        Assert.Equal("https://target.test/big.png", entry.Url);
    }

    [Fact]
    public void ParseResponseTimingMs_PrefersReceiveHeadersEnd_FallsBackToResponseEnd()
    {
        Assert.Equal(742.5, ResourceWaterfallAnalyzer.ParseResponseTimingMs("""{"receiveHeadersEnd":742.5,"responseEnd":900}"""));
        Assert.Equal(900, ResourceWaterfallAnalyzer.ParseResponseTimingMs("""{"responseEnd":900}"""));
        Assert.Null(ResourceWaterfallAnalyzer.ParseResponseTimingMs(null));
        Assert.Null(ResourceWaterfallAnalyzer.ParseResponseTimingMs("{broken"));
        Assert.Null(ResourceWaterfallAnalyzer.ParseResponseTimingMs("""{"receiveHeadersEnd":0}"""));
    }

    [Fact]
    public async Task AnalyzeAsync_EmitsLargeImageSlowResponseRenderBlockingCompressionAndCachingFindings()
    {
        const string timing = """{"receiveHeadersEnd":1500}""";
        var entries = new[]
        {
            Entry("https://target.test/", "document", 512, "text/html"),
            Entry("https://target.test/big.png", "image", 500_000, "image/png"),
            Entry("https://target.test/app.js", "script", 20_000, "application/javascript", timing),
        };
        var artifact = CreateArtifact(entries);
        var artifacts = new FakeArtifactRepository(artifact.Row);
        var store = new FakeContentStore((artifact.Key, artifact.Body));

        var analyzer = new ResourceWaterfallAnalyzer(
            new PerformanceAnalyzerOptions(), artifacts, store);
        var context = PerformanceContexts.Create(
            html: RenderBlockingHtml,
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch(bodyBytes: 512, headers: new Dictionary<string, string>
            {
                ["content-type"] = "text/html; charset=utf-8",
            }));

        var analysis = await analyzer.AnalyzeAsync(context);

        Assert.Equal(500_000, analysis.Metrics.ImageBytes);
        Assert.Equal(500_000, analysis.Metrics.LargeImageBytes);
        Assert.Equal(1500, analysis.Metrics.SlowestResponseMs);
        Assert.Equal(2, analysis.Metrics.RenderBlockingCount);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.LargeImage);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.SlowResponse);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.RenderBlocking);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.CompressionMissing);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.CachingMissing);
        Assert.All(analysis.Findings, finding => Assert.Equal(AuditCategory.Performance, finding.Category));
    }

    [Fact]
    public async Task AnalyzeAsync_CompressedAndCachedDocument_EmitsNoCompressionOrCachingFindings()
    {
        var artifact = CreateArtifact([]);
        var analyzer = new ResourceWaterfallAnalyzer(
            new PerformanceAnalyzerOptions(),
            new FakeArtifactRepository(artifact.Row),
            new FakeContentStore((artifact.Key, artifact.Body)));
        var context = PerformanceContexts.Create(
            html: "<html><body><p>x</p></body></html>",
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch(headers: new Dictionary<string, string>
            {
                ["content-type"] = "text/html",
                ["content-encoding"] = "gzip",
                ["cache-control"] = "max-age=3600",
            }));

        var analysis = await analyzer.AnalyzeAsync(context);

        Assert.DoesNotContain(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.CompressionMissing);
        Assert.DoesNotContain(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.CachingMissing);
    }

    [Fact]
    public async Task AnalyzeAsync_NoArtifactsAvailable_MeasuresNothingWithoutInventingFindings()
    {
        var analyzer = new ResourceWaterfallAnalyzer(new PerformanceAnalyzerOptions());
        var context = PerformanceContexts.Create(
            html: RenderBlockingHtml,
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch());

        var analysis = await analyzer.AnalyzeAsync(context);

        Assert.Equal(0, analysis.Metrics.ResourceCount);
        Assert.Equal(0, analysis.Metrics.PageWeightBytes);
        Assert.DoesNotContain(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.LargeImage);
        Assert.DoesNotContain(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.SlowResponse);
        // Render-blocking detection reads the document, not the artifact.
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.RenderBlocking);
    }

    [Fact]
    public async Task AnalyzeAsync_MalformedArtifactPayload_IsTolerated()
    {
        var row = new ContentArtifactDto(1, 100, 1, ContentArtifactKind.NetworkWaterfall, "broken", 12, "hash");
        var analyzer = new ResourceWaterfallAnalyzer(
            new PerformanceAnalyzerOptions(),
            new FakeArtifactRepository(row),
            new FakeContentStore(("broken", Encoding.UTF8.GetBytes("{not json"))));
        var context = PerformanceContexts.Create(html: "<html><body>x</body></html>", renderingMode: RenderMode.Always);

        var analysis = await analyzer.AnalyzeAsync(context);

        Assert.Equal(0, analysis.Metrics.ResourceCount);
    }

    /// <summary>Helper: builds a persisted waterfall artifact row plus its body.</summary>
    private sealed record PersistedArtifact(ContentArtifactDto Row, string Key, byte[] Body);

    private static PersistedArtifact CreateArtifact(IReadOnlyList<RenderedNetworkEntry> entries)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(entries, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        return new PersistedArtifact(
            new ContentArtifactDto(1, 100, 1, ContentArtifactKind.NetworkWaterfall, "key-1", body.Length, "hash"),
            "key-1",
            body);
    }
}
