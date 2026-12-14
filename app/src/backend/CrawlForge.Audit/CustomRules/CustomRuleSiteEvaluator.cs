using System.Text.Json;
using CrawlForge.Contracts.Audit;

namespace CrawlForge.Audit.CustomRules;

/// <summary>
/// Evaluates site-scoped custom issue rules (CAP-H-172; FS-CRAWL-001 §7.6:
/// "Aggregation passes run once over indexed views"). A site rule reads the
/// audit's aggregate facts (URL counts, template counts, segment counts, metric
/// means) through a keyed value map.
/// </summary>
/// <remarks>
/// Pure and offline: site values are supplied by the caller from stored
/// aggregates; the evaluator never re-fetches. Deterministic: conditions keep
/// declaration order. Thread-safe: no mutable instance state.
/// </remarks>
public sealed class CustomRuleSiteEvaluator
{
    /// <summary>
    /// Evaluates one site-scoped rule over the supplied aggregate values.
    /// </summary>
    /// <param name="rule">Custom issue rule (site scope).</param>
    /// <param name="values">
    /// Aggregate values keyed by a stable field name. The convention is the
    /// camelCase metric/dimension key used by the report surfaces, for example
    /// <c>urlCount</c>, <c>indexableUrlCount</c>, <c>errorCount</c>,
    /// <c>template:/pages/*</c>.
    /// </param>
    /// <returns>The verdict with per-condition outcomes.</returns>
    public CustomRuleMatch Evaluate(CustomIssueRule rule, IReadOnlyDictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(values);

        var results = new List<CustomRuleConditionResult>(rule.Conditions.Count);
        foreach (var condition in rule.Conditions)
        {
            var key = SiteValueKey(condition.Field);
            var present = values.TryGetValue(key, out var value);
            var actual = present ? value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
            results.Add(new CustomRuleConditionResult(
                condition.Field,
                condition.Operator,
                actual,
                present && Matches(condition, actual)));
        }

        var matched = rule.MatchMode == CustomRuleMatchMode.Any
            ? results.Any(r => r.Matched)
            : results.All(r => r.Matched);

        return new CustomRuleMatch(
            CustomRuleKeys.For(rule.Key),
            rule.Name,
            UrlId: 0,
            matched,
            results);
    }

    /// <summary>
    /// Maps a custom-rule field to its site-aggregate value key. The convention
    /// is the camelCase name shared with the report surfaces.
    /// </summary>
    /// <param name="field">Custom-rule field.</param>
    /// <returns>The aggregate value key.</returns>
    public static string SiteValueKey(CustomRuleField field) => field switch
    {
        CustomRuleField.Url => "urlCount",
        CustomRuleField.Host => "hostCount",
        CustomRuleField.Path => "pathCount",
        CustomRuleField.PathDepth => "maxPathDepth",
        CustomRuleField.Title => "titleIssueCount",
        CustomRuleField.MetaDescription => "descriptionIssueCount",
        CustomRuleField.MetaRobots => "robotsIssueCount",
        CustomRuleField.Canonical => "canonicalIssueCount",
        CustomRuleField.Language => "languageIssueCount",
        CustomRuleField.WordCount => "averageWordCount",
        CustomRuleField.ReadingEase => "averageReadingEase",
        CustomRuleField.StructuredDataErrorCount => "structuredDataErrorCount",
        CustomRuleField.ElementCount => "elementCount",
        CustomRuleField.TemplateKey => "templateCount",
        CustomRuleField.TemplateName => "templateCount",
        CustomRuleField.SegmentMembership => "segmentUrlCount",
        CustomRuleField.Indexable => "indexableUrlCount",
        CustomRuleField.ResponseSizeBytes => "averageResponseSizeBytes",
        CustomRuleField.StatusCode => "errorStatusCount",
        _ => field.ToString().ToLowerInvariant(),
    };

    private static bool Matches(CustomRuleCondition condition, string? actual)
    {
        var text = actual ?? string.Empty;
        return condition.Operator switch
        {
            CustomRuleOperator.Contains => text.Contains(condition.Value ?? string.Empty, Comparison(condition)),
            CustomRuleOperator.StartsWith => text.StartsWith(condition.Value ?? string.Empty, Comparison(condition)),
            CustomRuleOperator.EndsWith => text.EndsWith(condition.Value ?? string.Empty, Comparison(condition)),
            CustomRuleOperator.Equals => string.Equals(text, condition.Value ?? string.Empty, Comparison(condition)),
            CustomRuleOperator.InSet => InSet(condition.Value, text, condition.CaseSensitive),
            CustomRuleOperator.Regex => false,
            CustomRuleOperator.GreaterThan => Compare(condition.Value, actual) is < 0,
            CustomRuleOperator.GreaterThanOrEqual => Compare(condition.Value, actual) is <= 0,
            CustomRuleOperator.LessThan => Compare(condition.Value, actual) is > 0,
            CustomRuleOperator.LessThanOrEqual => Compare(condition.Value, actual) is >= 0,
            CustomRuleOperator.Between => Between(condition, actual),
            CustomRuleOperator.Present => !string.IsNullOrEmpty(actual),
            CustomRuleOperator.Absent => string.IsNullOrEmpty(actual),
            _ => false,
        };
    }

    private static StringComparison Comparison(CustomRuleCondition condition) =>
        condition.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static bool InSet(string? set, string actual, bool caseSensitive)
    {
        if (string.IsNullOrEmpty(set))
        {
            return false;
        }

        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return set.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(entry => string.Equals(entry, actual, comparison));
    }

    private static int? Compare(string? expected, string? actual) =>
        double.TryParse(expected, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var left)
        && double.TryParse(actual, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var right)
            ? Math.Sign(left - right)
            : null;

    private static bool Between(CustomRuleCondition condition, string? actual) =>
        Compare(condition.Value, actual) <= 0 && Compare(condition.SecondValue, actual) >= 0;
}

/// <summary>
/// Custom-rule findings helper: builds the persisted finding for a matched rule
/// with its rule evidence (§7.5 evidence; the wire shape is asserted by
/// <c>CustomIssueRuleConformanceTests</c>).
/// </summary>
public static class CustomRuleFinding
{
    /// <summary>
    /// Builds the finding draft for a matched rule.
    /// </summary>
    /// <param name="rule">Matched rule.</param>
    /// <param name="match">Match verdict with condition outcomes.</param>
    /// <returns>The finding draft.</returns>
    public static FindingDraft ForMatch(CustomIssueRule rule, CustomRuleMatch match)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(match);

        var evidence = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["ruleKey"] = CustomRuleKeys.For(rule.Key),
            ["ruleName"] = rule.Name,
            ["matchMode"] = rule.MatchMode.ToString(),
            ["conditions"] = match.Conditions.Select(c => new
            {
                field = c.Field.ToString(),
                op = c.Operator.ToString(),
                actual = c.Actual,
                matched = c.Matched,
            }).ToArray(),
        };

        return new FindingDraft(
            CustomRuleKeys.For(rule.Key),
            rule.Category,
            rule.Severity,
            UrlId: match.UrlId > 0 ? match.UrlId : null,
            JsonSerializer.Serialize(evidence, CustomRuleJson.Options),
            rule.RecommendationKey ?? ("rec." + CustomRuleKeys.For(rule.Key)));
    }
}
