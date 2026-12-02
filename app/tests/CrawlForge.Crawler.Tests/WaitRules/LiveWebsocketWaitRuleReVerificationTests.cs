using System.Diagnostics;
using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Capture;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Crawler.Tests.CaptureModes.TestSupport;
using CrawlForge.Crawler.Tests.ClickDiscovery;
using Xunit;

namespace CrawlForge.Crawler.Tests.WaitRules;

/// <summary>
/// WP-11-03 Item A — RE-VERIFICATION of the phase-10 wait-rule evidence for the
/// live-websocket trap (/live/odds.html, criterion #54). NOT a second wait rule and
/// NO product change (D-028 R9; the rendering seam hands off to WP-11-02, R5).
/// <para>
/// Provable facts re-verified here:
/// (a) long-lived websocket / SSE / long-poll connections are EXCLUDED from the
///     §5.6.2 quiet-network test (<see cref="NetworkWaterfallRecorder"/>);
/// (b) the rule settles when DOM and network are genuinely quiet, before the cap;
/// (c) the live-websocket pattern (fixture server.mjs pushes a DOM mutation every
///     300 ms, faster than the 500 ms quiet window) keeps the NETWORK quiet but the
///     DOM drives the wait to <see cref="RenderWaitDecision.HardCapReached"/>; the
///     phase-10 D2 render-budget headroom then yields a RENDERED capture at the cap
///     (not a timeout-to-raw).
/// </para>
/// <para>
/// TIER-2 RESOLVED (D-030 option a, owner approved; grant D-032): WP-11-02 added the
/// DOM-streaming settle exemption to CdpPageSession.WaitForSettleAsync (additive
/// NetworkWaterfallRecorder.InFlightStreamingCount; RenderWaitRule.cs unchanged).
/// Streaming-only activity now settles WITHOUT the cap. The session-level
/// re-verification below drives the real WaitForSettleAsync for the /live/odds.html
/// pattern (criterion #54); the pure-rule facts above remain valid — the rule is
/// unchanged, the session supplies an effective DOM-quiet age upstream of it.
/// </para>
/// <para>
/// D-038 (product defect, gate run 2): the exemption never fired on real Chrome because
/// <see cref="NetworkWaterfallRecorder"/> consumed only the six request-lifecycle events,
/// while Chrome reports websockets through the Network.webSocket* family — so
/// InFlightStreamingCount stayed 0. The session proof below now emits that REAL wire family
/// (webSocketCreated + webSocketHandshakeResponseReceived); the legacy synthetic
/// requestWillBeSent type="websocket" shape is kept only as a MapResourceType regression
/// fact, never as evidence of real-Chrome behavior.
/// </para>
/// </summary>
public sealed class LiveWebsocketWaitRuleReVerificationTests : IClassFixture<CaptureTestStack>
{
    private readonly CaptureTestStack _stack;

    /// <summary>Creates the suite over the real capture persistence stack.</summary>
    /// <param name="stack">Shared capture test stack.</param>
    public LiveWebsocketWaitRuleReVerificationTests(CaptureTestStack stack) => _stack = stack;

