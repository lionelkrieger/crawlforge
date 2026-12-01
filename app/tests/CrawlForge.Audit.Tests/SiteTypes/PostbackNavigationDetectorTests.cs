using System.Text.Json;
using CrawlForge.Audit.Indexability.SiteTypes;
using CrawlForge.Audit.Tests.Indexability.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// Postback navigation rule (FS-CRAWL-001 §7.19/§5.5; CAP-A-X15; fixture trap
/// postback-links): __doPostBack / WebForm_DoPostBackWithOptions controls are
/// recorded as uncrawlable navigation with control identifiers and inventoried
/// in the locked NavigationInventoryRow shape — never followed.
/// </summary>
public sealed class PostbackNavigationDetectorTests
{
    private const string PostbackUrl = "https://example.com/pages/postback.aspx";

    /// <summary>Fixture /pages/postback.aspx anchor shape (pages.mjs:127-128).</summary>
    private static DomDocument PostbackDocument(string url = PostbackUrl) =>
        DomBuilder.Document(url, DomBuilder.Page("ASP.NET postback navigation", null, new[]
        {
            DomBuilder.Element("form", new Dictionary<string, string> { ["method"] = "post", ["action"] = "/pages/postback.aspx" },
                DomBuilder.Anchor("javascript:__doPostBack('ctl00$lnkProducts','')", "Products (postback)"),
                DomBuilder.Anchor("javascript:WebForm_DoPostBackWithOptions(new WebForm_PostBackOptions('ctl00$lnkAbout', '', true, '', '', false, true))", "About (postback)"),
                DomBuilder.Anchor("/(S(abc123xyz))/pages/session.aspx", "Session page")),
        }));

