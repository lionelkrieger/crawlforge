using CrawlForge.Audit.Performance;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Tests.Performance.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Performance;

/// <summary>
/// Performance analysis pipeline tests (FS-CRAWL-001 §7.11): the live code path
/// that composes the lab probe, CWV analyzer, coverage analyzer, budget
/// evaluator and resource-waterfall analyzer into one invoked unit with one
/// measurement per page, plus the <see cref="IAuditRuleAnalyzer"/> adapter.
/// </summary>
public sealed class PerformanceAnalysisPipelineTests
{
    private const string PageHtml = """
        <html lang="en"><head>
          <title>Performance fixture</title>
          <link rel="stylesheet" href="/site.css">
        </head><body>
          <main><h1 style="font-size:28px">Title</h1><p style="font-size:10px">body</p></main>
          <script src="/app.js"></script>
        </body></html>
        """;

    [Fact]
    public async Task AnalyzeAsync_GoodSample_ProducesVitalsCoverageCompositionAndMetrics()
    {
        var probe = new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample());
        var pipeline = new PerformanceAnalysisPipeline(probe: probe);
        var context = PerformanceContexts.Create(
            html: PageHtml,
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch(bodyBytes: 2048, ttfbMs: 87),
            capturedRequests:
            [
                PerformanceContexts.Captured("https://target.test/", "text/html"),
                PerformanceContexts.Captured("https://target.test/app.js", "application/javascript"),
            ]);

        var analysis = await pipeline.AnalyzeAsync(context);

        // Lab vitals row: LCP/INP/CLS measured, TTFB from the fetch.
        Assert.Equal(1200, analysis.Vitals.LcpMilliseconds);
        Assert.Equal(0.02, analysis.Vitals.Cls);
        Assert.Equal(80, analysis.Vitals.InpMilliseconds);
        Assert.Equal(87, analysis.Vitals.TtfbMilliseconds);

