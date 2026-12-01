using CrawlForge.Audit.Indexability.SiteTypes;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Tests.Indexability.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using Xunit;

namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// Site-type rule family composition (FS-CRAWL-001 §7.19; WP-11-01): the four
/// locked WP-11-A1 rule keys, single-producer boundaries (D-028 R9 — never
/// soft-404 / service-worker / cookieless keys), and rule-host compatibility
/// for the WP-11-05 registration seam.
/// </summary>
public sealed class SiteTypeRuleAnalyzerTests
{
    private const string PageUrl = "https://example.com/pages/combined.aspx";
    private const string RedirectTarget = "https://example.com/pages/js-redirect-target.html";

    private static readonly DateTimeOffset LoadTime = DateTimeOffset.UnixEpoch.AddSeconds(1000);

    private static DomDocument CombinedDocument() =>
        DomBuilder.Document(PageUrl, DomBuilder.Page("Combined site-type page", null, new DomNode[]
        {
            DomBuilder.Element("nav", null,
                DomBuilder.Anchor("#/products", "Products"),
                DomBuilder.Anchor("#!/about", "About")),
            DomBuilder.Element("form", new Dictionary<string, string> { ["method"] = "post" },
                DomBuilder.Element("input", new Dictionary<string, string>
                {
                    ["type"] = "hidden",
                    ["name"] = "__VIEWSTATE",
                    ["value"] = string.Concat(Enumerable.Repeat("QUJD", 38000)),
                }),
                DomBuilder.Anchor("javascript:__doPostBack('ctl00$lnkProducts','')", "Products (postback)")),
        }));

