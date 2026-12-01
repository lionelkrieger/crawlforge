using System.Text;
using System.Text.Json;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Crawler.Rendering.ClickDiscovery;
using Xunit;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// Navigation-inventory artifact shape parity (WP-11-A1/D-028 R3; §12.2). The
/// producer's camelCase array must deserialize through the REAL read-route
/// options (NetworkWaterfallArtifactWriter.JsonOptions — the read authority used
/// by AuditArtifactsController.GetNavigationInventoryAsync) into the locked
/// (control, reason, page) row shape.
/// </summary>
public sealed class NavigationInventoryArtifactWriterTests
{
    private static readonly NavigationInventoryRow[] Rows =
    [
        new("button#nav-markets \"Markets\"", "click-only route", "http://127.0.0.1:47311/spa/"),
        new("button#nav-logout \"Logout\"", "destructive-action pattern: never triggered", "http://127.0.0.1:47311/spa/"),
    ];

    [Fact]
    public void Serialize_IsCamelCaseArray_WithLockedKeys()
    {
        var bytes = NavigationInventoryArtifactWriter.Serialize(Rows);
        using var document = JsonDocument.Parse(bytes);
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        Assert.Equal(2, document.RootElement.GetArrayLength());
        var first = document.RootElement[0];
        Assert.Equal("button#nav-markets \"Markets\"", first.GetProperty("control").GetString());
        Assert.Equal("click-only route", first.GetProperty("reason").GetString());
        Assert.Equal("http://127.0.0.1:47311/spa/", first.GetProperty("page").GetString());
        // camelCase, not PascalCase.
        Assert.False(first.TryGetProperty("Control", out _));
    }

    [Fact]
    public void StoredArray_RoundTripsThroughTheReadRouteDeserializer()
    {
        // The read route deserializes with NetworkWaterfallArtifactWriter.JsonOptions.
        var bytes = NavigationInventoryArtifactWriter.Serialize(Rows);
        var json = Encoding.UTF8.GetString(bytes);
        var read = JsonSerializer.Deserialize<List<NavigationInventoryRow>>(json, NetworkWaterfallArtifactWriter.JsonOptions);
        Assert.NotNull(read);
        Assert.Equal(Rows, read);
    }

    [Fact]
    public void WriterOptions_AreTheReadAuthorityOptions()
    {
        Assert.Same(NetworkWaterfallArtifactWriter.JsonOptions, NavigationInventoryArtifactWriter.JsonOptions);
    }

    [Fact]
    public async Task PersistAsync_WritesNavigationInventoryKind_WithReadableBytes()
    {
        var store = new InMemoryContentStore();
        var row = await NavigationInventoryArtifactWriter.PersistAsync(store, auditId: 7, urlId: 42, Rows);

        Assert.Equal(ContentArtifactKind.NavigationInventory, row.Kind);
        Assert.Equal(7, row.AuditId);
        Assert.Equal(42, row.UrlId);

        var stored = store.GetBytes(row.StorageKey);
        Assert.NotNull(stored);
        var read = JsonSerializer.Deserialize<List<NavigationInventoryRow>>(
            Encoding.UTF8.GetString(stored!), NetworkWaterfallArtifactWriter.JsonOptions);
        Assert.Equal(Rows, read);
    }

    [Fact]
    public void Serialize_EmptyRows_IsEmptyArray()
    {
        var bytes = NavigationInventoryArtifactWriter.Serialize([]);
        Assert.Equal("[]", Encoding.UTF8.GetString(bytes));
    }
}
