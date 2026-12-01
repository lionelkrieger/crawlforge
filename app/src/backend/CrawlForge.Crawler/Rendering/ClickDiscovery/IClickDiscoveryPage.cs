using System.Text.Json;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// The minimal live-page surface the click-discovery engine drives (FS-CRAWL-001
/// §5.6.4). Implemented by <c>CdpPageSession</c> over direct CDP; a scripted
/// double implements it for deterministic component tests. Keeping the engine
/// behind this abstraction means the discovery logic is testable without a real
/// browser and the CDP session exposes only a thin, additive public surface.
/// </summary>
public interface IClickDiscoveryPage
{
    /// <summary>
    /// Evaluates a JavaScript expression in the page (Runtime.evaluate,
    /// returnByValue + awaitPromise) and returns the evaluated <c>result.value</c>
    /// (default when undefined/null). This is also the general CDP execution hook
    /// WP-11-03's consent-state selector script drives.
    /// </summary>
    /// <param name="expression">The script to evaluate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The evaluated value element.</returns>
    Task<JsonElement> EvaluateAsync(string expression, CancellationToken cancellationToken = default);

    /// <summary>Reads the current <c>location.href</c>.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The current absolute URL.</returns>
    Task<string> GetCurrentUrlAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Enables the mandatory non-GET/HEAD safety gate (§5.6.4) at the rendering
    /// control layer. Idempotent. MUST be active before any automated clicking
    /// (consent application or click discovery).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task EnableNonGetSafetyGateAsync(CancellationToken cancellationToken = default);

    /// <summary>Count of non-GET/HEAD requests blocked by the safety gate this session.</summary>
    int BlockedNonGetRequests { get; }
}