    // (a) The open /ws/odds websocket is excluded from the quiet-network test but
    //     still retained in the waterfall for provenance (D-028 R12).
    [Fact]
    public async Task LiveOdds_OpenWebsocket_ExcludedFromQuietNetwork_RetainedInWaterfall()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"doc","type":"Document","request":{"url":"https://fixture.test/live/odds.html","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"doc","type":"Document","response":{"url":"https://fixture.test/live/odds.html","status":200,"mimeType":"text/html","headers":{}}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"doc","encodedDataLength":900}
            """));
        // LEGACY synthetic shape, kept deliberately: this fact is about MapResourceType
        // ("WebSocket" -> "websocket") feeding the quiet test, NOT about the wire. Real
        // Chrome reports websockets through the webSocket* event family — D-038 — which is
        // exercised for real in LiveOdds_StreamingOnlyActivity_SettlesWithoutCap below and
        // in NetworkWaterfallRecorderTests.
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"ws","type":"WebSocket","request":{"url":"wss://fixture.test/ws/odds","method":"GET"}}
            """));

        // The open websocket never counts against quiescence.
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
        var ageBefore = recorder.LastActivityAgeMs;
        await Task.Delay(60);

        // A websocket frame (streaming data) does NOT reset the network-quiet clock.
        recorder.OnEvent(Event("Network.dataReceived", """
            {"requestId":"ws","dataLength":12,"encodedDataLength":12}
            """));
        Assert.True(recorder.LastActivityAgeMs >= ageBefore);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);

        // Provenance: the websocket is still recorded in the stored waterfall shape.
        Assert.Contains(recorder.GetEntries(), e => e.ResourceType == "websocket");
    }

    // (a) SSE mime and long-polling pending requests are likewise excluded.
    [Fact]
    public async Task SseMime_AndLongPollPending_AreExcludedFromQuietNetwork()
    {
        var sse = new NetworkWaterfallRecorder();
        sse.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"XHR","request":{"url":"https://fixture.test/sse","method":"GET"}}
            """));
        sse.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"XHR","response":{"url":"https://fixture.test/sse","status":200,"mimeType":"text/event-stream","headers":{}}}
            """));
        Assert.Equal(0, sse.InFlightNonStreamingCount);

        var longPoll = new NetworkWaterfallRecorder(streamingPendingThresholdMs: 60);
        longPoll.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"XHR","request":{"url":"https://fixture.test/long-poll","method":"GET"}}
            """));
        Assert.Equal(1, longPoll.InFlightNonStreamingCount);
        await Task.Delay(120);
        Assert.Equal(0, longPoll.InFlightNonStreamingCount);
    }

    // (b) A genuinely quiet page settles before the hard cap.
    [Fact]
    public void GenuinelyQuietPage_SettlesBeforeHardCap()
    {
        var rule = new RenderWaitRule(quietMs: 500, hardCapMs: 20_000);
        var decision = rule.Evaluate(
            domReady: true,
            domQuietAgeMs: 600,
            inFlightNonStreaming: 0,
            networkQuietAgeMs: 600,
            elapsedMs: 1200);
        Assert.Equal(RenderWaitDecision.Settled, decision);
    }

    // (c) Pure-rule fact (the rule is UNCHANGED): given NON-exempted DOM input — the
    //     live-websocket DOM mutates every 300 ms (< 500 ms quiet window) — the
    //     network side stays quiet (websocket excluded) but the DOM age never reaches
    //     the window, so the rule runs to the hard cap. The D-030 session exemption
    //     (WP-11-02) supplies an effective DOM-quiet age UPSTREAM of this rule, so the
    //     real /live/odds.html session settles without the cap — re-verified in
    //     LiveOdds_StreamingOnlyActivity_SettlesWithoutCap below.
    [Fact]
    public void LiveOdds_DomMutatesEvery300ms_NetworkQuiet_DrivesToHardCap()
    {
        var rule = new RenderWaitRule(quietMs: 500, hardCapMs: 20_000);

        // Simulate the fixture: a DOM mutation every 300 ms resets domQuietAge; the
        // open websocket is excluded so inFlightNonStreaming stays 0 and the network
        // quiet age grows unbounded.
        for (long elapsed = 0; elapsed < 20_000; elapsed += 100)
        {
            var domQuietAge = elapsed % 300; // 0..299 — never reaches the 500 ms window
            var decision = rule.Evaluate(
                domReady: true,
                domQuietAgeMs: domQuietAge,
                inFlightNonStreaming: 0,
                networkQuietAgeMs: elapsed,
                elapsedMs: elapsed);
            Assert.Equal(RenderWaitDecision.Waiting, decision);
        }

        // At the cap the wait stops and capture proceeds with the current state.
        var atCap = rule.Evaluate(true, domQuietAgeMs: 100, inFlightNonStreaming: 0, networkQuietAgeMs: 20_000, elapsedMs: 20_000);
        Assert.Equal(RenderWaitDecision.HardCapReached, atCap);
    }

    // (c) D2 headroom: the render budget exceeds the hard cap, so the at-cap
    //     live-websocket render yields a RENDERED capture instead of timing out to raw.
    [Fact]
    public async Task LiveOdds_AtCapRender_YieldsRenderedCapture_WithBudgetHeadroom()
    {
        var settings = new CaptureSettings(RenderWaitQuietMs: 500, RenderWaitHardCapMs: 1000);
        UrlRecordDto url = await _stack.CreateUrlAsync("/live/odds.html");
        DomDocument raw = CaptureDomBuilder.WordsPage(url.CanonicalUrl, "Odds", 50);

        // Mirrors HeadlessRenderingPool: the budget covers the WHOLE render; a render
        // consuming hard-cap (1 s) + 0.5 s launch overhead must still SUCCEED.
        var pool = new BudgetAwarePool(TimeSpan.FromMilliseconds(1500));
        pool.Register(url.CanonicalUrl, "<rendered:odds>");
        var parser = new RegisteredDomParser().Register(
            "<rendered:odds>", CaptureDomBuilder.WordsPage(url.CanonicalUrl, "Odds", 80));
        var coordinator = new CaptureModeCoordinator(
            CaptureMode.Js, settings, pool, parser, _stack.ContentStore, _stack.Urls, _stack.Urls);

        RenderedCaptureOutcome outcome = await coordinator.CaptureAsync(new RenderedCaptureRequest(
            _stack.AuditId, url.Id, url.CanonicalUrl, url.Path, url.Depth, raw, 100,
            _stack.NewConfiguration(_stack.ProjectId, CaptureMode.Js, settings), CaptureDefaults.DesktopDevice));

        RenderRequest request = Assert.Single(pool.Requests);
        Assert.NotNull(request.TimeoutSeconds);
        Assert.True(request.TimeoutSeconds > settings.RenderWaitHardCapMs / 1000,
            $"render budget {request.TimeoutSeconds}s must exceed the wait hard cap {settings.RenderWaitHardCapMs / 1000}s");
        Assert.True(outcome.Rendered);
        Assert.Equal(CaptureSource.Rendered, outcome.CaptureSource);
        Assert.Null(outcome.RenderFailureReason);
        UrlRecordDto? stored = await _stack.Urls.GetByIdAsync(url.Id);
        Assert.Equal(CaptureSource.Rendered, stored!.CaptureSource);
    }

    // (d) D-030 re-verification (criterion #54): the REAL CdpPageSession.WaitForSettleAsync
    //     settles the /live/odds.html streaming-only pattern WITHOUT the 20 s cap.
    //     Complements WP-11-02's DomStreamingSettleExemptionTests from the wait-rule side.
    [Fact]
    public async Task LiveOdds_StreamingOnlyActivity_SettlesWithoutCap()
    {
        var (server, browser, session, conn, sessionId) = await CreateLiveOddsSessionAsync();
        await using var _ = browser;
        await using var __ = server;

        // The fixture feed mutates the DOM every 300 ms (< 500 ms quiet window); the
        // observer is present and the DOM age never reaches the window.
        ScriptDom(server, domQuietMs: 50, mutations: 100);
        // The open /ws/odds websocket is the SOLE ongoing activity, scripted with the
        // REAL CDP WebSocket event family (D-038) — Chrome never reports a websocket
        // through Network.requestWillBeSent.
        await conn.EmitAsync("Network.webSocketCreated", OddsWebSocketCreated("ws-odds"), sessionId);
        await EmitOddsHandshakeAsync(conn, sessionId, "ws-odds");
        await Task.Delay(600); // non-streaming network ages past the 500 ms quiet window

        Assert.Equal(0, session.Recorder.InFlightNonStreamingCount);
        Assert.True(session.Recorder.InFlightStreamingCount > 0);

        var clock = Stopwatch.StartNew();
        var settled = await session.WaitForSettleAsync(clock, requireNavigationActivity: false);

        // D-030 exemption: streaming-driven DOM churn no longer holds the page to the cap.
        Assert.True(settled);
        Assert.True(clock.ElapsedMilliseconds < 20_000,
            $"expected /live/odds.html to settle without the 20 s cap, took {clock.ElapsedMilliseconds}ms");
    }

    private static readonly DeviceProfile Desktop = new("desktop", 1366, 768, "CrawlForge-Render-Desktop", IsMobile: false);

    private static async Task<(ScriptedCdpServer Server, CdpBrowser Browser, CdpPageSession Session, ScriptedCdpServer.FakeConn Conn, string SessionId)> CreateLiveOddsSessionAsync()
    {
        var server = ScriptedCdpServer.Start();
        var browser = await CdpBrowser.ConnectAsync(server.Endpoint);
        var conn = await server.WaitForConnectionAsync();
        var contextId = await browser.CreateBrowserContextAsync();
        var targetId = await browser.CreateTargetAsync(contextId, "about:blank");
        var sessionId = await browser.AttachAsync(targetId);
        // Fixture-faithful quiet window + the real 20 s cap.
        var options = new RenderingPoolOptions { RenderWaitQuietMs = 500, RenderWaitHardCapMs = 20_000 };
        var session = new CdpPageSession(browser, targetId, sessionId, contextId, options);
        await session.InitializeAsync(new RenderRequest("http://127.0.0.1:9/live/odds.html", Desktop));
        return (server, browser, session, conn, sessionId);
    }

    /// <summary>Scripts the DOM-quiet observation: ready complete, observer present (count&gt;=0).</summary>
    private static void ScriptDom(ScriptedCdpServer server, long domQuietMs, long mutations) =>
        server.EvaluateResponder = expression => expression.Contains("domQuietMs", StringComparison.Ordinal)
            ? new Dictionary<string, object?> { ["ready"] = "complete", ["domQuietMs"] = domQuietMs, ["count"] = mutations }
            : null;

    /// <summary>
    /// The fixture's real websocket open event (D-038): <c>Network.webSocketCreated</c>
    /// {requestId, url} — the shape Chrome emits, with no <c>request</c> object and no
    /// <c>type</c> member (those belonged to the synthetic requestWillBeSent shape).
    /// </summary>
    private static object OddsWebSocketCreated(string requestId) => new Dictionary<string, object?>
    {
        ["requestId"] = requestId,
        ["url"] = "ws://127.0.0.1:9/ws/odds",
    };

    /// <summary>The 101 handshake Chrome reports on the same request id.</summary>
    private static Task EmitOddsHandshakeAsync(ScriptedCdpServer.FakeConn conn, string sessionId, string requestId) =>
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

    private static CdpEvent Event(string method, string paramsJson) =>
        new(method, JsonDocument.Parse(paramsJson).RootElement.Clone(), "session-waitrules");

    /// <summary>
    /// Fake pool mirroring the real pool's CancelAfter(budget) semantics: a render
    /// that outlives the whole-render budget throws the same Timeout failure.
    /// </summary>
    private sealed class BudgetAwarePool : IRenderingPool
    {
        private readonly TimeSpan _renderDuration;
        private readonly Dictionary<string, string> _pages = new(StringComparer.Ordinal);

        public BudgetAwarePool(TimeSpan renderDuration) => _renderDuration = renderDuration;

        public List<RenderRequest> Requests { get; } = [];

        public void Register(string url, string html) => _pages[url] = html;

        public async Task<RenderedPage> RenderAsync(RenderRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            budget.CancelAfter(TimeSpan.FromSeconds(request.TimeoutSeconds ?? 30));
            try
            {
                await Task.Delay(_renderDuration, budget.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new RenderFailureException(RenderFailureKind.Timeout,
                    $"render exceeded its {request.TimeoutSeconds}s budget");
            }

            string html = _pages.TryGetValue(request.Url, out string? registered)
                ? registered
                : "<html><head><title>identity</title></head><body></body></html>";
            return new RenderedPage(request.Url, html, ReadOnlyMemory<byte>.Empty, Array.Empty<ConsoleMessage>(), null);
        }
    }
}
