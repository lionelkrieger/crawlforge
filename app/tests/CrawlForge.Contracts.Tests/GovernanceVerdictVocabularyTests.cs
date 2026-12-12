using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Contracts.Tests;

/// <summary>
/// WP-12-A1 (D-041/CR-032) governance verdict vocabulary lock. The unreachable
/// outcome is a verdict of its own (§4.4.1): the row states the status/error and
/// the time in its evidence and makes NO per-bot allow/deny prediction. Existing
/// storage values and wire tokens stay frozen.
/// </summary>
public class GovernanceVerdictVocabularyTests
{
    [Fact]
    public void VerdictsKeepTheParentValuesAndAppendUnreachable()
    {
        Assert.Equal(0, (int)GovernanceVerdict.Unspecified);
        Assert.Equal(1, (int)GovernanceVerdict.Allow);
        Assert.Equal(2, (int)GovernanceVerdict.Deny);
        Assert.Equal(3, (int)GovernanceVerdict.Unreachable);
        Assert.Equal(4, Enum.GetValues<GovernanceVerdict>().Length);
        Assert.Equal(
            (int)GovernanceVerdict.Unreachable,
            Enum.GetValues<GovernanceVerdict>().Select(verdict => (int)verdict).Max());
    }

    [Fact]
    public void VerdictWireNamesFollowTheLowercaseConvention()
    {
        Assert.Equal("unspecified", EnumWireNames.ToWireValue(GovernanceVerdict.Unspecified));
        Assert.Equal("allow", EnumWireNames.ToWireValue(GovernanceVerdict.Allow));
        Assert.Equal("deny", EnumWireNames.ToWireValue(GovernanceVerdict.Deny));
        Assert.Equal("unreachable", EnumWireNames.ToWireValue(GovernanceVerdict.Unreachable));
        Assert.True(EnumWireNames.TryParse<GovernanceVerdict>("UNREACHABLE", out var parsed));
        Assert.Equal(GovernanceVerdict.Unreachable, parsed);
        Assert.False(EnumWireNames.TryParse<GovernanceVerdict>("unreachable-robots", out _));
    }

    [Fact]
    public void UnreachableRowIsNotAnAllowOrDenyPrediction()
    {
        // The matrix row keeps the verdict and the evidence payload; the
        // status/error/time live in evidence (no new column, no schema change).
        var row = new GovernanceMatrixRowDto(
            1,
            1,
            "GPTBot",
            "example.test/",
            AiAgentPurpose.Search,
            GovernanceVerdict.Unreachable,
            """{"host":"example.test","statusCode":503,"error":null,"observedAt":"2026-12-12T10:00:00Z"}""");

        Assert.NotEqual(GovernanceVerdict.Allow, row.Verdict);
        Assert.NotEqual(GovernanceVerdict.Deny, row.Verdict);
        Assert.Equal(3, (int)row.Verdict);
        Assert.Contains("statusCode", row.EvidenceJson, StringComparison.Ordinal);
        Assert.Contains("observedAt", row.EvidenceJson, StringComparison.Ordinal);
    }
}
