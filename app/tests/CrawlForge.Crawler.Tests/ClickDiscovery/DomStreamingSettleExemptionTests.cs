using System.Diagnostics;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Crawler.Rendering;
using Xunit;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// §5.6.4 D-030 (option a) DOM-streaming settle exemption (WP-11-02; grant D-032).
/// Drives the REAL CdpPageSession.WaitForSettleAsync against a scripted CDP server:
/// when streaming is the SOLE ongoing activity (non-streaming network quiet, no real
/// content in flight) the page settles without the hard cap even though streaming-
/// driven DOM mutations continue. Safety: a genuinely-loading page still waits;
/// baseline no-streaming pages are unaffected; pure client-side DOM churn with no
/// streaming still goes to the cap. RenderWaitRule.cs is unchanged — the session
/// computes an effective DOM-quiet age and the pure rule returns Settled.
/// <para>
/// D-038 wire-shape fidelity: the streaming connection is scripted with the REAL
/// CDP WebSocket event family (webSocketCreated + webSocketHandshakeResponseReceived),
/// not the synthetic <c>Network.requestWillBeSent type="websocket"</c> shape real
/// Chrome never emits. That mismatch is what let the recorder defect reach the gate.
/// </para>
/// </summary>
public sealed class DomStreamingSettleExemptionTests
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
        // Fast quiet period + short cap so the "still waits" proofs are quick.
        // StreamingPendingThresholdMs (3000) stays above the cap so a pending
        // non-streaming xhr is never reclassified as long-poll mid-test.
        var options = new RenderingPoolOptions { RenderWaitQuietMs = 100, RenderWaitHardCapMs = 1500, StreamingPendingThresholdMs = 3000 };
        var session = new CdpPageSession(browser, targetId, sessionId, contextId, options);
        await session.InitializeAsync(new RenderRequest("http://127.0.0.1:9/live/odds.html", Desktop));
        return (server, browser, session, conn, sessionId);
    }

    /// <summary>Scripts the DOM-quiet observation: ready complete, observer present (count>=0).</summary>
    private static void ScriptDom(ScriptedCdpServer server, long domQuietMs, long mutations) =>
        server.EvaluateResponder = expression => expression.Contains("domQuietMs", StringComparison.Ordinal)
            ? new Dictionary<string, object?> { ["ready"] = "complete", ["domQuietMs"] = domQuietMs, ["count"] = mutations }
            : null;

    /// <summary>
    /// Emits the REAL CDP WebSocket event family for an open feed (D-038). Chrome reports a
    /// websocket through Network.webSocketCreated + webSocketWillSendHandshakeRequest +
    /// webSocketHandshakeResponseReceived and NEVER through Network.requestWillBeSent; the
    /// earlier synthetic <c>requestWillBeSent type="websocket"</c> shape is a wire shape real
    /// Chrome never emits, which is exactly why the recorder defect reached the gate. Feeding
    /// the real family here is the wire-shape fidelity proof (CLAUDE.md known gotcha).
    /// </summary>
    private static Task EmitOpenWebSocketAsync(ScriptedCdpServer.FakeConn conn, string sessionId, string requestId) =>
        conn.EmitAsync("Network.webSocketCreated", new Dictionary<string, object?>
        {
            ["requestId"] = requestId,
            ["url"] = "ws://127.0.0.1:9/odds-feed",
        }, sessionId);

    /// <summary>Completes the handshake the way Chrome reports it (101 Switching Protocols).</summary>
    private static Task EmitWebSocketHandshakeAsync(ScriptedCdpServer.FakeConn conn, string sessionId, string requestId) =>
        conn.EmitAsync("Network.webSocketHandshakeResponseReceived", new Dictionary<string, object?>
        {
            ["requestId"] = requestId,
            ["timestamp"] = 0.0,
            ["response"] = new Dictionary<string, object?>
            {
                ["status"] = 101,
                ["statusText"] = "Switching Protocols",
                ["headers"] = new Dictionary<string, object?>
                {
                    ["Upgrade"] = "websocket",
                    ["Connection"] = "Upgrade",
                },
                ["headersText"] = "HTTP/1.1 101 Switching Protocols\r\n",
            },
        }, sessionId);

    private static object XhrRequest(string requestId) => new Dictionary<string, object?>
    {
        ["requestId"] = requestId,
        ["request"] = new Dictionary<string, object?> { ["url"] = "http://127.0.0.1:9/api/content", ["method"] = "GET" },
        ["type"] = "xhr",
    };

    [Fact]
    public async Task StreamingOnlyActivity_SettlesWithoutHardCap()
    {
        var (server, browser, session, conn, sessionId) = await CreateSessionAsync();
        await using var _ = browser;
        await using var __ = server;

        // DOM mutates continuously (streaming-driven feed); observer present.
        ScriptDom(server, domQuietMs: 50, mutations: 100);
        // A websocket feed (real wire family) is the sole ongoing activity (excluded from the quiet test).
        await EmitOpenWebSocketAsync(conn, sessionId, "ws-1");
        await EmitWebSocketHandshakeAsync(conn, sessionId, "ws-1");
        await Task.Delay(200); // non-streaming network ages past the quiet period

        Assert.Equal(0, session.Recorder.InFlightNonStreamingCount);
        Assert.True(session.Recorder.InFlightStreamingCount > 0);

        var clock = Stopwatch.StartNew();
        var settled = await session.WaitForSettleAsync(clock, requireNavigationActivity: false);

        Assert.True(settled);
        Assert.True(clock.ElapsedMilliseconds < 1500, $"expected settle without the cap, took {clock.ElapsedMilliseconds}ms");
    }

    [Fact]
    public async Task NonStreamingInFlight_StillWaitsToCap()
    {
        var (server, browser, session, conn, sessionId) = await CreateSessionAsync();
        await using var _ = browser;
        await using var __ = server;

        ScriptDom(server, domQuietMs: 50, mutations: 100);
        // A websocket feed (real wire family) AND a genuinely-loading non-streaming request (no response).
        await EmitOpenWebSocketAsync(conn, sessionId, "ws-1");
        await EmitWebSocketHandshakeAsync(conn, sessionId, "ws-1");
        await conn.EmitAsync("Network.requestWillBeSent", XhrRequest("xhr-1"), sessionId);
        await Task.Delay(200);

        Assert.True(session.Recorder.InFlightNonStreamingCount > 0);
        Assert.True(session.Recorder.InFlightStreamingCount > 0);

        var clock = Stopwatch.StartNew();
        var settled = await session.WaitForSettleAsync(clock, requireNavigationActivity: false);

        // Real content still loading: the exemption must NOT fire; the cap bounds the wait.
        Assert.False(settled);
        Assert.True(clock.ElapsedMilliseconds >= 1500);
    }

    [Fact]
    public async Task BaselineNoStreaming_QuietDom_SettlesNormally()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;

        // Baseline: DOM already quiet, no streaming, no network.
        ScriptDom(server, domQuietMs: 5000, mutations: 0);
        await Task.Delay(200);

        Assert.Equal(0, session.Recorder.InFlightStreamingCount);

        var clock = Stopwatch.StartNew();
        var settled = await session.WaitForSettleAsync(clock, requireNavigationActivity: false);

        // Settles through the unchanged rule (DOM quiet), no exemption involved.
        Assert.True(settled);
        Assert.True(clock.ElapsedMilliseconds < 1500);
    }

    [Fact]
    public async Task PureDomChurnNoStreaming_StillGoesToCap()
    {
        var (server, browser, session, _, _) = await CreateSessionAsync();
        await using var _b = browser;
        await using var __s = server;

        // DOM churns but there is NO streaming and NO network (e.g. a client-side
        // animation). The exemption is streaming-only, so this must NOT settle early.
        ScriptDom(server, domQuietMs: 50, mutations: 100);
        await Task.Delay(200);

        Assert.Equal(0, session.Recorder.InFlightStreamingCount);
        Assert.Equal(0, session.Recorder.InFlightNonStreamingCount);

        var clock = Stopwatch.StartNew();
        var settled = await session.WaitForSettleAsync(clock, requireNavigationActivity: false);

        Assert.False(settled);
        Assert.True(clock.ElapsedMilliseconds >= 1500);
    }
}
