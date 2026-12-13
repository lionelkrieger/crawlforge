using System.Text.Json;
using CrawlForge.Audit.Accessibility;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Accessibility;

/// <summary>
/// Engine-completion rules (WP-12-02): accessible names, the mobile-friendliness
/// rule set (CAP-C-093/094/X01), the machine-detectable vs human-assessment
/// distinction (CAP-D1-110), and colour contrast from rendered computed styles
/// (CAP-D1-103).
/// </summary>
public sealed class AccessibilityRuleCompletionTests
{
    private static readonly JsonSerializerOptions EvidenceOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static async Task<IReadOnlyList<FindingDraft>> Analyze(
        string html,
        AccessibilityAnalyzerOptions? options = null,
        RenderMode mode = RenderMode.None,
        string? renderedHtml = null)
    {
        var analyzer = new AccessibilityAnalyzer(options);
        return await analyzer.AnalyzeAsync(
            AuditContexts.Create(html: html, renderedHtml: renderedHtml, renderingMode: mode));
    }

    private static AccessibilityEvidence EvidenceOf(FindingDraft finding) =>
        JsonSerializer.Deserialize<AccessibilityEvidence>(finding.EvidenceJson, EvidenceOptions)!;

    // ── Accessible names (CAP-D1-107) ──────────────────────────────────────

