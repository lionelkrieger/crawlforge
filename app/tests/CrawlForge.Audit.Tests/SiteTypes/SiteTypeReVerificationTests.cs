using System.Text.Json;
using CrawlForge.Audit.Indexability;
using CrawlForge.Audit.Indexability.SiteTypes;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Scoping;
using CrawlForge.Audit.Tests.Indexability.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Canonicalization;
using Xunit;

namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// D-028 R9 RE-VERIFICATION (not rebuild): the phase-10 single producers for
/// rendered soft-404 (Soft404Detector pipeline step), service-worker notices
/// (ResponseRenderedComparer) and cookieless-session canonicalization
/// (UrlCanonicalizer + CanonicalizationFindingFactory) remain the sole owners
/// of their keys. These tests exercise the REAL producers over the fixture
/// shapes and assert the WP-11-01 site-type family never duplicates them.
/// </summary>
public sealed class SiteTypeReVerificationTests
{
    private const string SpaUnknownRouteUrl = SiteTypeFixturePages.BaseUrl + "/spa/does-not-exist";
    private const string SwAppUrl = SiteTypeFixturePages.BaseUrl + "/sw-app/";

    private static readonly AngleSharpDomParser Parser = new();

    /// <summary>The production composition (Soft404DedupTests pattern): the
    /// pipeline's dedicated detector step is the SOLE soft-404 emitter.</summary>
    private static AuditPipeline CreateProductionPipeline() =>
        new(
            Parser,
            new ElementInventoryExtractor(),
            new ContentScopeResolver(),
            new AuditRuleHost([]),
            indexability: new IndexabilityAnalyzer(new Soft404Detector()),
            soft404Detector: new Soft404Detector());

