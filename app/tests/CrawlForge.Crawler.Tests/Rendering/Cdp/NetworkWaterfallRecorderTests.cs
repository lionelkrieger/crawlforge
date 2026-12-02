using System.Text.Json;
using CrawlForge.Crawler.Rendering;
using Xunit;

namespace CrawlForge.Crawler.Tests.Rendering;

/// <summary>
/// Pure CDP-event → locked-waterfall reduction (CR-006/CR-031 component
/// proof): field mapping, transferred bytes, redirects, cache/service-worker
/// flags, and the streaming exclusion feeding the §5.6.2 quiet-network test.
/// </summary>
public sealed class NetworkWaterfallRecorderTests
{
    [Fact]
    public void DocumentAndImage_ProduceLockedEntries_WithTransferredBytes()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Document","request":{"url":"http://127.0.0.1:9/page","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"Document","response":{"url":"http://127.0.0.1:9/page","status":200,"mimeType":"text/html",
             "headers":{"Content-Type":"text/html"},"headersText":"HTTP/1.1 200 OK\r\n\r\n",
             "timing":{"requestTime":1.0,"sendStart":1.1,"receiveHeadersEnd":1.5}}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"1","encodedDataLength":120}
            """));
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"2","type":"Image","request":{"url":"http://127.0.0.1:9/pixel.gif","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"2","type":"Image","response":{"url":"http://127.0.0.1:9/pixel.gif","status":200,"mimeType":"image/gif","headers":{}}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"2","encodedDataLength":43}
            """));

        var entries = recorder.GetEntries();
        Assert.Equal(2, entries.Count);

        var document = entries[0];
        Assert.Equal("http://127.0.0.1:9/page", document.Url);
        Assert.Equal("document", document.ResourceType);
        Assert.Equal("GET", document.Method);
        Assert.Equal(200, document.StatusCode);
        Assert.Equal("text/html", document.MimeType);
        Assert.Equal(120, document.EncodedDataLength);
        // Transferred = encoded body + observed response head text.
        Assert.Equal(120 + "HTTP/1.1 200 OK\r\n\r\n".Length, document.TransferredBytes);
        Assert.NotNull(document.TimingJson);
        Assert.Contains("receiveHeadersEnd", document.TimingJson);
        Assert.False(document.FromCache);
        Assert.False(document.FromServiceWorker);

        var image = entries[1];
        Assert.Equal("image", image.ResourceType);
        // CR-031: the rendered image payload is measurable.
        Assert.True(image.TransferredBytes >= 43);
        Assert.Equal(43, image.EncodedDataLength);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void RedirectHop_ProducesTwoEntries()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Document","request":{"url":"http://127.0.0.1:9/old","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Document","request":{"url":"http://127.0.0.1:9/new","method":"GET"},
             "redirectResponse":{"url":"http://127.0.0.1:9/old","status":301,"mimeType":"text/html","headers":{"Location":"/new"}}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"Document","response":{"url":"http://127.0.0.1:9/new","status":200,"mimeType":"text/html","headers":{}}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"1","encodedDataLength":50}
            """));

        var entries = recorder.GetEntries();
        Assert.Equal(2, entries.Count);
        Assert.Equal("http://127.0.0.1:9/old", entries[0].Url);
        Assert.Equal(301, entries[0].StatusCode);
        Assert.Equal("http://127.0.0.1:9/new", entries[1].Url);
        Assert.Equal(200, entries[1].StatusCode);
    }

    [Fact]
    public void CacheHit_TransferredBytesZero_AndFlagged()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Image","request":{"url":"http://127.0.0.1:9/a.png","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.requestServedFromCache", """
            {"requestId":"1"}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"Image","response":{"url":"http://127.0.0.1:9/a.png","status":200,"mimeType":"image/png","headers":{},"fromDiskCache":true}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"1","encodedDataLength":0}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.True(entry.FromCache);
        Assert.Equal(0, entry.TransferredBytes);
    }

    [Fact]
    public void ServiceWorkerResponse_IsFlagged_AndTransferredZero()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Fetch","request":{"url":"http://127.0.0.1:9/api","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"Fetch","response":{"url":"http://127.0.0.1:9/api","status":200,"mimeType":"application/json","headers":{},"fromServiceWorker":true}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"1","encodedDataLength":10}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.True(entry.FromServiceWorker);
        Assert.Equal(0, entry.TransferredBytes);
        Assert.Equal("fetch", entry.ResourceType);
    }

    [Fact]
    public void DataReceived_Accumulates_WhenLoadingFinishedAbsent()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"XHR","request":{"url":"http://127.0.0.1:9/data","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.dataReceived", """
            {"requestId":"1","dataLength":100,"encodedDataLength":40}
            """));
        recorder.OnEvent(Event("Network.dataReceived", """
            {"requestId":"1","dataLength":100,"encodedDataLength":60}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(100, entry.EncodedDataLength);
        Assert.Equal(100, entry.TransferredBytes);
        Assert.Equal("xhr", entry.ResourceType);
        Assert.Equal(1, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void LoadingFailed_CompletesEntry_WithStatusZero()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Script","request":{"url":"http://127.0.0.1:9/missing.js","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.loadingFailed", """
            {"requestId":"1","errorText":"net::ERR_CONNECTION_REFUSED"}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(0, entry.StatusCode);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Theory]
    [InlineData("WebSocket", "websocket")]
    [InlineData("EventSource", "eventsource")]
    public void StreamingTypes_AreExcludedFromQuietTest(string cdpType, string expectedLabel)
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", $$$"""
            {"requestId":"1","type":"{{{cdpType}}}","request":{"url":"http://127.0.0.1:9/stream","method":"GET"}}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(expectedLabel, entry.ResourceType);
        // Open streaming connection must NOT block quiescence (§5.6.2).
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void EventStreamMime_IsExcludedFromQuietTest()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"XHR","request":{"url":"http://127.0.0.1:9/sse","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"XHR","response":{"url":"http://127.0.0.1:9/sse","status":200,"mimeType":"text/event-stream","headers":{}}}
            """));

        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void OpenChunkedBodyWithoutLength_IsExcludedFromQuietTest()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Fetch","request":{"url":"http://127.0.0.1:9/feed","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"Fetch","response":{"url":"http://127.0.0.1:9/feed","status":200,"mimeType":"application/json","headers":{"Transfer-Encoding":"chunked"}}}
            """));

        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public async Task LongPendingRequest_BecomesStreaming_AfterThreshold()
    {
        var recorder = new NetworkWaterfallRecorder(streamingPendingThresholdMs: 60);
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"XHR","request":{"url":"http://127.0.0.1:9/long-poll","method":"GET"}}
            """));

        Assert.Equal(1, recorder.InFlightNonStreamingCount);
        await Task.Delay(120);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public async Task StreamingActivity_DoesNotResetNetworkQuiet()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"EventSource","request":{"url":"http://127.0.0.1:9/sse","method":"GET"}}
            """));
        await Task.Delay(80);
        var ageBefore = recorder.LastActivityAgeMs;
        recorder.OnEvent(Event("Network.dataReceived", """
            {"requestId":"1","dataLength":10,"encodedDataLength":10}
            """));
        Assert.True(recorder.LastActivityAgeMs >= ageBefore);
    }

    [Fact]
    public void NonStreamingActivity_ResetsNetworkQuiet()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"Script","request":{"url":"http://127.0.0.1:9/app.js","method":"GET"}}
            """));
        Assert.True(recorder.LastActivityAgeMs < 1000);
    }

    [Fact]
    public void MissingType_MapsToOther_AndDocumentResponseIsFound()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","request":{"url":"http://127.0.0.1:9/page","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","response":{"url":"http://127.0.0.1:9/page","status":403,"mimeType":"text/html","headers":{"cf-mitigated":"challenge"}}}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal("other", entry.ResourceType);

        // The WAF hook reads the document response facts.
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"2","type":"Document","request":{"url":"http://127.0.0.1:9/page","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"2","type":"Document","response":{"url":"http://127.0.0.1:9/page","status":200,"mimeType":"text/html","headers":{"Server":"test"}}}
            """));
        var document = recorder.GetDocumentResponse("http://127.0.0.1:9/page");
        Assert.NotNull(document);
        Assert.Equal(200, document!.Value.StatusCode);
        Assert.Equal("test", document.Value.Headers["Server"]);
    }

    [Fact]
    public void EntrySoftCap_BoundsRetainedEntries()
    {
        var recorder = new NetworkWaterfallRecorder(maxEntries: 3);
        for (var i = 0; i < 10; i++)
        {
            recorder.OnEvent(Event("Network.requestWillBeSent", $$$"""
                {"requestId":"{{{i}}}","type":"Image","request":{"url":"http://127.0.0.1:9/img-{{{i}}}","method":"GET"}}
                """));
        }

        Assert.Equal(3, recorder.GetEntries().Count);
    }

    [Fact]
    public void NonNetworkEvents_AreIgnored()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Page.loadEventFired", """
            {"timestamp":1.0}
            """));
        Assert.Empty(recorder.GetEntries());
    }

    // --- D-038: the REAL CDP WebSocket event family -----------------------------------
    // Chrome reports a websocket through Network.webSocketCreated /
    // webSocketWillSendHandshakeRequest / webSocketHandshakeResponseReceived /
    // webSocketClosed / webSocketFrameError (frames: webSocketFrameSent /
    // webSocketFrameReceived) and NEVER through Network.requestWillBeSent. Before D-038
    // the recorder consumed only the six request-lifecycle events, so a real live feed
    // produced no waterfall entry and InFlightStreamingCount stayed 0 — the §5.6.4 D-030
    // DOM-streaming settle exemption could never fire (gate run 2, /live/odds.html).

    /// <summary>Chrome's 101 handshake response on a websocket (request id "ws").</summary>
    private const string HandshakeResponseJson = """
        {"requestId":"ws","timestamp":1000.5,"wallTime":1700000000.123,
         "response":{"status":101,"statusText":"Switching Protocols",
                     "headers":{"Upgrade":"websocket","Connection":"Upgrade"},
                     "headersText":"HTTP/1.1 101 Switching Protocols\r\n",
                     "timing":{"requestTime":1000.4,"sendStart":1000.42,"receiveHeadersEnd":1000.55}}}
        """;

    private static CdpEvent WebSocketCreated(string requestId, string url) =>
        Event("Network.webSocketCreated", $$"""{"requestId":"{{requestId}}","url":"{{url}}"}""");

    [Fact]
    public async Task WebSocketCreated_OpensStreamingEntry_DoesNotResetQuietClock()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"doc","type":"Document","request":{"url":"http://127.0.0.1:9/live/odds.html","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"doc","type":"Document","response":{"url":"http://127.0.0.1:9/live/odds.html","status":200,"mimeType":"text/html","headers":{}}}
            """));
        recorder.OnEvent(Event("Network.loadingFinished", """
            {"requestId":"doc","encodedDataLength":900}
            """));
        await Task.Delay(60);
        var ageBefore = recorder.LastActivityAgeMs;

        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));

        var entry = Assert.Single(recorder.GetEntries(), e => e.ResourceType == "websocket");
        Assert.Equal("ws://127.0.0.1:9/ws/odds", entry.Url);
        Assert.Equal("GET", entry.Method);
        Assert.Equal(0, entry.StatusCode); // no handshake response observed yet
        Assert.Null(entry.MimeType);
        // The open websocket IS the streaming in-flight signal (D-030 exemption input) and
        // never blocks the quiet-network test; completion is implied by the in-flight count.
        Assert.Equal(1, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
        // Streaming is excluded from the quiet test: the clock was NOT reset.
        Assert.True(ageBefore > 0, $"expected an aged quiet clock, saw {ageBefore}ms");
        Assert.True(recorder.LastActivityAgeMs >= ageBefore,
            $"webSocketCreated must not reset the quiet-network clock ({ageBefore} -> {recorder.LastActivityAgeMs})");
        // Provenance: both the document and the websocket are retained.
        Assert.Equal(2, recorder.GetEntries().Count);
    }

    [Fact]
    public void WebSocketHandshakeResponse_AppliesOneOhOneResponseFacts()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));

        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(101, entry.StatusCode);
        // Chrome sends no mimeType on the handshake response: null-safe, not fabricated.
        Assert.Null(entry.MimeType);
        Assert.NotNull(entry.TimingJson);
        Assert.Contains("receiveHeadersEnd", entry.TimingJson);
        // The gate-relevant stored shape: resourceType websocket + 101 after the handshake.
        Assert.Equal("websocket", entry.ResourceType);
        // Transferred = observed response head (no body bytes yet).
        Assert.Equal("HTTP/1.1 101 Switching Protocols\r\n".Length, entry.TransferredBytes);
        Assert.Equal(0, entry.EncodedDataLength);
        Assert.Equal(1, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void WebSocketHandshakeResponse_WithoutTiming_LeavesTimingJsonNull()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));
        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", """
            {"requestId":"ws","timestamp":1000.5,"response":{"status":101,"statusText":"Switching Protocols","headers":{}}}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(101, entry.StatusCode);
        Assert.Null(entry.TimingJson);
        Assert.Null(entry.MimeType);
        Assert.Equal(0, entry.TransferredBytes);
    }

    [Fact]
    public async Task WebSocketFrameEvents_AreIgnored_EntryAndQuietClockUnchanged()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));
        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));
        var before = Assert.Single(recorder.GetEntries());
        await Task.Delay(60);
        var ageBefore = recorder.LastActivityAgeMs;

        // The fixture feed pushes an odds frame every 300 ms (server.mjs:71-74).
        recorder.OnEvent(Event("Network.webSocketFrameReceived", """
            {"requestId":"ws","timestamp":1001.0,"response":{"opcode":1,"mask":false,"payloadData":"2.34 - 1.87"}}
            """));
        recorder.OnEvent(Event("Network.webSocketFrameSent", """
            {"requestId":"ws","timestamp":1001.5,"response":{"opcode":1,"mask":true,"payloadData":"ping"}}
            """));

        var after = Assert.Single(recorder.GetEntries());
        Assert.Equal(before, after); // the locked entry is untouched (no byte/frame accounting)
        Assert.Equal(1, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
        Assert.True(recorder.LastActivityAgeMs >= ageBefore,
            $"websocket frames must not reset the quiet-network clock ({ageBefore} -> {recorder.LastActivityAgeMs})");
    }

    [Fact]
    public void WebSocketClosed_CompletesEntry_AndStaysInWaterfall()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));
        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));
        Assert.Equal(1, recorder.InFlightStreamingCount);

        recorder.OnEvent(Event("Network.webSocketClosed", """
            {"requestId":"ws","timestamp":1002.0}
            """));

        // A closed feed is no longer ongoing activity: the D-030 exemption must not stay alive on it.
        Assert.Equal(0, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(101, entry.StatusCode);
        Assert.Equal("websocket", entry.ResourceType);
    }

    [Fact]
    public void WebSocketFrameError_CompletesEntry_AndLeavesInFlightCounts()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));

        recorder.OnEvent(Event("Network.webSocketFrameError", """
            {"requestId":"ws","timestamp":1002.0,"errorMessage":"net::ERR_SOCKET_NOT_CONNECTED"}
            """));

        // Failed is terminal like loadingFailed (internal state: the locked entry shape has
        // no failure member, exactly as for a failed request).
        Assert.Equal(0, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal(0, entry.StatusCode);
        Assert.Equal("websocket", entry.ResourceType);
    }

    [Fact]
    public void WebSocketHandshakeRequestWithoutCreated_AdmitsEntryFromRequestUrl()
    {
        var recorder = new NetworkWaterfallRecorder();

        // Defensive path: webSocketCreated was missed (late subscription / filtered event).
        recorder.OnEvent(Event("Network.webSocketWillSendHandshakeRequest", """
            {"requestId":"ws","timestamp":1000.0,"wallTime":1700000000.0,
             "request":{"url":"ws://127.0.0.1:9/ws/odds","method":"GET",
                        "headers":{"Upgrade":"websocket","Connection":"Upgrade"}}}
            """));

        var entry = Assert.Single(recorder.GetEntries());
        Assert.Equal("ws://127.0.0.1:9/ws/odds", entry.Url);
        Assert.Equal("websocket", entry.ResourceType);
        Assert.Equal("GET", entry.Method);
        Assert.Equal(1, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);

        // The later handshake response attaches to that same entry (no duplicate).
        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));
        Assert.Equal(101, Assert.Single(recorder.GetEntries()).StatusCode);
    }

    [Fact]
    public void WebSocketCreatedWithoutUrl_IsFilledFromHandshakeRequest()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(WebSocketCreated("ws", ""));
        Assert.Equal(string.Empty, Assert.Single(recorder.GetEntries()).Url);

        recorder.OnEvent(Event("Network.webSocketWillSendHandshakeRequest", """
            {"requestId":"ws","timestamp":1000.0,
             "request":{"url":"ws://127.0.0.1:9/ws/odds","method":"GET","headers":{}}}
            """));

        Assert.Equal("ws://127.0.0.1:9/ws/odds", Assert.Single(recorder.GetEntries()).Url);
    }

    [Fact]
    public void WebSocketEventsForUnknownRequestIds_AreIgnored()
    {
        var recorder = new NetworkWaterfallRecorder();

        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));
        recorder.OnEvent(Event("Network.webSocketClosed", """{"requestId":"ws","timestamp":1.0}"""));
        recorder.OnEvent(Event("Network.webSocketFrameError", """{"requestId":"nope","timestamp":1.0,"errorMessage":"x"}"""));

        Assert.Empty(recorder.GetEntries());
        Assert.Equal(0, recorder.InFlightStreamingCount);
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
    }

    [Fact]
    public void WebSocketEntries_RespectTheSoftBound_ButKnownEntriesKeepUpdating()
    {
        var recorder = new NetworkWaterfallRecorder(maxEntries: 2);
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"img","type":"Image","request":{"url":"http://127.0.0.1:9/pixel.gif","method":"GET"}}
            """));

        // Bound reached: a new websocket is not admitted, matching requestWillBeSent.
        recorder.OnEvent(WebSocketCreated("ws2", "ws://127.0.0.1:9/ws/other"));
        Assert.Equal(2, recorder.GetEntries().Count);
        Assert.DoesNotContain("ws://127.0.0.1:9/ws/other", recorder.GetEntries().Select(e => e.Url));

        // Known entries keep updating past the bound.
        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));
        Assert.Equal(101, Assert.Single(recorder.GetEntries(), e => e.ResourceType == "websocket").StatusCode);
    }

    [Fact]
    public void LiveOddsRealWireSequence_LeavesStreamingActiveAndDocumentResponseIntact()
    {
        var recorder = new NetworkWaterfallRecorder();
        recorder.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"doc","type":"Document","request":{"url":"http://127.0.0.1:9/live/odds.html","method":"GET"}}
            """));
        recorder.OnEvent(Event("Network.responseReceived", """
            {"requestId":"doc","type":"Document","response":{"url":"http://127.0.0.1:9/live/odds.html","status":200,"mimeType":"text/html","headers":{"Content-Type":"text/html"}}}
            """));
        recorder.OnEvent(WebSocketCreated("ws", "ws://127.0.0.1:9/ws/odds"));
        recorder.OnEvent(Event("Network.webSocketWillSendHandshakeRequest", """
            {"requestId":"ws","timestamp":1000.0,"request":{"url":"ws://127.0.0.1:9/ws/odds","method":"GET","headers":{}}}
            """));
        recorder.OnEvent(Event("Network.webSocketHandshakeResponseReceived", HandshakeResponseJson));
        recorder.OnEvent(Event("Network.loadingFinished", """{"requestId":"doc","encodedDataLength":1400}"""));
        recorder.OnEvent(Event("Network.webSocketFrameReceived", """
            {"requestId":"ws","timestamp":1001.0,"response":{"opcode":1,"mask":false,"payloadData":"2.34 - 1.87"}}
            """));

        // The gate condition: everything non-streaming finished, the feed is the sole
        // ongoing activity, so CdpPageSession's unchanged D-030 exemption fires.
        Assert.Equal(0, recorder.InFlightNonStreamingCount);
        Assert.Equal(1, recorder.InFlightStreamingCount);
        Assert.Contains(recorder.GetEntries(), e => e.ResourceType == "websocket" && e.StatusCode == 101);
        // Websockets never pollute the document response the post-render WAF hook reads.
        var document = recorder.GetDocumentResponse("http://127.0.0.1:9/live/odds.html");
        Assert.NotNull(document);
        Assert.Equal(200, document!.Value.StatusCode);
    }

    [Fact]
    public void StreamingClassification_Regressions_SseAndLegacyWebsocketShape()
    {
        // SSE: declared EventSource type plus the event-stream mime still classify streaming.
        var sse = new NetworkWaterfallRecorder();
        sse.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"EventSource","request":{"url":"http://127.0.0.1:9/sse","method":"GET"}}
            """));
        sse.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"EventSource","response":{"url":"http://127.0.0.1:9/sse","status":200,"mimeType":"text/event-stream","headers":{}}}
            """));
        Assert.Equal(1, sse.InFlightStreamingCount);
        Assert.Equal(0, sse.InFlightNonStreamingCount);

        // SSE delivered on an XHR-typed request is classified by the mime alone (untouched).
        var sseMime = new NetworkWaterfallRecorder();
        sseMime.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"XHR","request":{"url":"http://127.0.0.1:9/feed","method":"GET"}}
            """));
        sseMime.OnEvent(Event("Network.responseReceived", """
            {"requestId":"1","type":"XHR","response":{"url":"http://127.0.0.1:9/feed","status":200,"mimeType":"text/event-stream","headers":{}}}
            """));
        Assert.Equal(1, sseMime.InFlightStreamingCount);
        Assert.Equal(0, sseMime.InFlightNonStreamingCount);

        // Legacy synthetic requestWillBeSent type="websocket" still maps (MapResourceType untouched).
        var legacy = new NetworkWaterfallRecorder();
        legacy.OnEvent(Event("Network.requestWillBeSent", """
            {"requestId":"1","type":"WebSocket","request":{"url":"ws://127.0.0.1:9/ws/legacy","method":"GET"}}
            """));
        Assert.Equal("websocket", Assert.Single(legacy.GetEntries()).ResourceType);
        Assert.Equal(1, legacy.InFlightStreamingCount);
        Assert.Equal(0, legacy.InFlightNonStreamingCount);
    }

    private static CdpEvent Event(string method, string paramsJson) =>
        new(method, JsonDocument.Parse(paramsJson).RootElement.Clone(), "session-test");
}
