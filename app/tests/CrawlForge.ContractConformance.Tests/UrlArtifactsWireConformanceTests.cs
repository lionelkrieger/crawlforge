using System.Globalization;
using System.Text;
using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Data.ContentStore;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-10-A2 (D-023) URL-artifact wire conformance. The producer side uses the
/// REAL writers (content store + NetworkWaterfallArtifactWriter) against the
/// harness's own scratch database; the consumer is the REAL live route. The
/// exact wire shape, the all-null baseline case and the sibling 404 envelope
/// are asserted here, not in builder-supplied unit tests.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class UrlArtifactsWireConformanceTests
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private const int MaxArtifacts = 100;

    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public UrlArtifactsWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    /// <summary>
    /// Producer → real route → consumer: every stored artifact kind reaches the
    /// exact locked wire members, with capture source and browser identity
    /// round-tripped through the real repositories (schema v6).
    /// </summary>
    [Fact]
    public async Task StoredArtifacts_ReachTheRealRouteWire()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var store = new CompressedContentStore(Path.Combine(_fixture.DataDirectory, "content-store"), provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);

        // Use a dedicated synthetic URL: the shared harness URL already has a
        // Body artifact (offline re-audit) and the G03 shape lock asserts that
        // no RenderedDom artifact exists in the HTTP-mode crawl. All artifacts
        // written below are removed in the finally block.
        var synthetic = await urls.CreateAsync(new UrlRecordDto(
            Id: 0,
            AuditId: _fixture.AuditId,
            CanonicalUrl: "http://conformance.invalid/wp10a2-rendered",
            Host: "conformance.invalid",
            Path: "/wp10a2-rendered",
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
            IsIndexable: true)
        {
            // Repository round-trip of the new DTO members (schema v6 columns).
            CaptureSource = CaptureSource.Both,
            RenderBrowserProduct = "Chrome",
            RenderBrowserVersion = "141.0.7390.54",
        });
        long urlId = synthetic.Id;
        var rereadUrl = await urls.GetByIdAsync(urlId);
        Assert.Equal("Chrome", rereadUrl!.RenderBrowserProduct);
        Assert.Equal("141.0.7390.54", rereadUrl.RenderBrowserVersion);
        Assert.Equal(CaptureSource.Both, rereadUrl.CaptureSource);

        var audits = new SqlRepository<AuditDto>(provider);
        var audit = await audits.GetByIdAsync(_fixture.AuditId);
        Assert.NotNull(audit);
        await audits.UpdateAsync(audit! with
        {
            RenderBrowserProduct = "Chrome",
            RenderBrowserVersion = "141.0.7390.54",
        });
        var rereadAudit = await audits.GetByIdAsync(_fixture.AuditId);
        Assert.Equal("Chrome", rereadAudit!.RenderBrowserProduct);
        Assert.Equal("141.0.7390.54", rereadAudit.RenderBrowserVersion);

        var artifactReads = new SqlRepository<ContentArtifactDto>(provider);
        try
        {
        // Producer artifacts through the real writers.
        const string renderedDom = "<html><body>Rendered by CDP</body></html>";
        await store.PutAsync(_fixture.AuditId, urlId, ContentArtifactKind.RenderedDom,
            new MemoryStream(Encoding.UTF8.GetBytes(renderedDom)));

        var screenshot = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        await store.PutAsync(_fixture.AuditId, urlId, ContentArtifactKind.Screenshot,
            new MemoryStream(screenshot));

        await NetworkWaterfallArtifactWriter.PersistAsync(
            store, _fixture.AuditId, urlId,
            [
                new RenderedNetworkEntry(
                    "http://127.0.0.1:47311/app.js", "script", "GET", 200,
                    MimeType: "application/javascript", TransferredBytes: 1234),
            ]);

        var consoleMessages = new[]
        {
            new ConsoleMessage("warn", "deprecated API called", DateTimeOffset.Parse("2026-11-23T00:00:00Z", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)),
        };
        await store.PutAsync(_fixture.AuditId, urlId, ContentArtifactKind.ConsoleLog,
            new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(consoleMessages, NetworkWaterfallArtifactWriter.JsonOptions)));

        // Consumer: real read-only route over the live backend.
        var data = await Rest.GetDataAsync(_fixture.Http,
            $"/api/audits/{_fixture.AuditId}/urls/{urlId}/artifacts");

        Assert.Equal(
            new[] { "captureSource", "consoleMessages", "networkWaterfall", "renderBrowser", "renderedDom", "screenshotBase64" },
            data.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.Equal(renderedDom, data.GetProperty("renderedDom").GetString());
        Assert.Equal(Convert.ToBase64String(screenshot), data.GetProperty("screenshotBase64").GetString());
        Assert.Equal("both", data.GetProperty("captureSource").GetString());

        var console = data.GetProperty("consoleMessages");
        Assert.Equal(JsonValueKind.Array, console.ValueKind);
        var consoleRow = Assert.Single(console.EnumerateArray());
        Assert.Equal("warn", consoleRow.GetProperty("level").GetString());
        Assert.Equal("deprecated API called", consoleRow.GetProperty("text").GetString());
        Assert.Equal(JsonValueKind.String, consoleRow.GetProperty("timestamp").ValueKind);

        var waterfall = data.GetProperty("networkWaterfall");
        Assert.Equal(JsonValueKind.Array, waterfall.ValueKind);
        var entry = Assert.Single(waterfall.EnumerateArray());
        Assert.Equal("http://127.0.0.1:47311/app.js", entry.GetProperty("url").GetString());
        Assert.Equal("script", entry.GetProperty("resourceType").GetString());
        Assert.Equal("GET", entry.GetProperty("method").GetString());
        Assert.Equal(200, entry.GetProperty("statusCode").GetInt32());
        Assert.Equal(1234, entry.GetProperty("transferredBytes").GetInt64());

        var browser = data.GetProperty("renderBrowser");
        Assert.Equal("Chrome", browser.GetProperty("product").GetString());
        Assert.Equal("141.0.7390.54", browser.GetProperty("version").GetString());

        await _fixture.SaveCaptureAsync("url-artifacts-wire.json", JsonSerializer.SerializeToElement(data, Indented));
        }
        finally
        {
            // Isolate this synthetic rendered capture from the shared harness
            // database: StorageEngineConformanceTests.RenderedDomArtifacts_Absent_G03
            // locks "no RenderedDom rows in the HTTP-mode crawl". Delete through
            // the REAL writer pair (content store + artifact repository).
            var leftovers = await artifactReads.ListAsync(new ListQuery(
                0,
                MaxArtifacts,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["auditId"] = _fixture.AuditId.ToString(CultureInfo.InvariantCulture),
                    ["urlId"] = urlId.ToString(CultureInfo.InvariantCulture),
                }));
            foreach (var artifact in leftovers.Items)
            {
                await store.DeleteAsync(artifact.StorageKey);
                await artifactReads.DeleteAsync(artifact.Id);
            }

            await urls.DeleteAsync(urlId);
            // Restore the audit's non-rendered baseline identity.
            await audits.UpdateAsync(rereadAudit with
            {
                RenderBrowserProduct = null,
                RenderBrowserVersion = null,
            });
        }
    }

    /// <summary>
    /// Baseline (non-rendered / no stored artifacts): all six members are
    /// present and null — no fabricated DOM, screenshot, browser or source.
    /// </summary>
    [Fact]
    public async Task MissingArtifacts_AreAllNull()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var urls = new SqlRepository<UrlRecordDto>(provider);
        var empty = await urls.CreateAsync(new UrlRecordDto(
            Id: 0,
            AuditId: _fixture.AuditId,
            CanonicalUrl: "http://conformance.invalid/wp10a2-empty",
            Host: "conformance.invalid",
            Path: "/wp10a2-empty",
            Depth: 0,
            DiscoverySource.Seed,
            CrawlStatusClass.NotCrawled,
            FinalStatusCode: null,
            RedirectTargetUrl: null,
            ContentType: null,
            SizeBytes: null,
            TimingJson: null,
            RobotsState.Unknown,
            IndexabilityFlags.None,
            IsIndexable: false));

        var data = await Rest.GetDataAsync(_fixture.Http,
            $"/api/audits/{_fixture.AuditId}/urls/{empty.Id}/artifacts");
        foreach (var name in new[]
        {
            "renderedDom", "screenshotBase64", "consoleMessages", "networkWaterfall", "captureSource", "renderBrowser",
        })
        {
            Assert.True(data.TryGetProperty(name, out var value), $"missing wire member '{name}'");
            Assert.Equal(JsonValueKind.Null, value.ValueKind);
        }

        await _fixture.SaveCaptureAsync("url-artifacts-all-null.json", JsonSerializer.SerializeToElement(data, Indented));
        await urls.DeleteAsync(empty.Id);
    }

    /// <summary>
    /// Unknown audit and unknown URL produce the same 404 envelope (code +
    /// message) as the sibling URL-detail route — no route-specific error shape.
    /// </summary>
    [Fact]
    public async Task UnknownAuditAndUrl_UseSiblingNotFoundEnvelope()
    {
        const long missingId = 9_999_999;

        var siblingAudit = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{missingId}/urls/{_fixture.NoindexUrlId}");
        var artifactsAudit = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{missingId}/urls/{_fixture.NoindexUrlId}/artifacts");
        Assert.Equal(siblingAudit.Status, artifactsAudit.Status);
        Assert.Equal(ReadErrorCode(siblingAudit), ReadErrorCode(artifactsAudit));
        Assert.Equal(ReadErrorMessage(siblingAudit), ReadErrorMessage(artifactsAudit));

        var siblingUrl = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{_fixture.AuditId}/urls/{missingId}");
        var artifactsUrl = await Rest.SendAsync(_fixture.Http, "GET", $"/api/audits/{_fixture.AuditId}/urls/{missingId}/artifacts");
        Assert.Equal(siblingUrl.Status, artifactsUrl.Status);
        Assert.Equal(ReadErrorCode(siblingUrl), ReadErrorCode(artifactsUrl));
        Assert.Equal(ReadErrorMessage(siblingUrl), ReadErrorMessage(artifactsUrl));
    }

    private static string? ReadErrorCode(RestExchange exchange) =>
        exchange.Root.TryGetProperty("error", out var error) && error.TryGetProperty("code", out var code)
            ? code.GetString()
            : null;

    private static string? ReadErrorMessage(RestExchange exchange) =>
        exchange.Root.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var message)
            ? message.GetString()
            : null;
}
