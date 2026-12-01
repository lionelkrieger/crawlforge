using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// A compact scripted loopback CDP server for click-discovery / consent / safety
/// component tests. Unlike the peer-owned FakeCdpServer (fixed evaluate handler),
/// this double lets a test script Runtime.evaluate responses (so the REAL
/// CdpPageSession + ClickDiscoveryEngine run against a scripted DOM) and emit
/// arbitrary events (so non-GET/HEAD Fetch.requestPaused events can be injected
/// to prove the safety gate). No real browser, no downloads.
/// </summary>
internal sealed class ScriptedCdpServer : IAsyncDisposable
{
    public static byte[] MinimalPng { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private readonly ConcurrentQueue<Command> _commands = new();
    private readonly TaskCompletionSource<FakeConn> _firstConnection = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Scripts the Runtime.evaluate result.value for an expression (null = undefined).</summary>
    public Func<string, object?> EvaluateResponder { get; set; } = _ => null;

    public Uri Endpoint { get; }

    public IReadOnlyList<Command> Commands => [.. _commands];

    private ScriptedCdpServer(HttpListener listener, Uri endpoint)
    {
        _listener = listener;
        Endpoint = endpoint;
        _acceptLoop = AcceptLoopAsync();
    }

    public static ScriptedCdpServer Start()
    {
        var port = FreePort();
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        return new ScriptedCdpServer(listener, new Uri($"ws://127.0.0.1:{port}/devtools/browser/scripted"));
    }

    /// <summary>Waits for the first browser connection and returns its event-emission surface.</summary>
    public async Task<FakeConn> WaitForConnectionAsync() =>
        await _firstConnection.Task.WaitAsync(TimeSpan.FromSeconds(10));

    public async Task WaitForCommandAsync(Func<Command, bool> predicate)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (_commands.Any(predicate))
            {
                return;
            }

            await Task.Delay(15);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        _listener.Close();
        try
        {
            await _acceptLoop;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpListenerException or ObjectDisposedException)
        {
        }

        _cts.Dispose();
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or OperationCanceledException)
            {
                return;
            }

            if (!context.Request.IsWebSocketRequest)
            {
                context.Response.StatusCode = 400;
                context.Response.Close();
                continue;
            }

            var wsContext = await context.AcceptWebSocketAsync(null);
            var connection = new FakeConn(wsContext.WebSocket, this);
            _firstConnection.TrySetResult(connection);
            _ = connection.ReceiveLoopAsync(_cts.Token);
        }
    }

    private object? HandleCommand(string method, JsonElement parameters)
    {
        switch (method)
        {
            case "Browser.getVersion":
                return new Dictionary<string, object?> { ["product"] = "HeadlessChrome/131.0.0.0", ["userAgent"] = "Mozilla/5.0" };
            case "Target.createBrowserContext":
                return new Dictionary<string, object?> { ["browserContextId"] = "ctx-1" };
            case "Target.createTarget":
                return new Dictionary<string, object?> { ["targetId"] = "tgt-1" };
            case "Target.attachToTarget":
                return new Dictionary<string, object?> { ["sessionId"] = "ses-1" };
            case "Page.navigate":
                return new Dictionary<string, object?> { ["frameId"] = "frame-1", ["loaderId"] = "loader-1" };
            case "Page.captureScreenshot":
                return new Dictionary<string, object?> { ["data"] = Convert.ToBase64String(MinimalPng) };
            case "Runtime.evaluate":
                var expression = parameters.TryGetProperty("expression", out var e) ? e.GetString() ?? string.Empty : string.Empty;
                var value = EvaluateResponder(expression);
                return value is null
                    ? new Dictionary<string, object?> { ["result"] = new Dictionary<string, object?> { ["type"] = "undefined" } }
                    : new Dictionary<string, object?> { ["result"] = new Dictionary<string, object?> { ["type"] = "object", ["value"] = value } };
            default:
                return new Dictionary<string, object?>();
        }
    }

    internal void Record(Command command) => _commands.Enqueue(command);

    internal object? Dispatch(string method, JsonElement parameters) => HandleCommand(method, parameters);

    internal sealed record Command(string Method, JsonElement Params, string? SessionId);

    internal sealed class FakeConn(WebSocket socket, ScriptedCdpServer server)
    {
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        public async Task EmitAsync(string method, object parameters, string? sessionId = null)
        {
            var payload = new Dictionary<string, object?> { ["method"] = method, ["params"] = parameters };
            if (sessionId is not null)
            {
                payload["sessionId"] = sessionId;
            }

            await SendJsonAsync(payload);
        }

        public async Task ReceiveLoopAsync(CancellationToken cancellationToken)
        {
            var buffer = new byte[16 * 1024];
            try
            {
                while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
                {
                    using var message = new MemoryStream();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            return;
                        }

                        message.Write(buffer, 0, result.Count);
                    }
                    while (!result.EndOfMessage);

                    using var document = JsonDocument.Parse(message.ToArray());
                    var root = document.RootElement;
                    var id = root.GetProperty("id").GetInt64();
                    var method = root.GetProperty("method").GetString() ?? string.Empty;
                    var parameters = root.TryGetProperty("params", out var p) ? p.Clone() : default;
                    var sessionId = root.TryGetProperty("sessionId", out var s) ? s.GetString() : null;
                    server.Record(new Command(method, parameters, sessionId));
                    var response = new Dictionary<string, object?> { ["id"] = id, ["result"] = server.Dispatch(method, parameters) };
                    await SendJsonAsync(response);

                    if (string.Equals(method, "Page.navigate", StringComparison.Ordinal))
                    {
                        // Commit the navigation so the session's navigation-activity
                        // gate is satisfied (the pool settles with
                        // requireNavigationActivity:true). These events add no network
                        // entry, so the quiet-network test stays satisfied and the
                        // scripted DOM-quiet state drives the settle.
                        await EmitAsync("Page.frameNavigated", new Dictionary<string, object?>
                        {
                            ["frame"] = new Dictionary<string, object?> { ["id"] = "frame-1", ["loaderId"] = "loader-1" },
                        }, sessionId);
                        await EmitAsync("Page.loadEventFired", new Dictionary<string, object?> { ["timestamp"] = 0.0 }, sessionId);
                    }
                }
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException or IOException)
            {
            }
        }

        private async Task SendJsonAsync(object payload)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
            await _sendLock.WaitAsync();
            try
            {
                if (socket.State == WebSocketState.Open)
                {
                    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
                }
            }
            finally
            {
                _sendLock.Release();
            }
        }
    }
}
