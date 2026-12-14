using CrawlForge.Audit.LinkGraph;
using CrawlForge.Audit.Tests.LinkGraph.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Repositories;
using Xunit;

namespace CrawlForge.Audit.Tests.LinkGraph;

/// <summary>
/// Link-graph contract conformance (WP-12-04 contract_tests entry): the real
/// producer output (zone-aware link inventory → link_edges persistence) fed into
/// the real consumer (the graph read model), proving the
/// <c>link_edges.dom_zone</c> non-null invariant, the weighted-equity payload and
/// the whole-graph aggregate analytics payload against the real migrated stack.
/// </summary>
public sealed class LinkGraphConformanceTests : IAsyncLifetime
{
    private LinkGraphTestDatabase _database = null!;
    private LinkZoneInventoryService _inventory = null!;
    private LinkGraphReadModelProvider _readModel = null!;
    private WeightedLinkEquityCalculator _equity = null!;
    private LinkGraphAnalyzer _analyzer = null!;
    private long _auditId;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _database = await LinkGraphTestDatabase.CreateAsync();
        _inventory = new LinkZoneInventoryService(new LinkZoneClassifier(), new TestElementInventoryExtractor());
        _analyzer = new LinkGraphAnalyzer(_database.Provider);
        _readModel = new LinkGraphReadModelProvider(_database.Provider, _analyzer);
        _equity = new WeightedLinkEquityCalculator(_database.Provider);
        _auditId = 600;
        await _database.SeedAuditAsync(_auditId);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _database.DisposeAsync();

    /// <summary>
    /// Runs the real zone-aware inventory over a document with every boilerplate
    /// landmark and persists each classified link exactly as discovery does.
    /// </summary>
    private async Task<IReadOnlyList<LinkEdgeDto>> PersistDiscoveredEdgesAsync()
    {
        var breadcrumb = DomFactory.Element(
            "nav",
            new Dictionary<string, string> { ["aria-label"] = "Breadcrumb" },
            [DomFactory.Anchor("/crumb", "Crumb")]);
        var document = DomFactory.Document(
            DomFactory.Element("header", children: [DomFactory.Anchor("/header-target", "Header link")]),
            breadcrumb,
            DomFactory.Element("nav", children: [DomFactory.Anchor("/nav-target", "Nav link")]),
            DomFactory.Element("main", children: [DomFactory.Anchor("/content-target", "Content link")]),
            DomFactory.Element("aside", children: [DomFactory.Anchor("/sidebar-target", "Sidebar link")]),
            DomFactory.Element("footer", children: [DomFactory.Anchor("/footer-target", "Footer link")]));

        var extracted = await _inventory.ExtractZonedLinksAsync(document);
        var sourceId = await _database.InsertUrlAsync(_auditId, "https://example.com/page", source: DiscoverySource.Seed);
        var repository = new SqlRepository<LinkEdgeDto>(_database.Provider);
        var persisted = new List<LinkEdgeDto>();
        foreach (var link in extracted.Links)
        {
            var targetId = await _database.InsertUrlAsync(
                _auditId, $"https://example.com{link.Href}", depth: 1);
            persisted.Add(await repository.CreateAsync(new LinkEdgeDto(
                0, _auditId, sourceId, $"https://example.com{link.Href}", targetId,
                link.AnchorText, link.RelationFlags, IsInternal: true)
            {
                DomZone = link.Zone,
                ZoneEvidence = link.ZoneEvidence
            }));
        }

        // The source participates in the graph too.
        await _database.InsertUrlAsync(_auditId, "https://example.com/orphan", depth: 2);
        return persisted;
    }

    private async Task<IReadOnlyList<LinkEdgeDto>> LoadEdgesAsync() =>
        (await new SqlRepository<LinkEdgeDto>(_database.Provider)
            .ListAsync(new ListQuery(0, 1000, new Dictionary<string, string> { ["auditId"] = _auditId.ToString() })))
            .Items;

    [Fact]
    public async Task EveryLinkEdgeCarriesADomZoneAndEvidence_ThroughTheRealPersistencePath()
    {
        var persisted = await PersistDiscoveredEdgesAsync();

        Assert.Equal(6, persisted.Count);
        Assert.All(persisted, edge =>
        {
            Assert.NotNull(edge.DomZone);
            Assert.False(string.IsNullOrWhiteSpace(edge.ZoneEvidence));
        });

        // The invariant must also hold when the rows come back from the database.
        var reloaded = await LoadEdgesAsync();
        Assert.Equal(6, reloaded.Count);
        Assert.All(reloaded, edge =>
        {
            Assert.NotNull(edge.DomZone);
            Assert.False(string.IsNullOrWhiteSpace(edge.ZoneEvidence));
        });
    }

