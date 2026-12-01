using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Crawler.Rendering.ClickDiscovery;
using CrawlForge.Crawler.Tests.Rendering;
using Xunit;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// Click-discovery lifecycle through the REAL HeadlessRenderingPool + CdpPageSession
/// (D-028 R5/R6). Proves the ambient ClickDiscoveryScope flows through the frozen
/// pool into CaptureAsync (condition 1: no ExecutionContext.SuppressFlow), the
/// engine runs on the live session AFTER the audit document is snapshotted
/// (capture integrity), the non-GET/HEAD gate is enabled, discovered routes are
/// handed back, and the NavigationInventory artifact is persisted.
/// </summary>
public sealed class ClickDiscoveryLifecycleTests
{
    private const string Host = "http://127.0.0.1:47311";
    private static readonly DeviceProfile Desktop = new("desktop", 1366, 768, "CrawlForge-Render-Desktop", IsMobile: false);

    private static ScriptedClickPage SpaShell()
    {
        var page = new ScriptedClickPage { CurrentUrl = Host + "/spa/" };
        page.AddCandidate("button", "nav-markets", "", "", "Markets", "/spa/markets", "", "#nav-markets", "button||Markets|/spa/markets|");
        page.AddCandidate("button", "nav-promos", "", "", "Promotions", "/spa/promotions", "", "#nav-promos", "button||Promotions|/spa/promotions|");
        page.AddCandidate("span", "nav-results", "link", "", "Results", "/spa/results", "", "#nav-results", "span|link|Results|/spa/results|");
        page.AddCandidate("button", "nav-logout", "", "", "Logout", "", "", "#nav-logout", "button||Logout||");
        page.Outcomes["#nav-markets"] = new ClickOutcome(NewUrl: Host + "/spa/markets");
        page.Outcomes["#nav-promos"] = new ClickOutcome(NewUrl: Host + "/spa/promotions");
        page.Outcomes["#nav-results"] = new ClickOutcome(NewUrl: Host + "/spa/results");
        return page;
    }

    private static void WireResponder(ScriptedCdpServer server, ScriptedClickPage page)
    {
        server.EvaluateResponder = expression =>
        {
            if (expression.StartsWith(ClickDiscoveryDomScripts.EnumMarker, StringComparison.Ordinal)
                || expression.StartsWith(ClickDiscoveryDomScripts.ClickMarker, StringComparison.Ordinal)
                || expression.StartsWith(ClickDiscoveryDomScripts.StateMarker, StringComparison.Ordinal))
            {
                return page.Evaluate(expression);
            }

            if (expression.Contains("domQuietMs", StringComparison.Ordinal))
            {
                return new Dictionary<string, object?> { ["ready"] = "complete", ["domQuietMs"] = 5000, ["count"] = page.Mutations };
            }

            if (expression.Contains("getRegistrations", StringComparison.Ordinal))
            {
                return Array.Empty<object>();
            }

            if (expression.Contains("outerHTML", StringComparison.Ordinal))
            {
                return "<html><body>rendered-by-js</body></html>";
            }

            if (expression.Contains("scrollHeight", StringComparison.Ordinal))
            {
                return 600L;
            }

            if (expression.Contains("location.href", StringComparison.Ordinal))
            {
                return page.CurrentUrl;
            }

            return null;
        };
    }

    private static (HeadlessRenderingPool Pool, InMemoryContentStore Store, FakeBundleLayout Bundle) CreatePool(ScriptedCdpServer server)
    {
        var bundle = FakeBundleLayout.Create();
        var options = new RenderingPoolOptions
        {
            MaxConcurrency = 1,
            RenderWaitQuietMs = 100,
            RenderWaitHardCapMs = 5000,
            BrowserResolution = bundle.ResolutionOptions,
        };
        var store = new InMemoryContentStore();
        var pool = new HeadlessRenderingPool(
            options,
            new LocalBrowserResolver(options.BrowserResolution),
            store,
            wafEvaluator: null,
            proxy: null,
            logger: null,
            new ScriptedCdpBrowserFactory(server));
        return (pool, store, bundle);
    }

