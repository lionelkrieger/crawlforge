using System.Data.Common;
using System.Runtime.CompilerServices;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.LinkGraph;

/// <summary>
/// Per-URL navigation/breadcrumb degree profile (CAP-E-126, CAP-E-127).
/// </summary>
/// <param name="UrlId">url_records identifier.</param>
/// <param name="NavigationInLinks">Navigation-zone internal in-links.</param>
/// <param name="NavigationOutLinks">Navigation-zone internal out-links.</param>
/// <param name="BreadcrumbInLinks">Breadcrumb-zone internal in-links.</param>
/// <param name="BreadcrumbOutLinks">Breadcrumb-zone internal out-links.</param>
public sealed record UrlZoneDegreeProfile(
    long UrlId,
    long NavigationInLinks,
    long NavigationOutLinks,
    long BreadcrumbInLinks,
    long BreadcrumbOutLinks);

/// <summary>
/// Site-wide navigation and breadcrumb structure analysis (CAP-E-126, CAP-E-127).
/// </summary>
/// <param name="NavigationEdgeCount">Navigation-zone internal edges.</param>
/// <param name="NavigationEdgeShare">Navigation edges / all internal edges (0 when empty).</param>
/// <param name="NavigationOnlyTargetCount">URLs whose only internal in-links are navigation-zone.</param>
/// <param name="BreadcrumbEdgeCount">Breadcrumb-zone internal edges.</param>
/// <param name="BreadcrumbTargetCount">Distinct URLs targeted by breadcrumb-zone edges.</param>
public sealed record LinkStructureAnalysis(
    long NavigationEdgeCount,
    double NavigationEdgeShare,
    long NavigationOnlyTargetCount,
    long BreadcrumbEdgeCount,
    long BreadcrumbTargetCount);

/// <summary>
/// Navigation and breadcrumb analysis over the persisted link graph
/// (CAP-E-126, CAP-E-127). Streams rows with compact identifier-keyed state only.
/// </summary>
public interface ILinkStructureAnalyzer
{
    /// <summary>Computes the site-wide navigation/breadcrumb analysis.</summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The structure analysis.</returns>
    Task<LinkStructureAnalysis> AnalyzeAsync(long auditId, CancellationToken cancellationToken = default);

    /// <summary>Streams per-URL navigation/breadcrumb degree profiles in url_records id order.</summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Profiles for URLs with at least one navigation or breadcrumb edge.</returns>
    IAsyncEnumerable<UrlZoneDegreeProfile> StreamZoneDegreeProfilesAsync(long auditId, CancellationToken cancellationToken = default);

