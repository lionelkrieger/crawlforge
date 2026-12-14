using CrawlForge.Audit.LinkGraph;
using CrawlForge.Audit.Tests.LinkGraph.Support;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.LinkGraph;

/// <summary>
/// Anchor-text analysis (CAP-E-125): coverage, empty anchors, distinct
/// vocabulary, generic phrases, over-optimized distribution, per-URL profiles
/// and persistence.
/// </summary>
public sealed class AnchorTextAnalyzerTests : IAsyncLifetime
{
    private LinkGraphTestDatabase _database = null!;
    private AnchorTextAnalyzer _analyzer = null!;
    private long _a;
    private long _b;
    private long _c;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _database = await LinkGraphTestDatabase.CreateAsync();
        _analyzer = new AnchorTextAnalyzer(_database.Provider);
        await _database.SeedAuditAsync(800);

        _a = await _database.InsertUrlAsync(800, "https://example.com/a", source: DiscoverySource.Seed);
        _b = await _database.InsertUrlAsync(800, "https://example.com/b");
        _c = await _database.InsertUrlAsync(800, "https://example.com/c");
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task CoverageAndEmptyAnchorCountsAreExact()
    {
        await _database.InsertEdgeAsync(800, _a, _b, "https://example.com/b", DomZone.MainContent, anchorText: "Alpha");
        await _database.InsertEdgeAsync(800, _a, _c, "https://example.com/c", DomZone.MainContent, anchorText: "Beta");
        await _database.InsertEdgeAsync(800, _b, _c, "https://example.com/c", DomZone.MainContent, anchorText: null);

        var analysis = await _analyzer.AnalyzeAsync(800);

        Assert.Equal(3, analysis.TotalEdges);
        Assert.Equal(2, analysis.EdgesWithAnchorText);
        Assert.Equal(1, analysis.EmptyAnchorEdges);
        Assert.Equal(2, analysis.DistinctAnchorCount);
        Assert.Equal(2.0 / 3.0, analysis.Coverage, 10);
    }

    [Fact]
    public async Task GenericPhrasesAreCountedFromTheBundledSet()
    {
        await _database.InsertEdgeAsync(800, _a, _b, "https://example.com/b", DomZone.MainContent, anchorText: "Read more");
        await _database.InsertEdgeAsync(800, _a, _c, "https://example.com/c", DomZone.MainContent, anchorText: "Alpha");

        var analysis = await _analyzer.AnalyzeAsync(800);

        Assert.Equal(1, analysis.GenericAnchorEdgeCount);
        Assert.Equal(2, analysis.DistinctAnchorCount);
    }

    [Fact]
    public async Task OverOptimizedAnchorsAreThoseSpanningTheTargetThreshold()
    {
        // "Alpha" targets three distinct URLs; the default threshold is five.
        for (var i = 0; i < 5; i++)
        {
            var target = await _database.InsertUrlAsync(800, $"https://example.com/t{i}");
            await _database.InsertEdgeAsync(800, _a, target, $"https://example.com/t{i}", DomZone.MainContent, anchorText: "Alpha");
        }

        var analysis = await _analyzer.AnalyzeAsync(800);

        Assert.Equal(5, analysis.OverOptimizedAnchorEdgeCount);
        Assert.Equal(5, analysis.TopAnchors.Single(use => use.AnchorText == "Alpha").DistinctTargetCount);

        var strict = await _analyzer.AnalyzeAsync(800, new AnchorTextOptions(OverOptimizedTargetThreshold: 6));
        Assert.Equal(0, strict.OverOptimizedAnchorEdgeCount);
    }

    [Fact]
    public async Task TopAnchorsAreOrderedByEdgeCountThenText()
    {
        await _database.InsertEdgeAsync(800, _a, _b, "https://example.com/b", DomZone.MainContent, anchorText: "Zeta");
        await _database.InsertEdgeAsync(800, _a, _c, "https://example.com/c", DomZone.MainContent, anchorText: "Alpha");
        await _database.InsertEdgeAsync(800, _b, _c, "https://example.com/c", DomZone.MainContent, anchorText: "Alpha");

        var analysis = await _analyzer.AnalyzeAsync(800, new AnchorTextOptions(TopAnchorCount: 1));

        Assert.Single(analysis.TopAnchors);
        Assert.Equal("Alpha", analysis.TopAnchors[0].AnchorText);
        Assert.Equal(2, analysis.TopAnchors[0].EdgeCount);
    }

    [Fact]
    public async Task PerUrlProfilesCarryDistinctInlinkAndOutlinkAnchors()
    {
        await _database.InsertEdgeAsync(800, _a, _b, "https://example.com/b", DomZone.MainContent, anchorText: "Alpha");
        await _database.InsertEdgeAsync(800, _c, _b, "https://example.com/b", DomZone.MainContent, anchorText: "Beta");
        await _database.InsertEdgeAsync(800, _a, _c, "https://example.com/c", DomZone.MainContent, anchorText: "Gamma");

        var profiles = new List<UrlAnchorTextProfile>();
        await foreach (var profile in _analyzer.StreamUrlProfilesAsync(800))
        {
            profiles.Add(profile);
        }

        var b = profiles.Single(p => p.UrlId == _b);
        Assert.Equal(["Alpha", "Beta"], b.InlinkAnchors);
        Assert.Empty(b.OutlinkAnchors);

        var a = profiles.Single(p => p.UrlId == _a);
        Assert.Equal(["Alpha", "Gamma"], a.OutlinkAnchors);
        Assert.Empty(a.InlinkAnchors);
    }

    [Fact]
    public async Task PersistWritesTheAnchorMetricRowsAndIsIdempotent()
    {
        await _database.InsertEdgeAsync(800, _a, _b, "https://example.com/b", DomZone.MainContent, anchorText: "Alpha");
        var analysis = await _analyzer.AnalyzeAsync(800);

        await _analyzer.PersistAsync(800, analysis);
        await _analyzer.PersistAsync(800, analysis);

        await using var connection = await _database.Provider.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM metric_summaries WHERE audit_id = @audit";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@audit";
        parameter.Value = 800;
        command.Parameters.Add(parameter);

        var count = Convert.ToInt64(await command.ExecuteScalarAsync());
        Assert.Equal(5, count);
    }

    [Fact]
    public async Task EmptyAuditProducesZeroedAnalysisAndNoProfiles()
    {
        var analysis = await _analyzer.AnalyzeAsync(800);

        Assert.Equal(0, analysis.TotalEdges);
        Assert.Equal(0, analysis.Coverage);
        Assert.Empty(analysis.TopAnchors);

        var profiles = new List<UrlAnchorTextProfile>();
        await foreach (var profile in _analyzer.StreamUrlProfilesAsync(800))
        {
            profiles.Add(profile);
        }

        Assert.Empty(profiles);
    }
}
