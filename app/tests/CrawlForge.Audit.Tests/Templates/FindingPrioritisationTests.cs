using CrawlForge.Audit.FindingPrioritizer;
using CrawlForge.Contracts.Enums;
using Xunit;
using FindingPriorityScorer = CrawlForge.Audit.FindingPrioritizer.FindingPriorityScorer;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Unit tests for finding prioritisation (§7.5; CAP-I-194 business importance,
/// CAP-I-196 remediation effort): impact-weighted scoring, fix-effort hints and
/// priority queues ordered by impact weights.
/// </summary>
public sealed class FindingPrioritisationTests
{
    private static PrioritizationInput Input(
        long id,
        string ruleKey,
        FindingSeverity severity,
        double importance,
        RemediationEffort effort,
        int affectedUrls,
        double confidence = 1.0,
        bool suppressed = false) =>
        new(
            TemplateTestDtos.Finding(id, 42, ruleKey, id, severity, isSuppressed: suppressed),
            importance,
            effort,
            affectedUrls,
            confidence);

    [Fact]
    public void Score_IsImpactWeighted()
    {
        var prioritizer = new FindingPriorityScorer();
        var scored = prioritizer.Score(Input(1, "a.rule", FindingSeverity.Error, importance: 90, RemediationEffort.Low, affectedUrls: 100));

        Assert.Equal(100, scored.ImpactScore);
        Assert.Equal(PriorityBand.Critical, scored.Band);
        Assert.True(scored.PriorityScore > 0);
    }

    [Fact]
    public void EffortDiscountsLowersPriority()
    {
        var prioritizer = new FindingPriorityScorer();
        var low = prioritizer.Score(Input(1, "a.rule", FindingSeverity.Warning, 50, RemediationEffort.Low, 10));
        var high = prioritizer.Score(Input(2, "b.rule", FindingSeverity.Warning, 50, RemediationEffort.High, 10));

        Assert.True(low.PriorityScore > high.PriorityScore);
        Assert.Equal(low.ImpactScore, high.ImpactScore);
    }

    [Fact]
    public void ReachRaisesImpact()
    {
        var prioritizer = new FindingPriorityScorer();
        var one = prioritizer.Score(Input(1, "a.rule", FindingSeverity.Warning, 10, RemediationEffort.Medium, 1));
        var many = prioritizer.Score(Input(2, "b.rule", FindingSeverity.Warning, 10, RemediationEffort.Medium, 1000));

        Assert.True(many.ImpactScore > one.ImpactScore);
    }

    [Fact]
    public void BandThresholdsFollowOptions()
    {
        var options = new PrioritizationOptions(
            CriticalThreshold: 95,
            HighThreshold: 80,
            MediumThreshold: 50,
            LowThreshold: 25);
        var prioritizer = new FindingPriorityScorer(options);

        Assert.Equal(PriorityBand.Critical, prioritizer.Score(Input(1, "a", FindingSeverity.Error, 100, RemediationEffort.Trivial, 1)).Band);
        Assert.Equal(PriorityBand.Low, prioritizer.Score(Input(2, "b", FindingSeverity.Notice, 0, RemediationEffort.High, 0)).Band);
        Assert.Equal(PriorityBand.Deferred, prioritizer.Score(Input(3, "c", FindingSeverity.Pass, 0, RemediationEffort.High, 0)).Band);
    }

    [Fact]
    public void Rank_OrdersByPriorityScore()
    {
        var prioritizer = new FindingPriorityScorer();
        var queue = prioritizer.Rank(
        [
            prioritizer.Score(Input(1, "low", FindingSeverity.Notice, 10, RemediationEffort.High, 1)),
            prioritizer.Score(Input(2, "critical", FindingSeverity.Error, 95, RemediationEffort.Low, 50)),
            prioritizer.Score(Input(3, "warning", FindingSeverity.Warning, 60, RemediationEffort.Medium, 20)),
        ]);

        Assert.Equal(3, queue.Entries.Count);
        Assert.Equal("low", queue.Entries[2].RuleKey);
        Assert.Equal(1, queue.Entries[0].Rank);
        Assert.Equal("critical", queue.Entries[0].RuleKey);
        Assert.Equal(PriorityBand.Critical, queue.Entries[0].Band);
    }

    [Fact]
    public void Rank_ExcludesSuppressedFindings()
    {
        var prioritizer = new FindingPriorityScorer();
        var queue = prioritizer.Rank(
        [
            prioritizer.Score(Input(1, "visible", FindingSeverity.Error, 90, RemediationEffort.Low, 5)),
            prioritizer.Score(Input(2, "hidden", FindingSeverity.Error, 99, RemediationEffort.Low, 5, suppressed: true)),
        ]);

        Assert.Single(queue.Entries);
        Assert.Equal("visible", queue.Entries[0].RuleKey);
        Assert.Equal(1, queue.SuppressedCount);
    }

    [Fact]
    public void Rank_IsDeterministicForEqualScores()
    {
        var prioritizer = new FindingPriorityScorer();
        var inputs = new[]
        {
            Input(10, "b.rule", FindingSeverity.Warning, 50, RemediationEffort.Medium, 10),
            Input(2, "a.rule", FindingSeverity.Warning, 50, RemediationEffort.Medium, 10),
        };

        var first = prioritizer.Rank(inputs.Select(prioritizer.Score));
        var second = prioritizer.Rank(inputs.Select(prioritizer.Score));

        Assert.Equal(first.Entries.Select(e => e.RuleKey), second.Entries.Select(e => e.RuleKey));
        Assert.Equal("a.rule", first.Entries[0].RuleKey);
    }

    [Theory]
    [InlineData("low", RemediationEffort.Low)]
    [InlineData("medium", RemediationEffort.Medium)]
    [InlineData("high", RemediationEffort.High)]
    [InlineData(null, RemediationEffort.Medium)]
    public void EffortFromDifficulty_MapsTokens(string? difficulty, RemediationEffort expected) =>
        Assert.Equal(expected, FindingPriorityScorer.EffortFromDifficulty(difficulty));

    [Fact]
    public void EffortHint_NamesScopeAndAction()
    {
        var hint = FindingPriorityScorer.EffortHint(RemediationEffort.Medium, 12);
        Assert.Contains("12 pages", hint);

        var single = FindingPriorityScorer.EffortHint(RemediationEffort.Trivial, 1);
        Assert.Contains("1 page", single);
    }

    [Fact]
    public void Score_ClampsImportanceAndConfidence()
    {
        var prioritizer = new FindingPriorityScorer();
        var scored = prioritizer.Score(Input(1, "a", FindingSeverity.Notice, importance: 5000, RemediationEffort.Medium, 0, confidence: 9));

        Assert.Equal(100, scored.ImpactScore);
    }
}
