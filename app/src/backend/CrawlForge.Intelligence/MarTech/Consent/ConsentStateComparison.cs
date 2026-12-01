using CrawlForge.Contracts.Constants;

namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// One consent-state capture row (FS-CRAWL-002 §14.2.1; WP-11-03): the state, the
/// banner-detection fact, the network provenance read from the stored CDP waterfall
/// (D-028 R12), and the bounded dataLayer event count. This is DATA, not a finding —
/// the tag-before-consent finding is produced solely by the single phase-10
/// <c>ConsentModeAnalyzer</c> (D-028 R8, #50 closed), fed per state through
/// <see cref="ConsentStateProvenanceReader.ToCapturedRequests"/>.
/// </summary>
/// <param name="State">The consent-state token (none/accepted/rejected).</param>
/// <param name="BannerDetected">Whether a consent banner/control was present on the page.</param>
/// <param name="Provenance">Analytics hits (gcs/gcd) + consent-platform loads for the state.</param>
/// <param name="DataLayerEventCount">Bounded dataLayer events captured for the state.</param>
public sealed record ConsentStateCaptureRow(
    string State,
    bool BannerDetected,
    ConsentNetworkProvenance Provenance,
    int DataLayerEventCount);

/// <summary>
/// A neutral per-state summary for the comparison surface (UI-16 Analytics &amp;
/// tagging; WP-11-03). Counts and observed Consent Mode parameters only — no
/// severity, no finding key (the single producer owns those).
/// </summary>
/// <param name="State">The consent-state token.</param>
/// <param name="BannerDetected">Banner presence fact.</param>
/// <param name="AnalyticsHitCount">Number of analytics/tag hits in the state.</param>
/// <param name="PageViewHitCount">Number of initial-load pageview hits.</param>
/// <param name="GcsValues">Distinct gcs values observed.</param>
/// <param name="GcdValues">Distinct gcd values observed.</param>
/// <param name="ConsentPlatformLoadCount">Number of consent-platform loads.</param>
/// <param name="DataLayerEventCount">Bounded dataLayer event count.</param>
public sealed record ConsentStateSummary(
    string State,
    bool BannerDetected,
    int AnalyticsHitCount,
    int PageViewHitCount,
    IReadOnlyList<string> GcsValues,
    IReadOnlyList<string> GcdValues,
    int ConsentPlatformLoadCount,
    int DataLayerEventCount);

/// <summary>
/// The per-state comparison result (WP-11-03). Carries the capture rows and a
/// neutral summary per state plus the states in which analytics hits fired — the
/// raw material the UI and the single <c>ConsentModeAnalyzer</c> consume. Produces
/// NO findings (D-028 R8): tag-before-consent stays the single phase-10 producer.
/// </summary>
/// <param name="Rows">The per-state capture rows, in plan order (none first).</param>
/// <param name="Summaries">The neutral per-state summaries.</param>
/// <param name="StatesWithAnalyticsHits">States in which at least one analytics hit fired.</param>
public sealed record ConsentStateComparisonResult(
    IReadOnlyList<ConsentStateCaptureRow> Rows,
    IReadOnlyList<ConsentStateSummary> Summaries,
    IReadOnlyList<string> StatesWithAnalyticsHits);

/// <summary>
/// Builds the per-state consent comparison (FS-CRAWL-002 §14.2.1; WP-11-03). In
/// each state the tags, requests and dataLayer events are stored and compared.
/// This component assembles the comparison DATA from the stored CDP waterfall
/// provenance; it never raises a consent finding (the single
/// <c>ConsentModeAnalyzer</c> producer is preserved, D-028 R8). Content analysis
/// uses the no-interaction row (§14.2.1).
/// </summary>
public static class ConsentStateComparison
{
    /// <summary>
    /// Builds one capture row from a stored waterfall artifact, the banner fact and
    /// the dataLayer event count.
    /// </summary>
    /// <param name="state">The consent-state token.</param>
    /// <param name="bannerDetected">Banner presence fact.</param>
    /// <param name="waterfallArtifactJson">The stored CDP NetworkWaterfall artifact for the state.</param>
    /// <param name="dataLayerEventCount">Bounded dataLayer event count.</param>
    /// <returns>The capture row.</returns>
    public static ConsentStateCaptureRow BuildRow(
        string state,
        bool bannerDetected,
        string? waterfallArtifactJson,
        int dataLayerEventCount) =>
        new(state, bannerDetected, ConsentStateProvenanceReader.ReadArtifact(waterfallArtifactJson), dataLayerEventCount);

    /// <summary>
    /// Compares the per-state rows into a neutral result. Rows are ordered with the
    /// no-interaction state first (the content-analysis baseline) when present.
    /// </summary>
    /// <param name="rows">The per-state capture rows.</param>
    /// <returns>The comparison result (data only, no findings).</returns>
    public static ConsentStateComparisonResult Compare(IReadOnlyList<ConsentStateCaptureRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var ordered = rows
            .OrderBy(r => string.Equals(r.State, ConsentStateTokens.None, StringComparison.Ordinal) ? 0 : 1)
            .ToList();

        var summaries = ordered.Select(r => new ConsentStateSummary(
            r.State,
            r.BannerDetected,
            r.Provenance.AnalyticsHits.Count,
            r.Provenance.AnalyticsHits.Count(h => h.IsPageView),
            r.Provenance.GcsValues,
            r.Provenance.GcdValues,
            r.Provenance.ConsentPlatformLoads.Count,
            r.DataLayerEventCount)).ToList();

        var withHits = ordered
            .Where(r => r.Provenance.AnalyticsHits.Count > 0)
            .Select(r => r.State)
            .ToList();

        return new ConsentStateComparisonResult(ordered, summaries, withHits);
    }
}
