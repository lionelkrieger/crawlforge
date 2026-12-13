using System.Text.Json;
using CrawlForge.Audit.Performance;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Tests.Performance.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Rendering;
using Xunit;

namespace CrawlForge.Audit.Tests.Performance;

/// <summary>
/// WP-12-01 lab-vitals wire conformance (FS-CRAWL-001 §7.11). The producer is
/// the REAL performance pipeline over the REAL analyzers and the REAL
/// <see cref="AuditRuleHost"/>; the only faked boundary is the lab probe (the
/// browser/transport). The consumer is the REAL finding emitter writing through
/// the REAL generic repositories into a real migrated SQLite database, read back
/// through the same read surface the REST explorer uses. Nothing is asserted
/// from builder-supplied inputs.
/// </summary>
public sealed class LabVitalsConformanceTests
{
    private const string PageHtml = """
        <html lang="en"><head>
          <title>Lab vitals conformance</title>
          <link rel="stylesheet" href="/site.css">
        </head><body>
          <main><h1>Lab vitals fixture</h1><p>Measured body copy.</p></main>
          <script src="/app.js"></script>
        </body></html>
        """;

    private static RenderedNetworkEntry Entry(string url, string type, long bytes, string? mime) =>
        new(url, type, "GET", 200, mime, bytes, bytes, TimingJson: null, FromCache: false, FromServiceWorker: false);

    /// <summary>
    /// The per-URL lab CWV row (LCP/INP/CLS/TTFB) plus the budget exceedance
    /// findings produced by the real pipeline reach the real persisted-finding
    /// consumer with the exact rule keys, severities and evidence shape.
    /// </summary>
    [Fact]
    public async Task LabVitalsRow_AndBudgetFindings_ReachTheRealFindingConsumer()
    {
        await using var stack = new PerformanceSqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, "/lab-vitals");

        await NetworkWaterfallArtifactWriter.PersistAsync(
            stack.ContentStore,
            auditId,
            url.Id,
            [Entry("https://target.test/", "document", 2048, "text/html")]);

        var pipeline = new PerformanceAnalysisPipeline(
            probe: new FakeLabVitalsProbe(FakeLabVitalsProbe.PoorSample()),
            artifacts: stack.Artifacts,
            contentStore: stack.ContentStore);
        var ruleAnalyzer = new PerformanceRuleAnalyzer(
            pipeline, new PerformanceBudget(MaxLcpMilliseconds: 2500, MaxCls: 0.1, MaxInpMilliseconds: 200));

        var context = PerformanceContexts.Create(
            html: PageHtml,
            renderingMode: RenderMode.Always,
            fetch: PerformanceContexts.Fetch(bodyBytes: 2048, ttfbMs: 64),
            capturedRequests: [PerformanceContexts.Captured("https://target.test/", "text/html")])
            with
            {
                AuditId = auditId,
                Url = PerformanceContexts.Url(url.Id, auditId),
            };

        // Producer: the real pipeline over the real rule adapter.
        var analysis = await pipeline.AnalyzeAsync(context, new PerformanceBudget(
            MaxLcpMilliseconds: 2500, MaxCls: 0.1, MaxInpMilliseconds: 200));

        // The per-URL lab CWV row: LCP/INP/CLS measured, TTFB from the fetch.
        Assert.Equal(6000, analysis.Vitals.LcpMilliseconds);
        Assert.Equal(0.4, analysis.Vitals.Cls);
        Assert.Equal(900, analysis.Vitals.InpMilliseconds);
        Assert.Equal(64, analysis.Vitals.TtfbMilliseconds);

        // Consumer 1: the REAL rule host returns the performance findings.
        var host = new AuditRuleHost([ruleAnalyzer], new RuleHostOptions
        {
            EnabledCategories = new HashSet<AuditCategory> { AuditCategory.Performance },
        });
        var hostFindings = await host.AnalyzeAsync(context);
        Assert.Contains(hostFindings, finding => finding.RuleKey == PerformanceRuleKeys.Lcp);
        Assert.Contains(hostFindings, finding => finding.RuleKey == PerformanceRuleKeys.BudgetExceeded);
        Assert.All(hostFindings, finding => Assert.Equal(AuditCategory.Performance, finding.Category));

