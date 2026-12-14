using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Segmentation;

/// <summary>
/// Segment evaluation (FS-CRAWL-001 §8.7 "Segments": a saved query applied as a
/// named URL subset; CR-017). Evaluates a <see cref="SegmentDefinition"/> over a
/// URL set and produces membership verdicts plus dashboard aggregates.
/// </summary>
/// <remarks>
/// <para>
/// Semantics are deterministic: include clauses combine with OR (an empty
/// include list matches every URL); exclude clauses are applied after include
/// and always win; a clause with <see cref="SegmentRule.Negate"/> inverts. A
/// clause that cannot be parsed (bad regex, non-numeric depth) never matches and
/// is reported through <see cref="Validate"/> rather than failing the audit
/// (§7.9 bound philosophy).
/// </para>
/// <para>
/// Pure and offline: the evaluator consumes URL facts only — no network, no page
/// bodies — so a re-audit recomputes identical membership (§9.6). Thread-safe:
/// regular expressions are cached per pattern and shared reads are safe.
/// </remarks>
public sealed class SegmentEvaluator
{
    private static readonly ConcurrentDictionary<string, Regex> RegexCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Evaluates one segment over the supplied candidates.
    /// </summary>
    /// <param name="segment">Segment definition.</param>
    /// <param name="candidates">Candidate URLs.</param>
    /// <param name="options">Evaluation bounds; null uses the defaults.</param>
    /// <returns>One verdict per candidate, ordered by URL id.</returns>
    public IReadOnlyList<SegmentMatch> Evaluate(
        SegmentDefinition segment,
        IReadOnlyList<SegmentCandidate> candidates,
        SegmentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(candidates);

        var bounds = options ?? SegmentOptions.Default;
        var result = new List<SegmentMatch>(Math.Min(candidates.Count, bounds.MaxEvaluatedUrls));
        foreach (var candidate in candidates.OrderBy(c => c.UrlId))
        {
            if (result.Count >= bounds.MaxEvaluatedUrls)
            {
                break;
            }

            result.Add(EvaluateOne(segment, candidate));
        }

        return result;
    }

    /// <summary>
    /// Evaluates several segments over the same candidate set (segment picker
    /// across report surfaces).
    /// </summary>
    /// <param name="segments">Segment definitions.</param>
    /// <param name="candidates">Candidate URLs.</param>
    /// <param name="options">Evaluation bounds.</param>
    /// <returns>Verdicts grouped by segment key, each ordered by URL id.</returns>
    public IReadOnlyDictionary<string, IReadOnlyList<SegmentMatch>> EvaluateMany(
        IReadOnlyList<SegmentDefinition> segments,
        IReadOnlyList<SegmentCandidate> candidates,
        SegmentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(candidates);

        var result = new Dictionary<string, IReadOnlyList<SegmentMatch>>(StringComparer.Ordinal);
        foreach (var segment in segments.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            result[segment.Key] = Evaluate(segment, candidates, options);
        }

        return result;
    }

    /// <summary>
    /// Aggregates membership and finding counts for one segment (§8.7 dashboard
    /// counts).
    /// </summary>
    /// <param name="segment">Segment definition.</param>
    /// <param name="matches">Membership verdicts for the segment's candidates.</param>
    /// <param name="findingCounts">
    /// Optional per-URL finding counts keyed by URL id; each entry carries
    /// error/warning/notice counts.
    /// </param>
    /// <param name="indexableUrls">Optional indexability verdict per URL id.</param>
    /// <param name="templateKeys">Optional template key per URL id.</param>
    /// <returns>The segment aggregate.</returns>
    public static SegmentAggregate Aggregate(
        SegmentDefinition segment,
        IReadOnlyList<SegmentMatch> matches,
        IReadOnlyDictionary<long, FindingTally>? findingCounts = null,
        IReadOnlyDictionary<long, bool>? indexableUrls = null,
        IReadOnlyDictionary<long, string>? templateKeys = null)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(matches);

        var members = matches.Where(m => m.Included).ToArray();
        var templateCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var errors = 0;
        var warnings = 0;
        var notices = 0;
        var indexable = 0;

