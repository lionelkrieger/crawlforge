using System.Text.Json;
using CrawlForge.Crawler.Rendering;
using Xunit;

namespace CrawlForge.Crawler.Tests.WaitRules;

/// <summary>
/// WP-11-03 canonical contract conformance (phase-11 YAML contract_tests:
/// "render settle telemetry: quiet-network decision excluding long-lived streaming
/// connections; settle time &lt; 20 s cap"). RE-VERIFICATION of the phase-10 wait
/// rule (D-028 R9) — no product change, no second wait rule; the rendering seam
/// hands off to WP-11-02 (R5). The fixture-specific live-websocket pattern and the
/// D2 render-budget headroom are covered by
/// <see cref="LiveWebsocketWaitRuleReVerificationTests"/>.
/// </summary>
public sealed class WaitRuleConformanceTests
{
    private static CdpEvent Event(string method, string paramsJson) =>
        new(method, JsonDocument.Parse(paramsJson).RootElement.Clone(), "session-conformance");

    [Fact]
    public void DefaultHardCap_Is20Seconds()
    {
        var rule = new RenderWaitRule();
        Assert.Equal(500, rule.QuietMs);
        Assert.Equal(20_000, rule.HardCapMs);
    }

    [Fact]
    public void QuietNetworkDecision_ExcludesLongLivedStreamingConnections()
    {
        var recorder = new NetworkWaterfallRecorder();
        // An open websocket and an open SSE stream are long-lived streaming
        // connections; neither counts against the quiet-network decision.
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"ws","type":"WebSocket","request":{"url":"wss://fixture.test/ws/odds","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"sse","type":"XHR","request":{"url":"https://fixture.test/sse","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"sse","type":"XHR","response":{"url":"https://fixture.test/sse","status":200,"mimeType":"text/event-stream","headers":{}}}
            """));

        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void SettleTime_BelowHardCap_WhenDomAndNetworkQuiet()
    {
        var rule = new RenderWaitRule();
        var decision = rule.Evaluate(
            domReady: true,
            domQuietAgeMs: 600,
            inFlightNonStreaming: 0,
            networkQuietAgeMs: 600,
            elapsedMs: 1200);

        Assert.Equal(RenderWaitDecision.Settled, decision);
        Assert.True(1200 < rule.HardCapMs, "settle time must be below the 20 s cap");
    }

    [Fact]
    public void StreamingConnectionsOpen_DoNotPreventSettleBeforeCap()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"ws","type":"WebSocket","request":{"url":"wss://fixture.test/ws/odds","method":"GET"}}
            """));

        var rule = new RenderWaitRule();
        // The recorder reports zero in-flight non-streaming requests despite the
        // open websocket, so a quiet DOM + network settles well before the cap.
        var decision = rule.Evaluate(
            domReady: true,
            domQuietAgeMs: 600,
            inFlightNonStreaming: recorder.InFlightNonStreamingCount,
            networkQuietAgeMs: 600,
            elapsedMs: 1500);

        Assert.Equal(RenderWaitDecision.Settled, decision);
    }

    [Fact]
    public void HardCap_StopsWait_At20Seconds()
    {
        var rule = new RenderWaitRule();
        var decision = rule.Evaluate(
            domReady: false,
            domQuietAgeMs: 0,
            inFlightNonStreaming: 3,
            networkQuietAgeMs: 0,
            elapsedMs: 20_000);
        Assert.Equal(RenderWaitDecision.HardCapReached, decision);
    }
}
