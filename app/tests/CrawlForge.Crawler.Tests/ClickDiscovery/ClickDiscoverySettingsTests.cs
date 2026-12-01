using System.Text.Json.Nodes;
using CrawlForge.Crawler.Rendering.ClickDiscovery;
using Xunit;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// Click-discovery settings + the mandatory destructive-action safety list
/// (FS-CRAWL-001 §5.6.4, D-016/CR-009). Proves the baseline-preserving defaults
/// (discovery OFF), the behavior-document projection (WP-11-A1/D-028 R4 carrier),
/// and that the built-in safety floor can be extended but never removed.
/// </summary>
public sealed class ClickDiscoverySettingsTests
{
    [Fact]
    public void Defaults_PreserveBaseline_DiscoveryOff()
    {
        var settings = new ClickDiscoverySettings();
        Assert.False(settings.Enabled);
        Assert.Equal(ClickDiscoverySettings.DefaultPerPageClickBudget, settings.PerPageClickBudget);
        Assert.Equal(ClickDiscoverySettings.DefaultMaxClickDepth, settings.MaxClickDepth);
        Assert.Equal(ClickDiscoverySettings.DefaultTimeBudgetMs, settings.TimeBudgetMs);
        Assert.Equal(ClickDiscoverySettings.BuiltInDestructivePatterns, settings.EffectiveDestructivePatterns);
    }

    [Fact]
    public void FromBehaviorDocument_Null_KeepsDefaults()
    {
        var settings = ClickDiscoverySettings.FromBehaviorDocument(null);
        Assert.False(settings.Enabled);
        Assert.Equal(ClickDiscoverySettings.DefaultPerPageClickBudget, settings.PerPageClickBudget);
    }

    [Fact]
    public void FromBehaviorDocument_ProjectsCarrierKnobs()
    {
        var exclusions = new JsonArray();
        exclusions.Add("custom-danger");
        var document = new JsonObject
        {
            ["enabled"] = true,
            ["perPageClickBudget"] = 5,
            ["safetyExclusions"] = exclusions,
        };

        var settings = ClickDiscoverySettings.FromBehaviorDocument(document);
        Assert.True(settings.Enabled);
        Assert.Equal(5, settings.PerPageClickBudget);
        Assert.Contains("custom-danger", settings.EffectiveDestructivePatterns);
        // The built-in safety floor survives a user extension.
        Assert.Contains("logout", settings.EffectiveDestructivePatterns);
        Assert.Contains("bet", settings.EffectiveDestructivePatterns);
    }

    [Fact]
    public void FromBehaviorDocument_InvalidBudget_FallsBackToDefault()
    {
        var document = new JsonObject { ["enabled"] = true, ["perPageClickBudget"] = 0 };
        var settings = ClickDiscoverySettings.FromBehaviorDocument(document);
        Assert.Equal(ClickDiscoverySettings.DefaultPerPageClickBudget, settings.PerPageClickBudget);
    }

    [Fact]
    public void FromBehaviorDocument_AbsentKnobs_KeepDefaults()
    {
        var document = new JsonObject { ["enabled"] = true };
        var settings = ClickDiscoverySettings.FromBehaviorDocument(document);
        Assert.True(settings.Enabled);
        Assert.Equal(ClickDiscoverySettings.DefaultPerPageClickBudget, settings.PerPageClickBudget);
        Assert.Equal(ClickDiscoverySettings.BuiltInDestructivePatterns, settings.EffectiveDestructivePatterns);
    }

    [Theory]
    [InlineData("Place bet")]
    [InlineData("Deposit")]
    [InlineData("Logout")]
    [InlineData("PLACE BET")]
    [InlineData("  place   bet  ")]
    [InlineData("Buy now")]
    [InlineData("Delete account")]
    [InlineData("Withdraw funds")]
    [InlineData("Checkout")]
    [InlineData("Pay")]
    [InlineData("Submit")]
    [InlineData("Sign out")]
    public void IsDestructive_MatchesFixtureAndSpecPatterns(string description)
    {
        var settings = new ClickDiscoverySettings();
        Assert.True(settings.IsDestructive(description));
    }

    [Theory]
    [InlineData("Markets")]
    [InlineData("Promotions")]
    [InlineData("Results")]
    [InlineData("Load more")]
    [InlineData("Products")]
    [InlineData("About")]
    public void IsDestructive_DoesNotMatchSafeNavigation(string description)
    {
        var settings = new ClickDiscoverySettings();
        Assert.False(settings.IsDestructive(description));
    }

    [Fact]
    public void IsDestructive_NullOrEmpty_IsFalse()
    {
        var settings = new ClickDiscoverySettings();
        Assert.False(settings.IsDestructive(null));
        Assert.False(settings.IsDestructive("   "));
    }

    [Fact]
    public void SafetyExclusions_ExtendButNeverRemoveTheBuiltInFloor()
    {
        var settings = new ClickDiscoverySettings { SafetyExclusions = ["bespoke-danger"] };
        Assert.True(settings.IsDestructive("bespoke-danger action"));
        // Built-in patterns still enforced even though the user list replaced none.
        Assert.True(settings.IsDestructive("Logout"));
        Assert.True(settings.IsDestructive("Place bet"));
    }

    [Fact]
    public void SafetyExclusions_NullOrEmpty_AppliesBuiltInList()
    {
        Assert.Equal(
            ClickDiscoverySettings.BuiltInDestructivePatterns,
            new ClickDiscoverySettings { SafetyExclusions = null }.EffectiveDestructivePatterns);
        Assert.Equal(
            ClickDiscoverySettings.BuiltInDestructivePatterns,
            new ClickDiscoverySettings { SafetyExclusions = [] }.EffectiveDestructivePatterns);
    }
}
