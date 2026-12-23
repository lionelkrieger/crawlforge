using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.MarTech;

/// <summary>
/// Pure consent-sequencing comparison tests (CR-035 §1): strict ordering, tied
/// instants including equivalent offsets, each/both lanes absent, incomparable
/// clocks, separate visits, incomplete timing, and the fail-closed rule. The
/// first hit is represented by its instant alone — it need not carry gcs/gcd —
/// and no consent state or default time participates.
/// </summary>
public sealed class ConsentSequencingTests
{
    private static readonly DateTimeOffset HitAt = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset PlatformAt = new(2026, 12, 23, 10, 0, 5, TimeSpan.Zero);

    private static ConsentSequencingEvidence Evidence(
        DateTimeOffset? firstAnalyticsHitAt,
        DateTimeOffset? consentPlatformLoadAt,
        bool sameVisit = true,
        bool comparableClocks = true,
        bool timingComplete = true) =>
        new(sameVisit, comparableClocks, timingComplete, firstAnalyticsHitAt, consentPlatformLoadAt);

    // ── Strict ordering ───────────────────────────────────────────────────

    [Fact]
    public void HitStrictlyBeforePlatform_ReturnsHitBeforePlatform()
    {
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, PlatformAt));

        Assert.Equal(ConsentSequencing.HitBeforePlatform, verdict);
    }

    [Fact]
    public void PlatformStrictlyBeforeHit_ReturnsPlatformBeforeHit()
    {
        var verdict = ConsentSequencing.Compare(Evidence(PlatformAt, HitAt));

        Assert.Equal(ConsentSequencing.PlatformBeforeHit, verdict);
    }

    // ── Tied instants ─────────────────────────────────────────────────────

    [Fact]
    public void EqualInstants_ReturnsInsufficientCapture()
    {
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, HitAt));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void EquivalentOffsets_AreTiedAndInsufficient()
    {
        var hit = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
        var platform = new DateTimeOffset(2026, 12, 23, 11, 0, 0, TimeSpan.FromHours(1));
        Assert.Equal(hit, platform);

        var verdict = ConsentSequencing.Compare(Evidence(hit, platform));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    // ── Absent lanes ──────────────────────────────────────────────────────

    [Fact]
    public void FirstHitAbsent_ReturnsInsufficientCapture()
    {
        var verdict = ConsentSequencing.Compare(Evidence(null, PlatformAt));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void PlatformLoadAbsent_ReturnsInsufficientCapture()
    {
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, null));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void BothInstantsAbsent_ReturnsInsufficientCapture()
    {
        var verdict = ConsentSequencing.Compare(Evidence(null, null));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    // ── Proof gates (fail closed even when the times look ordered) ────────

    [Fact]
    public void SeparateVisits_ReturnsInsufficientCapture_EvenWhenOrdered()
    {
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, PlatformAt, sameVisit: false));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void IncomparableClocks_ReturnsInsufficientCapture_EvenWhenOrdered()
    {
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, PlatformAt, comparableClocks: false));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void IncompleteTiming_ReturnsInsufficientCapture_EvenWhenOrdered()
    {
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, PlatformAt, timingComplete: false));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void NullEvidence_ReturnsInsufficientCapture()
    {
        var verdict = ConsentSequencing.Compare(null);

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    [Fact]
    public void StoredProvenanceAbsentTimingSentinel_ReturnsInsufficientCapture()
    {
        // ConsentStateProvenanceReader maps absent/unparseable timing to
        // DateTimeOffset.MinValue; that sentinel is not an observation.
        var verdict = ConsentSequencing.Compare(Evidence(DateTimeOffset.MinValue, PlatformAt));

        Assert.Equal(ConsentSequencing.InsufficientCapture, verdict);
    }

    // ── Scope limits ──────────────────────────────────────────────────────

    [Fact]
    public void FirstHitWithoutGcsOrGcd_StillSequences()
    {
        // CR-035 §1: take the first analytics request over all recognized
        // requests BEFORE filtering for gcs/gcd. The evidence carries only the
        // observed instant, so an unparameterized first hit still sequences.
        var verdict = ConsentSequencing.Compare(Evidence(HitAt, PlatformAt));

        Assert.Equal(ConsentSequencing.HitBeforePlatform, verdict);
    }

    [Fact]
    public void Evidence_ExposesOnlyVisitClockTimingAndInstants()
    {
        // No consent state, gcs/gcd value or default time is an input, so the
        // comparison can never infer compliance or compare to a default.
        var members = typeof(ConsentSequencingEvidence)
            .GetProperties()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            new[]
            {
                "ComparableClocks",
                "ConsentPlatformLoadAt",
                "FirstAnalyticsHitAt",
                "SameVisit",
                "TimingComplete",
            },
            members);
    }

    [Fact]
    public void Verdict_Vocabulary_IsExactlyTheThreeSequencingTokens()
    {
        var verdicts = new[]
        {
            ConsentSequencing.Compare(Evidence(HitAt, PlatformAt)),
            ConsentSequencing.Compare(Evidence(PlatformAt, HitAt)),
            ConsentSequencing.Compare(Evidence(null, null)),
        };

        Assert.All(verdicts, verdict => Assert.Contains(verdict, new[]
        {
            ConsentSequencing.HitBeforePlatform,
            ConsentSequencing.PlatformBeforeHit,
            ConsentSequencing.InsufficientCapture,
        }));
    }
}
