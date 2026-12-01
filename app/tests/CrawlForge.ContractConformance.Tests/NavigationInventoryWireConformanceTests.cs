using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Data.ContentStore;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-11-A1 (D-028 R3) navigation-inventory wire conformance. The producer side
/// uses the REAL content-store write path (the same <c>PutAsync</c> the
/// click-discovery producer WP-11-02/05 calls) against the harness's own
/// scratch database; the consumer is the REAL live route
/// <c>GET /api/audits/{id}/navigation-inventory</c>. The exact (control, reason,
/// page) row shape, cross-URL concatenation, offset/limit paging, the empty
/// baseline case and the sibling 404 envelope are asserted here, not in
/// builder-supplied unit tests. Mirrors WP-10-A2 UrlArtifactsWireConformanceTests.
/// <para>
/// WP-11-05 isolation: the seeded-row tests run against a DEDICATED synthetic
/// audit record, not the shared fixture audit. The fixture audit's real analysis
/// pass now persists postback NavigationInventory rows (the WP-11-01/05 merge,
/// §7.19 — postbacks are detectable from static HTML, so HTTP-mode included),
/// which would otherwise concatenate with the seeded synthetic rows on the
/// audit-wide route. A fresh synthetic audit returns ONLY its seeded rows; the
/// empty-baseline test uses a fresh synthetic audit with no inventory. The
/// wire-shape / paging / empty / 404 assertions are unchanged.
/// </para>
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class NavigationInventoryWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public NavigationInventoryWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    /// <summary>
    /// Producer → real route → consumer: rows stored on two URLs through the real
    /// content store reach the exact locked wire shape, concatenated and paged,
    /// with the new artifact kind round-tripped through the real repository.
    /// </summary>
    [Fact]
    public async Task StoredInventory_ReachTheRealRouteWire()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var store = new CompressedContentStore(Path.Combine(_fixture.DataDirectory, "content-store"), provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);
        var artifacts = new SqlRepository<ContentArtifactDto>(provider);
        var audits = new SqlRepository<AuditDto>(provider);

        var auditId = await CreateSyntheticAuditAsync(audits);
        var urlA = await CreateSyntheticUrlAsync(urls, auditId, "wp11a1-nav-a");
        var urlB = await CreateSyntheticUrlAsync(urls, auditId, "wp11a1-nav-b");
        var storedIds = new List<long>();
        try
        {
            var rowsA = new[]
            {
                new NavigationInventoryRow("Menu button", "click-only route", urlA.CanonicalUrl),
                new NavigationInventoryRow("Load more", "state change without URL change", urlA.CanonicalUrl),
            };
            var rowsB = new[]
            {
                new NavigationInventoryRow("Tab link", "click-only route", urlB.CanonicalUrl),
            };

            // REAL write path: the canonical camelCase array the producer persists.
            var artifactA = await store.PutAsync(auditId, urlA.Id, ContentArtifactKind.NavigationInventory,
                new MemoryStream(Serialize(rowsA)));
            var artifactB = await store.PutAsync(auditId, urlB.Id, ContentArtifactKind.NavigationInventory,
                new MemoryStream(Serialize(rowsB)));
            storedIds.Add(artifactA.Id);
            storedIds.Add(artifactB.Id);

            // The new enum value round-trips through the real repository (no migration).
            var reread = await artifacts.GetByIdAsync(artifactA.Id);
            Assert.Equal(ContentArtifactKind.NavigationInventory, reread!.Kind);

            // Consumer: the REAL audit-wide read route (isolated synthetic audit).
            var exchange = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{auditId}/navigation-inventory");
            Assert.Equal(200, exchange.Status);
            Rest.AssertSuccessEnvelope(exchange);

            var data = exchange.Root.GetProperty("data");
            Assert.Equal(JsonValueKind.Array, data.ValueKind);
            Assert.Equal(3, data.GetArrayLength());

            // Artifacts read in index order: URL A's two rows, then URL B's one row.
            AssertRow(data[0], "Menu button", "click-only route", urlA.CanonicalUrl);
            AssertRow(data[1], "Load more", "state change without URL change", urlA.CanonicalUrl);
            AssertRow(data[2], "Tab link", "click-only route", urlB.CanonicalUrl);

            var pagination = exchange.Root.GetProperty("pagination");
            Assert.Equal(0, pagination.GetProperty("offset").GetInt32());
            Assert.Equal(50, pagination.GetProperty("limit").GetInt32());
            Assert.Equal(3, pagination.GetProperty("total").GetInt32());

            await _fixture.SaveCaptureAsync("wp11-a1-navigation-inventory.json", exchange.Root);
        }
        finally
        {
            foreach (var id in storedIds)
            {
                await artifacts.DeleteAsync(id);
            }

            await urls.DeleteAsync(urlA.Id);
            await urls.DeleteAsync(urlB.Id);
            await audits.DeleteAsync(auditId);
        }
    }

    /// <summary>offset/limit page the concatenated rows; total stays the full count.</summary>
    [Fact]
    public async Task PagedInventory_RespectsOffsetAndLimit()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var store = new CompressedContentStore(Path.Combine(_fixture.DataDirectory, "content-store"), provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);
        var artifacts = new SqlRepository<ContentArtifactDto>(provider);
        var audits = new SqlRepository<AuditDto>(provider);

        var auditId = await CreateSyntheticAuditAsync(audits);
        var url = await CreateSyntheticUrlAsync(urls, auditId, "wp11a1-nav-paged");
        long artifactId = 0;
        try
        {
            var rows = new[]
            {
                new NavigationInventoryRow("Control zero", "click-only route", url.CanonicalUrl),
                new NavigationInventoryRow("Control one", "postback", url.CanonicalUrl),
                new NavigationInventoryRow("Control two", "click-only route", url.CanonicalUrl),
            };
            var artifact = await store.PutAsync(auditId, url.Id, ContentArtifactKind.NavigationInventory,
                new MemoryStream(Serialize(rows)));
            artifactId = artifact.Id;

            var exchange = await Rest.SendAsync(_fixture.Http, "GET",
                $"/api/audits/{auditId}/navigation-inventory?offset=1&limit=1");
            Assert.Equal(200, exchange.Status);
            Rest.AssertSuccessEnvelope(exchange);

            var data = exchange.Root.GetProperty("data");
            Assert.Equal(1, data.GetArrayLength());
            AssertRow(data[0], "Control one", "postback", url.CanonicalUrl);

            var pagination = exchange.Root.GetProperty("pagination");
            Assert.Equal(1, pagination.GetProperty("offset").GetInt32());
            Assert.Equal(1, pagination.GetProperty("limit").GetInt32());
            Assert.Equal(3, pagination.GetProperty("total").GetInt32());
        }
        finally
        {
            if (artifactId != 0)
            {
                await artifacts.DeleteAsync(artifactId);
            }

            await urls.DeleteAsync(url.Id);
            await audits.DeleteAsync(auditId);
        }
    }

    /// <summary>An audit with no stored inventory returns an empty page, not an error.</summary>
    [Fact]
    public async Task EmptyInventory_ReturnsEmptyPage()
    {
        // WP-11-05: a FRESH synthetic audit with no NavigationInventory artifact.
        // (The shared fixture audit now carries real postback rows from the
        // WP-11-01/05 analysis merge, so it is no longer an empty baseline.)
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var auditId = await CreateSyntheticAuditAsync(audits);
        try
        {
            var exchange = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{auditId}/navigation-inventory");
            Assert.Equal(200, exchange.Status);
            Rest.AssertSuccessEnvelope(exchange);

            var data = exchange.Root.GetProperty("data");
            Assert.Equal(JsonValueKind.Array, data.ValueKind);
            Assert.Equal(0, data.GetArrayLength());
            Assert.Equal(0, exchange.Root.GetProperty("pagination").GetProperty("total").GetInt32());
        }
        finally
        {
            await audits.DeleteAsync(auditId);
        }
    }

    /// <summary>An unknown audit uses the identical sibling URL-detail 404 envelope.</summary>
    [Fact]
    public async Task UnknownAudit_UsesSiblingNotFoundEnvelope()
    {
        const long missingId = 999999;
        var sibling = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{missingId}/urls/{missingId}");
        var inventory = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{missingId}/navigation-inventory");
        Assert.Equal(sibling.Status, inventory.Status);
        Assert.Equal(ReadErrorCode(sibling), ReadErrorCode(inventory));
        Assert.Equal(ReadErrorMessage(sibling), ReadErrorMessage(inventory));
    }

    private static byte[] Serialize(IReadOnlyList<NavigationInventoryRow> rows) =>
        JsonSerializer.SerializeToUtf8Bytes(rows, NetworkWaterfallArtifactWriter.JsonOptions);

    private static void AssertRow(JsonElement row, string control, string reason, string page)
    {
        Assert.Equal(control, row.GetProperty("control").GetString());
        Assert.Equal(reason, row.GetProperty("reason").GetString());
        Assert.Equal(page, row.GetProperty("page").GetString());
    }

    /// <summary>
    /// Creates a dedicated synthetic audit record (real repository write) so the
    /// audit-wide navigation-inventory route returns only this test's seeded rows,
    /// isolated from the shared fixture audit's real postback inventory.
    /// </summary>
    private async Task<long> CreateSyntheticAuditAsync(SqlRepository<AuditDto> audits)
    {
        var created = await audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: _fixture.ProjectId,
            ConfigurationId: _fixture.ConfigurationId,
            ConfigurationSnapshotJson: "{}",
            Status: AuditStatus.Completed,
            Phase: AuditPhase.Finished,
            StartedAt: DateTimeOffset.UtcNow,
            FinishedAt: DateTimeOffset.UtcNow,
            CountersJson: "{}",
            EngineVersion: "conformance-isolated",
            IsDeleted: false));
        return created.Id;
    }

    private static async Task<UrlRecordDto> CreateSyntheticUrlAsync(SqlRepository<UrlRecordDto> urls, long auditId, string slug) =>
        await urls.CreateAsync(new UrlRecordDto(
            Id: 0,
            AuditId: auditId,
            CanonicalUrl: $"http://conformance.invalid/{slug}",
            Host: "conformance.invalid",
            Path: $"/{slug}",
            Depth: 0,
            DiscoverySource.Seed,
            CrawlStatusClass.NotCrawled,
            FinalStatusCode: 200,
            RedirectTargetUrl: null,
            ContentType: "text/html",
            SizeBytes: 100,
            TimingJson: null,
            RobotsState.Unknown,
            IndexabilityFlags.None,
            IsIndexable: true));

    private static string? ReadErrorCode(RestExchange exchange) =>
        exchange.Root.TryGetProperty("error", out var error) && error.TryGetProperty("code", out var code)
            ? code.GetString()
            : null;

    private static string? ReadErrorMessage(RestExchange exchange) =>
        exchange.Root.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var message)
            ? message.GetString()
            : null;
}