        // Band findings for the three lab vitals.
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.Lcp);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.Cls);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.Inp);
        Assert.All(analysis.Findings, finding => Assert.Equal(AuditCategory.Performance, finding.Category));

        // Coverage measurements. FS-CRAWL-001 §7.11 emits unused-code findings
        // only for LARGE unused payloads; GoodSample's 1500-byte script/stylesheet
        // payload is below the 100 KB minimum, so no unused-code finding is
        // expected here (the large-payload case is covered by the test below).
        Assert.Equal(700, analysis.Coverage.UsedBytes);
        Assert.Equal(1500, analysis.Coverage.TotalBytes);
        Assert.DoesNotContain(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.UnusedCode);

        // Composition: probe values win over the DOM-derived facts.
        Assert.Equal(120, analysis.Composition.DomNodes);
        Assert.Equal(4096, analysis.Composition.ImageBytes);
        Assert.Equal(11.5, analysis.Composition.SmallestFontSizePx);

        // Metrics: one row per key, URL dimension, all families present.
        Assert.DoesNotContain(analysis.Metrics, metric => string.IsNullOrEmpty(metric.MetricKey));
        Assert.Equal(
            analysis.Metrics.Count,
            analysis.Metrics.Select(metric => metric.MetricKey).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.Lcp && metric.Value == 1200);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.Ttfb && metric.Value == 87);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.Fcp && metric.Value == 600);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.Tbt);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.CoverageUnusedPercent);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.DomNodes);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.RequestCount && metric.Value == 2);
        Assert.Contains(analysis.Metrics, metric => metric.MetricKey == PerformanceMetricKeys.TotalBytes && metric.Value == 2048);
        Assert.All(analysis.Metrics, metric =>
            Assert.Contains("\"urlId\":" + context.Url.Id, metric.DimensionsJson));

        // One shared measurement for the whole family.
        Assert.Equal(1, probe.CallCount);
        Assert.Equal("https://target.test/", Assert.Single(probe.RequestedUrls));
    }

    [Fact]
    public async Task AnalyzeAsync_LargeUnusedPayload_EmitsUnusedCodeFinding()
    {
        var probe = new FakeLabVitalsProbe(FakeLabVitalsProbe.LargeUnusedSample());
        var pipeline = new PerformanceAnalysisPipeline(probe: probe);
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var analysis = await pipeline.AnalyzeAsync(context);

        // FS-CRAWL-001 §7.11: "large unused payloads emit findings". The sample
        // carries 300 KB of script/stylesheet with 285 KB unused (95%).
        var finding = Assert.Single(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.UnusedCode);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Contains("app.js", finding.EvidenceJson);
        Assert.Equal(285 * 1024, analysis.Coverage.TotalBytes - analysis.Coverage.UsedBytes);
    }

    [Fact]
    public async Task AnalyzeAsync_BudgetExceeded_EmitsBudgetFinding()
    {
        var pipeline = new PerformanceAnalysisPipeline(probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.PoorSample()));
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var analysis = await pipeline.AnalyzeAsync(
            context, new PerformanceBudget(MaxLcpMilliseconds: 2500, MaxCls: 0.1, MaxInpMilliseconds: 200));

        Assert.Equal(3, analysis.Findings.Count(finding => finding.RuleKey == PerformanceRuleKeys.BudgetExceeded));
        Assert.Contains(analysis.Findings, finding =>
            finding.RuleKey == PerformanceRuleKeys.BudgetExceeded
            && finding.EvidenceJson.Contains(PerformanceMetricKeys.Lcp));
    }

    [Fact]
    public async Task AnalyzeAsync_BudgetWithinLimits_EmitsNoBudgetFinding()
    {
        var pipeline = new PerformanceAnalysisPipeline(probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample()));
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var analysis = await pipeline.AnalyzeAsync(context, new PerformanceBudget(MaxLcpMilliseconds: 4000));

        Assert.DoesNotContain(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.BudgetExceeded);
    }

    [Fact]
    public async Task AnalyzeAsync_RenderingOff_EmitsRequiresRenderingNotice_AndSkipsProbe()
    {
        var probe = new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample());
        var pipeline = new PerformanceAnalysisPipeline(probe: probe);
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.None);

        var analysis = await pipeline.AnalyzeAsync(context);

        Assert.Null(analysis.Vitals.LcpMilliseconds);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.RequiresRendering);
        Assert.Equal(0, probe.CallCount);
    }

    [Fact]
    public async Task AnalyzeAsync_NoProbe_EmitsProbeUnavailableNotice()
    {
        var pipeline = new PerformanceAnalysisPipeline();
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var analysis = await pipeline.AnalyzeAsync(context);

        Assert.Null(analysis.Vitals.LcpMilliseconds);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.ProbeUnavailable);
    }

    [Fact]
    public async Task AnalyzeAsync_ProbeFailure_EmitsNotice_AndStillAnalyzesWaterfall()
    {
        var probe = new FakeLabVitalsProbe(new LabProbeException(LabProbeFailureKind.BrowserUnavailable, "no browser"));
        var pipeline = new PerformanceAnalysisPipeline(probe: probe);
        var context = PerformanceContexts.Create(
            html: PageHtml,
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch());

        var analysis = await pipeline.AnalyzeAsync(context);

        Assert.Null(analysis.Vitals.LcpMilliseconds);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.ProbeUnavailable);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.RenderBlocking);
    }

    [Fact]
    public async Task AnalyzeAsync_CategoryDisabled_ProducesNothing_AndSkipsProbe()
    {
        var probe = new FakeLabVitalsProbe(FakeLabVitalsProbe.GoodSample());
        var pipeline = new PerformanceAnalysisPipeline(
            new PerformanceAnalyzerOptions { Enabled = false }, probe);
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var analysis = await pipeline.AnalyzeAsync(context);

        Assert.Null(analysis.Vitals.LcpMilliseconds);
        Assert.Empty(analysis.Findings);
        Assert.Empty(analysis.Metrics);
        Assert.Equal(0, probe.CallCount);
    }

    [Fact]
    public async Task AnalyzeAsync_AnalyzerFailure_IsolatedAsDiagnostic()
    {
        var pipeline = new PerformanceAnalysisPipeline(
            new ThrowingVitalsAnalyzer(),
            new CodeCoverageAnalyzer(),
            new PerformanceBudgetEvaluator(),
            new ResourceWaterfallAnalyzer(),
            new LabVitalsSampleCache());
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var analysis = await pipeline.AnalyzeAsync(context);

        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PipelineDiagnostics.AnalyzerFailureRuleKey);
        Assert.Contains(analysis.Findings, finding =>
            finding.RuleKey == PipelineDiagnostics.AnalyzerFailureRuleKey
            && finding.EvidenceJson.Contains(nameof(ThrowingVitalsAnalyzer)));
    }

    [Fact]
    public async Task RuleAnalyzer_ExposesPerformanceFindingsThroughTheRealRuleHost()
    {
        // Good vitals plus a large unused payload: the host must surface both the
        // band findings and the §7.11 unused-code finding.
        var pipeline = new PerformanceAnalysisPipeline(probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.LargeUnusedSample()));
        var ruleAnalyzer = new PerformanceRuleAnalyzer(pipeline);
        var host = new AuditRuleHost([ruleAnalyzer], new RuleHostOptions());
        var context = PerformanceContexts.Create(html: PageHtml, renderingMode: RenderMode.Always);

        var findings = await host.AnalyzeAsync(context);

        Assert.Contains(PerformanceRuleKeys.All, key => ruleAnalyzer.SupportedRuleKeys.Contains(key));
        Assert.Contains(findings, finding => finding.RuleKey == PerformanceRuleKeys.Lcp);
        Assert.Contains(findings, finding => finding.RuleKey == PerformanceRuleKeys.UnusedCode);
    }

    private sealed class ThrowingVitalsAnalyzer : ICoreWebVitalsAnalyzer
    {
        public Task<CoreWebVitalsResult> AnalyzeAsync(PageAuditContext context, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vitals boom");
    }
}
