using System.Text.Json;
using CrawlForge.Audit.Accessibility;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Tests.Performance.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Accessibility;

/// <summary>
/// WP-12-02 accessibility wire conformance (FS-CRAWL-001 §7.10; CAP-D1-100…110,
/// CAP-D1-X01, CAP-C-093/094/X01).
/// </summary>
/// <remarks>
/// The producer is the REAL <see cref="AccessibilityAnalyzer"/> over the real
/// contract DOM; the consumer is the REAL <see cref="FindingEmitter"/> writing
/// through the REAL locked generic repositories into a real migrated SQLite
/// database, read back through the same read surface the REST explorer uses.
/// The only non-product boundary is the SQLite engine itself. Rule-host
/// composition (the <c>AnalyzerRuleAdapter</c> delegate) is WP-12-17's seam;
/// the analyzer is invoked directly here, exactly as that adapter does.
/// </remarks>
public sealed class AccessibilityFindingConformanceTests
{
    private const string ImagesHtml = """
        <html lang="en"><head><title>Images</title></head><body>
        <main><h1>Images</h1>
        <img src="/static/hero.png">
        <img src="/static/decoration.png" alt="">
        </main>
        </body></html>
        """;

    private const string HumanHtml = """
        <html lang="en"><head><title>Report</title></head><body>
        <main><h1>Report</h1><a href="/report">click here</a></main>
        </body></html>
        """;

    private static AccessibilityAnalyzer Host() => new();

    private static AuditRuleHost RuleHost(AccessibilityAnalyzer analyzer) => new(
        [new DelegateRuleAdapter(analyzer)],
        new RuleHostOptions { EnabledCategories = new HashSet<AuditCategory> { AuditCategory.Accessibility } });