    [Fact]
    public async Task AmbientScope_FlowsThroughPool_DiscoversRoutes_PersistsInventory_EnablesGate()
    {
        await using var server = ScriptedCdpServer.Start();
        var page = SpaShell();
        WireResponder(server, page);
        var (pool, store, bundle) = CreatePool(server);
        await using var _pool = pool;
        using var _bundle = bundle;

        var invocation = new ClickDiscoveryInvocation(
            new ClickDiscoverySettings { Enabled = true }, auditId: 7, urlId: 42, Host + "/spa/", store, new ClickDiscoveryDedup());

        RenderedPage rendered;
        using (ClickDiscoveryScope.Begin(invocation))
        {
            rendered = await pool.RenderAsync(new RenderRequest(Host + "/spa/", Desktop));
        }

        // Condition 1: the ambient invocation reached CaptureAsync and ran.
        Assert.NotNull(invocation.Result);
        Assert.Equal(3, invocation.Result!.DiscoveredRoutes.Count);
        Assert.Contains(invocation.Result.DiscoveredRoutes, r => r.Url == Host + "/spa/markets");
        Assert.Contains(invocation.Result.DiscoveredRoutes, r => r.Url == Host + "/spa/promotions");
        Assert.Contains(invocation.Result.DiscoveredRoutes, r => r.Url == Host + "/spa/results");

        // Capture integrity: the audit document is the ORIGINAL render, not a clicked route.
        Assert.Equal("<html><body>rendered-by-js</body></html>", rendered.Html);
        Assert.Equal(Host + "/spa/", rendered.FinalUrl);

        // Layer 2 gate enabled on the real session.
        Assert.Contains(server.Commands, c => c.Method == "Fetch.enable");

        // Layer 1: destructive control never clicked.
        Assert.DoesNotContain("#nav-logout", page.ClickedSelectors);

        // Inventory artifact persisted in the read-authority shape.
        var artifact = store.Single(ContentArtifactKind.NavigationInventory);
        Assert.NotNull(artifact);
        var bytes = store.GetBytes(artifact!.StorageKey);
        var rows = System.Text.Json.JsonSerializer.Deserialize<List<NavigationInventoryRow>>(
            System.Text.Encoding.UTF8.GetString(bytes!), NetworkWaterfallArtifactWriter.JsonOptions);
        Assert.NotNull(rows);
        Assert.Contains(rows!, r => r.Reason == ClickDiscoveryEngine.ReasonDiscovered);
        Assert.Contains(rows!, r => r.Control.Contains("Logout") && r.Reason == ClickDiscoveryEngine.ReasonDestructive);
    }

    [Fact]
    public async Task DiscoveryOff_ThroughPool_InventoryPersisted_NoGate_NoClicks()
    {
        await using var server = ScriptedCdpServer.Start();
        var page = SpaShell();
        WireResponder(server, page);
        var (pool, store, bundle) = CreatePool(server);
        await using var _pool = pool;
        using var _bundle = bundle;

        var invocation = new ClickDiscoveryInvocation(
            new ClickDiscoverySettings { Enabled = false }, auditId: 7, urlId: 42, Host + "/spa/", store, new ClickDiscoveryDedup());

        using (ClickDiscoveryScope.Begin(invocation))
        {
            await pool.RenderAsync(new RenderRequest(Host + "/spa/", Desktop));
        }

        Assert.NotNull(invocation.Result);
        Assert.Empty(invocation.Result!.DiscoveredRoutes);
        Assert.Empty(page.ClickedSelectors);
        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.enable");

        var artifact = store.Single(ContentArtifactKind.NavigationInventory);
        Assert.NotNull(artifact);
        var rows = System.Text.Json.JsonSerializer.Deserialize<List<NavigationInventoryRow>>(
            System.Text.Encoding.UTF8.GetString(store.GetBytes(artifact!.StorageKey)!), NetworkWaterfallArtifactWriter.JsonOptions);
        Assert.Contains(rows!, r => r.Reason == ClickDiscoveryEngine.ReasonDisabled);
    }

    [Fact]
    public async Task NoAmbientScope_BaselineRender_NoGate_NoInventory()
    {
        await using var server = ScriptedCdpServer.Start();
        var page = SpaShell();
        WireResponder(server, page);
        var (pool, store, bundle) = CreatePool(server);
        await using var _pool = pool;
        using var _bundle = bundle;

        // No ClickDiscoveryScope.Begin: baseline render is untouched.
        var rendered = await pool.RenderAsync(new RenderRequest(Host + "/spa/", Desktop));

        Assert.Equal("<html><body>rendered-by-js</body></html>", rendered.Html);
        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.enable");
        Assert.Empty(page.ClickedSelectors);
        Assert.Null(store.Single(ContentArtifactKind.NavigationInventory));
    }
}

/// <summary>Browser factory connecting the REAL pool to the scripted CDP server.</summary>
internal sealed class ScriptedCdpBrowserFactory : ICdpBrowserFactory
{
    private readonly ScriptedCdpServer _server;

    public ScriptedCdpBrowserFactory(ScriptedCdpServer server) => _server = server;

    public async Task<BrowserLease> LaunchAsync(ResolvedBrowser browser, RenderingPoolOptions options, ProxyEndpoint? proxyEndpoint, CancellationToken cancellationToken)
    {
        var connection = await CdpBrowser.ConnectAsync(_server.Endpoint, cancellationToken);
        return new BrowserLease(connection, browser, process: null);
    }
}
