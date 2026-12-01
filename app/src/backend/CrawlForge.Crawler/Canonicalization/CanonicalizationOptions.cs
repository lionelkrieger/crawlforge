namespace CrawlForge.Crawler.Canonicalization;

/// <summary>
/// Query-parameter handling policy during canonicalization (FS-CRAWL-001 §5.1/§5.2).
/// </summary>
public enum QueryParameterPolicy
{
    /// <summary>Keep all parameters except known session trackers.</summary>
    KeepAll = 0,

    /// <summary>Keep only whitelisted parameters (session trackers still stripped).</summary>
    KeepWhitelist = 1,

    /// <summary>Strip every query parameter.</summary>
    StripAll = 2
}

/// <summary>
/// Trailing-slash policy applied consistently during canonicalization
/// (FS-CRAWL-001 §5.2). The default preserves the authored path so baseline
/// behavior is unchanged for unconfigured projects (precedence rule 4).
/// </summary>
public enum TrailingSlashPolicy
{
    /// <summary>Keep the trailing slash exactly as authored.</summary>
    Preserve = 0,

    /// <summary>Append a trailing slash to non-root paths lacking one.</summary>
    Append = 1,

    /// <summary>Remove trailing slashes except on the root path.</summary>
    Strip = 2
}

/// <summary>
/// Local configuration of <see cref="UrlCanonicalizer"/>. Unconfigured options
/// reproduce the baseline exactly: keep-all query policy with session-tracker
/// stripping, preserved trailing slashes, no rewrite rules, no base override.
/// </summary>
public sealed record CanonicalizationOptions
{
    /// <summary>Query-parameter policy (default keep-all).</summary>
    public QueryParameterPolicy QueryPolicy { get; init; } = QueryParameterPolicy.KeepAll;

    /// <summary>Whitelisted parameter names when <see cref="QueryPolicy"/> is KeepWhitelist.</summary>
    public IReadOnlyList<string> QueryWhitelist { get; init; } = [];

    /// <summary>Trailing-slash policy (default preserve).</summary>
    public TrailingSlashPolicy TrailingSlash { get; init; } = TrailingSlashPolicy.Preserve;

    /// <summary>
    /// Remove ASP.NET cookieless session segments (<c>(S(...))</c>, <c>(A(...))</c>,
    /// <c>(F(...))</c>) from paths during canonicalization (FS-CRAWL-001 §5.2 as
    /// amended by CR-009/D-004). Default on: the amended baseline removes them, so
    /// an unconfigured project reproduces the specified behavior. Turning the
    /// option off retains the segments verbatim (local configuration only).
    /// </summary>
    public bool StripCookielessSessionSegments { get; init; } = true;

    /// <summary>
    /// Additional session-tracking parameter names to strip, extending the bundled
    /// local set. Bundled defaults are always applied (FS-CRAWL-001 §5.2).
    /// </summary>
    public IReadOnlyList<string> AdditionalSessionParameters { get; init; } = [];

    /// <summary>
    /// Ordered rewrite rules applied during canonicalization before seen-set keying
    /// (FS-CRAWL-002 §10.4). Empty by default.
    /// </summary>
    public IReadOnlyList<Contracts.Crawl.UrlRewriteRule> RewriteRules { get; init; } = [];

    /// <summary>
    /// Default document base used to resolve relative references when no explicit
    /// base is supplied. Null means relative input without an explicit base is rejected.
    /// </summary>
    public string? DefaultBase { get; init; }

    /// <summary>
    /// D-031 (WP-11-05): preserve SPA hash-route fragments (<c>#/</c> and <c>#!</c>
    /// only) in the canonical URL so distinct client-side routes become distinct
    /// frontier/seen keys and reportable URL rows (FS-CRAWL-001 §5.6.4 hash-route
    /// capture). Default off: the baseline discards every fragment, so an
    /// unconfigured project is unchanged. The engine sets this from the additive
    /// <c>behavior.hashRouteMode</c> carrier; fetch/render still resolves the base
    /// document (a fragment is never sent to the server). Non-route fragments
    /// (e.g. <c>#section</c>) are still discarded even when this is on.
    /// </summary>
    public bool PreserveHashRouteFragments { get; init; }
}
