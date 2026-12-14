using System.Text.Json;
using CrawlForge.Api.Hubs;
using CrawlForge.Contracts.Api;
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
/// Local diagnostics only: the payload carries the audit id, counters, the
/// provider kind and a phase label — never an identity, machine or account
/// dimension. Publishing is fire-and-forget and failure-isolated so a hub
/// hiccup can never fail an audit.
/// </remarks>
public sealed class SemanticJobProgressRelay : IProgress<SemanticJobProgress>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IRealtimeHub _hub;

    /// <summary>Creates the relay over the loopback hub.</summary>
    /// <param name="hub">Realtime hub abstraction.</param>
    public SemanticJobProgressRelay(IRealtimeHub hub)
    {
        ArgumentNullException.ThrowIfNull(hub);
        _hub = hub;
    }

    /// <inheritdoc />
    public void Report(SemanticJobProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.IsFinal)
        {
            var completed = JsonSerializer.Serialize(new
            {
                auditId = value.AuditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                finalCounts = new
                {
                    embedded = value.EmbeddedCount,
                    totalEligible = value.TotalEligible,
                    skipped = Math.Max(0, value.TotalEligible - value.EmbeddedCount),
                },
                // The pipeline's progress record does not carry per-pass
                // summaries; the surface's pass counts come from the persisted
                // semantic rows, so the event reports zeroes rather than
                // inventing numbers.
                passes = new { clusters = 0, linkOpportunities = 0, lowRelevanceLinks = 0 },
            }, JsonOptions);
            _ = _hub.PublishAsync(new HubEvent(HubEventCatalog.EmbeddingCompleted, completed));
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
}
