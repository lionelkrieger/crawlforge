using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// One distinct hash route observed on a page (FS-CRAWL-001 §7.19): an anchor
/// reference whose fragment starts <c>#/</c> or <c>#!</c>, resolved against the
/// page URL. Hash routes are not indexed by search engines; in rendered capture
/// with hash-route mode ON they are preserved as distinct routes.
/// </summary>
/// <param name="Url">Absolute page URL including the hash-route fragment.</param>
/// <param name="Fragment">The fragment including the leading '#' (e.g. <c>#/products</c>).</param>
/// <param name="AnchorText">Visible anchor text, whitespace-collapsed; null when empty.</param>
/// <param name="Source">Capture the route was observed in: raw, rendered or both.</param>
public sealed record HashRouteEntry(string Url, string Fragment, string? AnchorText, string Source);

/// <summary>
/// Hash-route detection result. The distinct-route list is the reusable fact
/// for the capture seam (frontier/canonicalization): with hash-route mode on,
/// each entry is a distinct route row (§7.19). Detection itself never crawls.
/// </summary>
/// <param name="Routes">Distinct hash routes, ordered by URL (ordinal).</param>
public sealed record HashRouteDetection(IReadOnlyList<HashRouteEntry> Routes);

/// <summary>
/// Hash-routing rule (FS-CRAWL-001 §7.19, CR-009; CAP-A-X16): hash routing is
/// ALWAYS reported — search engines do not index hash routes — and the finding
/// suggests enabling hash-route mode when it is off. Detection scans anchor
/// references in the raw and rendered documents for fragments starting
/// <c>#/</c> or <c>#!</c>; plain in-page anchors (<c>#section</c>) are not hash
/// routing and never fire the rule.
/// </summary>
/// <remarks>
/// Pure function of the stored page context: no network, no database reads;
/// re-runs identically from stored artifacts on re-audit (§9.6). The capture
/// side (preserving fragments as distinct frontier rows) lives in the
/// canonicalization/frontier seams and is NOT part of this analyzer.
/// </remarks>
public sealed class HashRouteDetector
{
    private static readonly JsonSerializerOptions EvidenceOptions = new(JsonSerializerDefaults.Web);

    private readonly SiteTypeOptions _options;

    /// <summary>Creates the detector with local configuration.</summary>
    /// <param name="options">Site-type options; null uses bundled defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option bound is invalid.</exception>
    public HashRouteDetector(SiteTypeOptions? options = null)
    {
        _options = options ?? SiteTypeOptions.Default;
        _options.Validate();
    }

    /// <summary>
    /// Detects the distinct hash routes referenced by the page's anchors.
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>Distinct routes ordered by URL; empty when no hash routing is present.</returns>
    public HashRouteDetection DetectRoutes(PageAuditContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var routes = new Dictionary<string, HashRouteEntry>(StringComparer.Ordinal);
        CollectRoutes(context.Document, context.Url.CanonicalUrl, "raw", routes);
        CollectRoutes(context.RenderedDocument, context.Url.CanonicalUrl, "rendered", routes);

        return new HashRouteDetection(routes.Values.OrderBy(r => r.Url, StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// Produces the <c>spa.hash-route</c> finding when hash routing is detected.
    /// The rule fires regardless of the hash-route mode state (§7.19 "always
    /// reported"); the mode only changes the remediation suggestion.
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <param name="detection">Detection result from <see cref="DetectRoutes"/>.</param>
    /// <returns>The finding draft, or null when no hash route was detected.</returns>
    public FindingDraft? CreateFinding(PageAuditContext context, HashRouteDetection detection)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(detection);

        if (detection.Routes.Count == 0)
        {
            return null;
        }

        bool modeEnabled = SiteTypeConfigReader.IsHashRouteModeEnabled(context.Configuration);
        int boundedCount = Math.Min(detection.Routes.Count, _options.MaxEvidenceEntries);
        var evidenceRoutes = detection.Routes.Take(boundedCount).Select(r => new
        {
            url = r.Url,
            fragment = r.Fragment,
            anchorText = r.AnchorText,
            source = r.Source,
        }).ToArray();

        string message = modeEnabled
            ? $"Hash routing detected: {detection.Routes.Count} distinct hash route(s) (#/ or #!) are not indexed by search engines; hash-route mode is enabled, so rendered capture preserves them as distinct routes."
            : $"Hash routing detected: {detection.Routes.Count} distinct hash route(s) (#/ or #!) are not indexed by search engines. Enable hash-route mode to capture them as distinct routes.";

        return new FindingDraft(
            FindingRuleKeys.SpaHashRoute,
            AuditCategory.Indexability,
            FindingSeverity.Warning,
            context.Url.Id,
            JsonSerializer.Serialize(new
            {
                message,
                pageUrl = context.Url.CanonicalUrl,
                routeCount = detection.Routes.Count,
                routes = evidenceRoutes,
                routesTruncated = detection.Routes.Count > boundedCount,
                hashRouteModeEnabled = modeEnabled,
                suggestion = modeEnabled ? null : "enable-hash-route-mode",
            }, EvidenceOptions),
            RecommendationKeys.ForRule(FindingRuleKeys.SpaHashRoute));
    }

    private static void CollectRoutes(
        DomDocument? document,
        string pageUrl,
        string source,
        Dictionary<string, HashRouteEntry> routes)
    {
        if (document is null || !Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri? baseUri))
        {
            return;
        }

        foreach (DomNode anchor in DomTraversal.Elements(document, "a"))
        {
            string? href = DomTraversal.Attribute(anchor, "href");
            if (string.IsNullOrWhiteSpace(href))
            {
                continue;
            }

            if (!Uri.TryCreate(baseUri, href.Trim(), out Uri? resolved))
            {
                continue;
            }

            string fragment = resolved.Fragment;
            if (!IsHashRouteFragment(fragment))
            {
                continue;
            }

            // Distinct route key: the full URL including the fragment. The
            // fragment is preserved verbatim (case-sensitive routes).
            string routeUrl = resolved.GetLeftPart(UriPartial.Path) + resolved.Query + fragment;
            string? anchorText = DomTraversal.CollapseWhitespace(anchor.TextContent);
            anchorText = string.IsNullOrEmpty(anchorText) ? null : anchorText;

            if (routes.TryGetValue(routeUrl, out HashRouteEntry? existing))
            {
                if (!string.Equals(existing.Source, source, StringComparison.Ordinal)
                    && !string.Equals(existing.Source, "both", StringComparison.Ordinal))
                {
                    routes[routeUrl] = existing with { Source = "both" };
                }
            }
            else
            {
                routes[routeUrl] = new HashRouteEntry(routeUrl, fragment, anchorText, source);
            }
        }
    }

    /// <summary>
    /// §7.19 hash-route mode preserves fragments starting <c>#/</c> or <c>#!</c>.
    /// Plain in-page anchors do not qualify.
    /// </summary>
    private static bool IsHashRouteFragment(string fragment) =>
        fragment.StartsWith("#/", StringComparison.Ordinal)
        || fragment.StartsWith("#!", StringComparison.Ordinal);
}
