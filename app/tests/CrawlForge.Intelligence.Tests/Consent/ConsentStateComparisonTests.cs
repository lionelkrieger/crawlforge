using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 Item C — the per-state consent comparison (DATA only). Rows carry the
/// state, banner fact, waterfall provenance and dataLayer count; the result is
/// neutral counts/parameters with NO findings — the tag-before-consent finding
/// stays the single phase-10 ConsentModeAnalyzer (D-028 R8, #50 closed).
/// </summary>
public sealed class ConsentStateComparisonTests
{
    private static readonly string[] GcsExpected = ["G100"];
    private static readonly string[] GcdExpected = ["13l3l3l3l1"];
    private static readonly string[] RejectedAccepted = ["rejected", "accepted"];

    private const string GaWaterfall = """
        [{"url":"https://www.google-analytics.com/g/collect?en=page_view&gcs=G100&gcd=13l3l3l3l1","resourceType":"XHR","method":"GET","statusCode":200}]
        """;

    private const string ConsentOnlyWaterfall = """
        [{"url":"https://consent.cookiebot.com/uc.js","resourceType":"Script","method":"GET","statusCode":200}]
        """;

    [Fact]
    public void BuildRow_ReadsArtifact_WithBannerAndDataLayer()
    {
        var row = ConsentStateComparison.BuildRow("accepted", bannerDetected: true, GaWaterfall, dataLayerEventCount: 4);
        Assert.Equal("accepted", row.State);
        Assert.True(row.BannerDetected);
        Assert.Single(row.Provenance.AnalyticsHits);
        Assert.Equal(4, row.DataLayerEventCount);
    }

    [Fact]
    public void Compare_OrdersNoneFirst()
    {
        var rows = new[]
        {
            ConsentStateComparison.BuildRow("rejected", false, GaWaterfall, 0),
            ConsentStateComparison.BuildRow("none", true, ConsentOnlyWaterfall, 2),
            ConsentStateComparison.BuildRow("accepted", true, GaWaterfall, 3),
        };
        var result = ConsentStateComparison.Compare(rows);
        Assert.Equal("none", result.Rows[0].State);
        Assert.Equal("none", result.Summaries[0].State);
    }

    [Fact]
    public void Compare_Summaries_CarryNeutralCounts()
    {
        var rows = new[]
        {
            ConsentStateComparison.BuildRow("none", true, GaWaterfall, 5),
        };
        var summary = Assert.Single(ConsentStateComparison.Compare(rows).Summaries);
        Assert.Equal(1, summary.AnalyticsHitCount);
        Assert.Equal(1, summary.PageViewHitCount);
        Assert.Equal(GcsExpected, summary.GcsValues);
        Assert.Equal(GcdExpected, summary.GcdValues);
        Assert.Equal(0, summary.ConsentPlatformLoadCount);
        Assert.Equal(5, summary.DataLayerEventCount);
    }

    [Fact]
    public void Compare_StatesWithAnalyticsHits_IsTheDataTheSingleProducerConsumes()
    {
        // A rejected-state render that still fires analytics is surfaced as DATA;
        // ConsentModeAnalyzer (the single producer) turns it into the finding.
        var rows = new[]
        {
            ConsentStateComparison.BuildRow("none", true, ConsentOnlyWaterfall, 1),
            ConsentStateComparison.BuildRow("rejected", true, GaWaterfall, 1),
            ConsentStateComparison.BuildRow("accepted", true, GaWaterfall, 2),
        };
        var result = ConsentStateComparison.Compare(rows);
        Assert.Equal(RejectedAccepted, result.StatesWithAnalyticsHits);
    }

    [Fact]
    public void Compare_ConsentPlatformLoadCounted()
    {
        var rows = new[] { ConsentStateComparison.BuildRow("none", true, ConsentOnlyWaterfall, 0) };
        var summary = Assert.Single(ConsentStateComparison.Compare(rows).Summaries);
        Assert.Equal(1, summary.ConsentPlatformLoadCount);
        Assert.Equal(0, summary.AnalyticsHitCount);
    }

    [Fact]
    public void Compare_Empty_ReturnsEmpty()
    {
        var result = ConsentStateComparison.Compare([]);
        Assert.Empty(result.Rows);
        Assert.Empty(result.Summaries);
        Assert.Empty(result.StatesWithAnalyticsHits);
    }

    [Fact]
    public void Compare_AbsentArtifact_BaselinePreserving()
    {
        var row = ConsentStateComparison.BuildRow("none", false, null, 0);
        Assert.Empty(row.Provenance.AnalyticsHits);
        var result = ConsentStateComparison.Compare([row]);
        Assert.Empty(result.StatesWithAnalyticsHits);
    }
}
