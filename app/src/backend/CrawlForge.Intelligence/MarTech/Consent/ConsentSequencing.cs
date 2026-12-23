namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// The proof a capture caller must supply before the first observed analytics
/// request and the first recognized consent-platform load may be compared
/// (FS-CRAWL-002 §14.2/§14.6; CR-035 §1). Both instants come from the SAME
/// recorded visit/capture context, on comparable clocks, with complete event
/// timing. <see cref="FirstAnalyticsHitAt"/> is the first analytics request over
/// ALL recognized requests — before any gcs/gcd filter — and
/// <see cref="ConsentPlatformLoadAt"/> is the first recognized platform load,
/// observed independently. A snapshot without event evidence is not timed.
/// </summary>
/// <param name="SameVisit">Both instants were observed in the same recorded visit; no cross-navigation or cross-consent-run mixing.</param>
/// <param name="ComparableClocks">Both instants were read from comparable clocks.</param>
/// <param name="TimingComplete">The caller has complete event timing for both lanes.</param>
/// <param name="FirstAnalyticsHitAt">First observed analytics request instant, or null when none was observed.</param>
/// <param name="ConsentPlatformLoadAt">First recognized consent-platform load instant, or null when none was observed.</param>
public sealed record ConsentSequencingEvidence(
    bool SameVisit,
    bool ComparableClocks,
    bool TimingComplete,
    DateTimeOffset? FirstAnalyticsHitAt,
    DateTimeOffset? ConsentPlatformLoadAt);

/// <summary>
/// Pure three-way sequencing comparison for the CR-035 §1 consent timeline
/// (<c>sequencingVerdict</c>). Compares ONLY the first observed analytics request
/// with the first recognized consent-platform load. It performs no consent or
/// compliance inference, never compares against a default-consent time, and does
/// not parse, store or read the wall clock. Missing, tied, incomparable or
/// incomplete timing fails closed to <see cref="InsufficientCapture"/>.
/// </summary>
public static class ConsentSequencing
{
    /// <summary>Verdict token: the first analytics request preceded the platform load.</summary>
    public const string HitBeforePlatform = "hit-before-platform";

    /// <summary>Verdict token: the platform load preceded the first analytics request.</summary>
    public const string PlatformBeforeHit = "platform-before-hit";

    /// <summary>Verdict token: timing is missing, tied, incomparable or incomplete.</summary>
    public const string InsufficientCapture = "insufficient-capture";

    /// <summary>
    /// Compares the two observed instants. Returns <see cref="InsufficientCapture"/>
    /// unless the caller proves same visit, comparable clocks and complete timing
    /// and supplies both instants; tied instants (including equivalent offsets)
    /// cannot order the lanes and are also insufficient.
    /// </summary>
    /// <param name="evidence">The caller's proof and the two nullable source instants; null lacks all proof.</param>
    /// <returns>One of <see cref="HitBeforePlatform"/>, <see cref="PlatformBeforeHit"/> or <see cref="InsufficientCapture"/>.</returns>
    public static string Compare(ConsentSequencingEvidence? evidence)
    {
        if (evidence is null
            || !evidence.SameVisit
            || !evidence.ComparableClocks
            || !evidence.TimingComplete
            || !IsObserved(evidence.FirstAnalyticsHitAt)
            || !IsObserved(evidence.ConsentPlatformLoadAt))
        {
            return InsufficientCapture;
        }

        var hit = evidence.FirstAnalyticsHitAt!.Value;
        var platform = evidence.ConsentPlatformLoadAt!.Value;

        if (hit < platform)
        {
            return HitBeforePlatform;
        }

        if (hit > platform)
        {
            return PlatformBeforeHit;
        }

        // Tied instants (including equivalent offsets) cannot order the lanes.
        return InsufficientCapture;
    }

    /// <summary>
    /// A null instant is absent; <see cref="DateTimeOffset.MinValue"/> is the
    /// stored-provenance sentinel for absent/unparseable timing
    /// (<see cref="ConsentStateProvenanceReader"/>) and is not an observation.
    /// </summary>
    private static bool IsObserved(DateTimeOffset? instant) =>
        instant is not null && instant.Value != DateTimeOffset.MinValue;
}