    private static PageAuditContext Context(
        DomDocument? document = null,
        DomDocument? renderedDocument = null,
        string url = PostbackUrl) =>
        IndexabilityContextFactory.Context(
            document: document,
            renderedDocument: renderedDocument,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: url));

    [Fact]
    public void FixturePostbackLinks_BothDetectedWithControlIds()
    {
        var detector = new PostbackNavigationDetector();

        PostbackDetection detection = detector.DetectPostbacks(Context(document: PostbackDocument()));

        Assert.Equal(2, detection.Controls.Count);
        PostbackControlFact products = Assert.Single(detection.Controls, c => c.ControlId == "ctl00$lnkProducts");
        Assert.Equal("__doPostBack", products.Mechanism);
        Assert.Equal("Products (postback)", products.AnchorText);
        Assert.Equal("raw", products.Source);
        PostbackControlFact about = Assert.Single(detection.Controls, c => c.ControlId == "ctl00$lnkAbout");
        Assert.Equal("WebForm_DoPostBackWithOptions", about.Mechanism);
        Assert.Equal("About (postback)", about.AnchorText);
    }

    [Fact]
    public void FixturePostbackLinks_ReportedAsUncrawlableNavigation()
    {
        var detector = new PostbackNavigationDetector();
        PageAuditContext context = Context(document: PostbackDocument());

        FindingDraft? finding = detector.CreateFinding(context, detector.DetectPostbacks(context));

        Assert.NotNull(finding);
        Assert.Equal(FindingRuleKeys.NavigationPostback, finding.RuleKey);
        Assert.Equal(AuditCategory.Linking, finding.Category);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(context.Url.Id, finding.UrlId);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(2, evidence.RootElement.GetProperty("controlCount").GetInt32());
        Assert.Equal(PostbackUrl, evidence.RootElement.GetProperty("pageUrl").GetString());
        Assert.Equal("/pages/*.aspx", evidence.RootElement.GetProperty("urlPattern").GetString());
        string message = evidence.RootElement.GetProperty("message").GetString()!;
        Assert.Contains("postback", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("uncrawlable", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InventoryRows_LockedShape_CamelCaseRoundTrip()
    {
        var detector = new PostbackNavigationDetector();
        PageAuditContext context = Context(document: PostbackDocument());

        PostbackDetection detection = detector.DetectPostbacks(context);

        Assert.Equal(2, detection.InventoryRows.Count);
        Assert.All(detection.InventoryRows, row =>
        {
            Assert.Equal("postback", row.Reason);
            Assert.Equal(PostbackUrl, row.Page);
        });
        Assert.Contains(detection.InventoryRows, r => r.Control == "Products (postback)");
        Assert.Contains(detection.InventoryRows, r => r.Control == "About (postback)");

        // Contract-shape conformance: the producer payload deserializes through
        // the LOCKED read shape (audits.getNavigationInventory reads camelCase
        // arrays of NavigationInventoryRow directly).
        string json = PostbackNavigationDetector.ToInventoryJson(detection.InventoryRows);
        Assert.Contains("\"control\"", json, StringComparison.Ordinal);
        Assert.Contains("\"reason\"", json, StringComparison.Ordinal);
        Assert.Contains("\"page\"", json, StringComparison.Ordinal);
        NavigationInventoryRow[]? read = JsonSerializer.Deserialize<NavigationInventoryRow[]>(
            json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(read);
        Assert.Equal(detection.InventoryRows, read);
    }

    [Fact]
    public void NonPostbackJavascriptHref_NotReported()
    {
        DomDocument document = DomBuilder.Document(PostbackUrl, DomBuilder.Page("Page", null, new[]
        {
            DomBuilder.Anchor("javascript:void(0)", "Click me"),
            DomBuilder.Anchor("javascript:alert('hi')", "Alert"),
        }));
        var detector = new PostbackNavigationDetector();

        Assert.Empty(detector.DetectPostbacks(Context(document: document)).Controls);
    }

    [Fact]
    public void OnclickPostbackTrigger_Detected()
    {
        DomDocument document = DomBuilder.Document(PostbackUrl, DomBuilder.Page("Page", null, new[]
        {
            DomBuilder.Element("button", new Dictionary<string, string>
            {
                ["onclick"] = "__doPostBack('ctl00$btnRefresh','')",
            }, DomBuilder.Text("span", "Refresh")),
        }));
        var detector = new PostbackNavigationDetector();

        PostbackControlFact fact = Assert.Single(detector.DetectPostbacks(Context(document: document)).Controls);

        Assert.Equal("ctl00$btnRefresh", fact.ControlId);
        Assert.Equal("__doPostBack", fact.Mechanism);
    }

    [Fact]
    public void ControlInBothCaptures_DedupedWithSourceBoth()
    {
        var detector = new PostbackNavigationDetector();

        PostbackDetection detection = detector.DetectPostbacks(
            Context(document: PostbackDocument(), renderedDocument: PostbackDocument()));

        Assert.Equal(2, detection.Controls.Count);
        Assert.All(detection.Controls, c => Assert.Equal("both", c.Source));
        Assert.Equal(2, detection.InventoryRows.Count);
    }

    [Fact]
    public void RenderedOnlyControl_Detected()
    {
        DomDocument raw = DomBuilder.Document(PostbackUrl, DomBuilder.Page("Page", null, null));
        var detector = new PostbackNavigationDetector();

        PostbackDetection detection = detector.DetectPostbacks(
            Context(document: raw, renderedDocument: PostbackDocument()));

        Assert.Equal(2, detection.Controls.Count);
        Assert.All(detection.Controls, c => Assert.Equal("rendered", c.Source));
    }

    [Fact]
    public void MissingControlId_FallsBackToTextThenTrigger()
    {
        DomDocument document = DomBuilder.Document(PostbackUrl, DomBuilder.Page("Page", null, new[]
        {
            DomBuilder.Anchor("javascript:__doPostBack()", "Mystery control"),
        }));
        var detector = new PostbackNavigationDetector();

        PostbackDetection detection = detector.DetectPostbacks(Context(document: document));

        PostbackControlFact fact = Assert.Single(detection.Controls);
        Assert.Null(fact.ControlId);
        Assert.Equal("Mystery control", Assert.Single(detection.InventoryRows).Control);
    }

    [Fact]
    public void EvidenceBounded_TruncationFlagged_InventoryComplete()
    {
        var detector = new PostbackNavigationDetector(new SiteTypeOptions { MaxEvidenceEntries = 1 });
        PageAuditContext context = Context(document: PostbackDocument());

        PostbackDetection detection = detector.DetectPostbacks(context);
        FindingDraft? finding = detector.CreateFinding(context, detection);

        Assert.NotNull(finding);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(2, evidence.RootElement.GetProperty("controlCount").GetInt32());
        Assert.True(evidence.RootElement.GetProperty("controlsTruncated").GetBoolean());
        Assert.Single(evidence.RootElement.GetProperty("controls").EnumerateArray());
        // The inventory itself stays complete for UI-12/13.
        Assert.Equal(2, detection.InventoryRows.Count);
    }

    [Fact]
    public void NoDocuments_NoDetection_NoThrow()
    {
        var detector = new PostbackNavigationDetector();
        PageAuditContext context = Context();

        PostbackDetection detection = detector.DetectPostbacks(context);

        Assert.Empty(detection.Controls);
        Assert.Empty(detection.InventoryRows);
        Assert.Null(detector.CreateFinding(context, detection));
    }

    [Fact]
    public void RepeatedRuns_AreDeterministic()
    {
        var detector = new PostbackNavigationDetector();
        PageAuditContext context = Context(document: PostbackDocument(), renderedDocument: PostbackDocument());

        PostbackDetection first = detector.DetectPostbacks(context);
        PostbackDetection second = detector.DetectPostbacks(context);

        Assert.Equal(first.Controls, second.Controls);
        Assert.Equal(first.InventoryRows, second.InventoryRows);
        Assert.Equal(
            detector.CreateFinding(context, first)!.EvidenceJson,
            detector.CreateFinding(context, second)!.EvidenceJson);
    }
}
