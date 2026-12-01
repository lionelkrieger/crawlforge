namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// Built-in consent-platform selectors (FS-CRAWL-002 §14.2.1; WP-11-03). The
/// specification names Cookiebot, OneTrust, CookieYes, Complianz and Agency
/// Support Consent as the platforms the built-in selectors operate; a custom
/// selector may be configured for any other platform (the locked
/// <c>consentStates.platformSelectors</c> carrier, WP-11-A2). Selectors are CSS
/// expressions the rendering seam executes to accept/reject consent before
/// capture (the CDP application is WP-11-02's hook — D-028 R5 hand-off). Offline:
/// a fixed local catalog, no vendor lookups (E2).
/// </summary>
public static class ConsentPlatformSelectors
{
    /// <summary>The built-in platform catalog, in specification order (§14.2.1).</summary>
    public static readonly IReadOnlyList<ConsentPlatformSelector> BuiltIn =
    [
        new("Cookiebot", "#CybotCookiebotDialogBodyButtonAccept", "#CybotCookiebotDialogBodyButtonDecline"),
        new("OneTrust", "#onetrust-accept-btn-handler", "#onetrust-reject-all-handler"),
        new("CookieYes", "[data-cky-tag='accept-button']", "[data-cky-tag='reject-button']"),
        new("Complianz", ".cmplz-accept", ".cmplz-deny"),
        new("Agency Support Consent", "[data-agency-consent='accept']", "[data-agency-consent='reject']"),
    ];

    /// <summary>
    /// Resolves the accept/reject selectors for a platform: a user-configured
    /// custom selector wins when it supplies a non-null selector; otherwise the
    /// built-in catalog applies; an unknown platform with no custom selector
    /// yields null selectors (no interaction possible — the state still renders,
    /// the banner simply is not dismissed).
    /// </summary>
    /// <param name="platform">Platform identifier (case-insensitive match).</param>
    /// <param name="customSelectors">User-configured custom selectors from the carrier.</param>
    /// <returns>The resolved accept/reject selectors (either may be null).</returns>
    public static (string? AcceptSelector, string? RejectSelector) Resolve(
        string platform,
        IReadOnlyList<ConsentPlatformSelector> customSelectors)
    {
        var custom = Find(customSelectors, platform);
        var builtIn = Find(BuiltIn, platform);

        var accept = !string.IsNullOrWhiteSpace(custom?.AcceptSelector)
            ? custom!.AcceptSelector
            : builtIn?.AcceptSelector;
        var reject = !string.IsNullOrWhiteSpace(custom?.RejectSelector)
            ? custom!.RejectSelector
            : builtIn?.RejectSelector;
        return (accept, reject);
    }

    /// <summary>Whether the platform is covered by the built-in catalog.</summary>
    /// <param name="platform">Platform identifier (case-insensitive).</param>
    /// <returns>True when a built-in selector set exists.</returns>
    public static bool IsBuiltIn(string platform) => Find(BuiltIn, platform) is not null;

    private static ConsentPlatformSelector? Find(IReadOnlyList<ConsentPlatformSelector> selectors, string platform) =>
        selectors.FirstOrDefault(s => string.Equals(s.Platform, platform, StringComparison.OrdinalIgnoreCase));
}
