using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.CustomRules;

/// <summary>
/// Generic rule host adapter for user-defined custom issue rules (CAP-H-172;
/// FS-CRAWL-001 §7.6: the generic evaluator applies declarative rules; adding a
/// rule is a data change, not an engine change). Registered at composition time
/// so the existing per-URL rule pass picks custom rules up without an engine
/// change.
/// </summary>
/// <remarks>
/// Per-rule failure isolation follows the host contract: an analyzer failure is
/// diagnosed and never fails the audit (§7.6). Disabled rules produce nothing.
/// Deterministic: findings keep rule declaration order. Thread-safe: the rule
/// list is fixed at construction.
/// </remarks>
public sealed class CustomRuleHost : IAuditRuleAnalyzer
{
    private readonly IReadOnlyList<CustomIssueRule> _rules;
    private readonly CustomRuleEvaluator _evaluator;
    private readonly CustomRuleOptions _options;

    /// <summary>Creates the host over the user-defined rules.</summary>
    /// <param name="rules">Custom issue rules (any order, possibly empty).</param>
    /// <param name="evaluator">Evaluator; null builds a default one.</param>
    /// <param name="options">Template/segment option maps.</param>
    public CustomRuleHost(
        IEnumerable<CustomIssueRule> rules,
        CustomRuleEvaluator? evaluator = null,
        CustomRuleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules.ToArray();
        _evaluator = evaluator ?? new CustomRuleEvaluator();
        _options = options ?? CustomRuleOptions.Default;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedRuleKeys =>
        _rules
            .Where(r => r.Enabled && r.Scope == CustomRuleScope.Page)
            .Select(r => CustomRuleKeys.For(r.Key))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    /// <inheritdoc />
    public Task<IReadOnlyList<FindingDraft>> AnalyzeAsync(
        PageAuditContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var findings = new List<FindingDraft>();
        foreach (var rule in _rules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!rule.Enabled || rule.Scope != CustomRuleScope.Page)
            {
                continue;
            }

            var match = _evaluator.Evaluate(rule, context, _options);
            if (match.Matched)
            {
                findings.Add(CustomRuleFinding.ForMatch(rule, match));
            }
        }

        return Task.FromResult<IReadOnlyList<FindingDraft>>(findings);
    }
}