    /// <summary>Persists the navigation/breadcrumb analytics under <c>metric_summaries</c> (idempotent).</summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="analysis">The analysis to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the rows are durable.</returns>
    Task PersistAsync(long auditId, LinkStructureAnalysis analysis, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default implementation of <see cref="ILinkStructureAnalyzer"/> over the configured
/// database provider.
/// </summary>
public sealed class LinkStructureAnalyzer : ILinkStructureAnalyzer
{
    private readonly IDbProvider _provider;

    /// <summary>Creates the analyzer.</summary>
    /// <param name="provider">The configured database provider.</param>
    public LinkStructureAnalyzer(IDbProvider provider)
    {
        _provider = provider;
    }

    /// <inheritdoc />
    public async Task<LinkStructureAnalysis> AnalyzeAsync(long auditId, CancellationToken cancellationToken = default)
    {
        long internalEdges = 0;
        long navigationEdges = 0;
        long breadcrumbEdges = 0;
        var breadcrumbTargets = new HashSet<long>();
        var totalInDegree = new Dictionary<long, long>();
        var navigationInDegree = new Dictionary<long, long>();

        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT source_url_id, target_url_id, dom_zone FROM link_edges " +
            "WHERE audit_id = @audit AND is_internal = 1 AND target_url_id IS NOT NULL ORDER BY id";
        AddParameter(command, "@audit", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var source = reader.GetInt64(0);
            var target = reader.GetInt64(1);
            var zone = reader.IsDBNull(2) ? (DomZone?)null : (DomZone)reader.GetInt64(2);
            internalEdges++;
            if (source == target)
            {
                continue;
            }

            totalInDegree[target] = totalInDegree.GetValueOrDefault(target) + 1;
            if (zone == DomZone.Navigation)
            {
                navigationEdges++;
                navigationInDegree[target] = navigationInDegree.GetValueOrDefault(target) + 1;
            }
            else if (zone == DomZone.Breadcrumb)
            {
                breadcrumbEdges++;
                breadcrumbTargets.Add(target);
            }
        }

        long navigationOnlyTargets = 0;
        foreach (var (target, navigationIn) in navigationInDegree)
        {
            if (navigationIn > 0 && navigationIn == totalInDegree.GetValueOrDefault(target))
            {
                navigationOnlyTargets++;
            }
        }

        return new LinkStructureAnalysis(
            navigationEdges,
            internalEdges == 0 ? 0 : (double)navigationEdges / internalEdges,
            navigationOnlyTargets,
            breadcrumbEdges,
            breadcrumbTargets.Count);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<UrlZoneDegreeProfile> StreamZoneDegreeProfilesAsync(
        long auditId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var navigationIn = new Dictionary<long, long>();
        var navigationOut = new Dictionary<long, long>();
        var breadcrumbIn = new Dictionary<long, long>();
        var breadcrumbOut = new Dictionary<long, long>();

        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT source_url_id, target_url_id, dom_zone FROM link_edges " +
                "WHERE audit_id = @audit AND is_internal = 1 ORDER BY id";
            AddParameter(command, "@audit", auditId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var source = reader.GetInt64(0);
                var target = reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1);
                var zone = reader.IsDBNull(2) ? (DomZone?)null : (DomZone)reader.GetInt64(2);
                if (zone is not (DomZone.Navigation or DomZone.Breadcrumb))
                {
                    continue;
                }

                if (zone == DomZone.Navigation)
                {
                    navigationOut[source] = navigationOut.GetValueOrDefault(source) + 1;
                    if (target is { } t)
                    {
                        navigationIn[t] = navigationIn.GetValueOrDefault(t) + 1;
                    }
                }
                else
                {
                    breadcrumbOut[source] = breadcrumbOut.GetValueOrDefault(source) + 1;
                    if (target is { } t)
                    {
                        breadcrumbIn[t] = breadcrumbIn.GetValueOrDefault(t) + 1;
                    }
                }
            }
        }

        var touched = new HashSet<long>(navigationIn.Keys);
        touched.UnionWith(navigationOut.Keys);
        touched.UnionWith(breadcrumbIn.Keys);
        touched.UnionWith(breadcrumbOut.Keys);

        await using var urlConnection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var urlCommand = urlConnection.CreateCommand();
        urlCommand.CommandText = "SELECT id FROM url_records WHERE audit_id = @audit ORDER BY id";
        AddParameter(urlCommand, "@audit", auditId);
        await using var urlReader = await urlCommand.ExecuteReaderAsync(cancellationToken);
        while (await urlReader.ReadAsync(cancellationToken))
        {
            var id = urlReader.GetInt64(0);
            if (!touched.Contains(id))
            {
                continue;
            }

            yield return new UrlZoneDegreeProfile(
                id,
                navigationIn.GetValueOrDefault(id),
                navigationOut.GetValueOrDefault(id),
                breadcrumbIn.GetValueOrDefault(id),
                breadcrumbOut.GetValueOrDefault(id));
        }
    }

    /// <inheritdoc />
    public async Task PersistAsync(
        long auditId,
        LinkStructureAnalysis analysis,
        CancellationToken cancellationToken = default)
    {
        var rows = new List<MetricRow>
        {
            new(LinkGraphMetricKeys.NavigationEdgeCount, "{}", analysis.NavigationEdgeCount),
            new(LinkGraphMetricKeys.NavigationEdgeShare, "{}", analysis.NavigationEdgeShare),
            new(LinkGraphMetricKeys.NavigationOnlyTargetCount, "{}", analysis.NavigationOnlyTargetCount),
            new(LinkGraphMetricKeys.BreadcrumbEdgeCount, "{}", analysis.BreadcrumbEdgeCount),
            new(LinkGraphMetricKeys.BreadcrumbTargetCount, "{}", analysis.BreadcrumbTargetCount)
        };

        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var key in StructureMetricKeys)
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

    private static readonly string[] StructureMetricKeys =
    [
        LinkGraphMetricKeys.NavigationEdgeCount,
        LinkGraphMetricKeys.NavigationEdgeShare,
        LinkGraphMetricKeys.NavigationOnlyTargetCount,
        LinkGraphMetricKeys.BreadcrumbEdgeCount,
        LinkGraphMetricKeys.BreadcrumbTargetCount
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
