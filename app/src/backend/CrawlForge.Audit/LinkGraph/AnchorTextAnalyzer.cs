using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.LinkGraph;

/// <summary>
/// Local options for <see cref="AnchorTextAnalyzer"/> (CAP-E-125).
/// </summary>
/// <param name="TopAnchorCount">Maximum entries returned in <see cref="AnchorTextAnalysis.TopAnchors"/>.</param>
/// <param name="OverOptimizedTargetThreshold">
/// Anchor texts targeting at least this many distinct URLs count as over-optimized
/// (exact-match anchor distribution across many targets).</param>
/// <param name="GenericAnchorTexts">Generic-phrase set; null uses the bundled defaults.</param>
public sealed record AnchorTextOptions(
    int TopAnchorCount = 20,
    int OverOptimizedTargetThreshold = 5,
    IReadOnlySet<string>? GenericAnchorTexts = null);

/// <summary>
/// One anchor text and how widely it is used.
/// </summary>
/// <param name="AnchorText">The visible anchor text.</param>
/// <param name="EdgeCount">Edges carrying the text.</param>
/// <param name="DistinctTargetCount">Distinct target URLs the text points at.</param>
public sealed record AnchorTextUse(string AnchorText, long EdgeCount, long DistinctTargetCount);

/// <summary>
/// Site-wide anchor-text analysis (CAP-E-125): coverage, empty anchors, distinct
/// vocabulary, generic phrases, over-optimized distribution, and the heaviest
/// anchor texts.
/// </summary>
/// <param name="TotalEdges">All link edges of the audit.</param>
/// <param name="EdgesWithAnchorText">Edges carrying non-empty anchor text.</param>
/// <param name="EmptyAnchorEdges">Edges with missing or empty anchor text.</param>
/// <param name="DistinctAnchorCount">Distinct non-empty anchor texts.</param>
/// <param name="GenericAnchorEdgeCount">Edges whose anchor text is a generic phrase.</param>
/// <param name="OverOptimizedAnchorEdgeCount">Edges whose anchor text spans at or above the threshold.</param>
/// <param name="Coverage">EdgesWithAnchorText / TotalEdges (0 when empty).</param>
/// <param name="TopAnchors">Heaviest anchor texts by edge count.</param>
public sealed record AnchorTextAnalysis(
    long TotalEdges,
    long EdgesWithAnchorText,
    long EmptyAnchorEdges,
    long DistinctAnchorCount,
    long GenericAnchorEdgeCount,
    long OverOptimizedAnchorEdgeCount,
    double Coverage,
    IReadOnlyList<AnchorTextUse> TopAnchors);

/// <summary>
/// Per-URL anchor-text profile: the distinct anchor texts used to link to the URL
/// (inlinks) and the distinct anchor texts the URL uses outbound (outlinks).
/// </summary>
/// <param name="UrlId">url_records identifier.</param>
/// <param name="InlinkAnchors">Distinct inbound anchor texts, ordinal order.</param>
/// <param name="OutlinkAnchors">Distinct outbound anchor texts, ordinal order.</param>
public sealed record UrlAnchorTextProfile(
    long UrlId,
    IReadOnlyList<string> InlinkAnchors,
    IReadOnlyList<string> OutlinkAnchors);

