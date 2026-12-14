using CrawlForge.Audit.LinkGraph;
using CrawlForge.Audit.Tests.LinkGraph.Support;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.LinkGraph;

/// <summary>
/// Navigation and breadcrumb analysis (CAP-E-126, CAP-E-127): zone edge counts
/// and shares, navigation-only targets, breadcrumb reach, per-URL degree profiles
/// and persistence.
/// </summary>
public sealed class LinkStructureAnalyzerTests : IAsyncLifetime
{
    private LinkGraphTestDatabase _database = null!;
    private LinkStructureAnalyzer _analyzer = null!;
    private long _home;
    private long _navOnly;
    private long _mixed;
    private long _crumbed;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _database = await LinkGraphTestDatabase.CreateAsync();
        _analyzer = new LinkStructureAnalyzer(_database.Provider);
        await _database.SeedAuditAsync(850);

        _home = await _database.InsertUrlAsync(850, "https://example.com/", source: DiscoverySource.Seed);
        _navOnly = await _database.InsertUrlAsync(850, "https://example.com/nav-only");
        _mixed = await _database.InsertUrlAsync(850, "https://example.com/mixed");
        _crumbed = await _database.InsertUrlAsync(850, "https://example.com/crumbed");

        await _database.InsertEdgeAsync(850, _home, _navOnly, "https://example.com/nav-only", DomZone.Navigation);
        await _database.InsertEdgeAsync(850, _home, _mixed, "https://example.com/mixed", DomZone.Navigation);
        await _database.InsertEdgeAsync(850, _home, _mixed, "https://example.com/mixed", DomZone.MainContent);
        await _database.InsertEdgeAsync(850, _home, _crumbed, "https://example.com/crumbed", DomZone.Breadcrumb);
        await _database.InsertEdgeAsync(850, _crumbed, _mixed, "https://example.com/mixed", DomZone.Breadcrumb);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task NavigationCountsShareAndNavigationOnlyTargetsAreExact()
    {
        var analysis = await _analyzer.AnalyzeAsync(850);

        Assert.Equal(2, analysis.NavigationEdgeCount);
        Assert.Equal(2, analysis.BreadcrumbEdgeCount);
        Assert.Equal(2.0 / 5.0, analysis.NavigationEdgeShare, 10);
        // nav-only has a single navigation in-link; mixed also has an in-content in-link.
        Assert.Equal(1, analysis.NavigationOnlyTargetCount);
        // Breadcrumb edges reach /crumbed and /mixed.
        Assert.Equal(2, analysis.BreadcrumbTargetCount);
    }

    [Fact]
    public async Task BreadcrumbTargetsAreDistinctUrls()
    {
        await _database.InsertEdgeAsync(850, _home, _crumbed, "https://example.com/crumbed", DomZone.Breadcrumb);

        var analysis = await _analyzer.AnalyzeAsync(850);

        Assert.Equal(3, analysis.BreadcrumbEdgeCount);
        Assert.Equal(2, analysis.BreadcrumbTargetCount);
    }

    [Fact]
    public async Task PerUrlProfilesCarryNavigationAndBreadcrumbDegrees()
    {
        var profiles = new List<UrlZoneDegreeProfile>();
        await foreach (var profile in _analyzer.StreamZoneDegreeProfilesAsync(850))
        {
            profiles.Add(profile);
        }

        var home = profiles.Single(p => p.UrlId == _home);
        Assert.Equal(2, home.NavigationOutLinks);
        Assert.Equal(1, home.BreadcrumbOutLinks);

        var navOnly = profiles.Single(p => p.UrlId == _navOnly);
        Assert.Equal(1, navOnly.NavigationInLinks);
        Assert.Equal(0, navOnly.NavigationOutLinks);

        var mixed = profiles.Single(p => p.UrlId == _mixed);
        Assert.Equal(1, mixed.NavigationInLinks);
        Assert.Equal(1, mixed.BreadcrumbInLinks);
    }

    [Fact]
    public async Task PersistWritesTheStructureMetricRowsAndIsIdempotent()
    {
        var analysis = await _analyzer.AnalyzeAsync(850);

        await _analyzer.PersistAsync(850, analysis);
        await _analyzer.PersistAsync(850, analysis);

        await using var connection = await _database.Provider.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT metric_key, metric_value FROM metric_summaries WHERE audit_id = @audit ORDER BY metric_key";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@audit";
        parameter.Value = 850;
        command.Parameters.Add(parameter);

        var rows = new Dictionary<string, double>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows[reader.GetString(0)] = reader.GetDouble(1);
        }

        Assert.Equal(5, rows.Count);
        Assert.Equal(2, rows[LinkGraphMetricKeys.NavigationEdgeCount]);
        Assert.Equal(1, rows[LinkGraphMetricKeys.NavigationOnlyTargetCount]);
        Assert.Equal(2, rows[LinkGraphMetricKeys.BreadcrumbEdgeCount]);
    }

    [Fact]
    public async Task EmptyAuditProducesZeroedAnalysisAndNoProfiles()
    {
        await _database.SeedAuditAsync(851);

        var analysis = await _analyzer.AnalyzeAsync(851);

        Assert.Equal(0, analysis.NavigationEdgeCount);
        Assert.Equal(0, analysis.NavigationEdgeShare);
        Assert.Equal(0, analysis.BreadcrumbEdgeCount);
        Assert.Equal(0, analysis.BreadcrumbTargetCount);

        var profiles = new List<UrlZoneDegreeProfile>();
        await foreach (var profile in _analyzer.StreamZoneDegreeProfilesAsync(851))
        {
            profiles.Add(profile);
        }

        Assert.Empty(profiles);
    }

    [Fact]
    public async Task UnclassifiedEdgesCountAsInternalButNeitherZone()
    {
        await _database.InsertEdgeAsync(850, _home, _navOnly, "https://example.com/nav-only", zone: null);

        var analysis = await _analyzer.AnalyzeAsync(850);

        Assert.Equal(2, analysis.NavigationEdgeCount);
        Assert.Equal(2.0 / 6.0, analysis.NavigationEdgeShare, 10);
    }
}
