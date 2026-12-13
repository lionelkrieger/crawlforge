using System.Text.Json;
using CrawlForge.Audit.Performance;
using CrawlForge.Audit.Tests.Performance.Support;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Rendering;
using Xunit;

namespace CrawlForge.Audit.Tests.Performance;

/// <summary>
/// WP-12-01 performance-metric wire conformance (FS-CRAWL-001 §7.11/§8.1; the
/// G06 metric families). The producer is the REAL performance pipeline; the
/// consumer is the REAL <c>metric_summaries</c> persistence the execution engine
/// uses (<see cref="MetricSummaryDto"/> through the locked generic repository),
/// read back through the same read surface the charts/explorer routes use. The
/// lab probe is the only faked boundary.
/// </summary>
public sealed class PerformanceMetricConformanceTests
{
    private const string PageHtml = """
        <html lang="en"><head>
          <title>Metric conformance</title>
          <link rel="stylesheet" href="/site.css">
        </head><body><main><h1>Metrics fixture</h1> <p>Measured body copy.</p></main></body></html>
        """;

    private static RenderedNetworkEntry Entry(string url, string type, long bytes, string? mime) =>
        new(url, type, "GET", 200, mime, bytes, bytes, TimingJson: null, FromCache: false, FromServiceWorker: false);

    /// <summary>
    /// The performance metric contributions produced by the real pipeline reach
    /// the real metric_summaries consumer with the exact keys, values and URL
    /// dimensions, and survive a read back through the real repository.
    /// </summary>
    [Fact]
    public async Task PerformanceMetrics_ReachTheRealMetricSummariesConsumer()
    {
        await using var stack = new PerformanceSqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, "/metrics");

        await NetworkWaterfallArtifactWriter.PersistAsync(
            stack.ContentStore,
            auditId,
            url.Id,
            [Entry("https://target.test/", "document", 2048, "text/html")]);