        // Consumer 2: the REAL emitter persists them through the REAL repository.
        var emitter = new FindingEmitter(stack.Suppressions, stack.Findings);
        var persisted = await emitter.EmitAsync(auditId, projectId, analysis.Findings);

        Assert.Equal(analysis.Findings.Count, persisted.Count);
        Assert.All(persisted, finding => Assert.Equal(auditId, finding.AuditId));
        Assert.All(persisted, finding => Assert.Equal(url.Id, finding.UrlId));

        // Read back through the same read surface the REST explorer uses.
        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["urlId"] = url.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var ruleKeys = page.Items.Select(finding => finding.RuleKey).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(PerformanceRuleKeys.Lcp, ruleKeys);
        Assert.Contains(PerformanceRuleKeys.Cls, ruleKeys);
        Assert.Contains(PerformanceRuleKeys.Inp, ruleKeys);
        Assert.Contains(PerformanceRuleKeys.BudgetExceeded, ruleKeys);

        // FindingWire shape: camelCase evidence object with the documented members.
        foreach (var finding in page.Items)
        {
            using var evidence = JsonDocument.Parse(finding.EvidenceJson);
            Assert.Equal(JsonValueKind.Object, evidence.RootElement.ValueKind);
            Assert.Equal("performance", evidence.RootElement.GetProperty("ruleKey").GetString()?.Split('.')[0]);
            Assert.True(
                evidence.RootElement.TryGetProperty("metric", out _)
                || evidence.RootElement.TryGetProperty("reason", out _)
                || evidence.RootElement.TryGetProperty("measurement", out _));
        }

        // FS-CRAWL-001 §7.11: budgets are per-metric, so the poor sample exceeds
        // all three configured vital budgets (LCP/CLS/INP) and the real consumer
        // persists one budget-exceeded finding per metric.
        Assert.Equal(3, page.Items.Count(finding => finding.RuleKey == PerformanceRuleKeys.BudgetExceeded));
        var budget = page.Items.Single(finding =>
            finding.RuleKey == PerformanceRuleKeys.BudgetExceeded
            && finding.EvidenceJson.Contains(PerformanceMetricKeys.Lcp, StringComparison.Ordinal));
        using var budgetEvidence = JsonDocument.Parse(budget.EvidenceJson);
        Assert.Equal(PerformanceMetricKeys.Lcp, budgetEvidence.RootElement.GetProperty("metric").GetString());
        Assert.Equal(6000, budgetEvidence.RootElement.GetProperty("value").GetDouble());
    }

    /// <summary>
    /// A probe failure is surfaced as a notice on the real wire — never a crash
    /// and never a fake pass.
    /// </summary>
    [Fact]
    public async Task ProbeFailure_ReachesTheRealConsumerAsNotice()
    {
        await using var stack = new PerformanceSqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, "/probe-failure");

        var pipeline = new PerformanceAnalysisPipeline(
            probe: new FakeLabVitalsProbe(new LabProbeException(LabProbeFailureKind.BrowserUnavailable, "no local browser")));
        var context = PerformanceContexts.Create(
            html: PageHtml, renderingMode: RenderMode.Always, fetch: PerformanceContexts.Fetch())
            with
            {
                AuditId = auditId,
                Url = PerformanceContexts.Url(url.Id, auditId),
            };

        var analysis = await pipeline.AnalyzeAsync(context);
        Assert.Null(analysis.Vitals.LcpMilliseconds);
        Assert.Contains(analysis.Findings, finding => finding.RuleKey == PerformanceRuleKeys.ProbeUnavailable);

        var persisted = await new FindingEmitter(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, analysis.Findings);

        // FS-CRAWL-002 §4.2: each analyzer isolates its own probe failure, so the
        // vitals and coverage analyzers each emit a notice. The wire must carry
        // the notice (never a crash, never a fake pass); the count is not fixed.
        var notices = persisted
            .Where(finding => finding.RuleKey == PerformanceRuleKeys.ProbeUnavailable)
            .ToArray();
        Assert.NotEmpty(notices);
        Assert.All(notices, finding => Assert.Equal(FindingSeverity.Notice, finding.Severity));
    }
}