    [Fact]
    public async Task AccessibleName_EmptyButton_EmitsError()
    {
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1><button></button></main></body></html>
            """);
        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.AccessibleName);
        Assert.Equal(FindingSeverity.Error, finding.Severity);
        Assert.Contains("button", finding.EvidenceJson);
    }

    [Fact]
    public async Task AccessibleName_LabelledButtonAndRolePass()
    {
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1>
            <button>Save</button>
            <button type="submit" value="Send">
            <div role="button" aria-label="Close">×</div>
            <div role="button" title="Menu">☰</div>
            </main></body></html>
            """);
        Assert.DoesNotContain(findings, finding => finding.RuleKey == AccessibilityRuleKeys.AccessibleName);
    }

    [Fact]
    public async Task AccessibleName_InteractiveRoleWithoutName_EmitsError()
    {
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1><div role="button"></div></main></body></html>
            """);
        Assert.Contains(findings, finding => finding.RuleKey == AccessibilityRuleKeys.AccessibleName);
    }

    [Fact]
    public async Task AccessibleName_DoesNotDuplicateFormLabelOrLinkPurpose()
    {
        // An unlabelled text input is the form-label rule's finding, not a
        // second accessible-name row; an empty anchor is link-purpose's.
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1>
            <input type="text" name="q"><a href="/x"></a>
            </main></body></html>
            """);
        Assert.DoesNotContain(findings, finding => finding.RuleKey == AccessibilityRuleKeys.AccessibleName);
        Assert.Contains(findings, finding => finding.RuleKey == AccessibilityRuleKeys.FormLabel);
        Assert.Contains(findings, finding => finding.RuleKey == AccessibilityRuleKeys.LinkPurpose);
    }

    // ── Mobile-friendliness rule set (CAP-C-093/094/X01) ───────────────────

    [Fact]
    public async Task Mobile_MissingViewportMeta_EmitsWarning()
    {
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1></main></body></html>
            """);
        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.MobileViewport);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.True(EvidenceOf(finding).MachineDetectable);
    }

    [Fact]
    public async Task Mobile_DeviceWidthViewportPasses()
    {
        var findings = await Analyze("""
            <html lang="en"><head><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body><main><h1>T</h1></main></body></html>
            """);
        Assert.DoesNotContain(findings, finding => finding.RuleKey == AccessibilityRuleKeys.MobileViewport);
    }

    [Fact]
    public async Task Mobile_FixedWidthViewport_EmitsWarningListingProblems()
    {
        var findings = await Analyze("""
            <html lang="en"><head><meta name="viewport" content="width=1200, user-scalable=no"></head>
            <body><main><h1>T</h1></main></body></html>
            """);
        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.MobileViewport);
        Assert.Contains("device-width", finding.EvidenceJson);
        Assert.Contains("user-scalable", finding.EvidenceJson);
    }

    [Fact]
    public async Task Mobile_NoResponsiveSignal_EmitsHumanAssessmentNotice()
    {
        var findings = await Analyze("""
            <html lang="en"><head><meta name="viewport" content="width=device-width"></head>
            <body><main><h1>T</h1></main></body></html>
            """);
        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.MobileResponsive);
        var evidence = EvidenceOf(finding);
        Assert.Equal(FindingSeverity.Notice, finding.Severity);
        Assert.False(evidence.MachineDetectable);
        Assert.False(string.IsNullOrWhiteSpace(evidence.HumanAssessment));
    }

    [Fact]
    public async Task Mobile_MediaQueryOrResponsiveImagePasses()
    {
        var withMediaQuery = await Analyze("""
            <html lang="en"><head><meta name="viewport" content="width=device-width">
            <style>@media (max-width: 600px) { main { display: block } }</style></head>
            <body><main><h1>T</h1></main></body></html>
            """);
        Assert.DoesNotContain(withMediaQuery, finding => finding.RuleKey == AccessibilityRuleKeys.MobileResponsive);

        var withSrcset = await Analyze("""
            <html lang="en"><head><meta name="viewport" content="width=device-width"></head>
            <body><main><h1>T</h1><img src="/a.png" srcset="/a.png 1x, /a2.png 2x" alt="a"></main></body></html>
            """);
        Assert.DoesNotContain(withSrcset, finding => finding.RuleKey == AccessibilityRuleKeys.MobileResponsive);
    }

    [Fact]
    public async Task Mobile_SmallDeclaredFont_EmitsWarning()
    {
        var findings = await Analyze("""
            <html lang="en"><head><meta name="viewport" content="width=device-width">
            <style>body { font-size: 10px; }</style></head>
            <body><main><h1>T</h1></main></body></html>
            """);
        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.MobileFont);
        Assert.Contains("10", finding.EvidenceJson);
        Assert.True(EvidenceOf(finding).MachineDetectable);
    }

    [Fact]
    public async Task Mobile_GeometryChecksRequireRendering()
    {
        const string html = """
            <html lang="en"><head><meta name="viewport" content="width=device-width"></head>
            <body><main><h1>T</h1>
            <a href="/x" width="20" height="20">small</a>
            <div width="800">wide</div>
            </main></body></html>
            """;

        var withoutRendering = await Analyze(html);
        // §7.10: a render-dependent check emits a requires-rendering NOTICE under
        // its own rule key; only that notice may exist, never a violation row.
        Assert.DoesNotContain(withoutRendering, finding => finding.RuleKey == AccessibilityRuleKeys.MobileTapTarget
            && !EvidenceOf(finding).RequiresRendering);
        Assert.DoesNotContain(withoutRendering, finding => finding.RuleKey == AccessibilityRuleKeys.MobileContentFit
            && !EvidenceOf(finding).RequiresRendering);
        // The two render-dependent checks are flagged with notices instead.
        Assert.Contains(withoutRendering, finding => finding.RuleKey == AccessibilityRuleKeys.MobileTapTarget
            && finding.EvidenceJson.Contains("requiresRendering"));
        Assert.Contains(withoutRendering, finding => finding.RuleKey == AccessibilityRuleKeys.MobileContentFit
            && finding.EvidenceJson.Contains("requiresRendering"));

        var withRendering = await Analyze(html, mode: RenderMode.Always, renderedHtml: html);
        var tap = Assert.Single(withRendering, finding => finding.RuleKey == AccessibilityRuleKeys.MobileTapTarget);
        Assert.Contains("20", tap.EvidenceJson);
        var fit = Assert.Single(withRendering, finding => finding.RuleKey == AccessibilityRuleKeys.MobileContentFit);
        Assert.Contains("800", fit.EvidenceJson);
    }

    // ── Machine-detectable vs human assessment (CAP-D1-110) ────────────────

    [Fact]
    public async Task Evidence_DistinguishesMachineDetectableFromHumanAssessment()
    {
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1>
            <img src="/hero.png">
            <a href="/report">click here</a>
            </main></body></html>
            """);

        var imageAlt = findings.Single(finding => finding.RuleKey == AccessibilityRuleKeys.ImageAlt);
        var imageEvidence = EvidenceOf(imageAlt);
        Assert.True(imageEvidence.MachineDetectable);
        Assert.Null(imageEvidence.HumanAssessment);

        var generic = findings.Single(finding => finding.RuleKey == AccessibilityRuleKeys.LinkGenericText);
        var genericEvidence = EvidenceOf(generic);
        Assert.False(genericEvidence.MachineDetectable);
        Assert.False(string.IsNullOrWhiteSpace(genericEvidence.HumanAssessment));
    }

    [Fact]
    public async Task Evidence_CarriesRemediationLocatorAndRuleSetVersion()
    {
        var findings = await Analyze("""
            <html lang="en"><body><main><h1>T</h1><img src="/hero.png"></main></body></html>
            """);
        var evidence = EvidenceOf(findings.Single(finding => finding.RuleKey == AccessibilityRuleKeys.ImageAlt));

        Assert.Equal(AccessibilityRuleSet.Version, evidence.RuleSetVersion);
        Assert.Equal(AccessibilityRuleSet.Families.Images, evidence.Family);
        Assert.Contains("img", evidence.Locator);
        Assert.StartsWith("/html", evidence.XPath);
        Assert.Contains("<img", evidence.ElementSnippet);
        Assert.False(string.IsNullOrWhiteSpace(evidence.Remediation));
    }

    // ── Colour contrast from rendered styles (CAP-D1-103) ──────────────────

    [Fact]
    public async Task Contrast_UsesRenderedComputedStyles_WhenSupplied()
    {
        const string html = """
            <html lang="en"><body><main><h1>T</h1>
            <p>dull text</p>
            </main></body></html>
            """;

        // The host wiring supplies the rendered computed style (low contrast).
        var options = new AccessibilityAnalyzerOptions
        {
            RenderedStyles = new RenderedStyleSnapshot(
                "https://target.test/",
                "rendered-computed-style",
                new Dictionary<string, RenderedStyleSample>(StringComparer.Ordinal)
                {
                    ["html > body:nth-of-type(1) > main:nth-of-type(1) > p:nth-of-type(1)"] =
                        new("rgb(119, 119, 119)", "rgb(255, 255, 255)", 16.0, Bold: false),
                })
        };

        var analyzer = new AccessibilityAnalyzer(options);
        var findings = await analyzer.AnalyzeAsync(AuditContexts.Create(
            html: html,
            renderedHtml: html,
            renderingMode: RenderMode.Always));

        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.ColorContrast);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Contains("\"styleSource\":\"computed\"", finding.EvidenceJson);
    }

    [Fact]
    public async Task Contrast_GoodRenderedComputedStyle_ProducesNoSignal()
    {
        const string html = """
            <html lang="en"><body><main><h1>T</h1>
            <p>clear text</p>
            </main></body></html>
            """;

        var options = new AccessibilityAnalyzerOptions
        {
            RenderedStyles = new RenderedStyleSnapshot(
                "https://target.test/",
                "rendered-computed-style",
                new Dictionary<string, RenderedStyleSample>(StringComparer.Ordinal)
                {
                    ["html > body:nth-of-type(1) > main:nth-of-type(1) > p:nth-of-type(1)"] =
                        new("rgb(0, 0, 0)", "rgb(255, 255, 255)", 16.0, Bold: false),
                })
        };

        var analyzer = new AccessibilityAnalyzer(options);
        var findings = await analyzer.AnalyzeAsync(AuditContexts.Create(
            html: html,
            renderedHtml: html,
            renderingMode: RenderMode.Always));

        Assert.DoesNotContain(findings, finding => finding.RuleKey == AccessibilityRuleKeys.ColorContrast);
    }

    [Fact]
    public async Task Contrast_RenderedTreeWithoutSnapshot_UsesRenderedDeclarations()
    {
        const string html = """
            <html lang="en"><body><main><h1>T</h1>
            <p style="color:#777777;background-color:#ffffff">faint text</p>
            </main></body></html>
            """;
        var findings = await Analyze(html, mode: RenderMode.Always, renderedHtml: html);
        var finding = Assert.Single(findings, finding => finding.RuleKey == AccessibilityRuleKeys.ColorContrast);
        Assert.Contains("\"styleSource\":\"stylesheet\"", finding.EvidenceJson);
    }

    [Fact]
    public async Task Contrast_SnapshotForAnotherPage_IsIgnored()
    {
        const string html = """
            <html lang="en"><body><main><h1>T</h1>
            <p style="color:#777777;background-color:#ffffff">faint text</p>
            </main></body></html>
            """;

        var options = new AccessibilityAnalyzerOptions
        {
            RenderedStyles = new RenderedStyleSnapshot(
                "https://other.test/",
                "rendered-computed-style",
                new Dictionary<string, RenderedStyleSample>(StringComparer.Ordinal)
                {
                    ["html > body:nth-of-type(1) > main:nth-of-type(1) > p:nth-of-type(1)"] =
                        new("rgb(0, 0, 0)", "rgb(255, 255, 255)", 16.0, Bold: false),
                })
        };

        var analyzer = new AccessibilityAnalyzer(options);
        var findings = await analyzer.AnalyzeAsync(AuditContexts.Create(
            html: html,
            renderedHtml: html,
            renderingMode: RenderMode.Always));

        // The foreign snapshot is ignored; the rendered declaration still fires.
        Assert.Contains(findings, finding => finding.RuleKey == AccessibilityRuleKeys.ColorContrast
            && finding.EvidenceJson.Contains("stylesheet"));
    }
}
