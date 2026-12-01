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
/// Client-side redirect rule (FS-CRAWL-001 §7.19; CAP-B-X05; fixture trap
/// client-side-redirect): script-performed navigations after load are reported
/// as a distinct redirect type with target evidence and timing — from
/// meta-refresh declarations and from the captured CDP network waterfall
/// (the fixture's 300 ms location.replace).
/// </summary>
public sealed class ClientSideRedirectDetectorTests
{
    private const string PageUrl = "https://example.com/pages/js-redirect.html";
    private const string TargetUrl = "https://example.com/pages/js-redirect-target.html";

    private static readonly DateTimeOffset LoadTime = DateTimeOffset.UnixEpoch.AddSeconds(1000);

    private static DomDocument RawDocument(string url = PageUrl) =>
        DomBuilder.Document(url, DomBuilder.Page("Client-side redirect", null, new[]
        {
            DomBuilder.Text("h1", "Redirecting"),
            DomBuilder.Text("script", "setTimeout(function(){ location.replace('/pages/js-redirect-target.html'); }, 300);"),
        }));

    private static ProxyCapturedRequest Document(string url, long afterLoadMs = 0, string method = "GET", string contentType = "text/html; charset=utf-8") =>
        new(url, method, 200, contentType, LoadTime.AddMilliseconds(afterLoadMs));

