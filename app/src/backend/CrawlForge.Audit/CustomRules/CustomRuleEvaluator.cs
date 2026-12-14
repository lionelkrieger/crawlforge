using System.Globalization;
using System.Text.RegularExpressions;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.CustomRules;

/// <summary>
/// Evaluates user-defined custom issue rules (CAP-H-172; FS-CRAWL-001 §7.6:
/// declarative conditions over the element inventory and aggregate views, applied
/// by a generic evaluator — adding a rule is a data change, not an engine change).
/// </summary>
/// <remarks>
/// <para>
/// Pure and offline: field values come from the page audit context (stored
/// document, element inventory, scoped text, URL record) and from the supplied
/// option maps — never from the network, so a re-audit recomputes identical
/// verdicts (§9.6). Invalid rule syntax never matches and is reported through
/// <see cref="Validate"/> rather than failing the audit (§7.9 bound philosophy).
/// </para>
/// <para>
/// Deterministic: condition outcomes keep declaration order; matches keep rule
/// declaration order. Thread-safe: no mutable instance state.
/// </para>
/// </remarks>
public sealed class CustomRuleEvaluator
{
    /// <summary>
    /// Evaluates one page-scoped rule against a page.
    /// </summary>
    /// <param name="rule">Custom issue rule.</param>
    /// <param name="context">Page audit context.</param>
    /// <param name="options">Template/segment option maps.</param>
    /// <returns>The verdict with per-condition outcomes.</returns>
    public CustomRuleMatch Evaluate(CustomIssueRule rule, PageAuditContext context, CustomRuleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(context);

        var opts = options ?? CustomRuleOptions.Default;
        var results = new List<CustomRuleConditionResult>(rule.Conditions.Count);
        foreach (var condition in rule.Conditions)
        {
            var actual = Resolve(condition.Field, context, opts);
            results.Add(new CustomRuleConditionResult(
                condition.Field,
                condition.Operator,
                actual,
                Matches(condition, actual)));
        }

        var matched = rule.MatchMode == CustomRuleMatchMode.Any
            ? results.Any(r => r.Matched)
            : results.All(r => r.Matched);

        return new CustomRuleMatch(
            CustomRuleKeys.For(rule.Key),
            rule.Name,
            context.Url.Id,
            matched,
            results);
    }

    /// <summary>
    /// Evaluates several page-scoped rules, keeping declaration order and
    /// skipping disabled rules.
    /// </summary>
    /// <param name="rules">Custom issue rules.</param>
    /// <param name="context">Page audit context.</param>
    /// <param name="options">Template/segment option maps.</param>
    /// <returns>One verdict per enabled rule.</returns>
    public IReadOnlyList<CustomRuleMatch> EvaluateMany(
        IReadOnlyList<CustomIssueRule> rules,
        PageAuditContext context,
        CustomRuleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(context);

        var results = new List<CustomRuleMatch>(rules.Count);
        foreach (var rule in rules)
        {
            if (!rule.Enabled)
            {
                continue;
            }

            results.Add(Evaluate(rule, context, options));
        }

        return results;
    }

    /// <summary>
    /// Validates a rule's conditions, returning a local diagnostic per invalid
    /// condition. An empty result means the rule is valid.
    /// </summary>
    /// <param name="rule">Custom issue rule.</param>
    /// <returns>Diagnostics in condition order; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(CustomIssueRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var diagnostics = new List<string>();
        if (string.IsNullOrWhiteSpace(rule.Key))
        {
            diagnostics.Add("A custom issue rule requires a non-empty key.");
        }

        if (rule.Conditions.Count == 0)
        {
            diagnostics.Add($"Custom rule '{rule.Key}' declares no match conditions.");
        }

        foreach (var condition in rule.Conditions)
        {
            diagnostics.AddRange(ValidateCondition(rule.Key, condition));
        }

