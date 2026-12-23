using System.Globalization;
using System.Text.Json;
using CrawlForge.Api.Metrics;
using CrawlForge.Contracts.Api;

namespace CrawlForge.Api.Hubs;

/// <summary>
/// Derives local metric families from the real payloads crossing the loopback
/// hub (WP-12-14, G06; FS-CRAWL-001 §10.5, FS-CRAWL-002 §3.7).
/// <para>
/// The hub is the owned observability seam: the engine's lossless
/// <c>url-batch</c> and <c>findings-updated</c> publications carry the exact
/// per-status-class and per-severity counts, <c>crawl-progress</c> carries the
/// authoritative throughput and frontier depth, <c>host-throttle</c> carries
/// the per-host rate/concurrency/trigger, and <c>stage-changed</c> carries the
/// phase transitions from which phase durations are measured. Recording here
/// observes real producer output — nothing is fabricated.
/// </para>
/// <para>
/// Families whose ground truth never crosses the hub (database operation
/// latency, content-store size) are NOT derived here; they need their real
/// producers instrumented (see the WP-12-14 report).
/// </para>
/// <para>
/// Local technical dimensions only: audit identifier, phase, status class,
/// host, trigger, severity. No identity, machine, or account dimension exists
/// (privacy invariant, criterion #20).
/// </para>
/// </summary>
internal sealed class HubEventMetricRecorder
{
    private readonly IMetricsExposition? _metrics;
    private readonly TimeProvider _timeProvider;
    private readonly object _gate = new();
    private readonly Dictionary<string, PhaseWindow> _phaseWindows = new(StringComparer.Ordinal);

    /// <summary>Creates the recorder.</summary>
    /// <param name="metrics">Local exposition sink (null disables recording).</param>
    /// <param name="timeProvider">Clock used for phase-duration measurement.</param>
    public HubEventMetricRecorder(IMetricsExposition? metrics, TimeProvider timeProvider)
    {
        _metrics = metrics;
        _timeProvider = timeProvider;
    }

    /// <summary>Records the metric observations carried by one real hub event.</summary>
    /// <param name="hubEvent">The event about to be dispatched.</param>
    public void Record(HubEvent hubEvent)
    {
        if (_metrics is null || hubEvent is null)
        {
            return;
        }

        switch (hubEvent.Name)
        {
            case HubEventCatalog.UrlBatch:
                RecordUrlBatch(hubEvent.PayloadJson);
                break;
            case HubEventCatalog.FindingsUpdated:
                RecordFindingsUpdated(hubEvent.PayloadJson);
                break;
            case HubEventCatalog.CrawlProgress:
                RecordCrawlProgress(hubEvent.PayloadJson);
                break;
            case HubEventCatalog.HostThrottle:
                RecordHostThrottle(hubEvent.PayloadJson);
                break;
            case HubEventCatalog.StageChanged:
                RecordStageChanged(hubEvent.PayloadJson);
                break;
            case HubEventCatalog.AuditCompleted:
            case HubEventCatalog.AuditFailed:
                ClosePhaseWindow(hubEvent.PayloadJson);
                break;
        }
    }

    private void RecordUrlBatch(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("urls", out var urls)
            || urls.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var auditId = ReadString(document.RootElement, "auditId");
        foreach (var entry in urls.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var statusClass = ReadString(entry, "statusClass");
            if (statusClass is null)
            {
                continue;
            }

            _metrics!.Record(
                MetricFamilyCatalog.CrawlUrlsTotal,
                1,
                Labels(auditId, ("statusClass", statusClass)));
        }
    }