    private static async Task<(PerformanceSqliteStack Stack, long AuditId, long ProjectId, long UrlId)> NewStackWithUrlAsync(
        string path = "/pages/images.html")
    {
        var stack = new PerformanceSqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, path);
        return (stack, auditId, projectId, url.Id);
    }

    private static PageAuditContext Context(string html, long auditId, long urlId, AccessibilityAnalyzerOptions? options = null)
    {
        var context = AuditContexts.Create(html: html, renderingMode: RenderMode.None) with
        {
            AuditId = auditId,
            Url = AuditContexts.Url(urlId, auditId, "https://target.test" + "/pages/images.html"),
        };
        return options is null ? context : context;
    }

    /// <summary>
    /// The fixture trap shape (missing-alt): the violation row reaches the real
    /// persisted-finding consumer with the locked category, rule key, severity
    /// and the locator + remediation + machine-detectable evidence the UI-16
    /// surface renders. The empty-alt decorative image produces no row.
    /// </summary>
    [Fact]
    public async Task MissingAltViolation_ReachesTheRealConsumer_WithLocatorAndRemediation()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync();
        var context = AuditContexts.Create(html: ImagesHtml, renderingMode: RenderMode.None) with
        {
            AuditId = auditId,
            Url = AuditContexts.Url(urlId, auditId, "https://target.test/pages/images.html"),
        };

        var drafts = await RuleHost(Host()).AnalyzeAsync(context);
        var imageAlt = Assert.Single(drafts, draft => draft.RuleKey == AccessibilityRuleKeys.ImageAlt);
        Assert.Equal(FindingSeverity.Error, imageAlt.Severity);
        Assert.Equal(AuditCategory.Accessibility, imageAlt.Category);
        Assert.Equal(urlId, imageAlt.UrlId);

        var persisted = await new FindingEmitter(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);
        Assert.Equal(drafts.Count, persisted.Count);

        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["urlId"] = urlId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var row = Assert.Single(page.Items, finding => finding.RuleKey == AccessibilityRuleKeys.ImageAlt);
        Assert.Equal(urlId, row.UrlId);
        Assert.Equal("accessibility", EnumWireNames.ToWireValue(row.Category));
        Assert.Equal("error", EnumWireNames.ToWireValue(row.Severity));

        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        var root = evidence.RootElement;
        Assert.Equal(AccessibilityRuleKeys.ImageAlt, root.GetProperty("ruleKey").GetString());
        Assert.Equal(AccessibilityRuleSet.Version, root.GetProperty("ruleSetVersion").GetString());
        Assert.Equal("images", root.GetProperty("family").GetString());
        Assert.True(root.GetProperty("machineDetectable").GetBoolean());
        Assert.Null(root.GetProperty("humanAssessment").GetString());
        // The locator the UI-16 surface shows, and the remediation it prints.
        Assert.Contains("img", root.GetProperty("locator").GetString() ?? string.Empty);
        Assert.StartsWith("/html", root.GetProperty("xPath").GetString() ?? string.Empty);
        Assert.Contains("<img", root.GetProperty("elementSnippet").GetString() ?? string.Empty);
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("remediation").GetString()));
        // The empty-alt decorative image is treated per the rule set: no row.
        Assert.DoesNotContain(page.Items, finding => finding.EvidenceJson.Contains("decoration.png"));
    }

    /// <summary>
    /// A heuristic signal (generic link text) carries the machine-detectable =
    /// false flag plus human-assessment guidance through the real consumer
    /// (CAP-D1-110).
    /// </summary>
    [Fact]
    public async Task HumanAssessmentSignal_CarriesTheFlagThroughTheRealConsumer()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync("/pages/report.html");
        var context = AuditContexts.Create(html: HumanHtml, renderingMode: RenderMode.None) with
        {
            AuditId = auditId,
            Url = AuditContexts.Url(urlId, auditId, "https://target.test/pages/report.html"),
        };

        var drafts = await RuleHost(Host()).AnalyzeAsync(context);
        await new FindingEmitter(stack.Suppressions, stack.Findings).EmitAsync(auditId, projectId, drafts);

        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var row = Assert.Single(page.Items, finding => finding.RuleKey == AccessibilityRuleKeys.LinkGenericText);
        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        Assert.False(evidence.RootElement.GetProperty("machineDetectable").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(evidence.RootElement.GetProperty("humanAssessment").GetString()));
    }

    /// <summary>
    /// The mobile-friendliness rule set (CAP-C-093/094/X01) reaches the same
    /// consumer: the viewport violation is persisted with the mobile family.
    /// </summary>
    [Fact]
    public async Task MobileRuleSet_ReachesTheRealConsumer()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync("/pages/mobile.html");
        const string html = """
            <html lang="en"><head><title>Mobile</title></head><body>
            <main><h1>Mobile</h1><img src="/a.png" alt="a"></main>
            </body></html>
            """;
        var context = AuditContexts.Create(html: html, renderingMode: RenderMode.None) with
        {
            AuditId = auditId,
            Url = AuditContexts.Url(urlId, auditId, "https://target.test/pages/mobile.html"),
        };

        var drafts = await RuleHost(Host()).AnalyzeAsync(context);
        await new FindingEmitter(stack.Suppressions, stack.Findings).EmitAsync(auditId, projectId, drafts);

        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var viewport = Assert.Single(page.Items, finding => finding.RuleKey == AccessibilityRuleKeys.MobileViewport);
        Assert.Equal(AuditCategory.Accessibility, viewport.Category);
        using var evidence = JsonDocument.Parse(viewport.EvidenceJson);
        Assert.Equal("mobile", evidence.RootElement.GetProperty("family").GetString());
        Assert.True(evidence.RootElement.GetProperty("machineDetectable").GetBoolean());
    }

    /// <summary>
    /// Rule-set toggles change results on re-run (CAP-D1-X01): disabling a rule
    /// removes its row from the persisted consumer; a severity remap changes
    /// the wire severity. Proven with the real emitter + repositories.
    /// </summary>
    [Fact]
    public async Task RuleSetToggles_ChangeResultsOnReRun()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync();
        var context = AuditContexts.Create(html: ImagesHtml, renderingMode: RenderMode.None) with
        {
            AuditId = auditId,
            Url = AuditContexts.Url(urlId, auditId, "https://target.test/pages/images.html"),
        };

        var baselineDrafts = await RuleHost(new AccessibilityAnalyzer()).AnalyzeAsync(context);
        Assert.Contains(baselineDrafts, draft => draft.RuleKey == AccessibilityRuleKeys.ImageAlt);

        // Re-run 1: the rule is disabled by the configuration document.
        const string disabledJson = """
            { "version": "1.1.0", "rules": [ { "key": "accessibility.image-alt", "enabled": false } ] }
            """;
        var disabledOptions = AccessibilityAnalyzerOptions.FromRuleSetConfig(disabledJson);
        var disabledDrafts = await new AccessibilityAnalyzer(disabledOptions).AnalyzeAsync(context);
        Assert.DoesNotContain(disabledDrafts, draft => draft.RuleKey == AccessibilityRuleKeys.ImageAlt);

        // Re-run 2: the rule stays enabled but its severity is remapped.
        const string severityJson = """
            { "version": "1.1.0", "rules": [ { "key": "accessibility.image-alt", "enabled": true, "severity": "notice" } ] }
            """;
        var severityOptions = AccessibilityAnalyzerOptions.FromRuleSetConfig(severityJson);
        var severityDrafts = await new AccessibilityAnalyzer(severityOptions).AnalyzeAsync(context);
        Assert.Equal(
            FindingSeverity.Notice,
            severityDrafts.Single(draft => draft.RuleKey == AccessibilityRuleKeys.ImageAlt).Severity);

        // Persist the remapped run through the real consumer: the wire severity
        // is the remapped value, proving the configuration reached the engine.
        await new FindingEmitter(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, severityDrafts);
        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));
        var row = Assert.Single(page.Items, finding => finding.RuleKey == AccessibilityRuleKeys.ImageAlt);
        Assert.Equal("notice", EnumWireNames.ToWireValue(row.Severity));
    }

    /// <summary>
    /// Test-local reproduction of the composition-root
    /// <c>AnalyzerRuleAdapter</c> delegate (Host/Composition is WP-12-17's
    /// seam): the real <see cref="AuditRuleHost"/> runs over the real analyzer.
    /// </summary>
    private sealed class DelegateRuleAdapter : IAuditRuleAnalyzer
    {
        private readonly AccessibilityAnalyzer _analyzer;

        public DelegateRuleAdapter(AccessibilityAnalyzer analyzer) => _analyzer = analyzer;

        public IReadOnlyList<string> SupportedRuleKeys =>
            AccessibilityRuleSet.Rules.Select(rule => rule.Key).ToArray();

        public Task<IReadOnlyList<FindingDraft>> AnalyzeAsync(
            PageAuditContext context,
            CancellationToken cancellationToken = default) =>
            _analyzer.AnalyzeAsync(context, cancellationToken);
    }
}
