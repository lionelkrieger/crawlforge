using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Templates;

/// <summary>
/// Template-level aggregation (FS-CRAWL-001 §7.20: "Findings, performance
/// results and structured-data errors can be grouped and counted by template, so
/// a problem shared by a template is reported once with its affected URLs";
/// CAP-I-197 template-level issue grouping, CAP-B2-080 structured-data errors by
/// template and entity type, CAP-C-099 performance at template level).
/// </summary>
/// <remarks>
/// Pure and offline: the aggregator consumes facts already computed by the audit
/// (findings, structured-data error observations, metric samples) and never
/// re-fetches or re-parses. Deterministic: groups ordered by template key then
/// rule key; affected URLs by URL id. Thread-safe: no mutable instance state.
/// </remarks>
public sealed class TemplateAggregator
{
    /// <summary>
    /// Ordinal equality for tuple keys. Tuple comparers are not covered by
    /// <see cref="StringComparer"/> (which implements <c>IEqualityComparer<object></c>
    /// only), so the template family supplies its own.
    /// </summary>
    private sealed class TupleComparer : IEqualityComparer<(string, string)>,
        IEqualityComparer<(string, string, string)>
    {
        public static readonly TupleComparer Ordinal = new();

        bool IEqualityComparer<(string, string)>.Equals((string, string) x, (string, string) y) =>
            string.Equals(x.Item1, y.Item1, StringComparison.Ordinal)
            && string.Equals(x.Item2, y.Item2, StringComparison.Ordinal);

        int IEqualityComparer<(string, string)>.GetHashCode((string, string) obj) =>
            HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(obj.Item1),
                StringComparer.Ordinal.GetHashCode(obj.Item2));

        bool IEqualityComparer<(string, string, string)>.Equals((string, string, string) x, (string, string, string) y) =>
            string.Equals(x.Item1, y.Item1, StringComparison.Ordinal)
            && string.Equals(x.Item2, y.Item2, StringComparison.Ordinal)
            && string.Equals(x.Item3, y.Item3, StringComparison.Ordinal);

