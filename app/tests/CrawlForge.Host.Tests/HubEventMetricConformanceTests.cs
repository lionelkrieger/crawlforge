using System.Collections.Concurrent;
using CrawlForge.Api.Hubs;
using CrawlForge.Api.Metrics;
using CrawlForge.Contracts.Api;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-14 metric-family conformance (G06; FS-CRAWL-001 §10.5,
/// FS-CRAWL-002 §3.7/§7.3): real producer publications (the engine's
/// <see cref="AuditRunEventPublisher"/> and the real wire payload shapes)
/// cross the real hub core and land in the real local exposition. No
/// synthetic metric writes — every observation is derived from an event the
/// engine actually publishes.
/// </summary>
public sealed class HubEventMetricConformanceTests
{
    [Fact]
    public async Task LosslessProducerBatches_ProduceExactCounterFamilies()
    {
        var metrics = new PrometheusMetricsExposition();
        var channel = new RecordingChannel();
        await using var hub = new RealtimeHubService(channel, new FixedSampler(), new ManualTimeProvider(), metrics);
        var publisher = new AuditRunEventPublisher(hub);

        await publisher.PublishUrlBatchAsync(
            7,
            [
                new UrlBatchEntry("1", "https://example.test/a", "2xx"),
                new UrlBatchEntry("2", "https://example.test/b", "2xx"),
                new UrlBatchEntry("3", "https://example.test/c", "4xx")
            ]);

        await publisher.PublishFindingsUpdatedAsync(
            7,
            new Dictionary<string, int> { ["error"] = 2, ["warning"] = 1 },
            new Dictionary<string, int> { ["linking"] = 3 });

        var text = metrics.Render();
        Assert.Contains("crawl_urls_total{auditId=\"7\",statusClass=\"2xx\"} 2", text, StringComparison.Ordinal);
        Assert.Contains("crawl_urls_total{auditId=\"7\",statusClass=\"4xx\"} 1", text, StringComparison.Ordinal);
        Assert.Contains("findings_emitted_total{auditId=\"7\",severity=\"error\"} 2", text, StringComparison.Ordinal);
        Assert.Contains("findings_emitted_total{auditId=\"7\",severity=\"warning\"} 1", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CrawlProgress_RecordsThroughputAndFrontierDepthGauges()
    {
        var metrics = new PrometheusMetricsExposition();
        await using var hub = new RealtimeHubService(new RecordingChannel(), new FixedSampler(), new ManualTimeProvider(), metrics);

        await hub.PublishAsync(new HubEvent(
            HubEventCatalog.CrawlProgress,
            """
            {"auditId":"7","counters":{"fetched":120},"queued":42,"phase":"crawling",
             "elapsedSeconds":60.0,"throughputPerSecond":2.0,"estimatedRemainderSeconds":null,
             "wafBlocked":1,"throttledHostCount":0,"meanEffectiveRate":2.0}
            """));

        var text = metrics.Render();
        Assert.Contains("crawl_throughput_per_second{auditId=\"7\",phase=\"crawling\"} 2", text, StringComparison.Ordinal);
        Assert.Contains("frontier_depth{auditId=\"7\"} 42", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostThrottle_RecordsRateConcurrencyAndAdjustmentCounter()
    {
        var metrics = new PrometheusMetricsExposition();
        await using var hub = new RealtimeHubService(new RecordingChannel(), new FixedSampler(), new ManualTimeProvider(), metrics);

        await hub.PublishAsync(new HubEvent(
            HubEventCatalog.HostThrottle,
            """
            {"auditId":"7","host":"example.test","trigger":"ttfb","rateBefore":4.0,"rateAfter":2.0,
             "concurrencyBefore":2,"concurrencyAfter":1,"ttfbSampleMs":800,"rollingBaselineRate":640.0}
            """));

        var text = metrics.Render();
        Assert.Contains("host_effective_rate{auditId=\"7\",host=\"example.test\"} 2", text, StringComparison.Ordinal);
        Assert.Contains("host_concurrency{auditId=\"7\",host=\"example.test\"} 1", text, StringComparison.Ordinal);
        Assert.Contains(
            "host_throttle_adjustments_total{auditId=\"7\",host=\"example.test\",trigger=\"ttfb\"} 1",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task StageTransitions_MeasurePhaseDurations()
    {
        var time = new ManualTimeProvider();
        var metrics = new PrometheusMetricsExposition();
        await using var hub = new RealtimeHubService(new RecordingChannel(), new FixedSampler(), time, metrics);

        await hub.PublishAsync(new HubEvent(
            HubEventCatalog.StageChanged,
            """{"auditId":"7","previousState":"queued","newState":"running","phase":"crawling"}"""));
        time.Advance(TimeSpan.FromSeconds(30));
        await hub.PublishAsync(new HubEvent(
            HubEventCatalog.StageChanged,
            """{"auditId":"7","previousState":"running","newState":"analyzing","phase":"analysis"}"""));
        time.Advance(TimeSpan.FromSeconds(5));
        await hub.PublishAsync(new HubEvent(
            HubEventCatalog.AuditCompleted,
            """{"auditId":"7","finalCounters":{"fetched":1},"reportReady":true}"""));

        var text = metrics.Render();
        Assert.Contains("audit_phase_duration_seconds{auditId=\"7\",phase=\"crawling\"} 30", text, StringComparison.Ordinal);
        Assert.Contains("audit_phase_duration_seconds{auditId=\"7\",phase=\"analysis\"} 5", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryDerivedFamily_HasSpecificHelpText()
    {
        string[] derived =
        [
            MetricFamilyCatalog.CrawlUrlsTotal,
            MetricFamilyCatalog.CrawlThroughputPerSecond,
            MetricFamilyCatalog.FrontierDepth,
            MetricFamilyCatalog.AuditPhaseDurationSeconds,
            MetricFamilyCatalog.FindingsEmittedTotal,
            MetricFamilyCatalog.HostEffectiveRate,
            MetricFamilyCatalog.HostConcurrency,
            MetricFamilyCatalog.HostThrottleAdjustmentsTotal
        ];

        foreach (var family in derived)
        {
            Assert.NotEqual("Local CrawlForge metric.", MetricFamilyCatalog.HelpFor(family));
        }
    }

    private sealed record SentRecord(string Name, string PayloadJson, string? Group);

    private sealed class RecordingChannel : IHubClientChannel
    {
        public ConcurrentQueue<SentRecord> Events { get; } = new();

        public Task SendAllAsync(string eventName, string payloadJson, CancellationToken cancellationToken = default)
        {
            Events.Enqueue(new SentRecord(eventName, payloadJson, null));
            return Task.CompletedTask;
        }

        public Task SendGroupAsync(string groupName, string eventName, string payloadJson, CancellationToken cancellationToken = default)
        {
            Events.Enqueue(new SentRecord(eventName, payloadJson, groupName));
            return Task.CompletedTask;
        }

        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FixedSampler : ISystemHealthSampler
    {
        public SystemHealthSnapshot CaptureSnapshot() => new(1_000_000, 500_000, 4096, DateTimeOffset.UnixEpoch);

        public SystemHealthPayload CapturePayload() =>
            new(DateTimeOffset.UnixEpoch, 1_000_000, 500_000, 3, 2, 1, 4096, null);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public void Advance(TimeSpan delta) => _now += delta;

        public override DateTimeOffset GetUtcNow() => _now;

        public override Timer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            new Timer(callback, state, dueTime, period);
    }
}
