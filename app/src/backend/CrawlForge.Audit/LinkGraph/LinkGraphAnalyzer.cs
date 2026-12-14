using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.LinkGraph;

/// <summary>
/// Streaming link-graph analyzer (schema catalog: link_edges "supports orphan
/// and graph analysis"). Two bounded passes over the persisted graph — edges
/// then URLs — with compact identifier-keyed state only (no row materialization),
/// satisfying the 500k+ URL scale invariant. Orphan definition: a URL with no
/// internal in-links from another URL (self-loops excluded); seeds are marked so
/// consumers can separate entry points from true orphans. Connected components
/// use iterative union-find (stack-safe at scale).
/// </summary>
public sealed class LinkGraphAnalyzer : ILinkGraphAnalyzer
{
    private readonly IDbProvider _provider;

    /// <summary>Creates the analyzer over the configured provider.</summary>
    /// <param name="provider">The configured database provider.</param>
    public LinkGraphAnalyzer(IDbProvider provider)
    {
        _provider = provider;
    }

    /// <inheritdoc />
    public async Task<LinkGraphAggregate> ComputeAggregateAsync(long auditId, CancellationToken cancellationToken = default)
    {
        var inDegree = new Dictionary<long, long>();
        var outDegree = new Dictionary<long, long>();
        var zoneDistribution = new Dictionary<DomZone, long>();
        var components = new UnionFind();
        long internalEdges = 0;
        long externalEdges = 0;

        // Pass 1: stream edges — degrees, zone distribution, component unions.
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT source_url_id, target_url_id, is_internal, dom_zone FROM link_edges " +
                "WHERE audit_id = @audit ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var source = reader.GetInt64(0);
                var target = reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1);
                var isInternal = reader.GetInt64(2) != 0;
                DomZone? zone = reader.IsDBNull(3) ? null : (DomZone)reader.GetInt64(3);

                if (zone is { } z)
                {
                    zoneDistribution[z] = zoneDistribution.GetValueOrDefault(z) + 1;
                }

                if (!isInternal)
                {
                    externalEdges++;
                    continue;
                }

