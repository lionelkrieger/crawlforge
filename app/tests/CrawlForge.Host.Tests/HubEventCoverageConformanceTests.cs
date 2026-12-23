using System.Collections.Concurrent;
using System.Reflection;
using CrawlForge.Api.Hubs;
using CrawlForge.Contracts.Api;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-14 hub event coverage (G05 remainder; FS-CRAWL-001 §10.3,
/// FS-CRAWL-002 §7.2 + Appendix C): the catalog names the complete 19-event
/// server→shell surface, the throttled families keep the 1 s cadence, and
/// every cataloged event dispatches through the composed hub core.
/// </summary>
public sealed class HubEventCoverageConformanceTests
{
    /// <summary>The complete server→shell event surface (19 events).</summary>
    private static readonly string[] SpecServerEvents =
    [
        // Baseline §10.3 (10)
        "crawl-progress", "url-batch", "stage-changed", "findings-updated",
        "audit-completed", "audit-failed", "backend-lifecycle", "schedule-fired",
        "schedule-run-completed", "export-delivery",
        // Additive §7.2 + Appendix C (8)
        "waf-blocks", "host-throttle", "system-health", "matrix-row-validated",
        "log-import-progress", "log-import-completed", "embedding-progress",
        "embedding-completed",
        // CR-027
        "local-notification",
    ];

    private static readonly HashSet<string> AuditScoped =
    [
        HubEventCatalog.CrawlProgress, HubEventCatalog.UrlBatch, HubEventCatalog.StageChanged,
        HubEventCatalog.FindingsUpdated, HubEventCatalog.AuditCompleted, HubEventCatalog.AuditFailed,
        HubEventCatalog.WafBlocks, HubEventCatalog.HostThrottle, HubEventCatalog.MatrixRowValidated,
        HubEventCatalog.EmbeddingProgress, HubEventCatalog.EmbeddingCompleted,
    ];

    [Fact]
    public void Catalog_CoversEverySpecifiedServerToShellEvent()
    {
        Assert.Equal(19, SpecServerEvents.Distinct(StringComparer.Ordinal).Count());
        var catalogNames = typeof(HubEventCatalog)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var name in SpecServerEvents)
        {
            Assert.Contains(name, catalogNames);
        }
    }

    [Fact]
    public void ThrottledFamilies_KeepTheOneSecondCadence()
    {
        string[] throttled =
        [
            HubEventCatalog.CrawlProgress, HubEventCatalog.UrlBatch, HubEventCatalog.FindingsUpdated,
            HubEventCatalog.WafBlocks, HubEventCatalog.HostThrottle, HubEventCatalog.MatrixRowValidated,
            HubEventCatalog.LogImportProgress, HubEventCatalog.EmbeddingProgress,
        ];
        foreach (var name in throttled)
        {
            Assert.Equal(TimeSpan.FromSeconds(1), HubEventCatalog.DefaultInterval(name));
        }

        string[] oncePerLifecycle =
        [
            HubEventCatalog.StageChanged, HubEventCatalog.AuditCompleted, HubEventCatalog.AuditFailed,
            HubEventCatalog.BackendLifecycle, HubEventCatalog.ScheduleFired, HubEventCatalog.ScheduleRunCompleted,
            HubEventCatalog.ExportDelivery, HubEventCatalog.LogImportCompleted, HubEventCatalog.EmbeddingCompleted,
            HubEventCatalog.SystemHealth, HubEventCatalog.LocalNotification,
        ];
        foreach (var name in oncePerLifecycle)
        {
            Assert.Null(HubEventCatalog.DefaultInterval(name));
        }
    }

    [Fact]
    public async Task EveryCatalogedServerEvent_DispatchesThroughTheHub()
    {
        var channel = new RecordingChannel();
        await using var service = new RealtimeHubService(channel, new FixedSampler());

        foreach (var name in SpecServerEvents)
        {
            var payload = AuditScoped.Contains(name) ? """{"auditId":"7"}""" : """{"kind":"ready"}""";
            await service.PublishAsync(new HubEvent(name, payload));
        }

        var delivered = channel.Events.Select(record => record.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var name in SpecServerEvents)
        {
            Assert.Contains(name, delivered);
        }

        // Per-audit events route to the audit group; global events to everyone.
        foreach (var record in channel.Events)
        {
            if (AuditScoped.Contains(record.Name))
            {
                Assert.Equal("audit-7", record.Group);
            }
            else
            {
                Assert.Null(record.Group);
            }
        }
    }

    [Fact]
    public async Task UnknownAdditiveEvents_StillDispatch()
    {
        var channel = new RecordingChannel();
        await using var service = new RealtimeHubService(channel, new FixedSampler());
        await service.PublishAsync(new HubEvent("future-event", """{"auditId":1}"""));
        var record = Assert.Single(channel.Events);
        Assert.Equal("future-event", record.Name);
        // Unknown events are global unless the name is in the audit-scoped set.
        Assert.Null(record.Group);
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
}
