using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Performance;

/// <summary>
/// One page's rendered-performance analysis (FS-CRAWL-001 §7.11): the lab
/// Core Web Vitals row (LCP/INP/CLS/TTFB), code coverage, page composition,
/// the resource-waterfall measurements, the associated findings and the
/// metric_summaries contributions. Produced by
/// <see cref="IPerformanceAnalysisPipeline"/> in one pass so the whole
/// performance family shares a single lab measurement per page.
/// </summary>
/// <param name="Vitals">Core Web Vitals result (TTFB from the fetch).</param>
/// <param name="Coverage">Code-coverage measurements.</param>
/// <param name="Composition">Merged DOM + lab composition sample.</param>
/// <param name="Resources">Resource-waterfall measurements.</param>
/// <param name="Findings">Every performance finding for the page.</param>
/// <param name="Metrics">metric_summaries contributions (URL dimension).</param>
public sealed record PerformancePageAnalysis(
    CoreWebVitalsResult Vitals,
    CodeCoverageResult Coverage,
    PageCompositionSample Composition,
    ResourceWaterfallMetrics Resources,
    IReadOnlyList<FindingDraft> Findings,
    IReadOnlyList<MetricContribution> Metrics);

/// <summary>
/// Composes the performance analyzer family over one page (WP-12-01). The
/// implementation is a pure orchestrator: it never fetches, never launches a
/// browser itself and never writes to storage — the lab probe is the only
/// measurement surface and the host persists the returned findings/metrics.
/// </summary>
public interface IPerformanceAnalysisPipeline
{
    /// <summary>Analyzes one page's rendered performance.</summary>
    /// <param name="context">Page audit context.</param>
    /// <param name="budget">Optional user-configured budget (null = none).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The page's performance analysis.</returns>
    Task<PerformancePageAnalysis> AnalyzeAsync(
        PageAuditContext context,
        PerformanceBudget? budget = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Performance analysis pipeline (FS-CRAWL-001 §7.11): the live code path that
/// makes the lab probe, CWV analyzer, coverage analyzer, budget evaluator and
/// resource-waterfall analyzer one invoked unit. Reuses the shared
/// <see cref="LabVitalsSampleCache"/> so a page is measured at most once, and
/// reuses the persisted network-waterfall artifact written by this audit's
/// capture phase — nothing is fetched at runtime.
/// </summary>
public sealed class PerformanceAnalysisPipeline : IPerformanceAnalysisPipeline
{
    private readonly ICoreWebVitalsAnalyzer _vitals;
    private readonly CodeCoverageAnalyzer _coverage;
    private readonly IPerformanceBudgetEvaluator _budgets;
    private readonly ResourceWaterfallAnalyzer _waterfall;
    private readonly LabVitalsSampleCache _cache;
    private readonly PerformanceAnalyzerOptions _options;

    /// <summary>
    /// Creates the pipeline over the shared family. The analyzers are built
    /// here so they all share one <see cref="LabVitalsSampleCache"/>; pass the
    /// same cache instance to the host if it composes the analyzers separately.
    /// </summary>
    /// <param name="options">Local options; null uses documented defaults.</param>
    /// <param name="probe">Lab probe; null disables lab measurement (notices emitted).</param>
    /// <param name="artifacts">Content-artifact read repository for the network waterfall; null disables waterfall measurement.</param>
    /// <param name="contentStore">Content store for waterfall payloads; null disables waterfall measurement.</param>
    /// <param name="cache">Shared per-page sample cache; null creates a private one.</param>
    public PerformanceAnalysisPipeline(
        PerformanceAnalyzerOptions? options = null,
        ILabVitalsProbe? probe = null,
        IReadRepository<ContentArtifactDto>? artifacts = null,
        IContentStore? contentStore = null,
        LabVitalsSampleCache? cache = null)
    {
        _options = options ?? new PerformanceAnalyzerOptions();
        _cache = cache ?? new LabVitalsSampleCache();
        _vitals = new CoreWebVitalsAnalyzer(_options, probe, _cache);
        _coverage = new CodeCoverageAnalyzer(_options, probe, _cache);
        _budgets = new PerformanceBudgetEvaluator(_options, probe, _cache);
        _waterfall = new ResourceWaterfallAnalyzer(_options, artifacts, contentStore);
    }

    /// <summary>
    /// Creates the pipeline over an explicitly composed analyzer family. The
    /// supplied <paramref name="cache"/> must be the instance those analyzers
    /// use, otherwise composition cannot reuse their lab sample.
    /// </summary>
    /// <param name="vitals">Core Web Vitals analyzer.</param>
    /// <param name="coverage">Code coverage analyzer (concrete: the locked
    /// interface returns measurements only; findings come from the detailed
    /// surface).</param>
    /// <param name="budgets">Budget evaluator.</param>
    /// <param name="waterfall">Resource-waterfall analyzer.</param>
    /// <param name="cache">The analyzers' shared sample cache.</param>
    /// <param name="options">Local options; null uses documented defaults.</param>
    public PerformanceAnalysisPipeline(
        ICoreWebVitalsAnalyzer vitals,
        CodeCoverageAnalyzer coverage,
        IPerformanceBudgetEvaluator budgets,
        ResourceWaterfallAnalyzer waterfall,
        LabVitalsSampleCache cache,
        PerformanceAnalyzerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(vitals);
        ArgumentNullException.ThrowIfNull(coverage);
        ArgumentNullException.ThrowIfNull(budgets);
        ArgumentNullException.ThrowIfNull(waterfall);
        ArgumentNullException.ThrowIfNull(cache);

        _vitals = vitals;
        _coverage = coverage;
        _budgets = budgets;
        _waterfall = waterfall;
        _cache = cache;
        _options = options ?? new PerformanceAnalyzerOptions();
    }

    /// <inheritdoc />
    public async Task<PerformancePageAnalysis> AnalyzeAsync(
        PageAuditContext context,
        PerformanceBudget? budget = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!_options.Enabled)
        {
            return Empty(context);
        }

        var urlId = context.Url.Id;
        var ttfb = context.Fetch?.Ttfb.TotalMilliseconds ?? 0.0;
        var findings = new List<FindingDraft>();

        var vitals = await IsolatedAsync(
            () => _vitals.AnalyzeAsync(context, cancellationToken),
            _vitals.GetType().Name,
            urlId,
            findings,
            () => new CoreWebVitalsResult(null, null, null, ttfb, [])).ConfigureAwait(false);
        findings.AddRange(vitals.Findings);

        var coverage = await IsolatedAsync(
            () => _coverage.AnalyzeDetailedAsync(context, cancellationToken),
            _coverage.GetType().Name,
            urlId,
            findings,
            () => new CodeCoverageAnalysis(new CodeCoverageResult(0, 0, 0), [])).ConfigureAwait(false);
        findings.AddRange(coverage.Findings);

        var waterfall = await IsolatedAsync(
            () => _waterfall.AnalyzeAsync(context, cancellationToken),
            _waterfall.GetType().Name,
            urlId,
            findings,
            EmptyWaterfall).ConfigureAwait(false);
        findings.AddRange(waterfall.Findings);

        if (budget is not null)
        {
            var budgetFindings = await IsolatedAsync(
                () => _budgets.EvaluateAsync(context, budget, cancellationToken),
                _budgets.GetType().Name,
                urlId,
                findings,
                () => Array.Empty<FindingDraft>()).ConfigureAwait(false);
            findings.AddRange(budgetFindings);
        }

        // Composition merges the DOM-derived facts with the lab sample. The
        // sample comes from the shared cache, so no second measurement runs.
        var document = context.RenderedDocument ?? context.Document;
        var domSample = document is null ? null : PageCompositionAnalyzer.FromDocument(document);
        var labSample = await _cache.TryGetAsync(context.AuditId, urlId, cancellationToken).ConfigureAwait(false);
        var composition = MergeComposition(domSample, labSample?.Composition);

        var metrics = BuildMetrics(context, vitals, coverage.Result, composition, waterfall.Metrics, labSample);

        return new PerformancePageAnalysis(
            vitals,
            coverage.Result,
            composition,
            waterfall.Metrics,
            findings,
            metrics);
    }

    private static PageCompositionSample MergeComposition(
        PageCompositionSample? domSample,
        PageCompositionSample? labSample)
    {
        var baseline = domSample ?? new PageCompositionSample(0, 0, 0, 0, ImageBytes: 0, SmallestFontSizePx: null);
        return PageCompositionAnalyzer.Merge(baseline, labSample);
    }

    private static IReadOnlyList<MetricContribution> BuildMetrics(
        PageAuditContext context,
        CoreWebVitalsResult vitals,
        CodeCoverageResult coverage,
        PageCompositionSample composition,
        ResourceWaterfallMetrics resources,
        LabVitalsSample? labSample)
    {
        var urlId = context.Url.Id;

        // Keyed by metric key: a page carries one row per metric (the MySQL
        // metric_summaries unique key is audit + metric + dimensions), so the
        // waterfall's transferred-byte measurements win over the probe's
        // resource-timing estimates for the shared image-bytes key.
        var metrics = new Dictionary<string, MetricContribution>(StringComparer.Ordinal);

        void Add(IEnumerable<MetricContribution> contributions)
        {
            foreach (var contribution in contributions)
            {
                metrics[contribution.MetricKey] = contribution;
            }
        }

        Add(PerformanceMetricContributions.FromVitals(vitals, urlId));
        if (labSample is not null)
        {
            Add(PerformanceMetricContributions.FromLabSample(labSample, urlId));
        }

        Add(PerformanceMetricContributions.FromCoverage(coverage, urlId));
        Add(PerformanceMetricContributions.FromComposition(composition, urlId));
        Add(PerformanceMetricContributions.FromPageFacts(context));
        Add(PerformanceMetricContributions.FromResourceWaterfall(resources, urlId));

        return metrics.Values.ToArray();
    }

    private static ResourceWaterfallAnalysis EmptyWaterfall() =>
        new(new ResourceWaterfallMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, 0), []);

    private static PerformancePageAnalysis Empty(PageAuditContext context) =>
        new(
            new CoreWebVitalsResult(null, null, null, context.Fetch?.Ttfb.TotalMilliseconds ?? 0.0, []),
            new CodeCoverageResult(0, 0, 0),
            new PageCompositionSample(0, 0, 0, 0, ImageBytes: 0, SmallestFontSizePx: null),
            new ResourceWaterfallMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, 0),
            [],
            []);

    private static async Task<T> IsolatedAsync<T>(
        Func<Task<T>> operation,
        string analyzerName,
        long urlId,
        List<FindingDraft> findings,
        Func<T> fallback)
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Bound philosophy (FS-CRAWL-002 §4.2): a per-page analyzer failure is
            // isolated as a diagnostic; it never fails the audit.
            findings.Add(PipelineDiagnostics.AnalyzerFailure(analyzerName, ex.Message, urlId));
            return fallback();
        }
    }
}