    private void RecordFindingsUpdated(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var auditId = ReadString(document.RootElement, "auditId");
        if (document.RootElement.TryGetProperty("severityDeltas", out var severityDeltas)
            && severityDeltas.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in severityDeltas.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Number
                    && property.Value.TryGetDouble(out var delta)
                    && delta > 0)
                {
                    _metrics!.Record(
                        MetricFamilyCatalog.FindingsEmittedTotal,
                        delta,
                        Labels(auditId, ("severity", property.Name)));
                }
            }
        }
    }

    private void RecordCrawlProgress(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var auditId = ReadString(document.RootElement, "auditId");
        var phase = ReadString(document.RootElement, "phase");
        if (document.RootElement.TryGetProperty("throughputPerSecond", out var throughput)
            && throughput.ValueKind == JsonValueKind.Number
            && throughput.TryGetDouble(out var rate))
        {
            _metrics!.Record(
                MetricFamilyCatalog.CrawlThroughputPerSecond,
                rate,
                Labels(auditId, phase is null ? null : ("phase", phase)));
        }

        if (document.RootElement.TryGetProperty("queued", out var queued)
            && queued.ValueKind == JsonValueKind.Number
            && queued.TryGetDouble(out var depth))
        {
            _metrics!.Record(MetricFamilyCatalog.FrontierDepth, depth, Labels(auditId));
        }
    }

    private void RecordHostThrottle(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var auditId = ReadString(document.RootElement, "auditId");
        var host = ReadString(document.RootElement, "host");
        var trigger = ReadString(document.RootElement, "trigger");
        if (host is null)
        {
            return;
        }

        if (document.RootElement.TryGetProperty("rateAfter", out var rateAfter)
            && rateAfter.ValueKind == JsonValueKind.Number
            && rateAfter.TryGetDouble(out var rate))
        {
            _metrics!.Record(
                MetricFamilyCatalog.HostEffectiveRate,
                rate,
                Labels(auditId, ("host", host)));
        }

        if (document.RootElement.TryGetProperty("concurrencyAfter", out var concurrencyAfter)
            && concurrencyAfter.ValueKind == JsonValueKind.Number
            && concurrencyAfter.TryGetDouble(out var concurrency))
        {
            _metrics!.Record(
                MetricFamilyCatalog.HostConcurrency,
                concurrency,
                Labels(auditId, ("host", host)));
        }

        _metrics!.Record(
            MetricFamilyCatalog.HostThrottleAdjustmentsTotal,
            1,
            Labels(auditId, ("host", host), trigger is null ? null : ("trigger", trigger)));
    }

    private void RecordStageChanged(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var auditId = ReadString(document.RootElement, "auditId");
        var phase = ReadString(document.RootElement, "phase");
        if (auditId is null || phase is null)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            if (_phaseWindows.TryGetValue(auditId, out var previous)
                && !string.Equals(previous.Phase, phase, StringComparison.Ordinal))
            {
                RecordPhaseDuration(auditId, previous.Phase, now - previous.StartedAt);
            }

            _phaseWindows[auditId] = new PhaseWindow(phase, now);
        }
    }

    private void ClosePhaseWindow(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var auditId = ReadString(document.RootElement, "auditId");
        if (auditId is null)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            if (_phaseWindows.Remove(auditId, out var previous))
            {
                RecordPhaseDuration(auditId, previous.Phase, now - previous.StartedAt);
            }
        }
    }

    private void RecordPhaseDuration(string auditId, string phase, TimeSpan duration)
    {
        var seconds = duration.TotalSeconds;
        if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
        {
            return;
        }

        _metrics!.Record(
            MetricFamilyCatalog.AuditPhaseDurationSeconds,
            seconds,
            Labels(auditId, ("phase", phase)));
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static IReadOnlyDictionary<string, string> Labels(
        string? auditId,
        params (string Key, string Value)?[] extra)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(auditId))
        {
            labels["auditId"] = auditId;
        }

        foreach (var entry in extra)
        {
            if (entry is { } pair && !string.IsNullOrWhiteSpace(pair.Value))
            {
                labels[pair.Key] = pair.Value;
            }
        }

        return labels;
    }

    private readonly record struct PhaseWindow(string Phase, DateTimeOffset StartedAt);
}
