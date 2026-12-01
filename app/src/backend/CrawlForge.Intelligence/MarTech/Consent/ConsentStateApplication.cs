using System.Text.Json;
using CrawlForge.Contracts.Constants;

namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// The outcome of applying one consent state to a rendered page (WP-11-03).
/// </summary>
/// <param name="Applied">True when the accept/reject control was found and clicked.</param>
/// <param name="Reason">Diagnostic when not applied (no-interaction / no-selector / not-found).</param>
public sealed record ConsentApplyResult(bool Applied, string? Reason);

/// <summary>
/// Applies a configured consent state to the CURRENT rendered page before capture
/// (FS-CRAWL-002 §14.2.1; WP-11-03). This is the hand-off abstraction (D-028 R5):
/// the CDP execution hook is owned by WP-11-02 (<c>CdpPageSession</c>); this layer
/// supplies the state + resolved selectors and the script to run. The engine
/// render-loop dispatch (WP-11-05) drives one application per planned state. No
/// rendering or finding production happens here — the single tag-before-consent
/// producer remains <c>ConsentModeAnalyzer</c> (D-028 R8).
/// </summary>
public interface IConsentStateApplier
{
    /// <summary>
    /// Applies the state: no-interaction is a no-op; accepted clicks the accept
    /// selector; rejected clicks the reject selector. Implementations execute
    /// <see cref="ConsentSelectorScript.BuildApplyScript"/> through the CDP seam.
    /// </summary>
    /// <param name="state">The consent-state token (none/accepted/rejected).</param>
    /// <param name="acceptSelector">Resolved accept CSS selector, when any.</param>
    /// <param name="rejectSelector">Resolved reject CSS selector, when any.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The application outcome.</returns>
    Task<ConsentApplyResult> ApplyAsync(
        string state,
        string? acceptSelector,
        string? rejectSelector,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Builds the JavaScript the rendering seam executes to apply a consent state and
/// to detect a consent banner (FS-CRAWL-002 §14.2.1; WP-11-03). Pure string
/// construction — selectors are JSON-escaped so a configured selector cannot break
/// out of the script. The seam (WP-11-02) may run these directly through a public
/// evaluate hook or via <see cref="IConsentStateApplier"/>; this component never
/// touches CDP itself (D-028 R5 hand-off).
/// </summary>
public static class ConsentSelectorScript
{
    /// <summary>
    /// The apply script for one state. No-interaction returns a no-op result;
    /// accepted/rejected query the resolved selector and click it when present.
    /// Returns a JSON object <c>{ applied, reason }</c> for the seam to read back.
    /// </summary>
    /// <param name="state">The consent-state token.</param>
    /// <param name="acceptSelector">Resolved accept selector.</param>
    /// <param name="rejectSelector">Resolved reject selector.</param>
    /// <returns>The JavaScript expression to evaluate.</returns>
    public static string BuildApplyScript(string state, string? acceptSelector, string? rejectSelector)
    {
        if (string.Equals(state, ConsentStateTokens.None, StringComparison.Ordinal))
        {
            return "(() => ({ applied: false, reason: 'no-interaction' }))()";
        }

        var selector = string.Equals(state, ConsentStateTokens.Accepted, StringComparison.Ordinal)
            ? acceptSelector
            : string.Equals(state, ConsentStateTokens.Rejected, StringComparison.Ordinal)
                ? rejectSelector
                : null;

        if (string.IsNullOrWhiteSpace(selector))
        {
            return "(() => ({ applied: false, reason: 'no-selector' }))()";
        }

        var literal = JsonSerializer.Serialize(selector);
        return $$"""
            (() => {
              const el = document.querySelector({{literal}});
              if (!el) return { applied: false, reason: 'not-found' };
              el.click();
              return { applied: true, reason: null };
            })()
            """;
    }

    /// <summary>
    /// A banner-detection script: true when ANY of the supplied platform selectors
    /// matches an element on the page. Used to record <c>bannerDetected</c> per state
    /// for the per-state comparison (the finding itself stays with ConsentModeAnalyzer).
    /// </summary>
    /// <param name="selectors">Candidate banner/control selectors.</param>
    /// <returns>The JavaScript expression to evaluate (boolean).</returns>
    public static string BuildBannerDetectionScript(IReadOnlyList<string> selectors)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        var literals = selectors
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => JsonSerializer.Serialize(s))
            .ToList();
        if (literals.Count == 0)
        {
            return "false";
        }

        var array = string.Join(", ", literals);
        return $"(() => [{array}].some(s => document.querySelector(s) !== null))()";
    }
}