        var pipeline = new PerformanceAnalysisPipeline(
            probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample()),
            artifacts: stack.Artifacts,
            contentStore: stack.ContentStore);
        var context = PerformanceContexts.Create(
            html: PageHtml,
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch(bodyBytes: 2048, ttfbMs: 64),
            capturedRequests: [PerformanceContexts.Captured("https://target.test/", "text/html")])
            with
            {
                AuditId = auditId,
                Url = PerformanceContexts.Url(url.Id, auditId),
            };

        var analysis = await pipeline.AnalyzeAsync(context);

        // Producer: URL-scoped metric contributions.
        Assert.NotEmpty(analysis.Metrics);
        Assert.All(analysis.Metrics, metric => Assert.NotNull(metric.MetricKey));
        Assert.All(analysis.Metrics, metric => Assert.True(metric.Value >= 0));

        // Consumer: the exact MetricSummaryDto write the execution engine performs.
        foreach (var metric in analysis.Metrics)
        {
            await stack.Metrics.CreateAsync(new MetricSummaryDto(
                0, auditId, metric.MetricKey, metric.DimensionsJson, metric.Value));
        }

        var page = await stack.Metrics.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        Assert.Equal(analysis.Metrics.Count, page.Items.Count);

        var stored = page.Items.ToDictionary(
            row => row.MetricKey,
            row => row,
            StringComparer.Ordinal);

        // Core Web Vitals row: LCP/INP/CLS/TTFB.
        Assert.Equal(1200, stored[PerformanceMetricKeys.Lcp].Value);
        Assert.Equal(0.02, stored[PerformanceMetricKeys.Cls].Value);
        Assert.Equal(80, stored[PerformanceMetricKeys.InpProxy].Value);
        Assert.Equal(64, stored[PerformanceMetricKeys.Ttfb].Value);

        // Lab-only vitals, coverage and composition families.
        Assert.Equal(600, stored[PerformanceMetricKeys.Fcp].Value);
        Assert.Equal(40, stored[PerformanceMetricKeys.Tbt].Value);
        Assert.True(stored[PerformanceMetricKeys.CoverageUnusedPercent].Value > 0);
        Assert.Equal(120, stored[PerformanceMetricKeys.DomNodes].Value);
        Assert.Equal(11.5, stored[PerformanceMetricKeys.MinFontSizePx].Value);
        Assert.Equal(2048, stored[PerformanceMetricKeys.TotalBytes].Value);
        Assert.Equal(1, stored[PerformanceMetricKeys.RequestCount].Value);

        // URL-level dimension: every row carries the owning urlId.
        foreach (var row in page.Items)
        {
            using var dimensions = JsonDocument.Parse(row.DimensionsJson);
            Assert.Equal(JsonValueKind.Object, dimensions.RootElement.ValueKind);
            Assert.Equal(url.Id, dimensions.RootElement.GetProperty("urlId").GetInt64());
        }

        // One row per metric key: the MySQL metric_summaries unique key is
        // (audit_id, metric_key, dimensions_hash), so duplicates are a wire defect.
        Assert.Equal(
            page.Items.Count,
            page.Items.Select(row => (row.MetricKey, row.DimensionsJson)).Distinct().Count());
    }

    /// <summary>
    /// The metric read surface the charts route uses (filter by audit + metric
    /// key) returns the stored performance series.
    /// </summary>
    [Fact]
    public async Task StoredPerformanceMetrics_AreReadableByMetricKey()
    {
        await using var stack = new PerformanceSqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, "/chart");

        var pipeline = new PerformanceAnalysisPipeline(probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample()));
        var context = PerformanceContexts.Create(
            html: PageHtml, renderingMode: RenderMode.Always, fetch: PerformanceContexts.Fetch(ttfbMs: 33))
            with
            {
                AuditId = auditId,
                Url = PerformanceContexts.Url(url.Id, auditId),
            };

        var analysis = await pipeline.AnalyzeAsync(context);
        foreach (var metric in analysis.Metrics)
        {
            await stack.Metrics.CreateAsync(new MetricSummaryDto(
                0, auditId, metric.MetricKey, metric.DimensionsJson, metric.Value));
        }

        var series = await stack.Metrics.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["metricKey"] = PerformanceMetricKeys.Lcp,
            }));

        var row = Assert.Single(series.Items);
        Assert.Equal(1200, row.Value);
        using var dimensions = JsonDocument.Parse(row.DimensionsJson);
        Assert.Equal(url.Id, dimensions.RootElement.GetProperty("urlId").GetInt64());
    }

    /// <summary>
    /// Two pages produce two URL-scoped rows for the same metric — URL-level
    /// results are persisted per page, not collapsed.
    /// </summary>
    [Fact]
    public async Task TwoPages_PersistDistinctUrlScopedMetricRows()
    {
        await using var stack = new PerformanceSqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        var first = await stack.CreateUrlAsync(auditId, "/first");
        var second = await stack.CreateUrlAsync(auditId, "/second");

        foreach (var url in new[] { first, second })
        {
            var context = PerformanceContexts.Create(
                html: PageHtml, renderingMode: RenderMode.Always, fetch: PerformanceContexts.Fetch())
                with
            {
                AuditId = auditId,
                Url = PerformanceContexts.Url(url.Id, auditId),
            };

            // A distinct pipeline per page: the sample cache is per audit run.
            var pagePipeline = new PerformanceAnalysisPipeline(probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample()));
            var analysis = await pagePipeline.AnalyzeAsync(context);
            foreach (var metric in analysis.Metrics)
            {
                await stack.Metrics.CreateAsync(new MetricSummaryDto(
                    0, auditId, metric.MetricKey, metric.DimensionsJson, metric.Value));
            }
        }

        var rows = await stack.Metrics.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["metricKey"] = PerformanceMetricKeys.Lcp,
            }));

        Assert.Equal(2, rows.Items.Count);
        var urlIds = rows.Items
            .Select(row =>
            {
                using var dimensions = JsonDocument.Parse(row.DimensionsJson);
                return dimensions.RootElement.GetProperty("urlId").GetInt64();
            })
            .ToHashSet();
        Assert.Equal(new[] { first.Id, second.Id }.ToHashSet(), urlIds);
    }
}
