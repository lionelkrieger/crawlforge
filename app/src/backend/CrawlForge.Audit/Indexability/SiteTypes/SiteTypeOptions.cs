namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// Site-type rule configuration (FS-CRAWL-001 §7.19, CR-009). Defaults are
/// bundled locally; user configuration is local-only (no remote catalogue, E2).
/// The ViewState weight threshold defaults to 100 KB (§7.19 "configurable
/// threshold (default 100 KB)").
/// </summary>
public sealed record SiteTypeOptions
{
    /// <summary>
    /// Combined <c>__VIEWSTATE</c> + <c>__EVENTVALIDATION</c> decoded byte weight
    /// above which the ViewState-weight finding is reported. Default 100 KB
    /// (102400 bytes).
    /// </summary>
    public long ViewStateThresholdBytes { get; init; } = 100 * 1024;

    /// <summary>
    /// Upper bound on per-finding evidence list entries (routes, controls,
    /// redirect targets). Evidence is bounded per the §7.9 truncation philosophy.
    /// </summary>
    public int MaxEvidenceEntries { get; init; } = 50;

    /// <summary>Default options (bundled defaults only).</summary>
    public static SiteTypeOptions Default { get; } = new();

    /// <summary>Validates the option bounds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A bound is invalid.</exception>
    public void Validate()
    {
        if (ViewStateThresholdBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ViewStateThresholdBytes), ViewStateThresholdBytes, "The ViewState threshold cannot be negative.");
        }

        if (MaxEvidenceEntries < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxEvidenceEntries), MaxEvidenceEntries, "At least one evidence entry must be allowed.");
        }
    }
}
