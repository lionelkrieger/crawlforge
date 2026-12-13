using CrawlForge.Contracts.Audit;

namespace CrawlForge.Audit.Performance;

/// <summary>
/// Adapts the performance family to the locked <see cref="IAuditRuleAnalyzer"/>
/// surface so the existing <c>AuditRuleHost</c> can host it with no pipeline
/// change: the host composes this adapter, isolates its failures per rule and
/// filters by category exactly like every other analyzer family. The host
/// returns findings only, so the metric_summaries contributions still need the
/// pipeline's <see cref="PerformancePageAnalysis.Metrics"/> persisted by the
/// execution layer (WP-12-17 wiring).
/// </summary>
public sealed class PerformanceRuleAnalyzer : IAuditRuleAnalyzer
{
    private readonly IPerformanceAnalysisPipeline _pipeline;
    private readonly PerformanceBudget? _budget;

    /// <summary>Creates the adapter.</summary>
    /// <param name="pipeline">Performance pipeline.</param>
    /// <param name="budget">Optional budget applied to every page.</param>
    public PerformanceRuleAnalyzer(IPerformanceAnalysisPipeline pipeline, PerformanceBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        _pipeline = pipeline;
        _budget = budget;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedRuleKeys => PerformanceRuleKeys.All;

    /// <inheritdoc />
    public async Task<IReadOnlyList<FindingDraft>> AnalyzeAsync(
        PageAuditContext context,
        CancellationToken cancellationToken = default)
    {
        var analysis = await _pipeline.AnalyzeAsync(context, _budget, cancellationToken).ConfigureAwait(false);
        return analysis.Findings;
    }
}
