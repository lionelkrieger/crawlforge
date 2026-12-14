using CrawlForge.Audit.LinkGraph;
using CrawlForge.Audit.Tests.LinkGraph.Support;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.LinkGraph;

/// <summary>
/// Whole-graph aggregate analytics payload (deliverable 2, CAP-E-X03): depth and
/// zone distributions plus component/orphan counts, persisted under
/// <c>metric_summaries</c> for the visualization window and rewritten
/// idempotently without touching the equity keys owned by the enrichment pass.
/// </summary>
public sealed class LinkGraphAggregatePersistenceTests : IAsyncLifetime
{
    private LinkGraphTestDatabase _database = null!;
    private LinkGraphAnalyzer _analyzer = null!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _database = await LinkGraphTestDatabase.CreateAsync();
        _analyzer = new LinkGraphAnalyzer(_database.Provider);
        await _database.SeedAuditAsync(950);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task SeedAsync()
    {
        var seed = await _database.InsertUrlAsync(950, "https://example.com/", depth: 0, source: DiscoverySource.Seed);
        var first = await _database.InsertUrlAsync(950, "https://example.com/first", depth: 1);
        var second = await _database.InsertUrlAsync(950, "https://example.com/second", depth: 2);
        var orphan = await _database.InsertUrlAsync(950, "https://example.com/orphan", depth: 2);

        await _database.InsertEdgeAsync(950, seed, first, "https://example.com/first", DomZone.MainContent, "content region");
        await _database.InsertEdgeAsync(950, first, second, "https://example.com/second", DomZone.Navigation, "landmark nav");
        await _database.InsertEdgeAsync(950, first, second, "https://example.com/second", DomZone.Footer, "landmark footer");
    }

    private async Task<Dictionary<string, (string Dimensions, double Value)>> LoadMetricsAsync(long auditId)
    {
        await using var connection = await _database.Provider.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT metric_key, dimensions_json, metric_value FROM metric_summaries WHERE audit_id = @audit ORDER BY metric_key";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@audit";
        parameter.Value = auditId;
        command.Parameters.Add(parameter);

        var rows = new Dictionary<string, (string, double)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows[reader.GetString(0)] = (reader.GetString(1), reader.GetDouble(2));
        }

        return rows;
    }

    [Fact]
    public async Task AggregateCarriesComponentDepthAndZoneDistributions()
    {
        await SeedAsync();

        var aggregate = await _analyzer.ComputeAggregateAsync(950);

        Assert.Equal(4, aggregate.UrlCount);
        Assert.Equal(3, aggregate.InternalEdgeCount);
        Assert.Equal(2, aggregate.MaxDepth);
        Assert.Equal(1.25, aggregate.AverageDepth, 10);
        Assert.Equal(2, aggregate.ConnectedComponentCount); // {seed,first,second} + {orphan}
        // The seed is an entry point with no in-links, so it is counted as an
        // orphan too (seeds are marked separately by IsSeed/SeedCount).
        Assert.Equal(2, aggregate.OrphanCount);
        Assert.Equal(2, aggregate.DepthDistribution[2]);
        Assert.Equal(1, aggregate.ZoneDistribution[DomZone.MainContent]);
        Assert.Equal(1, aggregate.ZoneDistribution[DomZone.Navigation]);
        Assert.Equal(1, aggregate.ZoneDistribution[DomZone.Footer]);
    }

    [Fact]
    public async Task PersistWritesTheWholeGraphAnalyticsPayload()
    {
        await SeedAsync();
        var aggregate = await _analyzer.ComputeAggregateAsync(950);

        await _analyzer.PersistAggregateAsync(950, aggregate);

        var rows = await LoadMetricsAsync(950);

        Assert.Equal(aggregate.UrlCount, rows[LinkGraphMetricKeys.UrlCount].Value);
        Assert.Equal(aggregate.OrphanCount, rows[LinkGraphMetricKeys.OrphanCount].Value);
        Assert.Equal(aggregate.OrphanRate, rows[LinkGraphMetricKeys.OrphanRate].Value, 10);
        Assert.Equal(aggregate.ConnectedComponentCount, rows[LinkGraphMetricKeys.ConnectedComponents].Value);
        Assert.Equal(aggregate.MaxDepth, rows[LinkGraphMetricKeys.MaxDepth].Value);
        Assert.Equal(aggregate.AverageDepth, rows[LinkGraphMetricKeys.AverageDepth].Value, 10);
        Assert.Contains("\"2\":2", rows[LinkGraphMetricKeys.DepthDistribution].Dimensions);
        Assert.Contains("\"mainContent\":1", rows[LinkGraphMetricKeys.ZoneDistribution].Dimensions);
        Assert.Contains("\"footer\":1", rows[LinkGraphMetricKeys.ZoneDistribution].Dimensions);
    }

    [Fact]
    public async Task PersistIsIdempotentAndLeavesEquityKeysUntouched()
    {
        await SeedAsync();
        await _database.InsertMetricAsync(950, MetricKeys.LinkEquityWeighted, "{\"urlId\":1,\"percentile\":0.5}", 0.42);

        var aggregate = await _analyzer.ComputeAggregateAsync(950);
        await _analyzer.PersistAggregateAsync(950, aggregate);
        await _analyzer.PersistAggregateAsync(950, aggregate);

        var rows = await LoadMetricsAsync(950);

        Assert.Equal(1, rows.Count(kvp => kvp.Key == LinkGraphMetricKeys.UrlCount));
        Assert.Equal(1, rows.Count(kvp => kvp.Key == LinkGraphMetricKeys.DepthDistribution));
        Assert.Equal(0.42, rows[MetricKeys.LinkEquityWeighted].Value, 10);
    }

    [Fact]
    public async Task EmptyAuditPersistsZeroedAnalytics()
    {
        var aggregate = await _analyzer.ComputeAggregateAsync(950);

        await _analyzer.PersistAggregateAsync(950, aggregate);

        var rows = await LoadMetricsAsync(950);

        Assert.Equal(0, rows[LinkGraphMetricKeys.UrlCount].Value);
        Assert.Equal(0, rows[LinkGraphMetricKeys.ConnectedComponents].Value);
        Assert.Equal(0, rows[LinkGraphMetricKeys.MaxDepth].Value);
        Assert.Equal("{}", rows[LinkGraphMetricKeys.ZoneDistribution].Dimensions);
    }
}
