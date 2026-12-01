using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// One route discovered by triggering a navigation element during click
/// discovery (FS-CRAWL-001 §5.6.4). The resulting history/hash route is added to
/// the frontier as <see cref="DiscoverySource.Click"/> with the triggering
/// element. Dispatch to the frontier is the engine call site (WP-11-05, D-028
/// R6); this record is the hand-off payload.
/// </summary>
/// <param name="Url">The discovered absolute route URL.</param>
/// <param name="Control">Display description of the triggering control.</param>
/// <param name="Page">The page on which the control was triggered.</param>
public sealed record ClickDiscoveredRoute(string Url, string Control, string Page)
{
    /// <summary>The discovery source stamped on the frontier entry (locked WP-11-A1 member).</summary>
    public DiscoverySource Source => DiscoverySource.Click;
}

/// <summary>
/// Safety facts observed during a click-discovery pass (§5.6.4). The two
/// independent safety layers: destructive controls never triggered (layer 1)
/// and non-GET/HEAD requests blocked at the rendering control layer (layer 2).
/// </summary>
/// <param name="NeverTriggeredDestructive">Controls skipped because they match a destructive-action pattern.</param>
/// <param name="BlockedNonGetRequests">Non-GET/HEAD requests blocked by the CDP safety gate.</param>
/// <param name="ClicksTriggered">Number of controls actually clicked (within budget).</param>
public sealed record ClickSafetyFacts(
    IReadOnlyList<string> NeverTriggeredDestructive,
    int BlockedNonGetRequests,
    int ClicksTriggered);

/// <summary>
/// The outcome of one click-discovery pass on a rendered page (FS-CRAWL-001
/// §5.6.4). Carries the discovered routes for frontier dispatch (WP-11-05), the
/// non-crawlable navigation inventory rows persisted as the
/// <see cref="ContentArtifactKind.NavigationInventory"/> artifact, and the safety
/// facts.
/// </summary>
public sealed class ClickDiscoveryResult
{
    /// <summary>Routes discovered by click (frontier dispatch payload, DiscoverySource.Click).</summary>
    public List<ClickDiscoveredRoute> DiscoveredRoutes { get; } = [];

    /// <summary>Non-crawlable navigation inventory rows (control, reason, page).</summary>
    public List<NavigationInventoryRow> InventoryRows { get; } = [];

    /// <summary>Controls never triggered because they match a destructive-action pattern.</summary>
    public List<string> NeverTriggeredDestructive { get; } = [];

    /// <summary>Number of controls actually clicked (within the per-page budget).</summary>
    public int ClicksTriggered { get; set; }

    /// <summary>Builds the safety facts snapshot (layer 1 + layer 2).</summary>
    /// <param name="blockedNonGet">Non-GET/HEAD requests blocked by the CDP gate.</param>
    /// <returns>The safety facts.</returns>
    public ClickSafetyFacts ToSafetyFacts(int blockedNonGet) =>
        new(NeverTriggeredDestructive, blockedNonGet, ClicksTriggered);
}
