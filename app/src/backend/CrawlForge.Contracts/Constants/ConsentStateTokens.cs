namespace CrawlForge.Contracts.Constants;

/// <summary>
/// Locked consent-state wire tokens (FS-CRAWL-001 §14.2.1; amendment WP-11-A2,
/// D-029). In rendered capture a configuration selects one or more consent
/// states: <c>none</c> (no interaction — what search-engine crawlers see),
/// <c>accepted</c> (consent accepted), <c>rejected</c> (consent rejected).
/// The vocabulary is closed; the multi-state producer is WP-11-03/04.
/// </summary>
public static class ConsentStateTokens
{
    /// <summary>No interaction with the consent banner (baseline crawler view).</summary>
    public const string None = "none";

    /// <summary>Consent accepted.</summary>
    public const string Accepted = "accepted";

    /// <summary>Consent rejected.</summary>
    public const string Rejected = "rejected";

    /// <summary>All locked consent-state tokens, in canonical order.</summary>
    public static readonly IReadOnlyList<string> All = [None, Accepted, Rejected];
}