    private static PageAuditContext Context(
        DomDocument? document = null,
        DomDocument? renderedDocument = null,
        IReadOnlyList<ProxyCapturedRequest>? capturedRequests = null,
        string url = PageUrl) =>
        IndexabilityContextFactory.Context(
            document: document,
            renderedDocument: renderedDocument,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: url))
        with { CapturedRequests = capturedRequests };

    [Fact]
    public void SupportedRuleKeys_ExactlyTheFourLockedKeys()
    {
        var analyzer = new SiteTypeRuleAnalyzer();

        Assert.Equal(
            new[]
            {
                FindingRuleKeys.SpaHashRoute,
                FindingRuleKeys.RedirectClientSide,
                FindingRuleKeys.NavigationPostback,
                FindingRuleKeys.PerformanceViewstateWeight,
            },
            analyzer.SupportedRuleKeys);
    }

    [Fact]
    public async Task CombinedContext_AllFourRulesFire()
    {
        var analyzer = new SiteTypeRuleAnalyzer();
        PageAuditContext context = Context(
            document: CombinedDocument(),
            capturedRequests: new[]
            {
                new ProxyCapturedRequest(PageUrl, "GET", 200, "text/html", LoadTime),
                new ProxyCapturedRequest(RedirectTarget, "GET", 200, "text/html", LoadTime.AddMilliseconds(300)),
            });

        IReadOnlyList<FindingDraft> findings = await analyzer.AnalyzeAsync(context);

        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.SpaHashRoute);
        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.RedirectClientSide);
        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.NavigationPostback);
        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.PerformanceViewstateWeight);
        Assert.All(findings, f => Assert.Equal(context.Url.Id, f.UrlId));
    }

    [Fact]
    public async Task SpaShellAndServiceWorkerContext_NeverEmitsReVerificationKeys()
    {
        // D-028 R9 single-producer boundaries: rendered soft-404 belongs to the
        // phase-10 Soft404Detector pipeline step; the service-worker notice to
        // ResponseRenderedComparer. This family must not duplicate them.
        DomDocument raw = DomBuilder.Document(PageUrl, DomBuilder.Page("Fixture SPA", null, new DomNode[]
        {
            DomBuilder.Text("div", "Loading application shell."),
            DomBuilder.Text("script", "navigator.serviceWorker.register('/sw-app/sw.js');"),
        }));
        DomDocument rendered = DomBuilder.Document(PageUrl, DomBuilder.Page("Page not found", null, new[]
        {
            DomBuilder.Text("h1", "Page not found"),
        }));
        var analyzer = new SiteTypeRuleAnalyzer();

        IReadOnlyList<FindingDraft> findings = await analyzer.AnalyzeAsync(
            Context(document: raw, renderedDocument: rendered));

        Assert.DoesNotContain(findings, f => f.RuleKey.Contains("soft-404", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(findings, f => f.RuleKey.Contains("service-worker", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(findings, f => f.RuleKey.Contains("session-segment", StringComparison.OrdinalIgnoreCase));
        Assert.All(findings, f => Assert.Contains(f.RuleKey, analyzer.SupportedRuleKeys));
    }

    [Fact]
    public async Task HealthyPage_NoFindings()
    {
        DomDocument document = DomBuilder.Document(PageUrl, DomBuilder.Page("Healthy page", null, new[]
        {
            DomBuilder.Text("p", "Browse our full range of products with detailed descriptions and reviews."),
            DomBuilder.Anchor("/other-page", "Other page"),
        }));
        var analyzer = new SiteTypeRuleAnalyzer();

        IReadOnlyList<FindingDraft> findings = await analyzer.AnalyzeAsync(Context(document: document));

        Assert.Empty(findings);
    }

    [Fact]
    public async Task RuleHostComposition_RunsTheFamilyWithoutRegistration()
    {
        // The exact host composition WP-11-05 will register: the family as one
        // IAuditRuleAnalyzer in the AuditRuleHost adapter list.
        var analyzer = new SiteTypeRuleAnalyzer();
        var host = new AuditRuleHost([analyzer]);

        Assert.Equal(analyzer.SupportedRuleKeys, host.SupportedRuleKeys);

        IReadOnlyList<FindingDraft> findings = await host.AnalyzeAsync(Context(document: CombinedDocument()));

        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.SpaHashRoute);
        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.NavigationPostback);
        Assert.Contains(findings, f => f.RuleKey == FindingRuleKeys.PerformanceViewstateWeight);
        Assert.DoesNotContain(findings, f => f.RuleKey == PipelineDiagnostics.AnalyzerFailureRuleKey);
    }

    [Fact]
    public async Task DetectionAccessors_ExposeReusableFactsForWiring()
    {
        var analyzer = new SiteTypeRuleAnalyzer();
        PageAuditContext context = Context(
            document: CombinedDocument(),
            capturedRequests: new[]
            {
                new ProxyCapturedRequest(PageUrl, "GET", 200, "text/html", LoadTime),
                new ProxyCapturedRequest(RedirectTarget, "GET", 200, "text/html", LoadTime.AddMilliseconds(300)),
            });

        Assert.Equal(2, analyzer.DetectHashRoutes(context).Routes.Count);
        Assert.Equal(RedirectTarget, Assert.Single(analyzer.DetectClientSideRedirects(context).Redirects).TargetUrl);
        PostbackDetection postbacks = analyzer.DetectPostbacks(context);
        Assert.Single(postbacks.Controls);
        Assert.Single(postbacks.InventoryRows);
        Assert.NotNull(analyzer.MeasureViewState(context));
    }

    [Fact]
    public async Task NullContext_Throws()
    {
        var analyzer = new SiteTypeRuleAnalyzer();
        await Assert.ThrowsAsync<ArgumentNullException>(() => analyzer.AnalyzeAsync(null!));
    }

    [Fact]
    public async Task PreCancelledToken_Throws()
    {
        var analyzer = new SiteTypeRuleAnalyzer();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => analyzer.AnalyzeAsync(Context(document: CombinedDocument()), cts.Token));
    }

    [Fact]
    public async Task RepeatedRuns_AreDeterministic()
    {
        var analyzer = new SiteTypeRuleAnalyzer();
        PageAuditContext context = Context(document: CombinedDocument());

        IReadOnlyList<FindingDraft> first = await analyzer.AnalyzeAsync(context);
        IReadOnlyList<FindingDraft> second = await analyzer.AnalyzeAsync(context);

        Assert.Equal(first.Select(f => f.EvidenceJson), second.Select(f => f.EvidenceJson));
        Assert.Equal(first.Select(f => f.RuleKey), second.Select(f => f.RuleKey));
    }
}