    [Fact]
    public async Task ZoneClassificationMatchesTheSpecPrecedenceOnEveryEdge()
    {
        var persisted = await PersistDiscoveredEdgesAsync();

        Assert.Contains(persisted, e => e.AnchorText == "Header link" && e.DomZone == DomZone.Header);
        Assert.Contains(persisted, e => e.AnchorText == "Crumb" && e.DomZone == DomZone.Breadcrumb);
        Assert.Contains(persisted, e => e.AnchorText == "Nav link" && e.DomZone == DomZone.Navigation);
        Assert.Contains(persisted, e => e.AnchorText == "Content link" && e.DomZone == DomZone.MainContent);
        Assert.Contains(persisted, e => e.AnchorText == "Sidebar link" && e.DomZone == DomZone.Sidebar);
        Assert.Contains(persisted, e => e.AnchorText == "Footer link" && e.DomZone == DomZone.Footer);
    }

    [Fact]
    public async Task ReadModelSurfacesZoneAnchorAndEquityOnEveryEdge()
    {
        await PersistDiscoveredEdgesAsync();

        var edges = new List<LinkGraphEdge>();
        await foreach (var edge in _readModel.StreamEdgesAsync(_auditId))
        {
            edges.Add(edge);
        }

        Assert.Equal(6, edges.Count);
        Assert.All(edges, edge =>
        {
            Assert.NotNull(edge.Zone);
            Assert.NotNull(edge.AnchorText);
            Assert.False(string.IsNullOrWhiteSpace(edge.ZoneEvidence));
        });

        // Weighted equity is stamped by the enrichment computation and surfaced.
        var result = await _equity.ComputeFullAsync(_auditId, WeightedLinkEquityCalculator.DefaultZoneWeights);
        foreach (var score in result.Weighted)
        {
            Assert.True(score.Equity > 0);
        }
    }

    [Fact]
    public async Task WeightedEquityPayloadHasOneRowPerUrlUnderTheMandatedKey()
    {
        await PersistDiscoveredEdgesAsync();

        var result = await _equity.ComputeFullAsync(_auditId, WeightedLinkEquityCalculator.DefaultZoneWeights);
        await _equity.PersistAsync(_auditId, result);

        await using var connection = await _database.Provider.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT dimensions_json FROM metric_summaries WHERE audit_id = @audit AND metric_key = @key";
        var auditParameter = command.CreateParameter();
        auditParameter.ParameterName = "@audit";
        auditParameter.Value = _auditId;
        command.Parameters.Add(auditParameter);
        var keyParameter = command.CreateParameter();
        keyParameter.ParameterName = "@key";
        keyParameter.Value = MetricKeys.LinkEquityWeighted;
        command.Parameters.Add(keyParameter);

        var urls = await new SqlRepository<UrlRecordDto>(_database.Provider)
            .ListAsync(new ListQuery(0, 1000, new Dictionary<string, string> { ["auditId"] = _auditId.ToString() }));
        var dimensions = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            dimensions.Add(reader.GetString(0));
        }

        Assert.Equal(urls.Items.Count, dimensions.Count);
        Assert.All(dimensions, json => Assert.Contains("\"percentile\"", json));
    }

    [Fact]
    public async Task GraphAggregateAnalyticsPayloadPersistsWithComponentsDepthAndZones()
    {
        await PersistDiscoveredEdgesAsync();

        var aggregate = await _analyzer.ComputeAggregateAsync(_auditId);
        await _analyzer.PersistAggregateAsync(_auditId, aggregate);

        await using var connection = await _database.Provider.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT metric_key, dimensions_json, metric_value FROM metric_summaries WHERE audit_id = @audit ORDER BY metric_key";
        var auditParameter = command.CreateParameter();
        auditParameter.ParameterName = "@audit";
        auditParameter.Value = _auditId;
        command.Parameters.Add(auditParameter);

        var rows = new Dictionary<string, (string Dimensions, double Value)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows[reader.GetString(0)] = (reader.GetString(1), reader.GetDouble(2));
        }

        // Component counts, depth distribution and zone distribution are all present.
        Assert.Equal(aggregate.ConnectedComponentCount, rows[LinkGraphMetricKeys.ConnectedComponents].Value);
        Assert.Equal(aggregate.OrphanCount, rows[LinkGraphMetricKeys.OrphanCount].Value);
        Assert.True(rows.ContainsKey(LinkGraphMetricKeys.DepthDistribution));
        Assert.True(rows.ContainsKey(LinkGraphMetricKeys.ZoneDistribution));
        Assert.Contains("\"mainContent\"", rows[LinkGraphMetricKeys.ZoneDistribution].Dimensions);
        Assert.Contains("\"breadcrumb\"", rows[LinkGraphMetricKeys.ZoneDistribution].Dimensions);
        Assert.Equal(aggregate.UrlCount, rows[LinkGraphMetricKeys.UrlCount].Value);

        // The read model exposes the same aggregate to the visualization window.
        var snapshot = await _readModel.GetSnapshotAsync(_auditId);
        Assert.Equal(aggregate.ConnectedComponentCount, snapshot.Aggregate.ConnectedComponentCount);
        Assert.Equal(aggregate.ZoneDistribution[DomZone.Breadcrumb], snapshot.Aggregate.ZoneDistribution[DomZone.Breadcrumb]);
    }
}
