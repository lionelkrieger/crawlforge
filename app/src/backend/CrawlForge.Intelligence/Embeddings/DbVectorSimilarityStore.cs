using System.Data.Common;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Intelligence.Embeddings;

/// <summary>
/// One bounded cosine-similarity pair read from the vector store
/// (FS-CRAWL-002 §12.4). <see cref="SourceUrlId"/> is always less than
/// <see cref="TargetUrlId"/>; the pipeline expands both directions.
/// </summary>
/// <param name="SourceUrlId">Lower URL identifier of the pair.</param>
/// <param name="TargetUrlId">Higher URL identifier of the pair.</param>
/// <param name="Similarity">Cosine similarity.</param>
public sealed record VectorSimilarityPair(long SourceUrlId, long TargetUrlId, double Similarity);

/// <summary>
/// Vector-similarity store port (FS-CRAWL-002 §12.4): cosine similarity is
/// executed through the database provider's vector-similarity capability
/// (§2.4) on both providers, and queries are bounded by a similarity window
/// so the result set stays top-K shaped rather than a full cross join.
/// The default implementation is <see cref="DbVectorSimilarityStore"/>.
/// </summary>
public interface IVectorSimilarityStore
{
    /// <summary>
    /// Loads every stored-embedding pair whose cosine similarity falls in
    /// [minSimilarity, maxSimilarityExclusive), ordered by descending score.
    /// </summary>
    /// <param name="auditId">Audit reference.</param>
    /// <param name="minSimilarity">Inclusive lower bound.</param>
    /// <param name="maxSimilarityExclusive">Exclusive upper bound.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Bounded similarity pairs.</returns>
    Task<IReadOnlyList<VectorSimilarityPair>> LoadPairsAsync(
        long auditId,
        double minSimilarity,
        double maxSimilarityExclusive,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads cosine similarities for specific existing-link pairs only
    /// (the low-relevance pass, §12.5). Pairs without a stored vector on both
    /// sides are absent from the result.
    /// </summary>
    /// <param name="auditId">Audit reference.</param>
    /// <param name="edges">Source/target URL pairs to score.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Similarity by (source, target) pair.</returns>
    Task<IReadOnlyDictionary<(long Source, long Target), double>> LoadEdgeSimilaritiesAsync(
        long auditId,
        IReadOnlyCollection<(long Source, long Target)> edges,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Database-backed vector-similarity store (FS-CRAWL-002 §12.4): executes
/// cosine similarity through the configured provider's vector-similarity
/// capability — <c>vec_cosine</c> over JSON-extracted payload vectors on the
/// embedded provider, <see cref="MySqlDialect.CosineSimilaritySql"/> on the
/// external provider. Reads only the local <c>url_embeddings</c> table; no
/// remote vector service is ever consulted (exclusion E7). Malformed payload
/// vectors yield SQL NULL and are skipped, never fatal.
/// </summary>
public sealed class DbVectorSimilarityStore : IVectorSimilarityStore
{
    private const int EdgeChunkSize = 100;

    private readonly IDbProvider _provider;

    /// <summary>Creates the store over a database provider.</summary>
    /// <param name="provider">Configured database provider (both providers supported).</param>
    public DbVectorSimilarityStore(IDbProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VectorSimilarityPair>> LoadPairsAsync(
        long auditId,
        double minSimilarity,
        double maxSimilarityExclusive,
        CancellationToken cancellationToken = default)
    {
        using var connection = await _provider.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = BuildPairsSql();
        AddParameter(command, "@auditId", auditId);
        AddParameter(command, "@min", minSimilarity);
        AddParameter(command, "@max", maxSimilarityExclusive);

        var pairs = new List<VectorSimilarityPair>();
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (reader.IsDBNull(2))
            {
                continue;
            }

            pairs.Add(new VectorSimilarityPair(reader.GetInt64(0), reader.GetInt64(1), reader.GetDouble(2)));
        }

        return pairs;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<(long Source, long Target), double>> LoadEdgeSimilaritiesAsync(
        long auditId,
        IReadOnlyCollection<(long Source, long Target)> edges,
        CancellationToken cancellationToken = default)
    {
        var results = new Dictionary<(long Source, long Target), double>();
        var pending = edges.Where(edge => edge.Source != edge.Target).Distinct().ToList();
        if (pending.Count == 0)
        {
            return results;
        }

        var scoreExpression = BuildScoreExpression();
        foreach (var chunk in pending.Chunk(EdgeChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var connection = await _provider.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            var conditions = new List<string>(chunk.Length);
            for (var i = 0; i < chunk.Length; i++)
            {
                conditions.Add($"(a.`url_id` = @s{i} AND b.`url_id` = @t{i})");
                AddParameter(command, $"@s{i}", chunk[i].Source);
                AddParameter(command, $"@t{i}", chunk[i].Target);
            }

            command.CommandText =
                $"SELECT a.`url_id`, b.`url_id`, {scoreExpression} AS `score` " +
                "FROM `url_embeddings` a JOIN `url_embeddings` b ON a.`audit_id` = b.`audit_id` " +
                $"WHERE a.`audit_id` = @auditId AND ({string.Join(" OR ", conditions)})";
            AddParameter(command, "@auditId", auditId);

            using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (reader.IsDBNull(2))
                {
                    continue;
                }

                results[(reader.GetInt64(0), reader.GetInt64(1))] = reader.GetDouble(2);
            }
        }

        return results;
    }

    private string BuildScoreExpression()
    {
        var vectorA = PayloadVectorExpression("a");
        var vectorB = PayloadVectorExpression("b");
        return _provider.Kind == DatabaseProviderKind.MySql
            ? MySqlCosineSql(vectorA, vectorB)
            : $"vec_cosine({vectorA}, {vectorB})";
    }

    /// <summary>
    /// MySQL cosine rendering (provider capability, §2.4). MySQL has no native
    /// vector type, so JSON arrays are expanded with <c>JSON_TABLE</c>. This
    /// mirrors <c>MySqlDialect.CosineSimilaritySql</c> (Data.MySql); the
    /// Intelligence project carries no Data.MySql reference, so the expression
    /// is rendered locally. Both branches are provider-agnostic at the storage
    /// layer (precedence rule 6).
    /// </summary>
    /// <param name="vectorAExpression">SQL expression yielding the first JSON array.</param>
    /// <param name="vectorBExpression">SQL expression yielding the second JSON array.</param>
    /// <returns>A scalar subquery computing cosine similarity.</returns>
    private static string MySqlCosineSql(string vectorAExpression, string vectorBExpression) =>
        "(SELECT SUM(`a`.`v` * `b`.`v`) / NULLIF(SQRT(SUM(`a`.`v` * `a`.`v`)) * SQRT(SUM(`b`.`v` * `b`.`v`)), 0) " +
        $"FROM JSON_TABLE({vectorAExpression}, '$[*]' COLUMNS (`ord` FOR ORDINALITY, `v` DOUBLE PATH '$')) AS `a` " +
        $"JOIN JSON_TABLE({vectorBExpression}, '$[*]' COLUMNS (`ord` FOR ORDINALITY, `v` DOUBLE PATH '$')) AS `b` ON `b`.`ord` = `a`.`ord`)";

    private string BuildPairsSql()
    {
        var scoreExpression = BuildScoreExpression();
        if (_provider.Kind == DatabaseProviderKind.MySql)
        {
            // MySQL cannot reference a SELECT alias in WHERE; HAVING applies the
            // same bounded window without a GROUP BY.
            return
                "SELECT a.`url_id`, b.`url_id`, " + scoreExpression + " AS `score` " +
                "FROM `url_embeddings` a JOIN `url_embeddings` b ON a.`audit_id` = b.`audit_id` AND a.`url_id` < b.`url_id` " +
                "WHERE a.`audit_id` = @auditId " +
                "HAVING `score` >= @min AND `score` < @max " +
                "ORDER BY `score` DESC";
        }

        return
            "SELECT a.`url_id`, b.`url_id`, " + scoreExpression + " AS `score` " +
            "FROM `url_embeddings` a JOIN `url_embeddings` b ON a.`audit_id` = b.`audit_id` AND a.`url_id` < b.`url_id` " +
            "WHERE a.`audit_id` = @auditId " +
            "AND " + scoreExpression + " >= @min " +
            "AND " + scoreExpression + " < @max " +
            "ORDER BY `score` DESC";
    }

    private static string PayloadVectorExpression(string tableAlias) =>
        $"json_extract({tableAlias}.`embedding_payload_json`, '$.values')";

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
