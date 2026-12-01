using System.Text.Json;
using CrawlForge.Audit.Indexability.SiteTypes;
using CrawlForge.Audit.Tests.Indexability.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// Hash-routing rule (FS-CRAWL-001 §7.19; CAP-A-X16; fixture trap hash-route):
/// #/ and #!/ routing is ALWAYS reported with a hash-route-mode suggestion;
/// plain in-page anchors never fire the rule. Detection is a pure function of
/// the stored raw/rendered documents.
/// </summary>
public sealed class HashRouteDetectorTests
{
    private const string HashAppUrl = "https://example.com/hash-app/";

    /// <summary>Fixture /hash-app/ shape (pages.mjs): #/products + #!/about anchors.</summary>
    private static DomDocument HashAppDocument(string url = HashAppUrl) =>
        DomBuilder.Document(url, DomBuilder.Page("Hash-routed app", null, new[]
        {
            DomBuilder.Element("nav", null,
                DomBuilder.Anchor("#/products", "Products"),
                DomBuilder.Anchor("#!/about", "About")),
        }));

    private static PageAuditContext Context(
        DomDocument? document = null,
        DomDocument? renderedDocument = null,
        string? scopeRulesJson = null,
        string url = HashAppUrl) =>
        IndexabilityContextFactory.Context(
            document: document,
            renderedDocument: renderedDocument,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: url),
            configuration: IndexabilityContextFactory.Configuration() with { ScopeRulesJson = scopeRulesJson });

    [Fact]
    public void FixtureHashApp_BothRoutesDetectedAsDistinct()
    {
        var detector = new HashRouteDetector();

        HashRouteDetection detection = detector.DetectRoutes(Context(document: HashAppDocument()));

        Assert.Equal(2, detection.Routes.Count);
        Assert.Contains(detection.Routes, r => r.Fragment == "#/products" && r.Url == HashAppUrl + "#/products");
        Assert.Contains(detection.Routes, r => r.Fragment == "#!/about" && r.Url == HashAppUrl + "#!/about");
        Assert.All(detection.Routes, r => Assert.Equal("raw", r.Source));
        Assert.Contains(detection.Routes, r => r.AnchorText == "Products");
        Assert.Contains(detection.Routes, r => r.AnchorText == "About");
    }

    [Fact]
    public void FixtureHashApp_AlwaysReported_ModeOffSuggestsEnabling()
    {
        var detector = new HashRouteDetector();
        PageAuditContext context = Context(document: HashAppDocument());

        FindingDraft? finding = detector.CreateFinding(context, detector.DetectRoutes(context));

        Assert.NotNull(finding);
        Assert.Equal(FindingRuleKeys.SpaHashRoute, finding.RuleKey);
        Assert.Equal(AuditCategory.Indexability, finding.Category);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(context.Url.Id, finding.UrlId);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(2, evidence.RootElement.GetProperty("routeCount").GetInt32());
        Assert.False(evidence.RootElement.GetProperty("hashRouteModeEnabled").GetBoolean());
        Assert.Equal("enable-hash-route-mode", evidence.RootElement.GetProperty("suggestion").GetString());
        Assert.Contains("hash", evidence.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ModeOn_StillReported_NoEnableSuggestion()
    {
        var detector = new HashRouteDetector();
        PageAuditContext context = Context(
            document: HashAppDocument(),
            scopeRulesJson: "{\"hashRouteMode\":true}");

        FindingDraft? finding = detector.CreateFinding(context, detector.DetectRoutes(context));

        Assert.NotNull(finding);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.True(evidence.RootElement.GetProperty("hashRouteModeEnabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, evidence.RootElement.GetProperty("suggestion").ValueKind);
    }

    [Fact]
    public void PlainInPageAnchors_NotHashRouting()
    {
        DomDocument document = DomBuilder.Document(HashAppUrl, DomBuilder.Page("Page", null, new[]
        {
            DomBuilder.Anchor("#section", "Section"),
            DomBuilder.Anchor("#top", "Top"),
            DomBuilder.Anchor("/other-page", "Other"),
        }));
        var detector = new HashRouteDetector();
        PageAuditContext context = Context(document: document);

        HashRouteDetection detection = detector.DetectRoutes(context);

        Assert.Empty(detection.Routes);
        Assert.Null(detector.CreateFinding(context, detection));
    }

    [Fact]
    public void RenderedOnlyRoutes_DetectedWithRenderedSource()
    {
        DomDocument raw = DomBuilder.Document(HashAppUrl, DomBuilder.Page("Hash app", null, null));
        var detector = new HashRouteDetector();

        HashRouteDetection detection = detector.DetectRoutes(
            Context(document: raw, renderedDocument: HashAppDocument()));

        Assert.Equal(2, detection.Routes.Count);
        Assert.All(detection.Routes, r => Assert.Equal("rendered", r.Source));
    }

    [Fact]
    public void RouteInBothCaptures_SourceBoth_AndDeduped()
    {
        var detector = new HashRouteDetector();

        HashRouteDetection detection = detector.DetectRoutes(
            Context(document: HashAppDocument(), renderedDocument: HashAppDocument()));

        Assert.Equal(2, detection.Routes.Count);
        Assert.All(detection.Routes, r => Assert.Equal("both", r.Source));
    }

    [Fact]
    public void AbsoluteReferenceWithHashRouteFragment_ResolvedAgainstPage()
    {
        DomDocument document = DomBuilder.Document(HashAppUrl, DomBuilder.Page("Hash app", null, new[]
        {
            DomBuilder.Anchor(HashAppUrl + "#/products", "Products"),
            DomBuilder.Anchor("#/products", "Products again"),
        }));
        var detector = new HashRouteDetector();

        HashRouteDetection detection = detector.DetectRoutes(Context(document: document));

        Assert.Single(detection.Routes);
        Assert.Equal(HashAppUrl + "#/products", detection.Routes[0].Url);
    }

    [Fact]
    public void EvidenceBounded_TruncationFlagged()
    {
        var detector = new HashRouteDetector(new SiteTypeOptions { MaxEvidenceEntries = 1 });
        PageAuditContext context = Context(document: HashAppDocument());

        FindingDraft? finding = detector.CreateFinding(context, detector.DetectRoutes(context));

        Assert.NotNull(finding);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(2, evidence.RootElement.GetProperty("routeCount").GetInt32());
        Assert.True(evidence.RootElement.GetProperty("routesTruncated").GetBoolean());
        Assert.Single(evidence.RootElement.GetProperty("routes").EnumerateArray());
    }

    [Fact]
    public void NoDocuments_NoDetection_NoThrow()
    {
        var detector = new HashRouteDetector();
        PageAuditContext context = Context();

        HashRouteDetection detection = detector.DetectRoutes(context);

        Assert.Empty(detection.Routes);
        Assert.Null(detector.CreateFinding(context, detection));
    }

    [Fact]
    public void RepeatedRuns_AreDeterministic()
    {
        var detector = new HashRouteDetector();
        PageAuditContext context = Context(document: HashAppDocument(), renderedDocument: HashAppDocument());

        HashRouteDetection first = detector.DetectRoutes(context);
        HashRouteDetection second = detector.DetectRoutes(context);

        Assert.Equal(first.Routes, second.Routes);
        Assert.Equal(
            detector.CreateFinding(context, first)!.EvidenceJson,
            detector.CreateFinding(context, second)!.EvidenceJson);
    }

    [Fact]
    public void InvalidOptions_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HashRouteDetector(new SiteTypeOptions { MaxEvidenceEntries = 0 }));
    }
}
