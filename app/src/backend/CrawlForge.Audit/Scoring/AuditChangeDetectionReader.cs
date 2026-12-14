using System.Data.Common;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Scoring;

/// <summary>
/// Change-detection read model (FS-CRAWL-001 §8.2 "Audit comparison" / §8.1
/// "Scores" trend): issue trend (new/resolved/remaining), structural changes
/// (URLs added/removed), disappearing content (indexable pages present in the
/// base audit but absent from the target), and deteriorating health (score and
/// adverse metric movement). Fully offline — reads stored findings, URL
/// records, scores, and aggregates; no URL is fetched and no content artifact
/// is required. Finding identity is (rule key, canonical URL) because URL
/// surrogate keys differ between audits; suppressed findings are excluded,
/// consistent with §7.5.
/// </summary>
public sealed class AuditChangeDetectionReader
{
    private readonly IDbProvider _provider;

    /// <summary>Creates the reader over the configured database provider.</summary>
    /// <param name="provider">Database provider (SQLite or MySQL).</param>
    public AuditChangeDetectionReader(IDbProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    /// <summary>
    /// Detects changes from a base audit to a target audit.
    /// </summary>
    /// <param name="baseAuditId">Earlier (base) audit reference.</param>
    /// <param name="targetAuditId">Later (target) audit reference.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The change-detection read model.</returns>
    public async Task<AuditChangeDetectionResult> DetectAsync(
        long baseAuditId,
        long targetAuditId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);

        var baseFindings = await ReadFindingsAsync(connection, baseAuditId, cancellationToken);
        var targetFindings = await ReadFindingsAsync(connection, targetAuditId, cancellationToken);
        var issues = BuildIssueTrend(baseFindings, targetFindings);

        var baseUrls = await ReadUrlsAsync(connection, baseAuditId, cancellationToken);
        var targetUrls = await ReadUrlsAsync(connection, targetAuditId, cancellationToken);
        var structural = BuildStructuralChanges(baseUrls, targetUrls);
        var disappearing = baseUrls
            .Where(url => url.Value.IsIndexable && !targetUrls.ContainsKey(url.Key))
            .Select(url => url.Value)
            .OrderBy(u => u.CanonicalUrl, StringComparer.Ordinal)
            .ToArray();

        var health = await ReadHealthAsync(connection, baseAuditId, targetAuditId, cancellationToken);

        return new AuditChangeDetectionResult(
            baseAuditId, targetAuditId, issues, structural, disappearing, health);
    }

    private static IssueTrend BuildIssueTrend(
        IReadOnlyList<ChangeDetectionFinding> baseFindings,
        IReadOnlyList<ChangeDetectionFinding> targetFindings)
    {
        var baseKeys = new HashSet<(string RuleKey, string Url)>(baseFindings.Select(Identity));
        var targetKeys = new HashSet<(string RuleKey, string Url)>(targetFindings.Select(Identity));

        var newFindings = ProjectUnique(targetFindings, key => !baseKeys.Contains(key));
        var resolvedFindings = ProjectUnique(baseFindings, key => !targetKeys.Contains(key));
        var remainingFindings = ProjectUnique(targetFindings, key => baseKeys.Contains(key) && targetKeys.Contains(key));

        return new IssueTrend(newFindings, resolvedFindings, remainingFindings);
    }

    private static IReadOnlyList<ChangeDetectionFinding> ProjectUnique(
        IReadOnlyList<ChangeDetectionFinding> findings,
        Func<(string RuleKey, string Url), bool> predicate)
    {
        return findings
            .Where(f => predicate(Identity(f)))
            .GroupBy(Identity)
            .Select(g => g.First())
            .OrderBy(f => f.RuleKey, StringComparer.Ordinal)
            .ThenBy(f => f.CanonicalUrl, StringComparer.Ordinal)
            .ToArray();
    }

    private static (string RuleKey, string Url) Identity(ChangeDetectionFinding finding) =>
        (finding.RuleKey, finding.CanonicalUrl ?? string.Empty);

    private static StructuralChanges BuildStructuralChanges(
        IReadOnlyDictionary<string, ContentUrlChange> baseUrls,
        IReadOnlyDictionary<string, ContentUrlChange> targetUrls)
    {
        var added = targetUrls
            .Where(pair => !baseUrls.ContainsKey(pair.Key))
            .Select(pair => pair.Value)
            .OrderBy(u => u.CanonicalUrl, StringComparer.Ordinal)
            .ToArray();
        var removed = baseUrls
            .Where(pair => !targetUrls.ContainsKey(pair.Key))
            .Select(pair => pair.Value)
            .OrderBy(u => u.CanonicalUrl, StringComparer.Ordinal)
            .ToArray();

        return new StructuralChanges(added, removed);
    }

