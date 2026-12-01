using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// One page's click-discovery invocation (FS-CRAWL-001 §5.6.4; D-028 R5/R6).
/// The engine call site (WP-11-05, Host/Execution) creates this around the
/// existing capture call; the rendering control layer reads it through
/// <see cref="ClickDiscoveryScope"/> and runs the engine on the live session.
/// Carries the configuration, the artifact context, the per-audit dedup set and
/// the result sink. The inventory artifact is persisted by the runner; the
/// discovered routes are handed back for frontier dispatch (DiscoverySource.Click).
/// </summary>
public sealed class ClickDiscoveryInvocation
{
    /// <summary>Creates the invocation.</summary>
    /// <param name="settings">The click-discovery configuration.</param>
    /// <param name="auditId">Owning audit (artifact context).</param>
    /// <param name="urlId">Owning URL record (artifact context).</param>
    /// <param name="pageUrl">The page URL (canonical; the runner uses the rendered final URL).</param>
    /// <param name="contentStore">The content store for the inventory artifact, when any.</param>
    /// <param name="dedup">The per-audit DOM-signature dedup set.</param>
    /// <param name="engine">The engine (null = a default <see cref="ClickDiscoveryEngine"/>).</param>
    public ClickDiscoveryInvocation(
        ClickDiscoverySettings settings,
        long auditId,
        long urlId,
        string pageUrl,
        IContentStore? contentStore,
        ClickDiscoveryDedup dedup,
        IClickDiscoveryEngine? engine = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dedup);
        Settings = settings;
        AuditId = auditId;
        UrlId = urlId;
        PageUrl = pageUrl;
        ContentStore = contentStore;
        Dedup = dedup;
        Engine = engine ?? new ClickDiscoveryEngine();
    }

    /// <summary>The click-discovery configuration.</summary>
    public ClickDiscoverySettings Settings { get; }

    /// <summary>Owning audit identifier.</summary>
    public long AuditId { get; }

    /// <summary>Owning URL record identifier.</summary>
    public long UrlId { get; }

    /// <summary>The page URL supplied by the engine call site.</summary>
    public string PageUrl { get; }

    /// <summary>The content store for the inventory artifact, when any.</summary>
    public IContentStore? ContentStore { get; }

    /// <summary>The per-audit dedup set.</summary>
    public ClickDiscoveryDedup Dedup { get; }

    /// <summary>The engine that runs the pass.</summary>
    public IClickDiscoveryEngine Engine { get; }

    /// <summary>The result, set by the runner after the pass completes.</summary>
    public ClickDiscoveryResult? Result { get; set; }

    /// <summary>Non-GET/HEAD requests blocked by the CDP gate during the pass.</summary>
    public int BlockedNonGetRequests { get; set; }
}

/// <summary>
/// The ambient click-discovery scope (D-028 R5/R6 reconciliation). The frozen
/// <c>HeadlessRenderingPool</c> creates and disposes the page session privately,
/// so the engine call site cannot hand a live session to the engine post-hoc.
/// Instead WP-11-05 wraps the EXISTING capture call in
/// <see cref="Begin"/>; the ambient invocation flows through the standard
/// async/await chain (no ExecutionContext.SuppressFlow anywhere in the backend)
/// into <c>CdpPageSession.CaptureAsync</c>, which runs the engine on the live
/// session AFTER snapshotting the audit document (so clicking never corrupts the
/// captured render). AsyncLocal is per-async-flow, so concurrent renders carry
/// their own invocations.
/// </summary>
public static class ClickDiscoveryScope
{
    private static readonly AsyncLocal<ClickDiscoveryInvocation?> Ambient = new();

    /// <summary>The invocation flowing through the current async context, when any.</summary>
    public static ClickDiscoveryInvocation? Current => Ambient.Value;

    /// <summary>
    /// Begins an ambient click-discovery scope. Dispose the returned handle to
    /// restore the previous scope (typically a <c>using</c> around the capture call).
    /// </summary>
    /// <param name="invocation">The invocation to flow into the render.</param>
    /// <returns>A handle restoring the previous scope on dispose.</returns>
    public static IDisposable Begin(ClickDiscoveryInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        var previous = Ambient.Value;
        Ambient.Value = invocation;
        return new Restore(previous);
    }

    private sealed class Restore(ClickDiscoveryInvocation? previous) : IDisposable
    {
        public void Dispose() => Ambient.Value = previous;
    }
}

/// <summary>
/// Runs one click-discovery invocation on the live page and persists the
/// navigation-inventory artifact. Called by <c>CdpPageSession.CaptureAsync</c>
/// when an ambient scope is present. Failure is isolated by the caller (a
/// click-discovery fault never breaks the render).
/// </summary>
public static class ClickDiscoveryRunner
{
    /// <summary>Runs the engine, persists the inventory artifact, and fills the result sink.</summary>
    /// <param name="page">The live page surface (the CDP session).</param>
    /// <param name="invocation">The ambient invocation.</param>
    /// <param name="pageUrl">The rendered final URL the controls are inventoried against.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task RunAsync(
        IClickDiscoveryPage page,
        ClickDiscoveryInvocation invocation,
        string pageUrl,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(invocation);

        var result = await invocation.Engine.RunAsync(page, pageUrl, invocation.Settings, invocation.Dedup, cancellationToken);
        invocation.BlockedNonGetRequests = page.BlockedNonGetRequests;
        invocation.Result = result;

        // Persist the non-crawlable navigation inventory artifact (WP-11-A1 kind)
        // so the read route returns (control, reason, page). Skip empty rows to
        // avoid write amplification on pages with no click-only controls.
        if (invocation.ContentStore is not null && result.InventoryRows.Count > 0)
        {
            await NavigationInventoryArtifactWriter.PersistAsync(
                invocation.ContentStore, invocation.AuditId, invocation.UrlId, result.InventoryRows, cancellationToken);
        }
    }
}
