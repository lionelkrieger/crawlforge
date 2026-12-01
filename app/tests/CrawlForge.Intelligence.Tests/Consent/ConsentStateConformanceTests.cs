using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Intelligence.MarTech;
using CrawlForge.Intelligence.MarTech.Consent;
using CrawlForge.Intelligence.Tests.MarTech;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 canonical contract conformance (phase-11 YAML contract_tests:
/// "consent-state capture rows (state, banner detected, tag hits before/after
/// consent) + tag-before-consent finding"). Proves the per-state capture rows are
/// assembled from the STORED CDP NetworkWaterfall artifact (D-028 R12) and that the
/// tag-before-consent FINDING is produced solely by the single phase-10
/// <see cref="ConsentModeAnalyzer"/> (D-028 R8, #50 closed) — fed through
/// <see cref="ConsentStateProvenanceReader.ToCapturedRequests"/>. No second consent
/// finding producer exists.
/// </summary>
public sealed class ConsentStateConformanceTests
{
    private static readonly string[] NoneAccepted = ["none", "accepted"];

    private const string ConsentDefaultHtml = """
        <html><head><script>
        gtag('consent', 'default', {ad_storage: 'denied', analytics_storage: 'denied'});
        </script></head><body></body></html>
        """;

    // A none-state waterfall: an analytics pageview fires at wallTime …005, the
    // consent platform loads later at …010 → tags-before-consent.
    private static readonly RenderedNetworkEntry[] NoneStateWaterfall =
    [
        new("https://www.google-analytics.com/g/collect?tid=G-TEST1&en=page_view&gcs=G100",
            "XHR", "GET", 200, null, 0, 0, """{"requestTime":1.0,"wallTime":1700000005}"""),
        new("https://cdn.cookielaw.org/scripttemplates/otSDKStub.js",
            "Script", "GET", 200, null, 0, 0, """{"requestTime":2.0,"wallTime":1700000010}"""),
    ];

    private const string NoneStateWaterfallJson = """
        [
          {"url":"https://www.google-analytics.com/g/collect?tid=G-TEST1&en=page_view&gcs=G100","resourceType":"XHR","method":"GET","statusCode":200,"timingJson":"{\"wallTime\":1700000005}"},
          {"url":"https://cdn.cookielaw.org/scripttemplates/otSDKStub.js","resourceType":"Script","method":"GET","statusCode":200,"timingJson":"{\"wallTime\":1700000010}"}
        ]
        """;

    [Fact]
    public void PerStateCaptureRows_CarryStateBannerAndProvenance()
    {
        var rows = new[]
        {
            ConsentStateComparison.BuildRow("none", bannerDetected: true, NoneStateWaterfallJson, dataLayerEventCount: 2),
            ConsentStateComparison.BuildRow("accepted", bannerDetected: true, NoneStateWaterfallJson, dataLayerEventCount: 3),
        };
        var result = ConsentStateComparison.Compare(rows);

        Assert.Equal("none", result.Rows[0].State);
        Assert.All(result.Rows, r => Assert.True(r.BannerDetected));
        Assert.All(result.Rows, r => Assert.Single(r.Provenance.AnalyticsHits));
        Assert.Equal(NoneAccepted, result.StatesWithAnalyticsHits);
    }

    [Fact]
    public async Task TagBeforeConsentFinding_ProducedBySingleAnalyzer_FromStoredWaterfall()
    {
        // Bridge the stored CDP waterfall onto the analyzer's capture input.
        var captures = ConsentStateProvenanceReader.ToCapturedRequests(NoneStateWaterfall);
        var analyzer = new ConsentModeAnalyzer(new ElementInventoryExtractor());
        var context = AuditContexts.Create(
            html: ConsentDefaultHtml, renderingMode: RenderMode.Always, capturedRequests: captures);

        var result = await analyzer.AnalyzeAsync(context);

        // The finding is the SINGLE producer's ConsentModeMissing key, with the
        // before-consent-load evidence — not a second WP-11-03 producer.
        var finding = Assert.Single(result.Findings, f => f.RuleKey == MarTechRuleKeys.ConsentModeMissing);
        Assert.Contains("before-consent-load", finding.EvidenceJson);
        Assert.Contains("consentPlatformLoadAt", finding.EvidenceJson);
        using var state = JsonDocument.Parse(result.ConsentStateJson!);
        Assert.Equal("tags-before-consent", state.RootElement.GetProperty("sequencingVerdict").GetString());
    }

    [Fact]
    public async Task GcsGcdCorrelated_FromStoredWaterfall_BySingleAnalyzer()
    {
        var captures = ConsentStateProvenanceReader.ToCapturedRequests(NoneStateWaterfall);
        var analyzer = new ConsentModeAnalyzer(new ElementInventoryExtractor());
        var context = AuditContexts.Create(
            html: ConsentDefaultHtml, renderingMode: RenderMode.Always, capturedRequests: captures);

        var result = await analyzer.AnalyzeAsync(context);
        using var state = JsonDocument.Parse(result.ConsentStateJson!);
        var observation = state.RootElement.GetProperty("gcsObservations")[0];
        Assert.Equal("G100", observation.GetProperty("gcs").GetString());
        Assert.Equal("denied", observation.GetProperty("analyticsStorage").GetString());
    }

    [Fact]
    public void ComparisonIsDataOnly_SingleProducerPreserved()
    {
        // The comparison surface exposes neutral rows/summaries only — it has no
        // finding collection. The tag-before-consent finding above comes exclusively
        // from ConsentModeAnalyzer, so WP-11-03 adds no second producer (D-028 R8).
        var result = ConsentStateComparison.Compare([
            ConsentStateComparison.BuildRow("none", true, NoneStateWaterfallJson, 0),
        ]);
        Assert.Single(result.Rows);
        Assert.Single(result.Summaries);
        Assert.Equal(1, result.Summaries[0].AnalyticsHitCount);
        Assert.Equal(1, result.Summaries[0].ConsentPlatformLoadCount);
    }
}
