using CrawlForge.Api.Hubs;
using CrawlForge.Api.Metrics;
using CrawlForge.Contracts.Api;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-14 metric family coverage (G06; FS-CRAWL-001 §10.5, FS-CRAWL-002
/// §3.7/§7.3): every specified family exists with real help text, the
/// Prometheus exposition renders deterministically (counters accumulate,
/// gauges replace), runtime memory/GC/WAL families refresh from the health
/// sampler at render time, and identity dimensions are rejected.
/// </summary>
public sealed class MetricsFamilyConformanceTests
{
    private static readonly string[] SpecifiedFamilies =
    [
        // §10.5 parent families
        MetricFamilyCatalog.CrawlUrlsTotal,
        MetricFamilyCatalog.CrawlThroughputPerSecond,
        MetricFamilyCatalog.FrontierDepth,
        MetricFamilyCatalog.AuditPhaseDurationSeconds,
        MetricFamilyCatalog.FindingsEmittedTotal,
        MetricFamilyCatalog.DbOperationDurationSeconds,
        MetricFamilyCatalog.ContentStoreBytes,
        MetricFamilyCatalog.HubConnections,
        // §7.3 formalized runtime families
        MetricFamilyCatalog.ProcessWorkingSetBytes,
        MetricFamilyCatalog.ProcessManagedHeapBytes,
        MetricFamilyCatalog.GcCollectionsTotal,
        MetricFamilyCatalog.SqliteWalBytes,
        // §3.7 host-throttle families
        MetricFamilyCatalog.HostEffectiveRate,
        MetricFamilyCatalog.HostConcurrency,
        MetricFamilyCatalog.HostThrottleAdjustmentsTotal,
    ];

    [Fact]
    public void Catalog_CoversEverySpecifiedFamily_WithSpecificHelp()
    {
        foreach (var family in SpecifiedFamilies)
        {
            Assert.NotEqual("Local CrawlForge metric.", MetricFamilyCatalog.HelpFor(family));
        }

        Assert.Equal(SpecifiedFamilies.Length, SpecifiedFamilies.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Exposition_RendersEveryRecordedFamily_Deterministically()
    {
        var metrics = new PrometheusMetricsExposition();
        foreach (var family in SpecifiedFamilies)
        {
            var labels = family == MetricFamilyCatalog.GcCollectionsTotal
                ? new Dictionary<string, string> { ["generation"] = "0" }
                : family == MetricFamilyCatalog.HostEffectiveRate
                    ? new Dictionary<string, string> { ["host"] = "127.0.0.1" }
                    : null;
            metrics.Record(family, 1, labels);
        }

        var first = metrics.Render();
        Assert.Equal(first, metrics.Render());
        foreach (var family in SpecifiedFamilies)
        {
            Assert.Contains($"# HELP {family} ", first, StringComparison.Ordinal);
            Assert.Contains($"# TYPE {family} ", first, StringComparison.Ordinal);
        }

        // Families ending in _total are counters; the rest are gauges.
        Assert.Contains("# TYPE crawl_urls_total counter", first, StringComparison.Ordinal);
        Assert.Contains("# TYPE findings_emitted_total counter", first, StringComparison.Ordinal);
        Assert.Contains("# TYPE gc_collections_total counter", first, StringComparison.Ordinal);
        Assert.Contains("# TYPE hub_connections gauge", first, StringComparison.Ordinal);
        Assert.Contains("# TYPE host_effective_rate gauge", first, StringComparison.Ordinal);

        // Counter accumulation vs. gauge replacement.
        metrics.Record(MetricFamilyCatalog.CrawlUrlsTotal, 2);
        metrics.Record(MetricFamilyCatalog.HubConnections, 5);
        var second = metrics.Render();
        Assert.Contains("crawl_urls_total 3", second, StringComparison.Ordinal);
        Assert.Contains("hub_connections 5", second, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeFamilies_RefreshFromTheSampler_AtRenderTime()
    {
        var sampler = new MutableSampler();
        var metrics = new PrometheusMetricsExposition(sampler);

        var text = metrics.Render();
        Assert.Contains("process_working_set_bytes 1000000", text, StringComparison.Ordinal);
        Assert.Contains("process_managed_heap_bytes 500000", text, StringComparison.Ordinal);
        Assert.Contains("gc_collections_total{generation=\"0\"} 3", text, StringComparison.Ordinal);
        Assert.Contains("gc_collections_total{generation=\"1\"} 2", text, StringComparison.Ordinal);
        Assert.Contains("gc_collections_total{generation=\"2\"} 1", text, StringComparison.Ordinal);
        Assert.Contains("sqlite_wal_bytes 4096", text, StringComparison.Ordinal);

        sampler.Payload = sampler.Payload with { BackendWorkingSetBytes = 2_000_000, SqliteWalBytes = null };
        var refreshed = metrics.Render();
        Assert.Contains("process_working_set_bytes 2000000", refreshed, StringComparison.Ordinal);
        Assert.DoesNotContain("sqlite_wal_bytes", refreshed, StringComparison.Ordinal);

        // Hub payload and the rendered families carry the same values.
        Assert.Contains($"process_managed_heap_bytes {sampler.Payload.ManagedHeapBytes}", refreshed, StringComparison.Ordinal);
    }

    [Fact]
    public void Exposition_RejectsIdentityDimensions()
    {
        var metrics = new PrometheusMetricsExposition();
        Assert.Throws<ArgumentException>(() =>
            metrics.Record("custom_metric", 1, new Dictionary<string, string> { ["userId"] = "42" }));
        Assert.Throws<ArgumentException>(() =>
            metrics.Record("custom_metric", 1, new Dictionary<string, string> { ["machineId"] = "abc" }));
        Assert.Throws<ArgumentException>(() =>
            metrics.Record("custom_metric", 1, new Dictionary<string, string> { ["account"] = "x" }));
    }

    private sealed class MutableSampler : ISystemHealthSampler
    {
        public SystemHealthPayload Payload { get; set; } =
            new(DateTimeOffset.UnixEpoch, 1_000_000, 500_000, 3, 2, 1, 4096, null);

        public SystemHealthSnapshot CaptureSnapshot() =>
            new(Payload.BackendWorkingSetBytes, Payload.ManagedHeapBytes, Payload.SqliteWalBytes, Payload.Timestamp);

        public SystemHealthPayload CapturePayload() => Payload;
    }
}