                internalEdges++;
                outDegree[source] = outDegree.GetValueOrDefault(source) + 1;
                components.Add(source);
                if (target is { } t && t != source)
                {
                    inDegree[t] = inDegree.GetValueOrDefault(t) + 1;
                    components.Union(source, t);
                }
            }
        }

        // Pass 2: stream URLs — counts, orphans, isolated components, depth distribution.
        long urlCount = 0;
        long seedCount = 0;
        long orphanCount = 0;
        long maxInDegree = 0;
        long inDegreeSum = 0;
        var maxDepth = 0;
        long depthSum = 0;
        var depthDistribution = new Dictionary<int, long>();
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT id, discovery_source, depth FROM url_records WHERE audit_id = @audit ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = reader.GetInt64(0);
                var source = (DiscoverySource)reader.GetInt64(1);
                var depth = reader.GetInt32(2);
                urlCount++;
                if (source is DiscoverySource.Seed or DiscoverySource.List)
                {
                    seedCount++;
                }

                var degree = inDegree.GetValueOrDefault(id);
                if (degree == 0)
                {
                    orphanCount++;
                }

                inDegreeSum += degree;
                maxInDegree = Math.Max(maxInDegree, degree);
                maxDepth = Math.Max(maxDepth, depth);
                depthSum += depth;
                depthDistribution[depth] = depthDistribution.GetValueOrDefault(depth) + 1;
                components.Add(id);
            }
        }

        return new LinkGraphAggregate(
            urlCount,
            internalEdges,
            externalEdges,
            orphanCount,
            urlCount == 0 ? 0 : (double)orphanCount / urlCount,
            seedCount,
            urlCount == 0 ? 0 : (double)inDegreeSum / urlCount,
            maxInDegree,
            components.CountRoots(),
            zoneDistribution,
            maxDepth,
            urlCount == 0 ? 0 : (double)depthSum / urlCount,
            depthDistribution);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<OrphanUrlRecord> StreamOrphansAsync(
        long auditId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Pass 1: compact set of internally-linked targets (self-loops excluded).
        var linkedTargets = new HashSet<long>();
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT source_url_id, target_url_id FROM link_edges " +
                "WHERE audit_id = @audit AND is_internal = 1 AND target_url_id IS NOT NULL ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var source = reader.GetInt64(0);
                var target = reader.GetInt64(1);
                if (target != source)
                {
                    linkedTargets.Add(target);
                }
            }
        }

        // Pass 2: stream URLs, yielding those without internal in-links.
        await using var urlConnection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var urlCommand = urlConnection.CreateCommand();
        urlCommand.CommandText =
            "SELECT id, canonical_url, host, depth, discovery_source FROM url_records " +
            "WHERE audit_id = @audit ORDER BY id";
        AddParameter(urlCommand, "@audit", auditId);
        await using var urlReader = await urlCommand.ExecuteReaderAsync(cancellationToken);
        while (await urlReader.ReadAsync(cancellationToken))
        {
            var id = urlReader.GetInt64(0);
            if (linkedTargets.Contains(id))
            {
                continue;
            }

            var discoverySource = (DiscoverySource)urlReader.GetInt64(4);
            yield return new OrphanUrlRecord(
                id,
                urlReader.GetString(1),
                urlReader.GetString(2),
                urlReader.GetInt32(3),
                discoverySource,
                discoverySource is DiscoverySource.Seed or DiscoverySource.List);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<long, int>> ComputeClickDepthsAsync(
        long auditId,
        CancellationToken cancellationToken = default)
    {
        // Index URL identifiers (compact, bounded memory).
        var urlIds = new List<long>();
        var indexById = new Dictionary<long, int>();
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT id FROM url_records WHERE audit_id = @audit ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = reader.GetInt64(0);
                indexById[id] = urlIds.Count;
                urlIds.Add(id);
            }
        }

        var nodeCount = urlIds.Count;
        if (nodeCount == 0)
        {
            return new Dictionary<long, int>();
        }

        // Compact edge arrays (self-loops and unresolved references excluded).
        var sources = new List<int>();
        var targets = new List<int>();
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT source_url_id, target_url_id FROM link_edges " +
                "WHERE audit_id = @audit AND is_internal = 1 AND target_url_id IS NOT NULL ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var sourceId = reader.GetInt64(0);
                var targetId = reader.GetInt64(1);
                if (sourceId == targetId ||
                    !indexById.TryGetValue(sourceId, out var source) ||
                    !indexById.TryGetValue(targetId, out var target))
                {
                    continue;
                }

                sources.Add(source);
                targets.Add(target);
            }
        }

        // CSR adjacency: three int arrays, no per-node object overhead.
        var offsets = new int[nodeCount + 1];
        for (var e = 0; e < sources.Count; e++)
        {
            offsets[sources[e] + 1]++;
        }

        for (var i = 0; i < nodeCount; i++)
        {
            offsets[i + 1] += offsets[i];
        }

        var adjacency = new int[offsets[nodeCount]];
        var cursor = new int[nodeCount];
        Array.Copy(offsets, 0, cursor, 0, nodeCount);
        for (var e = 0; e < sources.Count; e++)
        {
            adjacency[cursor[sources[e]]++] = targets[e];
        }

        // Multi-source BFS from every seed/list entry point.
        var depths = new int[nodeCount];
        Array.Fill(depths, -1);
        var queue = new Queue<int>();
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT id, discovery_source FROM url_records WHERE audit_id = @audit ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = reader.GetInt64(0);
                if ((DiscoverySource)reader.GetInt64(1) is not (DiscoverySource.Seed or DiscoverySource.List))
                {
                    continue;
                }

                if (indexById.TryGetValue(id, out var index) && depths[index] < 0)
                {
                    depths[index] = 0;
                    queue.Enqueue(index);
                }
            }
        }

        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = queue.Dequeue();
            var nextDepth = depths[node] + 1;
            for (var i = offsets[node]; i < offsets[node + 1]; i++)
            {
                var neighbour = adjacency[i];
                if (depths[neighbour] < 0)
                {
                    depths[neighbour] = nextDepth;
                    queue.Enqueue(neighbour);
                }
            }
        }

        var result = new Dictionary<long, int>();
        for (var i = 0; i < nodeCount; i++)
        {
            if (depths[i] >= 0)
            {
                result[urlIds[i]] = depths[i];
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task PersistAggregateAsync(
        long auditId,
        LinkGraphAggregate aggregate,
        CancellationToken cancellationToken = default)
    {
        var rows = new List<MetricRow>
        {
            new(LinkGraphMetricKeys.UrlCount, "{}", aggregate.UrlCount),
            new(LinkGraphMetricKeys.SeedCount, "{}", aggregate.SeedCount),
            new(LinkGraphMetricKeys.OrphanCount, "{}", aggregate.OrphanCount),
            new(LinkGraphMetricKeys.OrphanRate, "{}", aggregate.OrphanRate),
            new(LinkGraphMetricKeys.InternalLinkCount, "{}", aggregate.InternalEdgeCount),
            new(LinkGraphMetricKeys.ExternalLinkCount, "{}", aggregate.ExternalEdgeCount),
            new(LinkGraphMetricKeys.AverageInDegree, "{}", aggregate.AverageInDegree),
            new(LinkGraphMetricKeys.MaxInDegree, "{}", aggregate.MaxInDegree),
            new(LinkGraphMetricKeys.ConnectedComponents, "{}", aggregate.ConnectedComponentCount),
            new(LinkGraphMetricKeys.MaxDepth, "{}", aggregate.MaxDepth),
            new(LinkGraphMetricKeys.AverageDepth, "{}", aggregate.AverageDepth),
            new(
                LinkGraphMetricKeys.DepthDistribution,
                JsonSerializer.Serialize(aggregate.DepthDistribution.OrderBy(kvp => kvp.Key)
                    .ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value)),
                aggregate.UrlCount),
            new(
                LinkGraphMetricKeys.ZoneDistribution,
                JsonSerializer.Serialize(aggregate.ZoneDistribution
                    .ToDictionary(kvp => DomZoneWireKey(kvp.Key), kvp => kvp.Value)),
                aggregate.ZoneDistribution.Values.Sum())
        };

        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var key in AggregateMetricKeys)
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

    /// <summary>Metric keys owned by <see cref="PersistAggregateAsync"/> (deleted before rewrite).</summary>
    private static readonly string[] AggregateMetricKeys =
    [
        LinkGraphMetricKeys.UrlCount,
        LinkGraphMetricKeys.SeedCount,
        LinkGraphMetricKeys.OrphanCount,
        LinkGraphMetricKeys.OrphanRate,
        LinkGraphMetricKeys.InternalLinkCount,
        LinkGraphMetricKeys.ExternalLinkCount,
        LinkGraphMetricKeys.AverageInDegree,
        LinkGraphMetricKeys.MaxInDegree,
        LinkGraphMetricKeys.ConnectedComponents,
        LinkGraphMetricKeys.MaxDepth,
        LinkGraphMetricKeys.AverageDepth,
        LinkGraphMetricKeys.DepthDistribution,
        LinkGraphMetricKeys.ZoneDistribution
    ];

    /// <summary>
    /// Stable zone key used by the persisted zone distribution; matches the REST
    /// graph/link wire projection (additive, never repurposed).
    /// </summary>
    internal static string DomZoneWireKey(DomZone zone) => zone switch
    {
        DomZone.Header => "header",
        DomZone.Navigation => "navigation",
        DomZone.MainContent => "mainContent",
        DomZone.Sidebar => "sidebar",
        DomZone.Footer => "footer",
        DomZone.Breadcrumb => "breadcrumb",
        _ => "other"
    };

    private sealed record MetricRow(string MetricKey, string DimensionsJson, double Value);

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    /// <summary>
    /// Iterative union-find over URL identifiers: path compression without
    /// recursion (stack-safe at 500k+ nodes), union by size. Memory is compact
    /// identifier-keyed dictionaries only.
    /// </summary>
    private sealed class UnionFind
    {
        private readonly Dictionary<long, long> _parent = [];
        private readonly Dictionary<long, int> _size = [];

        public void Add(long node)
        {
            if (!_parent.ContainsKey(node))
            {
                _parent[node] = node;
                _size[node] = 1;
            }
        }

        public void Union(long a, long b)
        {
            // Endpoints may appear first as targets; ensure both exist.
            Add(a);
            Add(b);
            var rootA = Find(a);
            var rootB = Find(b);
            if (rootA == rootB)
            {
                return;
            }

            if (_size[rootA] < _size[rootB])
            {
                (rootA, rootB) = (rootB, rootA);
            }

            _parent[rootB] = rootA;
            _size[rootA] += _size[rootB];
        }

        public long CountRoots()
        {
            long roots = 0;
            foreach (var (node, parent) in _parent)
            {
                if (node == parent)
                {
                    roots++;
                }
            }

            return roots;
        }

        private long Find(long node)
        {
            var root = node;
            while (_parent[root] != root)
            {
                root = _parent[root];
            }

            // Iterative path compression.
            var current = node;
            while (_parent[current] != root)
            {
                var next = _parent[current];
                _parent[current] = root;
                current = next;
            }

            return root;
        }
    }
}
