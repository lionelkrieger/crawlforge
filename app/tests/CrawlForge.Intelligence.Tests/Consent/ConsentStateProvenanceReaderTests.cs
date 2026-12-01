using CrawlForge.Contracts.Crawl;
using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 Item C — consent provenance read from the STORED CDP NetworkWaterfall
/// artifact (D-028 R12), reusing the locked classifiers, plus the bridge onto the
/// single ConsentModeAnalyzer's proxy-capture input. Baseline-preserving on
/// absent/malformed artifacts; conservative timestamps when CDP timing is absent.
/// </summary>
public sealed class ConsentStateProvenanceReaderTests
{
    private static readonly string[] GcsExpected = ["G100", "G111"];
    private static readonly string[] GcdExpected = ["13l3l3l3l1"];

    private const string GaHit =
        "https://www.google-analytics.com/g/collect?v=2&tid=G-ABC&en=page_view&gcs=G100&gcd=13l3l3l3l1";

    private static RenderedNetworkEntry Entry(string url, string? timing = null, string type = "XHR") =>
        new(url, type, "GET", 200, null, 0, 0, timing);

    [Fact]
    public void Read_AnalyticsHit_ExtractsGcsGcdAndPageView()
    {
        var provenance = ConsentStateProvenanceReader.Read([Entry(GaHit)]);
        var hit = Assert.Single(provenance.AnalyticsHits);
        Assert.Equal("G100", hit.Gcs);
        Assert.Equal("13l3l3l3l1", hit.Gcd);
        Assert.True(hit.IsPageView);
    }

    [Fact]
    public void Read_ConsentPlatformLoad_DetectedByCatalogue()
    {
        var provenance = ConsentStateProvenanceReader.Read([Entry("https://consent.cookiebot.com/uc.js", type: "Script")]);
        var load = Assert.Single(provenance.ConsentPlatformLoads);
        Assert.Equal("cookiebot", load.Vendor);
        Assert.Empty(provenance.AnalyticsHits);
    }

    [Fact]
    public void Read_NonAnalyticsUrl_NoHits()
    {
        var provenance = ConsentStateProvenanceReader.Read([Entry("https://fixture.test/page.html", type: "Document")]);
        Assert.Empty(provenance.AnalyticsHits);
        Assert.Empty(provenance.ConsentPlatformLoads);
    }

    [Fact]
    public void Read_Empty_ReturnsEmpty()
    {
        var provenance = ConsentStateProvenanceReader.Read([]);
        Assert.Empty(provenance.AnalyticsHits);
        Assert.Empty(provenance.ConsentPlatformLoads);
    }

    [Fact]
    public void GcsGcdValues_AreDistinct()
    {
        var provenance = ConsentStateProvenanceReader.Read([
            Entry(GaHit),
            Entry("https://www.google-analytics.com/g/collect?en=page_view&gcs=G111&gcd=13l3l3l3l1"),
            Entry("https://www.google-analytics.com/g/collect?en=scroll&gcs=G100"),
        ]);
        Assert.Equal(GcsExpected, provenance.GcsValues);
        Assert.Equal(GcdExpected, provenance.GcdValues);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{not json")]
    [InlineData("{}")]
    public void DeserializeArtifact_AbsentOrMalformed_ReturnsEmpty(string? json) =>
        Assert.Empty(ConsentStateProvenanceReader.DeserializeArtifact(json));

    [Fact]
    public void DeserializeArtifact_CamelCaseArray_ReadsEntries()
    {
        var entries = ConsentStateProvenanceReader.DeserializeArtifact("""
            [{"url":"https://www.google-analytics.com/g/collect?gcs=G100","resourceType":"XHR","method":"GET","statusCode":200}]
            """);
        var entry = Assert.Single(entries);
        Assert.Equal("https://www.google-analytics.com/g/collect?gcs=G100", entry.Url);
        Assert.Equal("XHR", entry.ResourceType);
    }

    [Fact]
    public void ReadArtifact_DeserializesAndReadsInOneStep()
    {
        var provenance = ConsentStateProvenanceReader.ReadArtifact("""
            [{"url":"https://www.google-analytics.com/g/collect?en=page_view&gcs=G111","resourceType":"XHR","method":"GET","statusCode":200}]
            """);
        var hit = Assert.Single(provenance.AnalyticsHits);
        Assert.Equal("G111", hit.Gcs);
    }

    [Fact]
    public void ToCapturedRequests_MapsFields_AndWallTime()
    {
        var requests = ConsentStateProvenanceReader.ToCapturedRequests([
            Entry(GaHit, timing: """{"requestTime":1.0,"wallTime":1700000000.5}"""),
        ]);
        var request = Assert.Single(requests);
        Assert.Equal(GaHit, request.Url);
        Assert.Equal("GET", request.Method);
        Assert.Equal(200, request.StatusCode);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1700000000500), request.CapturedAt);
    }

    [Fact]
    public void ToCapturedRequests_AbsentTiming_ConservativeMinValue()
    {
        var requests = ConsentStateProvenanceReader.ToCapturedRequests([Entry(GaHit)]);
        Assert.Equal(DateTimeOffset.MinValue, Assert.Single(requests).CapturedAt);
    }

    [Fact]
    public void ToCapturedRequests_MalformedTiming_ConservativeMinValue()
    {
        var requests = ConsentStateProvenanceReader.ToCapturedRequests([Entry(GaHit, timing: "{bad")]);
        Assert.Equal(DateTimeOffset.MinValue, Assert.Single(requests).CapturedAt);
    }

    [Fact]
    public void ToCapturedRequests_PreservesOrder_SkipsEmptyUrl()
    {
        var requests = ConsentStateProvenanceReader.ToCapturedRequests([
            Entry("https://fixture.test/a"),
            Entry(""),
            Entry("https://fixture.test/b"),
        ]);
        Assert.Equal(2, requests.Count);
        Assert.Equal("https://fixture.test/a", requests[0].Url);
        Assert.Equal("https://fixture.test/b", requests[1].Url);
    }
}