    private static PageAuditContext SpaContext() =>
        IndexabilityContextFactory.Context(
            document: Parser.Parse(SiteTypeFixturePages.SpaShellHtml, SpaUnknownRouteUrl),
            renderedDocument: Parser.Parse(SiteTypeFixturePages.SpaUnknownRouteRenderedHtml, SpaUnknownRouteUrl),
            fetch: IndexabilityContextFactory.Fetch(url: SpaUnknownRouteUrl, body: SiteTypeFixturePages.SpaShellHtml),
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: SpaUnknownRouteUrl));

    // ── Rendered soft-404 (criterion #53 trap soft-404-client-route) ─────────

    [Fact]
    public async Task SpaShellUnknownRoute_RealDetector_ClassifiesFromRenderedDocument()
    {
        var detector = new Soft404Detector();

        Soft404Verdict verdict = await detector.DetectAsync(SpaContext());

        Assert.True(verdict.IsSoft404);
        Assert.True(verdict.Confidence >= 0.9);
        using JsonDocument evidence = JsonDocument.Parse(verdict.EvidenceJson);
        Assert.Equal("rendered-client-route", evidence.RootElement.GetProperty("reason").GetString());
        Assert.Equal("rendered", evidence.RootElement.GetProperty("source").GetString());
        Assert.Equal("Page not found", evidence.RootElement.GetProperty("title").GetString());
        Assert.Equal("Fixture SPA", evidence.RootElement.GetProperty("rawTitle").GetString());
    }

    [Fact]
    public async Task SpaShellUnknownRoute_ProductionPipeline_EmitsExactlyOneSoft404()
    {
        AuditPipeline pipeline = CreateProductionPipeline();

        PageAuditResult result = await pipeline.RunAsync(SpaContext());

        FindingDraft soft404 = Assert.Single(result.Findings, f => f.RuleKey == IndexabilityRuleKeys.Soft404);
        Assert.Equal(FindingSeverity.Warning, soft404.Severity);
        Assert.Equal(AuditCategory.Indexability, soft404.Category);
    }

    [Fact]
    public async Task SpaShellUnknownRoute_SiteTypeFamily_NeverDuplicatesSoft404()
    {
        var family = new SiteTypeRuleAnalyzer();

        IReadOnlyList<FindingDraft> findings = await family.AnalyzeAsync(SpaContext());

        Assert.DoesNotContain(findings, f => f.RuleKey == IndexabilityRuleKeys.Soft404);
        Assert.DoesNotContain(findings, f => f.RuleKey == PipelineDiagnostics.Soft404RuleKey);
    }

    // ── Service-worker notice (criterion #53 trap service-worker) ────────────

    [Fact]
    public async Task ServiceWorkerApp_RealComparer_EmitsSingleInformationalNotice()
    {
        DomDocument document = Parser.Parse(SiteTypeFixturePages.ServiceWorkerAppHtml, SwAppUrl);
        PageAuditContext context = IndexabilityContextFactory.Context(
            document: document,
            renderedDocument: document,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: SwAppUrl));
        var comparer = new ResponseRenderedComparer();

        ResponseRenderedComparison comparison = await comparer.CompareAsync(context);

        FindingDraft notice = Assert.Single(comparison.Findings, f => f.RuleKey == FindingRuleKeys.RenderServiceWorkerRegistered);
        Assert.Equal(FindingSeverity.Notice, notice.Severity);
        Assert.Equal(AuditCategory.Indexability, notice.Category);
        using JsonDocument evidence = JsonDocument.Parse(notice.EvidenceJson);
        Assert.True(evidence.RootElement.GetProperty("registered").GetBoolean());
        Assert.True(evidence.RootElement.GetProperty("bypassed").GetBoolean());
        Assert.Equal("/sw-app/sw.js", evidence.RootElement.GetProperty("scriptUrl").GetString());
    }

    [Fact]
    public async Task ServiceWorkerApp_SiteTypeFamily_NeverDuplicatesTheNotice()
    {
        DomDocument document = Parser.Parse(SiteTypeFixturePages.ServiceWorkerAppHtml, SwAppUrl);
        PageAuditContext context = IndexabilityContextFactory.Context(
            document: document,
            renderedDocument: document,
            url: IndexabilityContextFactory.UrlRecord(canonicalUrl: SwAppUrl));
        var family = new SiteTypeRuleAnalyzer();

        IReadOnlyList<FindingDraft> findings = await family.AnalyzeAsync(context);

        Assert.DoesNotContain(findings, f => f.RuleKey == FindingRuleKeys.RenderServiceWorkerRegistered);
    }

    // ── Cookieless-session canonicalization (criterion #53 trap) ─────────────

    [Fact]
    public void CookielessSessionUrl_RealCanonicalizer_StripsSegmentAndReports()
    {
        var canonicalizer = new UrlCanonicalizer();

        UrlCanonicalizer.CanonicalizationOutcome outcome =
            canonicalizer.CanonicalizeDetailed(SiteTypeFixturePages.CookielessSessionUrl);

        Assert.Equal(SiteTypeFixturePages.SessionPageUrl, outcome.CanonicalUrl);
        Assert.Single(outcome.RemovedSessionSegments);
        Assert.Equal("(S(abc123xyz))", outcome.RemovedSessionSegments[0]);

        FindingDraft? finding = CanonicalizationFindingFactory.CreateSessionSegmentFinding(1, outcome);
        Assert.NotNull(finding);
        Assert.Equal(FindingRuleKeys.CanonicalizationSessionSegmentRemoved, finding.RuleKey);
        Assert.Equal(FindingSeverity.Notice, finding.Severity);
        using JsonDocument evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(SiteTypeFixturePages.CookielessSessionUrl, evidence.RootElement.GetProperty("originalUrl").GetString());
        Assert.Equal(SiteTypeFixturePages.SessionPageUrl, evidence.RootElement.GetProperty("canonicalUrl").GetString());
    }

    [Fact]
    public void HealthyUrl_NoSessionSegmentFinding()
    {
        var canonicalizer = new UrlCanonicalizer();

        UrlCanonicalizer.CanonicalizationOutcome outcome =
            canonicalizer.CanonicalizeDetailed(SiteTypeFixturePages.SessionPageUrl);

        Assert.Empty(outcome.RemovedSessionSegments);
        Assert.Null(CanonicalizationFindingFactory.CreateSessionSegmentFinding(1, outcome));
    }

    [Fact]
    public void CookielessSessionUrl_CanonicalizationIsIdempotent()
    {
        var canonicalizer = new UrlCanonicalizer();

        string once = canonicalizer.Canonicalize(SiteTypeFixturePages.CookielessSessionUrl);
        string twice = canonicalizer.Canonicalize(once);

        Assert.Equal(once, twice);
        Assert.Equal(SiteTypeFixturePages.SessionPageUrl, once);
    }
}