/// <summary>
/// Anchor-text analysis over the persisted link graph (CAP-E-125). All passes
/// stream rows with compact identifier/string-keyed state only — no full-row
/// materialization — preserving the 500k+ URL scale invariant.
/// </summary>
public interface IAnchorTextAnalyzer
{
    /// <summary>Computes the site-wide anchor-text analysis.</summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="options">Local options; null uses the documented defaults.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The anchor-text analysis.</returns>
    Task<AnchorTextAnalysis> AnalyzeAsync(long auditId, AnchorTextOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>Streams per-URL anchor profiles in url_records id order.</summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Profiles for URLs with at least one inlink or outlink anchor.</returns>
    IAsyncEnumerable<UrlAnchorTextProfile> StreamUrlProfilesAsync(long auditId, CancellationToken cancellationToken = default);

    /// <summary>Persists the anchor-text analytics under <c>metric_summaries</c> (idempotent).</summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="analysis">The analysis to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the rows are durable.</returns>
    Task PersistAsync(long auditId, AnchorTextAnalysis analysis, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default implementation of <see cref="IAnchorTextAnalyzer"/> over the configured
/// database provider.
/// </summary>
public sealed class AnchorTextAnalyzer : IAnchorTextAnalyzer
{
    /// <summary>
    /// Bundled generic anchor phrases (offline, deterministic; never fetched).
    /// These are the calls-to-action that carry no topical signal for the target.
    /// </summary>
    public static readonly IReadOnlySet<string> DefaultGenericAnchorTexts = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase)
    {
        "click here", "click", "here", "read more", "learn more", "more", "link",
        "website", "site", "details", "this", "continue", "go", "download", "this article"
    };

    private readonly IDbProvider _provider;

    /// <summary>Creates the analyzer.</summary>
    /// <param name="provider">The configured database provider.</param>
    public AnchorTextAnalyzer(IDbProvider provider)
    {
        _provider = provider;
    }

    /// <inheritdoc />
    public async Task<AnchorTextAnalysis> AnalyzeAsync(
        long auditId,
        AnchorTextOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new AnchorTextOptions();
        var generic = options.GenericAnchorTexts ?? DefaultGenericAnchorTexts;

        long totalEdges = 0;
        long edgesWithAnchorText = 0;
        long emptyAnchorEdges = 0;
        long genericAnchorEdgeCount = 0;
        var edgeCountByAnchor = new Dictionary<string, long>(StringComparer.Ordinal);
        var targetsByAnchor = new Dictionary<string, HashSet<long>>(StringComparer.Ordinal);

        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT target_url_id, anchor_text FROM link_edges WHERE audit_id = @audit ORDER BY id";
        AddParameter(command, "@audit", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            totalEdges++;
            if (reader.IsDBNull(1) || string.IsNullOrWhiteSpace(reader.GetString(1)))
            {
                emptyAnchorEdges++;
                continue;
            }

            var anchor = reader.GetString(1).Trim();
            if (anchor.Length == 0)
            {
                emptyAnchorEdges++;
                continue;
            }

            edgesWithAnchorText++;
            if (generic.Contains(anchor))
            {
                genericAnchorEdgeCount++;
            }

            edgeCountByAnchor[anchor] = edgeCountByAnchor.GetValueOrDefault(anchor) + 1;
            if (!targetsByAnchor.TryGetValue(anchor, out var targets))
            {
                targets = new HashSet<long>();
                targetsByAnchor[anchor] = targets;
            }

            if (!reader.IsDBNull(0))
            {
                targets.Add(reader.GetInt64(0));
            }
        }

        long overOptimized = 0;
        foreach (var (anchor, targets) in targetsByAnchor)
        {
            if (targets.Count >= options.OverOptimizedTargetThreshold)
            {
                overOptimized += edgeCountByAnchor[anchor];
            }
        }

        var topAnchors = edgeCountByAnchor
            .Select(kvp => new AnchorTextUse(kvp.Key, kvp.Value, targetsByAnchor[kvp.Key].Count))
            .OrderByDescending(use => use.EdgeCount)
            .ThenBy(use => use.AnchorText, StringComparer.Ordinal)
            .Take(options.TopAnchorCount)
            .ToList();

        return new AnchorTextAnalysis(
            totalEdges,
            edgesWithAnchorText,
            emptyAnchorEdges,
            edgeCountByAnchor.Count,
            genericAnchorEdgeCount,
            overOptimized,
            totalEdges == 0 ? 0 : (double)edgesWithAnchorText / totalEdges,
            topAnchors);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<UrlAnchorTextProfile> StreamUrlProfilesAsync(
        long auditId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var outlinks = new Dictionary<long, HashSet<string>>();
        var inlinks = new Dictionary<long, HashSet<string>>();

        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT source_url_id, target_url_id, anchor_text FROM link_edges " +
                "WHERE audit_id = @audit ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.IsDBNull(2) || string.IsNullOrWhiteSpace(reader.GetString(2)))
                {
                    continue;
                }

                var anchor = reader.GetString(2).Trim();
                if (anchor.Length == 0)
                {
                    continue;
                }

                var source = reader.GetInt64(0);
                if (!outlinks.TryGetValue(source, out var outbound))
                {
                    outbound = new HashSet<string>(StringComparer.Ordinal);
                    outlinks[source] = outbound;
                }

                outbound.Add(anchor);

                if (reader.IsDBNull(1))
                {
                    continue;
                }

                var target = reader.GetInt64(1);
                if (!inlinks.TryGetValue(target, out var inbound))
                {
                    inbound = new HashSet<string>(StringComparer.Ordinal);
                    inlinks[target] = inbound;
                }

                inbound.Add(anchor);
            }
        }

        await using var urlConnection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var urlCommand = urlConnection.CreateCommand();
        urlCommand.CommandText = "SELECT id FROM url_records WHERE audit_id = @audit ORDER BY id";
        AddParameter(urlCommand, "@audit", auditId);
        await using var urlReader = await urlCommand.ExecuteReaderAsync(cancellationToken);
        while (await urlReader.ReadAsync(cancellationToken))
        {
            var id = urlReader.GetInt64(0);
            if (!outlinks.ContainsKey(id) && !inlinks.ContainsKey(id))
            {
                continue;
            }

            yield return new UrlAnchorTextProfile(
                id,
                inlinks.TryGetValue(id, out var inbound) ? inbound.Order(StringComparer.Ordinal).ToArray() : [],
                outlinks.TryGetValue(id, out var outbound) ? outbound.Order(StringComparer.Ordinal).ToArray() : []);
        }
    }

    /// <inheritdoc />
    public async Task PersistAsync(
        long auditId,
        AnchorTextAnalysis analysis,
        CancellationToken cancellationToken = default)
    {
        var rows = new List<MetricRow>
        {
            new(LinkGraphMetricKeys.AnchorTextCoverage, "{}", analysis.Coverage),
            new(LinkGraphMetricKeys.EmptyAnchorCount, "{}", analysis.EmptyAnchorEdges),
            new(LinkGraphMetricKeys.DistinctAnchorCount, "{}", analysis.DistinctAnchorCount),
            new(LinkGraphMetricKeys.GenericAnchorCount, "{}", analysis.GenericAnchorEdgeCount),
            new(LinkGraphMetricKeys.OverOptimizedAnchorCount, "{}", analysis.OverOptimizedAnchorEdgeCount)
        };

        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var key in AnchorMetricKeys)
        {
            await using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM metric_summaries WHERE audit_id = @audit AND metric_key = @key";
            AddParameter(delete, "@audit", auditId);
            AddParameter(delete, "@key", key);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var row in rows)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                "INSERT INTO metric_summaries (audit_id, metric_key, dimensions_json, metric_value) " +
                "VALUES (@audit, @key, @dimensions, @value)";
            AddParameter(command, "@audit", auditId);
            AddParameter(command, "@key", row.MetricKey);
            AddParameter(command, "@dimensions", row.DimensionsJson);
            AddParameter(command, "@value", row.Value);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static readonly string[] AnchorMetricKeys =
    [
        LinkGraphMetricKeys.AnchorTextCoverage,
        LinkGraphMetricKeys.EmptyAnchorCount,
        LinkGraphMetricKeys.DistinctAnchorCount,
        LinkGraphMetricKeys.GenericAnchorCount,
        LinkGraphMetricKeys.OverOptimizedAnchorCount
    ];

    private sealed record MetricRow(string MetricKey, string DimensionsJson, double Value);

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