        return diagnostics;
    }

    /// <summary>
    /// Validates one condition.
    /// </summary>
    /// <param name="ruleKey">Owning rule key (for the message).</param>
    /// <param name="condition">Condition to validate.</param>
    /// <returns>Diagnostics; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateCondition(string ruleKey, CustomRuleCondition condition)
    {
        var diagnostics = new List<string>();
        var label = $"Custom rule '{ruleKey}' field '{condition.Field}'";

        switch (condition.Operator)
        {
            case CustomRuleOperator.Contains:
            case CustomRuleOperator.StartsWith:
            case CustomRuleOperator.EndsWith:
            case CustomRuleOperator.Equals:
            case CustomRuleOperator.InSet:
                if (string.IsNullOrEmpty(condition.Value))
                {
                    diagnostics.Add($"{label} requires a comparison value.");
                }

                break;

            case CustomRuleOperator.Regex:
                if (string.IsNullOrEmpty(condition.Value))
                {
                    diagnostics.Add($"{label} requires a regular expression.");
                }
                else if (!TryGetRegex(condition.Value, out _))
                {
                    diagnostics.Add($"{label} regular expression '{condition.Value}' is not valid.");
                }

                break;

            case CustomRuleOperator.GreaterThan:
            case CustomRuleOperator.GreaterThanOrEqual:
            case CustomRuleOperator.LessThan:
            case CustomRuleOperator.LessThanOrEqual:
                if (!double.TryParse(condition.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    diagnostics.Add($"{label} requires a numeric comparison value.");
                }

                break;

            case CustomRuleOperator.Between:
                if (!double.TryParse(condition.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out _)
                    || !double.TryParse(condition.SecondValue, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    diagnostics.Add($"{label} requires numeric lower and upper bounds.");
                }

                break;

            case CustomRuleOperator.Present:
            case CustomRuleOperator.Absent:
                break;

            default:
                diagnostics.Add($"{label} uses an unsupported operator '{condition.Operator}'.");
                break;
        }

        return diagnostics;
    }

    /// <summary>
    /// Resolves a field's observed value for a page. Null means the field is
    /// absent or not extractable from the stored facts.
    /// </summary>
    /// <param name="field">Field to read.</param>
    /// <param name="context">Page audit context.</param>
    /// <param name="options">Template/segment option maps.</param>
    /// <returns>The observed value as text; null when absent.</returns>
    public static string? Resolve(CustomRuleField field, PageAuditContext context, CustomRuleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var opts = options ?? CustomRuleOptions.Default;

        switch (field)
        {
            case CustomRuleField.Url:
                return context.Url.CanonicalUrl;

            case CustomRuleField.Host:
                return context.Url.Host;

            case CustomRuleField.Path:
                return Uri.TryCreate(context.Url.CanonicalUrl, UriKind.Absolute, out var uri)
                    ? uri.AbsolutePath
                    : context.Url.Path;

            case CustomRuleField.PathDepth:
                return CountSegments(context.Url.CanonicalUrl).ToString(CultureInfo.InvariantCulture);

            case CustomRuleField.Title:
                return HeadValue(context, "title");

            case CustomRuleField.MetaDescription:
                return HeadValue(context, "metaDescription");

            case CustomRuleField.MetaRobots:
                return HeadValue(context, "metaRobots");

            case CustomRuleField.Canonical:
                return HeadValue(context, "canonicalUrl");

            case CustomRuleField.Language:
                return HeadValue(context, "language") ?? HeadValue(context, "lang");

            case CustomRuleField.WordCount:
                return WordCount(context).ToString(CultureInfo.InvariantCulture);

            case CustomRuleField.ReadingEase:
                return MetricsValue(context, "fleschReadingEase")
                    ?? MetricsValue(context, "readingEase");

            case CustomRuleField.StructuredDataErrorCount:
                return CountStructuredDataErrors(context).ToString(CultureInfo.InvariantCulture);

            case CustomRuleField.ElementCount:
                return CountTags(context, "img").ToString(CultureInfo.InvariantCulture);

            case CustomRuleField.TemplateKey:
                return opts.TemplateKeys is not null && opts.TemplateKeys.TryGetValue(context.Url.Id, out var key)
                    ? key
                    : null;

            case CustomRuleField.TemplateName:
                return opts.TemplateNames is not null && opts.TemplateNames.TryGetValue(context.Url.Id, out var name)
                    ? name
                    : null;

            case CustomRuleField.SegmentMembership:
                return opts.SegmentMembers is not null && opts.SegmentMembers.TryGetValue(context.Url.Id, out var member)
                    ? member.ToString(CultureInfo.InvariantCulture)
                    : null;

            case CustomRuleField.Indexable:
                return context.Url.IsIndexable.ToString(CultureInfo.InvariantCulture);

            case CustomRuleField.ResponseSizeBytes:
                return context.Url.SizeBytes?.ToString(CultureInfo.InvariantCulture);

            case CustomRuleField.StatusCode:
                return context.Url.FinalStatusCode?.ToString(CultureInfo.InvariantCulture);

            default:
                return null;
        }
    }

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
            CustomRuleOperator.Regex => RegexMatches(condition.Value, text),
            CustomRuleOperator.GreaterThan => Numeric(condition.Value, actual) is { } a && a < 0,
            CustomRuleOperator.GreaterThanOrEqual => Numeric(condition.Value, actual) is { } b && b <= 0,
            CustomRuleOperator.LessThan => Numeric(condition.Value, actual) is { } c && c > 0,
            CustomRuleOperator.LessThanOrEqual => Numeric(condition.Value, actual) is { } d && d >= 0,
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
        foreach (var entry in set.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.Equals(entry, actual, comparison))
            {
                return true;
            }
        }

        return false;
    }

    private static bool RegexMatches(string? pattern, string actual)
    {
        if (string.IsNullOrEmpty(pattern) || !TryGetRegex(pattern, out var regex) || regex is null)
        {
            return false;
        }

        try
        {
            return regex.IsMatch(actual);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static int? Numeric(string? expected, string? actual) =>
        double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var left)
        && double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var right)
            ? Math.Sign(left - right)
            : null;

    private static bool Between(CustomRuleCondition condition, string? actual)
    {
        // Compare(expected, actual) = sign(expected - actual). The value must be
        // at or above the lower bound and at or below the upper bound.
        var lower = Numeric(condition.Value, actual);
        var upper = Numeric(condition.SecondValue, actual);
        return lower <= 0 && upper >= 0;
    }

    private static int CountSegments(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
            ? uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Length
            : 0;

    private static string? HeadValue(PageAuditContext context, string name)
    {
        var document = context.RenderedDocument ?? context.Document;
        if (document is null)
        {
            return null;
        }

        return name switch
        {
            "title" => TextOfFirst(document, "title"),
            "metaDescription" => MetaContent(document, "description"),
            "metaRobots" => MetaContent(document, "robots"),
            "canonicalUrl" => LinkHref(document, "canonical"),
            "language" => LangOf(document),
            "lang" => LangOf(document),
            _ => null,
        };
    }

    private static int WordCount(PageAuditContext context)
    {
        var text = context.ScopedText?.Text;
        if (string.IsNullOrEmpty(text))
        {
            var document = context.RenderedDocument ?? context.Document;
            text = document?.Root.TextContent;
        }

        return string.IsNullOrEmpty(text)
            ? 0
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private static string? MetricsValue(PageAuditContext context, string name)
    {
        // Reading-ease metrics are produced by the content-quality analyzer and
        // persisted in findings/metrics, not in the page context; a custom rule
        // may read them through the site-aggregate map instead (CustomRuleOptions).
        return null;
    }

    private static int CountStructuredDataErrors(PageAuditContext context)
    {
        var document = context.RenderedDocument ?? context.Document;
        if (document is null)
        {
            return 0;
        }

        var errors = 0;
        foreach (var node in Walk(document.Root))
        {
            var type = Attr(node, "type");
            if (type is null)
            {
                continue;
            }

            var isValid = Attr(node, "isValid");
            if (isValid is not null
                && string.Equals(isValid, "false", StringComparison.OrdinalIgnoreCase))
            {
                errors++;
            }
        }

        return errors;
    }

    private static int CountTags(PageAuditContext context, string tag)
    {
        var document = context.RenderedDocument ?? context.Document;
        if (document is null)
        {
            return 0;
        }

        var count = 0;
        foreach (var node in Walk(document.Root))
        {
            if (string.Equals(node.TagName, tag, StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }

        return count;
    }

    private static string? TextOfFirst(DomDocument document, string tag)
    {
        foreach (var node in Walk(document.Root))
        {
            if (string.Equals(node.TagName, tag, StringComparison.OrdinalIgnoreCase))
            {
                return Normalize(node.TextContent);
            }
        }

        return null;
    }

    private static string? MetaContent(DomDocument document, string name)
    {
        foreach (var node in Walk(document.Root))
        {
            if (!string.Equals(node.TagName, "meta", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var metaName = Attr(node, "name") ?? Attr(node, "property");
            if (string.Equals(metaName, name, StringComparison.OrdinalIgnoreCase))
            {
                return Normalize(Attr(node, "content"));
            }
        }

        return null;
    }

    private static string? LinkHref(DomDocument document, string relation)
    {
        foreach (var node in Walk(document.Root))
        {
            if (!string.Equals(node.TagName, "link", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relations = Attr(node, "rel");
            if (relations is not null
                && relations.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Any(r => string.Equals(r, relation, StringComparison.OrdinalIgnoreCase)))
            {
                return Normalize(Attr(node, "href"));
            }
        }

        return null;
    }

    private static string? LangOf(DomDocument document)
    {
        foreach (var node in Walk(document.Root))
        {
            if (!string.Equals(node.TagName, "html", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return Normalize(Attr(node, "lang"));
        }

        return null;
    }

    private static string? Attr(DomNode node, string name) =>
        node.Attributes.TryGetValue(name, out var value) ? value : null;

    private static string? Normalize(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static IEnumerable<DomNode> Walk(DomNode root)
    {
        var stack = new Stack<DomNode>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            for (var i = node.Children.Count - 1; i >= 0; i--)
            {
                stack.Push(node.Children[i]);
            }
        }
    }

    private static bool TryGetRegex(string pattern, out Regex? regex)
    {
        try
        {
            regex = new Regex(
                pattern,
                RegexOptions.Compiled | RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(1));
            return true;
        }
        catch (ArgumentException)
        {
            regex = null;
            return false;
        }
    }
}
