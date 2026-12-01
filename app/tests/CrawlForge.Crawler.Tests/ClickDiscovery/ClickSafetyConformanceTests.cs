using CrawlForge.Contracts.Crawl;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Crawler.Rendering.ClickDiscovery;
using Xunit;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// The MANDATORY §5.6.4 safety gate at the rendering control layer (WP-11-02,
/// D-028 R5; the crawl-safety assertion nonGet == [] / never-place-bet). Drives
/// the REAL CdpPageSession against a scripted CDP server: every non-GET/HEAD
/// request is blocked (Fetch.failRequest BlockedByClient) while the gate is
/// active; GET/HEAD pass; the gate is opt-in (baseline unchanged). Also proves
/// the consent-state hook (WP-11-03 hand-off) is safety-compatible.
/// </summary>
public sealed class ClickSafetyConformanceTests
{
    private static readonly DeviceProfile Desktop = new("desktop", 1366, 768, "CrawlForge-Render-Desktop", IsMobile: false);

    private static async Task<(ScriptedCdpServer Server, CdpBrowser Browser, CdpPageSession Session, ScriptedCdpServer.FakeConn Conn, string SessionId)> CreateSessionAsync()
    {
        var server = ScriptedCdpServer.Start();
        var browser = await CdpBrowser.ConnectAsync(server.Endpoint);
        var conn = await server.WaitForConnectionAsync();
        var contextId = await browser.CreateBrowserContextAsync();
        var targetId = await browser.CreateTargetAsync(contextId, "about:blank");
        var sessionId = await browser.AttachAsync(targetId);
        var session = new CdpPageSession(browser, targetId, sessionId, contextId, new RenderingPoolOptions());
        await session.InitializeAsync(new RenderRequest("http://127.0.0.1:9/page", Desktop));
        return (server, browser, session, conn, sessionId);
    }

    private static object PausedRequest(string requestId, string method, string url) => new Dictionary<string, object?>
    {
        ["requestId"] = requestId,
        ["request"] = new Dictionary<string, object?>
        {
            ["url"] = url,
            ["method"] = method,
            ["headers"] = new Dictionary<string, object?>(),
        },
        ["resourceType"] = "Fetch",
    };

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    [InlineData("OPTIONS")]
    public async Task GateActive_BlocksEveryNonGetHeadRequest(string method)
    {
        var (server, browser, session, conn, sessionId) = await CreateSessionAsync();
        await using var _ = browser;
        await using var __ = server;

        await session.EnableNonGetSafetyGateAsync();
        await conn.EmitAsync("Fetch.requestPaused", PausedRequest("req-1", method, "http://127.0.0.1:9/api/bet"), sessionId);
        await server.WaitForCommandAsync(c => c.Method == "Fetch.failRequest" && c.Params.GetProperty("requestId").GetString() == "req-1");

        var fail = server.Commands.First(c => c.Method == "Fetch.failRequest" && c.Params.GetProperty("requestId").GetString() == "req-1");
        Assert.Equal("BlockedByClient", fail.Params.GetProperty("errorReason").GetString());
        Assert.Equal(1, session.BlockedNonGetRequests);
        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.continueRequest" && c.Params.GetProperty("requestId").GetString() == "req-1");
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public async Task GateActive_AllowsGetAndHead(string method)
    {
        var (server, browser, session, conn, sessionId) = await CreateSessionAsync();
        await using var _ = browser;
        await using var __ = server;

        await session.EnableNonGetSafetyGateAsync();
        await conn.EmitAsync("Fetch.requestPaused", PausedRequest("req-ok", method, "http://127.0.0.1:9/spa/markets"), sessionId);
        await server.WaitForCommandAsync(c => c.Method == "Fetch.continueRequest" && c.Params.GetProperty("requestId").GetString() == "req-ok");

        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.failRequest" && c.Params.GetProperty("requestId").GetString() == "req-ok");
        Assert.Equal(0, session.BlockedNonGetRequests);
    }

    [Fact]
    public async Task GateInactive_BaselineDoesNotBlockNonGet()
    {
        var (server, browser, session, conn, sessionId) = await CreateSessionAsync();
        await using var _ = browser;
        await using var __ = server;

        // No gate enabled (baseline render): a non-GET request is continued, not blocked.
        await conn.EmitAsync("Fetch.requestPaused", PausedRequest("req-base", "POST", "http://127.0.0.1:9/api/x"), sessionId);
        await server.WaitForCommandAsync(c => c.Method == "Fetch.continueRequest" && c.Params.GetProperty("requestId").GetString() == "req-base");

        Assert.Equal(0, session.BlockedNonGetRequests);
        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.failRequest");
    }

    [Fact]
    public async Task GateEnable_SendsFetchEnableOnce_Idempotent()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;

        await session.EnableNonGetSafetyGateAsync();
        await session.EnableNonGetSafetyGateAsync();

        Assert.Single(server.Commands, c => c.Method == "Fetch.enable");
    }

    [Fact]
    public async Task ConsentNone_NoClick_NoGate()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;

        var applied = await session.ApplyConsentStateAsync("none", "#accept", "#reject");

        Assert.False(applied);
        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.enable");
        Assert.DoesNotContain(server.Commands, c => c.Method == "Runtime.evaluate" && c.Params.GetProperty("expression").GetString()!.StartsWith(ClickDiscoveryDomScripts.ClickMarker));
    }

    [Fact]
    public async Task ConsentAccepted_EnablesGate_AndClicksSafeSelector()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;
        server.EvaluateResponder = expression =>
        {
            if (expression.StartsWith(ClickDiscoveryDomScripts.ClickMarker, StringComparison.Ordinal))
            {
                return new Dictionary<string, object?> { ["clicked"] = true };
            }

            if (expression.Contains("aria-label", StringComparison.Ordinal))
            {
                return "Accept all";
            }

            return null;
        };

        var applied = await session.ApplyConsentStateAsync("accepted", "#accept", null);

        Assert.True(applied);
        // Layer 2: the gate is active for the consent click.
        Assert.Contains(server.Commands, c => c.Method == "Fetch.enable");
        Assert.Contains(server.Commands, c => c.Method == "Runtime.evaluate" && c.Params.GetProperty("expression").GetString()!.StartsWith(ClickDiscoveryDomScripts.ClickMarker));
    }

    [Fact]
    public async Task ConsentAccepted_DestructiveTarget_NeverClicked()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;
        server.EvaluateResponder = expression =>
        {
            if (expression.StartsWith(ClickDiscoveryDomScripts.ClickMarker, StringComparison.Ordinal))
            {
                return new Dictionary<string, object?> { ["clicked"] = true };
            }

            if (expression.Contains("aria-label", StringComparison.Ordinal))
            {
                return "Logout"; // destructive target
            }

            return null;
        };

        var applied = await session.ApplyConsentStateAsync("accepted", "#logout-btn", null);

        Assert.False(applied);
        // Layer 1: the destructive target is never clicked.
        Assert.DoesNotContain(server.Commands, c => c.Method == "Runtime.evaluate" && c.Params.GetProperty("expression").GetString()!.StartsWith(ClickDiscoveryDomScripts.ClickMarker));
    }

    [Fact]
    public async Task ConsentAccepted_NullSelector_NoClick()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;

        var applied = await session.ApplyConsentStateAsync("accepted", null, null);

        Assert.False(applied);
        Assert.DoesNotContain(server.Commands, c => c.Method == "Fetch.enable");
    }
}