        int IEqualityComparer<(string, string, string)>.GetHashCode((string, string, string) obj) =>
            HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(obj.Item1),
                StringComparer.Ordinal.GetHashCode(obj.Item2),
                StringComparer.Ordinal.GetHashCode(obj.Item3));
    }

    private readonly AuditRuleCatalog? _catalog;
    private readonly TemplateAggregationOptions _options;

    /// <summary>Creates the aggregator.</summary>
    /// <param name="catalog">Optional rule catalog for category/severity metadata.</param>
    /// <param name="options">Aggregation bounds; null uses the defaults.</param>
    public TemplateAggregator(AuditRuleCatalog? catalog = null, TemplateAggregationOptions? options = null)
    {
        _catalog = catalog;
        _options = options ?? TemplateAggregationOptions.Default;
    }

    /// <summary>
    /// Groups findings by template and rule key, one group per (template, rule)
    /// pair with the distinct affected URLs.
    /// </summary>
    /// <param name="groups">Template groups supplying keys, names and membership.</param>
    /// <param name="facts">Finding facts to group.</param>
    /// <returns>Template issue groups ordered by template key then rule key.</returns>
    public IReadOnlyList<TemplateIssueGroup> GroupIssues(
        IReadOnlyList<TemplateGroup> groups,
        IReadOnlyList<TemplateIssueFact> facts)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(facts);

        var templateByName = ResolveTemplateNames(groups);
        var urlToTemplate = BuildUrlIndex(groups);

        var buckets = new Dictionary<(string TemplateKey, string RuleKey), Bucket>(TupleComparer.Ordinal);
        foreach (var fact in facts)
        {
            if (fact.UrlId is null || !urlToTemplate.TryGetValue(fact.UrlId.Value, out var templateKey))
            {
                // A finding whose URL is not part of any template (for example a
                // site-wide finding) is not template-attributable; it is already
                // reported by its own site-wide aggregation.
                continue;
            }

            var key = (templateKey, fact.RuleKey);
            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = new Bucket(fact.Category, fact.Severity);
                buckets[key] = bucket;
            }

            bucket.Add(fact);
        }

        var result = new List<TemplateIssueGroup>(buckets.Count);
        foreach (var ((templateKey, ruleKey), bucket) in buckets)
        {
            var orderedUrls = bucket.Urls
                .OrderBy(u => u.UrlId)
                .ThenBy(u => u.Url, StringComparer.Ordinal)
                .Distinct()
                .ToArray();

            var category = bucket.Category;
            var severity = bucket.Severity;
            if (_catalog is not null && _catalog.TryGet(ruleKey, out var definition) && definition is not null)
            {
                category = definition.Category;
                severity = definition.DefaultSeverity;
            }

            var bounded = orderedUrls.Length > _options.MaxAffectedUrls
                ? orderedUrls[.._options.MaxAffectedUrls]
                : orderedUrls;

            result.Add(new TemplateIssueGroup(
                TemplateKey: templateKey,
                TemplateName: templateByName(templateKey),
                RuleKey: ruleKey,
                Category: category,
                Severity: severity,
                AffectedUrlCount: orderedUrls.Length,
                FindingCount: bucket.FindingCount,
                AffectedUrls: bounded));
        }

        return result
            .OrderBy(g => g.TemplateKey, StringComparer.Ordinal)
            .ThenBy(g => g.RuleKey, StringComparer.Ordinal)
            .Take(_options.MaxIssueGroups)
            .ToArray();
    }

    /// <summary>
    /// Groups structured-data errors by template and entity type
    /// (CAP-B2-080; §7.13 structured error taxonomy).
    /// </summary>
    /// <param name="groups">Template groups supplying keys and names.</param>
    /// <param name="facts">Structured-data error observations.</param>
    /// <returns>Error groups ordered by template key, entity type then error kind.</returns>
    public IReadOnlyList<StructuredDataErrorGroup> GroupStructuredDataErrors(
        IReadOnlyList<TemplateGroup> groups,
        IReadOnlyList<StructuredDataErrorFact> facts)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(facts);

        var templateByName = ResolveTemplateNames(groups);
        var urlToTemplate = BuildUrlIndex(groups);

        var buckets = new Dictionary<(string TemplateKey, string EntityType, string ErrorKind), ErrorBucket>(
            TupleComparer.Ordinal);
        foreach (var fact in facts)
        {
            var templateKey = urlToTemplate.TryGetValue(fact.UrlId, out var key)
                ? key
                : fact.TemplateKey;
            if (string.IsNullOrEmpty(templateKey))
            {
                continue;
            }

            var bucketKey = (templateKey, fact.EntityType, fact.ErrorKind);
            if (!buckets.TryGetValue(bucketKey, out var bucket))
            {
                bucket = new ErrorBucket();
                buckets[bucketKey] = bucket;
            }

            bucket.Add(fact.UrlId);
        }

        return buckets
            .Select(pair =>
            {
                var (templateKey, entityType, errorKind) = pair.Key;
                var urls = pair.Value.Urls.OrderBy(u => u).ToArray();
                return new StructuredDataErrorGroup(
                    templateKey,
                    templateByName(templateKey),
                    entityType,
                    errorKind,
                    urls.Length,
                    pair.Value.BlockCount);
            })
            .OrderBy(g => g.TemplateKey, StringComparer.Ordinal)
            .ThenBy(g => g.EntityType, StringComparer.Ordinal)
            .ThenBy(g => g.ErrorKind, StringComparer.Ordinal)
            .Take(_options.MaxStructuredDataGroups)
            .ToArray();
    }

    /// <summary>
    /// Aggregates per-page metric samples at template level (CAP-C-099).
    /// </summary>
    /// <param name="groups">Template groups supplying keys and names.</param>
    /// <param name="samples">Per-page metric samples.</param>
    /// <returns>Aggregates ordered by template key then metric key.</returns>
    public IReadOnlyList<TemplateMetricAggregate> AggregatePerformance(
        IReadOnlyList<TemplateGroup> groups,
        IReadOnlyList<TemplateMetricSample> samples)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(samples);

        var templateByName = ResolveTemplateNames(groups);
        var buckets = new Dictionary<(string TemplateKey, string MetricKey), MetricBucket>(TupleComparer.Ordinal);
        foreach (var sample in samples)
        {
            if (string.IsNullOrEmpty(sample.TemplateKey))
            {
                continue;
            }

            var key = (sample.TemplateKey, sample.MetricKey);
            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = new MetricBucket(_options.MaxMetricSamples);
                buckets[key] = bucket;
            }

            bucket.Add(sample);
        }

        return buckets
            .Select(pair =>
            {
                var (templateKey, metricKey) = pair.Key;
                var values = pair.Value.Values.OrderBy(v => v).ToArray();
                var worst = pair.Value.Worst;
                return new TemplateMetricAggregate(
                    templateKey,
                    templateByName(templateKey),
                    metricKey,
                    values.Length,
                    values.Average(),
                    values[0],
                    values[^1],
                    Median(values),
                    worst?.UrlId,
                    worst?.Url);
            })
            .OrderBy(a => a.TemplateKey, StringComparer.Ordinal)
            .ThenBy(a => a.MetricKey, StringComparer.Ordinal)
            .ToArray();
    }

    private static double Median(double[] ordered)
    {
        if (ordered.Length == 0)
        {
            return 0;
        }

        var middle = ordered.Length / 2;
        return ordered.Length % 2 == 1
            ? ordered[middle]
            : (ordered[middle - 1] + ordered[middle]) / 2.0;
    }

    private Dictionary<long, string> BuildUrlIndex(IReadOnlyList<TemplateGroup> groups)
    {
        var index = new Dictionary<long, string>();
        foreach (var group in groups)
        {
            foreach (var member in group.Members)
            {
                index[member.UrlId] = group.TemplateKey;
            }
        }

        return index;
    }

    private Func<string, string> ResolveTemplateNames(IReadOnlyList<TemplateGroup> groups)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            names[group.TemplateKey] = group.TemplateName;
        }

        return key => names.TryGetValue(key, out var name) ? name : key;
    }

    private sealed class Bucket
    {
        private readonly Dictionary<long, string> _urls = new();

        public Bucket(AuditCategory category, FindingSeverity severity)
        {
            Category = category;
            Severity = severity;
        }

        public AuditCategory Category { get; }

        public FindingSeverity Severity { get; }

        public int FindingCount { get; private set; }

        public IEnumerable<TemplateIssueUrl> Urls => _urls.Select(pair => new TemplateIssueUrl(pair.Key, pair.Value));

        public void Add(TemplateIssueFact fact)
        {
            FindingCount++;
            if (fact.UrlId is { } urlId)
            {
                _urls[urlId] = fact.Url ?? string.Empty;
            }
        }
    }

    private sealed class ErrorBucket
    {
        private readonly HashSet<long> _urls = [];

        public int BlockCount { get; private set; }

        public IEnumerable<long> Urls => _urls;

        public void Add(long urlId)
        {
            BlockCount++;
            _urls.Add(urlId);
        }
    }

    private sealed class MetricBucket
    {
        private readonly List<double> _values = [];
        private TemplateMetricSample? _worst;
        private readonly int _maxSamples;

        public MetricBucket(int maxSamples)
        {
            _maxSamples = maxSamples;
        }

        public IEnumerable<double> Values => _values;

        public TemplateMetricSample? Worst => _worst;

        public void Add(TemplateMetricSample sample)
        {
            if (_values.Count < _maxSamples)
            {
                _values.Add(sample.Value);
            }

            if (_worst is null || sample.Value > _worst.Value)
            {
                _worst = sample;
            }
        }
    }
}