    private static PageAuditContext Context(
        DomDocument? document = null,
        DomDocument? renderedDocument = null,
        IReadOnlyList<ProxyCapturedRequest>? capturedRequests = null,
        string url = PageUrl) =>
        IndexabilityContextFactory.Context(
            document: document ?? RawDocument(url),
            renderedDocument: renderedDocument,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: url))
        with { CapturedRequests = capturedRequests };

    [Fact]
    public void FixtureWaterfallRedirect_TargetAndTimingReported()
    {
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(capturedRequests: new[]
        {
            Document(PageUrl),
            Document(TargetUrl, afterLoadMs: 300),
        });

        ClientSideRedirectDetection detection = detector.DetectRedirects(context);

        ClientSideRedirectFact fact = Assert.Single(detection.Redirects);
        Assert.Equal(TargetUrl, fact.TargetUrl);
        Assert.Equal("script-navigation", fact.Mechanism);
        Assert.Equal(300, fact.DelayMs);
        Assert.Equal("waterfall", fact.Source);
        Assert.True(fact.ObservedInWaterfall);

        FindingDraft finding = Assert.Single(detector.CreateFindings(context, detection));
        Assert.Equal(FindingRuleKeys.RedirectClientSide, finding.RuleKey);
        Assert.Equal(AuditCategory.Indexability, finding.Category);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(context.Url.Id, finding.UrlId);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(TargetUrl, evidence.RootElement.GetProperty("targetUrl").GetString());
        Assert.Equal(300, evidence.RootElement.GetProperty("delayMs").GetInt64());
        Assert.Equal("client-side", evidence.RootElement.GetProperty("redirectType").GetString());
        // The harness filters client-side redirects on "client" in the message.
        Assert.Contains("client", evidence.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MetaRefresh_DeclaredDelayAndTargetReported()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Refreshing",
            new[] { DomBuilder.Element("meta", new Dictionary<string, string> { ["http-equiv"] = "refresh", ["content"] = "2;url=/pages/late-meta-other.html" }) },
            null));
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(document: document);

        ClientSideRedirectFact fact = Assert.Single(detector.DetectRedirects(context).Redirects);

        Assert.Equal("https://example.com/pages/late-meta-other.html", fact.TargetUrl);
        Assert.Equal("meta-refresh", fact.Mechanism);
        Assert.Equal(2000, fact.DelayMs);
        Assert.Equal("raw", fact.Source);
    }

    [Fact]
    public void MetaRefreshQuotedUrlAndFractionalDelay_Parsed()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Refreshing",
            new[] { DomBuilder.Element("meta", new Dictionary<string, string> { ["http-equiv"] = "REFRESH", ["content"] = "1.5; URL='/target.html'" }) },
            null));
        var detector = new ClientSideRedirectDetector();

        ClientSideRedirectFact fact = Assert.Single(detector.DetectRedirects(Context(document: document)).Redirects);

        Assert.Equal("https://example.com/target.html", fact.TargetUrl);
        Assert.Equal(1500, fact.DelayMs);
    }

    [Fact]
    public void MetaRefreshCorroboratedByWaterfall_OneFindingWithBothSources()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Refreshing",
            new[] { DomBuilder.Element("meta", new Dictionary<string, string> { ["http-equiv"] = "refresh", ["content"] = "0;url=/pages/js-redirect-target.html" }) },
            null));
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(document: document, capturedRequests: new[]
        {
            Document(PageUrl),
            Document(TargetUrl, afterLoadMs: 50),
        });

        ClientSideRedirectDetection detection = detector.DetectRedirects(context);

        ClientSideRedirectFact fact = Assert.Single(detection.Redirects);
        Assert.Equal("meta-refresh", fact.Mechanism);
        Assert.True(fact.ObservedInWaterfall);
        Assert.Single(detector.CreateFindings(context, detection));
    }

    [Fact]
    public void IframeSource_NotReportedAsRedirect()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Host page", null, new[]
        {
            DomBuilder.Element("iframe", new Dictionary<string, string> { ["src"] = "/embedded.html" }),
        }));
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(document: document, capturedRequests: new[]
        {
            Document(PageUrl),
            Document("https://example.com/embedded.html", afterLoadMs: 100),
        });

        Assert.Empty(detector.DetectRedirects(context).Redirects);
    }

    [Fact]
    public void FragmentOnlyNavigation_NotARedirect()
    {
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(capturedRequests: new[]
        {
            Document(PageUrl),
            Document(PageUrl + "#/products", afterLoadMs: 100),
        });

        Assert.Empty(detector.DetectRedirects(context).Redirects);
    }

    [Fact]
    public void PreLoadTraffic_NotReportedAsPostLoadRedirect()
    {
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(capturedRequests: new[]
        {
            Document(TargetUrl, afterLoadMs: -500),
            Document(PageUrl),
        });

        Assert.Empty(detector.DetectRedirects(context).Redirects);
    }

    [Fact]
    public void NonHtmlAndNonGetTraffic_Excluded()
    {
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(capturedRequests: new[]
        {
            Document(PageUrl),
            Document("https://example.com/static/app.js", afterLoadMs: 50, contentType: "application/javascript"),
            Document("https://example.com/api/data", afterLoadMs: 60, method: "POST"),
            Document("https://example.com/static/pixel.png", afterLoadMs: 70, contentType: "image/png"),
        });

        Assert.Empty(detector.DetectRedirects(context).Redirects);
    }

    [Fact]
    public void HealthyPage_NoRedirects()
    {
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(capturedRequests: new[]
        {
            Document(PageUrl),
            Document("https://example.com/static/style.css", afterLoadMs: 20, contentType: "text/css"),
        });

        ClientSideRedirectDetection detection = detector.DetectRedirects(context);

        Assert.Empty(detection.Redirects);
        Assert.Empty(detector.CreateFindings(context, detection));
    }

    [Fact]
    public void MetaRefreshBareReload_NoTarget()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Reloading",
            new[] { DomBuilder.Element("meta", new Dictionary<string, string> { ["http-equiv"] = "refresh", ["content"] = "5" }) },
            null));
        var detector = new ClientSideRedirectDetector();

        Assert.Empty(detector.DetectRedirects(Context(document: document)).Redirects);
    }

    [Fact]
    public void MetaRefreshToSameDocument_NoRedirect()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Reloading",
            new[] { DomBuilder.Element("meta", new Dictionary<string, string> { ["http-equiv"] = "refresh", ["content"] = "0;url=/pages/js-redirect.html" }) },
            null));
        var detector = new ClientSideRedirectDetector();

        Assert.Empty(detector.DetectRedirects(Context(document: document)).Redirects);
    }

    [Fact]
    public void MultipleTargets_OneFindingPerTarget_DeterministicOrder()
    {
        var detector = new ClientSideRedirectDetector();
        PageAuditContext context = Context(capturedRequests: new[]
        {
            Document(PageUrl),
            Document("https://example.com/b.html", afterLoadMs: 300),
            Document("https://example.com/a.html", afterLoadMs: 600),
        });

        ClientSideRedirectDetection first = detector.DetectRedirects(context);
        ClientSideRedirectDetection second = detector.DetectRedirects(context);

        Assert.Equal(2, first.Redirects.Count);
        Assert.Equal("https://example.com/a.html", first.Redirects[0].TargetUrl);
        Assert.Equal("https://example.com/b.html", first.Redirects[1].TargetUrl);
        Assert.Equal(first.Redirects, second.Redirects);
        Assert.Equal(2, detector.CreateFindings(context, first).Count);
    }

    [Fact]
    public void NullWaterfall_MetaRefreshStillDetected()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Refreshing",
            new[] { DomBuilder.Element("meta", new Dictionary<string, string> { ["http-equiv"] = "refresh", ["content"] = "0;url=/target.html" }) },
            null));
        var detector = new ClientSideRedirectDetector();

        Assert.Single(detector.DetectRedirects(Context(document: document, capturedRequests: null)).Redirects);
    }
}
