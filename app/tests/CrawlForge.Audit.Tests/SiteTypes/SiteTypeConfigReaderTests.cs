using CrawlForge.Audit.Indexability.SiteTypes;
using CrawlForge.Audit.Tests.Indexability.TestSupport;
using CrawlForge.Contracts.Entities;
using Xunit;

namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// WP-11-A1 (D-028 R4) hash-route mode carrier reading: the member rides the
/// ROOT of the stored scope_rules_json behavior document; absent/null/malformed
/// preserves the baseline (off, §7.19 "off by default").
/// </summary>
public sealed class SiteTypeConfigReaderTests
{
    [Fact]
    public void NullConfiguration_HashRouteModeOff()
    {
        Assert.False(SiteTypeConfigReader.IsHashRouteModeEnabled((CrawlConfigurationDto?)null));
    }

    [Fact]
    public void NullBehaviorDocument_HashRouteModeOff()
    {
        CrawlConfigurationDto configuration = IndexabilityContextFactory.Configuration();
        Assert.Null(configuration.ScopeRulesJson);
        Assert.False(SiteTypeConfigReader.IsHashRouteModeEnabled(configuration));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"hashRouteMode\":null}")]
    [InlineData("{\"hashRouteMode\":false}")]
    [InlineData("{\"hashRouteMode\":\"true\"}")]
    [InlineData("{\"hashRouteMode\":1}")]
    [InlineData("{\"canonicalization\":{\"hashRouteMode\":true}}")]
    public void AbsentNullOrNonTrueMember_HashRouteModeOff(string? scopeRulesJson)
    {
        Assert.False(SiteTypeConfigReader.IsHashRouteModeEnabled(scopeRulesJson));
    }

    [Fact]
    public void ExplicitTrueMember_HashRouteModeOn()
    {
        Assert.True(SiteTypeConfigReader.IsHashRouteModeEnabled("{\"hashRouteMode\":true}"));
    }

    [Fact]
    public void TrueMemberAlongsideOtherBehaviorKeys_HashRouteModeOn()
    {
        // The carrier coexists with the WP-09-06 behavior keys and the
        // WP-11-A1 clickDiscovery object on the same document.
        const string json = """
            {"description":"fixture","respectRobotsTxt":true,"hashRouteMode":true,"clickDiscovery":{"enabled":true}}
            """;
        CrawlConfigurationDto configuration = IndexabilityContextFactory.Configuration() with
        {
            ScopeRulesJson = json,
        };

        Assert.True(SiteTypeConfigReader.IsHashRouteModeEnabled(configuration));
    }

    [Fact]
    public void StoredFalseOverridesNothing_HashRouteModeOff()
    {
        CrawlConfigurationDto configuration = IndexabilityContextFactory.Configuration() with
        {
            ScopeRulesJson = "{\"hashRouteMode\":false}",
        };

        Assert.False(SiteTypeConfigReader.IsHashRouteModeEnabled(configuration));
    }
}

/// <summary>
/// Site-type option bounds (Soft404Options Validate pattern).
/// </summary>
public sealed class SiteTypeOptionsTests
{
    [Fact]
    public void Defaults_ThresholdIs100Kb()
    {
        var options = new SiteTypeOptions();
        Assert.Equal(102400, options.ViewStateThresholdBytes);
        Assert.True(options.MaxEvidenceEntries >= 1);
        options.Validate();
    }

    [Fact]
    public void InvalidBounds_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SiteTypeOptions { ViewStateThresholdBytes = -1 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SiteTypeOptions { MaxEvidenceEntries = 0 }.Validate());
    }

    [Fact]
    public void ConfiguredThreshold_Accepted()
    {
        var options = new SiteTypeOptions { ViewStateThresholdBytes = 50 * 1024 };
        options.Validate();
        Assert.Equal(51200, options.ViewStateThresholdBytes);
    }
}