    private static async Task<HealthTrend> ReadHealthAsync(
        DbConnection connection,
        long baseAuditId,
        long targetAuditId,
        CancellationToken cancellationToken)
    {
        var baseScores = await ReadScoresAsync(connection, baseAuditId, cancellationToken);
        var targetScores = await ReadScoresAsync(connection, targetAuditId, cancellationToken);
        var baseOverall = baseScores.TryGetValue(OverallKey, out var baseOverallValue) ? baseOverallValue : (double?)null;
        var targetOverall = targetScores.TryGetValue(OverallKey, out var targetOverallValue) ? targetOverallValue : (double?)null;

        var deteriorating = new List<AuditCategoryScore>();
        foreach (var category in baseScores.Keys.Union(targetScores.Keys).Where(key => key != OverallKey))
        {
            var hasBase = baseScores.TryGetValue(category, out var baseValue);
            var hasTarget = targetScores.TryGetValue(category, out var targetValue);
            if (hasBase && hasTarget && targetValue < baseValue)
            {
                deteriorating.Add(new AuditCategoryScore((AuditCategory)category, targetValue, 0));
            }
        }

        var metricDeltas = await ReadMetricDeltasAsync(connection, baseAuditId, targetAuditId, cancellationToken);
        var worsening = metricDeltas
            .Where(IsWorsening)
            .OrderBy(d => d.MetricKey, StringComparer.Ordinal)
            .ThenBy(d => d.DimensionsJson, StringComparer.Ordinal)
            .ToArray();

        return new HealthTrend(
            baseOverall is null || targetOverall is null ? null : Math.Round(targetOverall.Value - baseOverall.Value, 2),
            deteriorating.OrderBy(c => c.Category).ToArray(),
            worsening);
    }

    private const int OverallKey = -1;

    /// <summary>
    /// True when a metric delta moved adversely. Direction is keyed by the
    /// stable metric keys; unknown metrics are never classified as worsening.
    /// </summary>
    public static bool IsWorsening(MetricDelta delta)
    {
        if (delta.Delta is null)
        {
            return false;
        }

        var value = delta.Delta.Value;
        return delta.MetricKey switch
        {
            ScoringMetricKeys.FindingsTotal => value > 0,
            ScoringMetricKeys.FindingsBySeverity => value > 0,
            ScoringMetricKeys.FindingsByCategory => value > 0,
            "waf-blocks" => value > 0,
            ScoringMetricKeys.UrlsIndexable => value < 0,
            ScoringMetricKeys.UrlsTotal => value < 0,
            _ => false
        };
    }

    private static async Task<IReadOnlyList<ChangeDetectionFinding>> ReadFindingsAsync(
        DbConnection connection,
        long auditId,
        CancellationToken cancellationToken)
    {
        var findings = new List<ChangeDetectionFinding>();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT f.rule_key, f.category, f.severity, u.canonical_url " +
            "FROM findings f LEFT JOIN url_records u ON u.id = f.url_id " +
            "WHERE f.audit_id = @auditId AND f.is_suppressed = 0";
        AddParameter(command, "@auditId", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            findings.Add(new ChangeDetectionFinding(
                reader.GetString(0),
                (AuditCategory)reader.GetInt32(1),
                (FindingSeverity)reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return findings;
    }

    private static async Task<IReadOnlyDictionary<string, ContentUrlChange>> ReadUrlsAsync(
        DbConnection connection,
        long auditId,
        CancellationToken cancellationToken)
    {
        var urls = new Dictionary<string, ContentUrlChange>(StringComparer.Ordinal);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT canonical_url, final_status_code, content_type, is_indexable " +
            "FROM url_records WHERE audit_id = @auditId";
        AddParameter(command, "@auditId", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var canonicalUrl = reader.GetString(0);
            urls[canonicalUrl] = new ContentUrlChange(
                canonicalUrl,
                reader.IsDBNull(1) ? null : reader.GetInt32(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetBoolean(3));
        }

        return urls;
    }

    private static async Task<Dictionary<int, double>> ReadScoresAsync(
        DbConnection connection,
        long auditId,
        CancellationToken cancellationToken)
    {
        var scores = new Dictionary<int, double>();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT category, score FROM audit_scores WHERE audit_id = @auditId";
        AddParameter(command, "@auditId", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            scores[reader.IsDBNull(0) ? OverallKey : reader.GetInt32(0)] = reader.GetDouble(1);
        }

        return scores;
    }

    private static async Task<IReadOnlyList<MetricDelta>> ReadMetricDeltasAsync(
        DbConnection connection,
        long baseAuditId,
        long targetAuditId,
        CancellationToken cancellationToken)
    {
        var baseMetrics = await ReadMetricsAsync(connection, baseAuditId, cancellationToken);
        var targetMetrics = await ReadMetricsAsync(connection, targetAuditId, cancellationToken);
        var keys = baseMetrics.Keys.Union(targetMetrics.Keys)
            .OrderBy(k => k.MetricKey, StringComparer.Ordinal)
            .ThenBy(k => k.DimensionsJson, StringComparer.Ordinal);
        var deltas = new List<MetricDelta>();
        foreach (var key in keys)
        {
            baseMetrics.TryGetValue(key, out var baseValue);
            targetMetrics.TryGetValue(key, out var targetValue);
            deltas.Add(new MetricDelta(
                key.MetricKey,
                key.DimensionsJson,
                baseMetrics.ContainsKey(key) ? baseValue : null,
                targetMetrics.ContainsKey(key) ? targetValue : null,
                baseMetrics.ContainsKey(key) && targetMetrics.ContainsKey(key)
                    ? Math.Round(targetValue - baseValue, 6)
                    : null));
        }

        return deltas;
    }

    private static async Task<Dictionary<(string MetricKey, string DimensionsJson), double>> ReadMetricsAsync(
        DbConnection connection,
        long auditId,
        CancellationToken cancellationToken)
    {
        var metrics = new Dictionary<(string, string), double>();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT metric_key, dimensions_json, metric_value FROM metric_summaries WHERE audit_id = @auditId";
        AddParameter(command, "@auditId", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            metrics[(reader.GetString(0), reader.GetString(1))] = reader.GetDouble(2);
        }

        return metrics;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
