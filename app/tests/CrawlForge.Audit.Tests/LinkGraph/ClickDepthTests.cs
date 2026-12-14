using CrawlForge.Audit.LinkGraph;
using CrawlForge.Audit.Tests.LinkGraph.Support;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.LinkGraph;

/// <summary>
/// Click depth (CAP-E-120): minimum internal-link hops from any seed/list entry
/// point, surfaced on every read-model node. Orphans and unreachable URLs are
/// null; self-loops never shorten a path.
/// </summary>
public sealed class ClickDepthTests : IAsyncLifetime
{
    private LinkGraphTestDatabase _database = null!;
    private LinkGraphAnalyzer _analyzer = null!;
    private LinkGraphReadModelProvider _readModel = null!;
    private long _seed;
    private long _first;
    private long _second;
    private long _orphan;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _database = await LinkGraphTestDatabase.CreateAsync();
        _analyzer = new LinkGraphAnalyzer(_database.Provider);
        _readModel = new LinkGraphReadModelProvider(_database.Provider, _analyzer);
        await _database.SeedAuditAsync(700);

        _seed = await _database.InsertUrlAsync(700, "https://example.com/", source: DiscoverySource.Seed);
        _first = await _database.InsertUrlAsync(700, "https://example.com/first", depth: 1);
        _second = await _database.InsertUrlAsync(700, "https://example.com/second", depth: 2);
        _orphan = await _database.InsertUrlAsync(700, "https://example.com/orphan", depth: 3);

        await _database.InsertEdgeAsync(700, _seed, _first, "https://example.com/first", DomZone.MainContent);
        await _database.InsertEdgeAsync(700, _first, _second, "https://example.com/second", DomZone.Navigation);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task ClickDepthIsTheMinimumHopCountFromAnySeed()
    {
        var depths = await _analyzer.ComputeClickDepthsAsync(700);

        Assert.Equal(0, depths[_seed]);
        Assert.Equal(1, depths[_first]);
        Assert.Equal(2, depths[_second]);
        Assert.False(depths.ContainsKey(_orphan));
    }

    [Fact]
    public async Task EverySeedIsAZeroDepthSource()
    {
        var extraSeed = await _database.InsertUrlAsync(700, "https://example.com/extra-seed", source: DiscoverySource.Seed);
        await _database.InsertEdgeAsync(700, extraSeed, _second, "https://example.com/second", DomZone.MainContent);

        var depths = await _analyzer.ComputeClickDepthsAsync(700);

        Assert.Equal(0, depths[extraSeed]);
        // The shorter path wins.
        Assert.Equal(1, depths[_second]);
    }

    [Fact]
    public async Task ListInputsAreSeedSourcesToo()
    {
        var listEntry = await _database.InsertUrlAsync(700, "https://example.com/list", source: DiscoverySource.List);
        await _database.InsertEdgeAsync(700, listEntry, _orphan, "https://example.com/orphan", DomZone.MainContent);

        var depths = await _analyzer.ComputeClickDepthsAsync(700);

        Assert.Equal(0, depths[listEntry]);
        Assert.Equal(1, depths[_orphan]);
    }

    [Fact]
    public async Task SelfLoopsDoNotBreakOrShortenPaths()
    {
        await _database.InsertEdgeAsync(700, _first, _first, "https://example.com/first", DomZone.MainContent);

        var depths = await _analyzer.ComputeClickDepthsAsync(700);

        Assert.Equal(1, depths[_first]);
    }

    [Fact]
    public async Task ReadModelNodesCarryClickDepthAndNullForUnreachableUrls()
    {
        var nodes = new List<LinkGraphNode>();
        await foreach (var node in _readModel.StreamNodesAsync(700))
        {
            nodes.Add(node);
        }

        Assert.Equal(0, nodes.Single(n => n.UrlId == _seed).ClickDepth);
        Assert.Equal(1, nodes.Single(n => n.UrlId == _first).ClickDepth);
        Assert.Equal(2, nodes.Single(n => n.UrlId == _second).ClickDepth);
        Assert.Null(nodes.Single(n => n.UrlId == _orphan).ClickDepth);
    }

    [Fact]
    public async Task SnapshotNodesCarryClickDepth()
    {
        var snapshot = await _readModel.GetSnapshotAsync(700, new LinkGraphQuery(NodeLimit: 10));

        Assert.Equal(0, snapshot.Nodes.Single(n => n.UrlId == _seed).ClickDepth);
        Assert.Null(snapshot.Nodes.Single(n => n.UrlId == _orphan).ClickDepth);
    }

    [Fact]
    public async Task EmptyAuditProducesNoClickDepths()
    {
        await _database.SeedAuditAsync(701);

        var depths = await _analyzer.ComputeClickDepthsAsync(701);

        Assert.Empty(depths);
    }

    [Fact]
    public async Task ClickDepthsAreIsolatedPerAudit()
    {
        await _database.SeedAuditAsync(702);
        var otherSeed = await _database.InsertUrlAsync(702, "https://example.com/other", source: DiscoverySource.Seed);

        var depths = await _analyzer.ComputeClickDepthsAsync(702);

        Assert.Single(depths);
        Assert.Equal(0, depths[otherSeed]);
    }
}
