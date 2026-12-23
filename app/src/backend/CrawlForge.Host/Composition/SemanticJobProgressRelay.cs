using System.Text.Json;
using CrawlForge.Api.Hubs;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Intelligence.Embeddings;

namespace CrawlForge.Host.Composition;

/// <summary>
/// Relays <see cref="SemanticJobProgress"/> to the loopback hub
/// (FS-CRAWL-002 §12.9, WP-12-18 D-053): non-final reports become
/// <c>embedding-progress</c> throttled to at most once per second, and the
/// final report becomes <c>embedding-completed</c>. These hub events had no
/// producer before this relay.
/// </summary>
/// <remarks>
/// <para>
/// G3 (WP-12-14): the final <c>passes</c> summary is read from the rows the
/// semantic pipeline actually persisted — <c>metric_summaries</c> for
/// <see cref="MetricKeys.SemanticClusters"/> /
/// <see cref="MetricKeys.SemanticOpportunities"/> and the persisted
/// <see cref="FindingRuleKeys.LinkingLowRelevanceLink"/> findings — instead of
/// the fabricated zeroes this relay previously emitted. When the persistence
/// ports are absent (unit composition) the summary degrades to zeroes, never
/// to invented numbers.
/// </para>
/// <para>
/// Local diagnostics only: the payload carries the audit id, counters, the
/// provider kind and a phase label — never an identity, machine or account
/// dimension. Publishing is fire-and-forget and failure-isolated so a hub
/// hiccup can never fail an audit.
/// </para>
/// </remarks>
public sealed class SemanticJobProgressRelay : IProgress<SemanticJobProgress>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IRealtimeHub _hub;
    private readonly IReadRepository<MetricSummaryDto>? _metricsRead;
    private readonly IReadRepository<FindingDto>? _findingsRead;

    /// <summary>Creates the relay over the loopback hub.</summary>
    /// <param name="hub">Realtime hub abstraction.</param>
    /// <param name="metricsRead">
    /// Optional persisted <c>metric_summaries</c> reads (pass counts). Null in
    /// unit composition; the final summary then reports zeroes.
    /// </param>
    /// <param name="findingsRead">
    /// Optional persisted <c>findings</c> reads (low-relevance link count).
    /// Null in unit composition; the final summary then reports zeroes.
    /// </param>
    public SemanticJobProgressRelay(
        IRealtimeHub hub,
        IReadRepository<MetricSummaryDto>? metricsRead = null,
        IReadRepository<FindingDto>? findingsRead = null)
    {
        ArgumentNullException.ThrowIfNull(hub);
        _hub = hub;
        _metricsRead = metricsRead;
        _findingsRead = findingsRead;
    }

    /// <inheritdoc />
    public void Report(SemanticJobProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.IsFinal)
        {
            _ = PublishCompletedAsync(value);
            return;
        }

        var progress = JsonSerializer.Serialize(new
        {
            auditId = value.AuditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            embeddedCount = value.EmbeddedCount,
            totalEligible = value.TotalEligible,
            // The hub payload binds the EmbeddingProvider vocabulary
            // ('onnx' | 'loopback-daemon'); the progress provider is a model tag.
            provider = value.Provider.Contains("loopback", StringComparison.OrdinalIgnoreCase)
                ? "loopback-daemon"
                : "onnx",
            phase = value.Phase,
        }, JsonOptions);
        _ = _hub.PublishAsync(new HubEvent(
            HubEventCatalog.EmbeddingProgress,
            progress,
            ThrottleKey: string.Create(System.Globalization.CultureInfo.InvariantCulture, $"embedding:{value.AuditId}"),
            ThrottleInterval: TimeSpan.FromSeconds(1)));
    }

    private async Task PublishCompletedAsync(SemanticJobProgress value)
    {
        var (clusters, linkOpportunities, lowRelevanceLinks) = await ReadPassCountsAsync(value.AuditId).ConfigureAwait(false);

        var completed = JsonSerializer.Serialize(new
        {
            auditId = value.AuditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            finalCounts = new
            {
                embedded = value.EmbeddedCount,
                totalEligible = value.TotalEligible,
                skipped = Math.Max(0, value.TotalEligible - value.EmbeddedCount),
            },
            passes = new
            {
                clusters,
                linkOpportunities,
                lowRelevanceLinks,
            },
        }, JsonOptions);

        try
        {
            await _hub.PublishAsync(new HubEvent(HubEventCatalog.EmbeddingCompleted, completed)).ConfigureAwait(false);
        }
        catch
        {
            // Local hub only; emission must never break the audit.
        }
    }

    /// <summary>
    /// Reads the persisted pass counts for one audit. The pipeline writes these
    /// rows before its final progress report, so the completed event carries the
    /// same numbers the REST semantics surface exposes.
    /// </summary>
    private async Task<(int Clusters, int LinkOpportunities, int LowRelevanceLinks)> ReadPassCountsAsync(long auditId)
    {
        int clusters = 0;
        int linkOpportunities = 0;
        int lowRelevanceLinks = 0;

        if (_metricsRead is not null)
        {
            var invariants = System.Globalization.CultureInfo.InvariantCulture;
            clusters = (int)await ReadMetricAsync(auditId, MetricKeys.SemanticClusters, invariants).ConfigureAwait(false);
            linkOpportunities = (int)await ReadMetricAsync(auditId, MetricKeys.SemanticOpportunities, invariants).ConfigureAwait(false);
        }

        if (_findingsRead is not null)
        {
            var page = await _findingsRead.ListAsync(new ListQuery(
                Offset: 0,
                Limit: 1,
                Filters: new Dictionary<string, string>
                {
                    ["AuditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["RuleKey"] = FindingRuleKeys.LinkingLowRelevanceLink,
                })).ConfigureAwait(false);
            lowRelevanceLinks = (int)Math.Clamp(page.TotalCount, 0, int.MaxValue);
        }

        return (clusters, linkOpportunities, lowRelevanceLinks);
    }

    private async Task<double> ReadMetricAsync(long auditId, string metricKey, System.Globalization.CultureInfo invariants)
    {
        var page = await _metricsRead!.ListAsync(new ListQuery(
            Offset: 0,
            Limit: 1,
            Filters: new Dictionary<string, string>
            {
                ["AuditId"] = auditId.ToString(invariants),
                ["MetricKey"] = metricKey,
            })).ConfigureAwait(false);

        return page.Items.Count > 0 ? page.Items[0].Value : 0;
    }
}