        foreach (var member in members)
        {
            if (findingCounts is not null
                && findingCounts.TryGetValue(member.UrlId, out var tally))
            {
                errors += tally.Errors;
                warnings += tally.Warnings;
                notices += tally.Notices;
            }

            if (indexableUrls is not null
                && indexableUrls.TryGetValue(member.UrlId, out var isIndexable)
                && isIndexable)
            {
                indexable++;
            }

            if (templateKeys is not null
                && templateKeys.TryGetValue(member.UrlId, out var template)
                && !string.IsNullOrEmpty(template))
            {
                templateCounts[template] = templateCounts.TryGetValue(template, out var count) ? count + 1 : 1;
            }
        }

        return new SegmentAggregate(
            segment.Key,
            segment.Name,
            members.Length,
            indexable,
            errors,
            warnings,
            notices,
            templateCounts);
    }

    /// <summary>
    /// Validates a segment's clauses, returning a local diagnostic per invalid
    /// clause. An empty result means the segment is valid.
    /// </summary>
    /// <param name="segment">Segment definition.</param>
    /// <returns>Diagnostics in clause order; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(SegmentDefinition segment)
    {
        ArgumentNullException.ThrowIfNull(segment);

        var diagnostics = new List<string>();
        foreach (var rule in segment.Include)
        {
            diagnostics.AddRange(ValidateRule(rule));
        }

        foreach (var rule in segment.Exclude)
        {
            diagnostics.AddRange(ValidateRule(rule));
        }

        return diagnostics;
    }

    /// <summary>
    /// Validates one clause.
    /// </summary>
    /// <param name="rule">Segment rule.</param>
    /// <returns>Diagnostics; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateRule(SegmentRule rule)
    {
        var diagnostics = new List<string>();
        switch (rule.Kind)
        {
            case SegmentRuleKind.Regex:
                if (!TryGetRegex(rule.Value, out _))
                {
                    diagnostics.Add($"Segment regex clause '{rule.Value}' is not a valid regular expression.");
                }

                break;

            case SegmentRuleKind.PathDepth:
                if (!int.TryParse(rule.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var depth) || depth < 0)
                {
                    diagnostics.Add($"Segment path-depth clause '{rule.Value}' is not a non-negative integer.");
                }

                break;

            case SegmentRuleKind.StatusClass:
                if (!Enum.TryParse<CrawlStatusClass>(rule.Value, ignoreCase: true, out _))
                {
                    diagnostics.Add($"Segment status clause '{rule.Value}' is not a known crawl status class.");
                }

                break;

            case SegmentRuleKind.Indexable:
                if (!bool.TryParse(rule.Value, out _))
                {
                    diagnostics.Add($"Segment indexable clause '{rule.Value}' is not true or false.");
                }

                break;

            case SegmentRuleKind.QueryParameter:
                if (string.IsNullOrWhiteSpace(rule.Value))
                {
                    diagnostics.Add("Segment query-parameter clause has an empty value.");
                }

                break;

            case SegmentRuleKind.PathPattern:
            case SegmentRuleKind.Host:
            default:
                if (string.IsNullOrWhiteSpace(rule.Value))
                {
                    diagnostics.Add($"Segment {rule.Kind} clause has an empty value.");
                }

                break;
        }

        return diagnostics;
    }

    private static SegmentMatch EvaluateOne(SegmentDefinition segment, SegmentCandidate candidate)
    {
        var matchedInclude = new List<string>();
        var included = segment.Include.Count == 0;
        if (!included)
        {
            foreach (var rule in segment.Include)
            {
                if (Matches(rule, candidate))
                {
                    included = true;
                    matchedInclude.Add(Describe(rule));
                }
            }
        }

        var matchedExclude = new List<string>();
        foreach (var rule in segment.Exclude)
        {
            if (Matches(rule, candidate))
            {
                matchedExclude.Add(Describe(rule));
            }
        }

        if (matchedExclude.Count > 0)
        {
            included = false;
        }

        return new SegmentMatch(
            candidate.UrlId,
            candidate.Url,
            segment.Key,
            included,
            matchedInclude,
            matchedExclude);
    }

    private static bool Matches(SegmentRule rule, SegmentCandidate candidate)
    {
        var result = rule.Kind switch
        {
            SegmentRuleKind.PathPattern => MatchesPathPattern(rule.Value, candidate.Path, rule.CaseSensitive),
            SegmentRuleKind.Regex => MatchesRegex(rule.Value, candidate.Url),
            SegmentRuleKind.Host => MatchesText(rule.Value, candidate.Host, rule.CaseSensitive),
            SegmentRuleKind.QueryParameter => MatchesQueryParameter(rule.Value, candidate),
            SegmentRuleKind.PathDepth => MatchesPathDepth(rule.Value, candidate.Depth),
            SegmentRuleKind.StatusClass => MatchesStatus(rule.Value, candidate.StatusClass),
            SegmentRuleKind.Indexable => MatchesIndexable(rule.Value, candidate.IsIndexable),
            _ => false,
        };

        return rule.Negate ? !result : result;
    }

    private static bool MatchesPathPattern(string pattern, string path, bool caseSensitive)
    {
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (string.IsNullOrEmpty(pattern))
        {
            return false;
        }

        // Exact match first (the common case).
        if (string.Equals(pattern, path, comparison))
        {
            return true;
        }

        var regex = WildcardRegex(pattern, caseSensitive);
        return regex.IsMatch(path);
    }

    private static bool MatchesRegex(string pattern, string url)
    {
        if (!TryGetRegex(pattern, out var regex) || regex is null)
        {
            return false;
        }

        try
        {
            return regex.IsMatch(url);        }
        catch (RegexMatchTimeoutException)
        {
            // Time-bounded evaluation: a pathological pattern never matches and
            // never fails the audit (§7.9 bound philosophy).
            return false;
        }
    }

    private static bool MatchesText(string expected, string actual, bool caseSensitive) =>
        string.Equals(expected, actual, caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    private static bool MatchesQueryParameter(string clause, SegmentCandidate candidate)
    {
        var separator = clause.IndexOf('=');
        var name = separator < 0 ? clause.Trim() : clause[..separator].Trim();
        if (name.Length == 0)
        {
            return false;
        }

        if (!candidate.QueryParameters.TryGetValue(name, out var actual))
        {
            // Name-only clause: presence is enough. The dictionary is built
            // ordinal, so fall back to a case-insensitive probe.
            foreach (var (key, value) in candidate.QueryParameters)
            {
                if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                {
                    actual = value;
                    break;
                }
            }

            if (separator < 0)
            {
                return actual is not null;
            }

            if (actual is null)
            {
                return false;
            }
        }

        if (separator < 0)
        {
            return true;
        }

        var expectedValue = clause[(separator + 1)..];
        return string.Equals(actual, expectedValue, StringComparison.Ordinal);
    }

    private static bool MatchesPathDepth(string value, int depth) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expected)
        && expected == depth;

    private static bool MatchesStatus(string value, string actual) =>
        string.Equals(value, actual, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesIndexable(string value, bool actual) =>
        bool.TryParse(value, out var expected) && expected == actual;

    private static string Describe(SegmentRule rule) => $"{rule.Kind}:{rule.Value}";

    internal static Regex WildcardRegex(string pattern, bool caseSensitive)
    {
        var builder = new System.Text.StringBuilder("^", pattern.Length + 8);
        foreach (var ch in pattern)
        {
            switch (ch)
            {
                case '*':
                    builder.Append(".*");
                    break;
                case '?':
                    builder.Append('.');
                    break;
                case '.':
                case '\\':
                case '+':
                case '(':
                case ')':
                case '[':
                case ']':
                case '{':
                case '}':
                case '^':
                case '$':
                case '|':
                    builder.Append('\\').Append(ch);
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        builder.Append('$');
        var options = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        if (!caseSensitive)
        {
            options |= RegexOptions.IgnoreCase;
        }

        return new Regex(builder.ToString(), options, TimeSpan.FromSeconds(1));
    }

    private static bool TryGetRegex(string pattern, out Regex? regex)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            regex = null;
            return false;
        }

        try
        {
            regex = RegexCache.GetOrAdd(pattern, static p => new Regex(
                p,
                RegexOptions.Compiled | RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(1)));
            return true;
        }
        catch (ArgumentException)
        {
            regex = null;
            return false;
        }
    }
}
