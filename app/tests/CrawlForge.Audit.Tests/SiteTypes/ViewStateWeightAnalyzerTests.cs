using System.Text.Json;
using CrawlForge.Audit.Indexability.SiteTypes;
using CrawlForge.Audit.Tests.Indexability.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// ViewState weight rule (FS-CRAWL-001 §7.19; CAP-C-X05; fixture trap
/// large-viewstate): __VIEWSTATE + __EVENTVALIDATION measured per page and
/// reported above the configurable threshold (default 100 KB). The fixture's
/// 152000-character base64 payload decodes to 114000 bytes — above 102400.
/// </summary>
public sealed class ViewStateWeightAnalyzerTests
{
    private const string LargeUrl = "https://example.com/pages/viewstate-large.aspx";
    private const string PostbackUrl = "https://example.com/pages/postback.aspx";

    private static DomNode Hidden(string name, string value) =>
        DomBuilder.Element("input", new Dictionary<string, string>
        {
            ["type"] = "hidden",
            ["name"] = name,
            ["id"] = name,
            ["value"] = value,
        });

    /// <summary>Fixture /pages/viewstate-large.aspx (pages.mjs:188-192): 'QUJD' x 38000.</summary>
    private static DomDocument LargeViewStateDocument() =>
        DomBuilder.Document(LargeUrl, DomBuilder.Page("Large ViewState", null, new[]
        {
            DomBuilder.Element("form", new Dictionary<string, string> { ["method"] = "post" },
                Hidden("__VIEWSTATE", string.Concat(Enumerable.Repeat("QUJD", 38000)))),
        }));

    /// <summary>Fixture /pages/postback.aspx hidden fields (pages.mjs:124-125): small payloads.</summary>
    private static DomDocument SmallViewStateDocument() =>
        DomBuilder.Document(PostbackUrl, DomBuilder.Page("ASP.NET postback navigation", null, new[]
        {
            DomBuilder.Element("form", new Dictionary<string, string> { ["method"] = "post" },
                Hidden("__VIEWSTATE", string.Concat(Enumerable.Repeat("dDw", 300))),
                Hidden("__EVENTVALIDATION", string.Concat(Enumerable.Repeat("ZXY", 50)))),
        }));

