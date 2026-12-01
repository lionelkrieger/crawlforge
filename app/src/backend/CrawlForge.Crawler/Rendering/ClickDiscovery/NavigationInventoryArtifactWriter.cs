using System.Text.Json;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// Canonical writer for <see cref="ContentArtifactKind.NavigationInventory"/>
/// content artifacts (FS-CRAWL-001 §5.6.4/§7.19; WP-11-A1/D-028 R3; CAP-A-X17).
/// One camelCase JSON array of <see cref="NavigationInventoryRow"/> per URL,
/// written through the content store exactly like the console-log /
/// network-waterfall arrays.
/// <para>
/// The read route <c>GET /api/audits/{id}/navigation-inventory</c>
/// (AuditArtifactsController) deserializes the stored arrays with
/// <see cref="NetworkWaterfallArtifactWriter.JsonOptions"/> — the producer's
/// camelCase serializer options ARE the read authority (NetworkWaterfall
/// precedent). This writer therefore reuses those exact options so the stored
/// shape is byte-identical to what the read route expects.
/// </para>
/// </summary>
public static class NavigationInventoryArtifactWriter
{
    /// <summary>
    /// The canonical camelCase serializer — the SAME options the read route
    /// uses (NetworkWaterfallArtifactWriter.JsonOptions), guaranteeing shape
    /// parity between producer and consumer.
    /// </summary>
    public static JsonSerializerOptions JsonOptions => NetworkWaterfallArtifactWriter.JsonOptions;

    /// <summary>Serializes inventory rows to the canonical camelCase JSON array.</summary>
    /// <param name="rows">The locked-shape (control, reason, page) rows.</param>
    /// <returns>UTF-8 JSON array bytes.</returns>
    public static byte[] Serialize(IReadOnlyList<NavigationInventoryRow> rows) =>
        JsonSerializer.SerializeToUtf8Bytes(rows, JsonOptions);

    /// <summary>Persists the non-crawlable navigation inventory artifact for one URL.</summary>
    /// <param name="store">The content store.</param>
    /// <param name="auditId">Owning audit.</param>
    /// <param name="urlId">Owning URL record.</param>
    /// <param name="rows">The inventory rows for the page.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The persisted artifact index row.</returns>
    public static Task<ContentArtifactDto> PersistAsync(
        IContentStore store,
        long auditId,
        long urlId,
        IReadOnlyList<NavigationInventoryRow> rows,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(rows);
        var bytes = Serialize(rows);
        return store.PutAsync(auditId, urlId, ContentArtifactKind.NavigationInventory, new MemoryStream(bytes), cancellationToken);
    }
}
