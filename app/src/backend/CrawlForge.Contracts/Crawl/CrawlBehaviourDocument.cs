namespace CrawlForge.Contracts.Crawl;

/// <summary>
/// Additive member names of the configuration behaviour document persisted in
/// <c>crawl_configurations.scope_rules_json</c> (FS-CRAWL-001 §5.1; added by
/// WP-12-A1, D-041/CR-032). The document is an open JSON object: these members
/// are additive to it, require no schema change, and an absent member preserves
/// the documented baseline. This class is the shared contract between the API
/// carrier (<c>ProjectWireMapper</c>/<c>ConfigurationsController</c>) and the
/// engine readers (robots policy → robots cache; sitemap seeds → sitemap
/// ingestor), so both sides use the exact same names.
/// </summary>
public static class CrawlBehaviourDocument
{
    /// <summary>
    /// Unreachable-robots.txt policy member (§4.4.1): a
    /// <see cref="Enums.RobotsUnreachablePolicy"/> wire token
    /// ("crawl-and-flag" | "skip-host"). Absent/null preserves the
    /// crawl-and-flag default.
    /// </summary>
    public const string RobotsPolicy = "robotsPolicy";

    /// <summary>
    /// Sitemap-seed URLs member (§5.1 "Sitemap seeds"): a JSON array of
    /// absolute http(s) sitemap URLs expanded at crawl start in addition to
    /// discovered sitemaps. Absent/null means none configured.
    /// </summary>
    public const string SitemapSeeds = "sitemapSeeds";
}