    private static PageAuditContext Context(
        DomDocument? document = null,
        DomDocument? renderedDocument = null,
        string url = LargeUrl) =>
        IndexabilityContextFactory.Context(
            document: document,
            renderedDocument: renderedDocument,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: url));

    [Fact]
    public void FixtureLargeViewState_DecodedWeightAboveThreshold_Reported()
    {
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(document: LargeViewStateDocument());

        ViewStateMeasurement? measurement = analyzer.Measure(context);

        Assert.NotNull(measurement);
        Assert.Equal(152000, measurement.ViewStateEncodedLength);
        Assert.Equal(114000, measurement.ViewStateBytes);
        Assert.Equal(114000, measurement.TotalBytes);
        Assert.True(measurement.DecodedFromBase64);
        Assert.Equal("raw", measurement.Source);

        FindingDraft? finding = analyzer.CreateFinding(context, measurement);
        Assert.NotNull(finding);
        Assert.Equal(FindingRuleKeys.PerformanceViewstateWeight, finding.RuleKey);
        Assert.Equal(AuditCategory.Performance, finding.Category);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(context.Url.Id, finding.UrlId);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(114000, evidence.RootElement.GetProperty("totalBytes").GetInt64());
        Assert.Equal(102400, evidence.RootElement.GetProperty("thresholdBytes").GetInt64());
        Assert.Contains("viewstate", evidence.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FixturePostbackPageSmallViewState_MeasuredButNotReported()
    {
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(document: SmallViewStateDocument(), url: PostbackUrl);

        ViewStateMeasurement? measurement = analyzer.Measure(context);

        Assert.NotNull(measurement);
        // 'dDw' x 300 = 900 valid base64 chars -> 675 bytes; 'ZXY' x 50 = 150
        // chars is not valid base64 (length % 4 != 0) -> encoded-length fallback.
        Assert.Equal(675, measurement.ViewStateBytes);
        Assert.Equal(150, measurement.EventValidationBytes);
        Assert.Equal(825, measurement.TotalBytes);
        Assert.False(measurement.DecodedFromBase64);
        Assert.Null(analyzer.CreateFinding(context, measurement));
    }

    [Fact]
    public void ConfigurableThreshold_LowersAndRaisesReporting()
    {
        PageAuditContext small = Context(document: SmallViewStateDocument(), url: PostbackUrl);
        PageAuditContext large = Context(document: LargeViewStateDocument());

        var low = new ViewStateWeightAnalyzer(new SiteTypeOptions { ViewStateThresholdBytes = 500 });
        Assert.NotNull(low.CreateFinding(small, low.Measure(small)));

        var high = new ViewStateWeightAnalyzer(new SiteTypeOptions { ViewStateThresholdBytes = 200_000 });
        Assert.Null(high.CreateFinding(large, high.Measure(large)));
    }

    [Fact]
    public void EventValidationAlone_CountedTowardThreshold()
    {
        DomDocument document = DomBuilder.Document(LargeUrl, DomBuilder.Page("Page", null, new[]
        {
            Hidden("__EVENTVALIDATION", string.Concat(Enumerable.Repeat("QUJD", 38000))),
        }));
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(document: document);

        ViewStateMeasurement? measurement = analyzer.Measure(context);

        Assert.NotNull(measurement);
        Assert.Equal(0, measurement.ViewStateBytes);
        Assert.Equal(114000, measurement.EventValidationBytes);
        Assert.NotNull(analyzer.CreateFinding(context, measurement));
    }

    [Fact]
    public void NonHiddenInputs_NotMeasured()
    {
        DomDocument document = DomBuilder.Document(LargeUrl, DomBuilder.Page("Page", null, new[]
        {
            DomBuilder.Element("input", new Dictionary<string, string>
            {
                ["type"] = "text",
                ["name"] = "__VIEWSTATE",
                ["value"] = string.Concat(Enumerable.Repeat("QUJD", 38000)),
            }),
        }));
        var analyzer = new ViewStateWeightAnalyzer();

        Assert.Null(analyzer.Measure(Context(document: document)));
    }

    [Fact]
    public void RenderedDocumentFallback_WhenNoRawDocument()
    {
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(renderedDocument: LargeViewStateDocument());

        ViewStateMeasurement? measurement = analyzer.Measure(context);

        Assert.NotNull(measurement);
        Assert.Equal("rendered", measurement.Source);
        Assert.NotNull(analyzer.CreateFinding(context, measurement));
    }

    [Fact]
    public void RawDocumentPreferred_WhenBothCapturesExist()
    {
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(
            document: SmallViewStateDocument(),
            renderedDocument: LargeViewStateDocument(),
            url: PostbackUrl);

        ViewStateMeasurement? measurement = analyzer.Measure(context);

        Assert.NotNull(measurement);
        Assert.Equal("raw", measurement.Source);
        Assert.Equal(825, measurement.TotalBytes);
    }

    [Fact]
    public void NoViewStateInputs_NoMeasurement_NoFinding()
    {
        DomDocument document = DomBuilder.Document(LargeUrl, DomBuilder.Page("Plain page", null, new[]
        {
            DomBuilder.Text("p", "No forms here."),
        }));
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(document: document);

        Assert.Null(analyzer.Measure(context));
        Assert.Null(analyzer.CreateFinding(context, null));
    }

    [Fact]
    public void InvalidBase64_FallsBackToEncodedLength()
    {
        DomDocument document = DomBuilder.Document(LargeUrl, DomBuilder.Page("Page", null, new[]
        {
            Hidden("__VIEWSTATE", "not-base64!!!"),
        }));
        var analyzer = new ViewStateWeightAnalyzer(new SiteTypeOptions { ViewStateThresholdBytes = 5 });
        PageAuditContext context = Context(document: document);

        ViewStateMeasurement? measurement = analyzer.Measure(context);

        Assert.NotNull(measurement);
        Assert.Equal(13, measurement.ViewStateBytes);
        Assert.False(measurement.DecodedFromBase64);
        Assert.NotNull(analyzer.CreateFinding(context, measurement));
    }

    [Fact]
    public void RepeatedRuns_AreDeterministic()
    {
        var analyzer = new ViewStateWeightAnalyzer();
        PageAuditContext context = Context(document: LargeViewStateDocument());

        ViewStateMeasurement? first = analyzer.Measure(context);
        ViewStateMeasurement? second = analyzer.Measure(context);

        Assert.Equal(first, second);
        Assert.Equal(
            analyzer.CreateFinding(context, first)!.EvidenceJson,
            analyzer.CreateFinding(context, second)!.EvidenceJson);
    }

    [Fact]
    public void InvalidOptions_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ViewStateWeightAnalyzer(new SiteTypeOptions { ViewStateThresholdBytes = -1 }));
    }
}
