using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Host;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// D2 (WP-10-04 finish) composition proof: the REAL composed
/// <c>CaptureModeCoordinatorFactory</c> (EngineServicesModule) receives a logger,
/// so a per-URL render failure is visible in the audit log instead of being
/// swallowed silently. Before the fix the composition passed no logger, so the
/// coordinator's §5.6.2 "keeping raw capture" warning never reached the log and
/// /live/odds.html staying raw was invisible.
/// <para>
/// The test drives a full audit through the composed backend. A non-JS config
/// with an explicit rendered override forces the seed page to render through the
/// SHARED pool, which is replaced by a fake that always throws the real
/// <see cref="RenderFailureException"/> (Timeout) — no browser is launched. The
/// composed factory's logger must surface the isolation warning.
/// </para>
/// </summary>
public sealed class CaptureRenderFailureLoggingTests : IDisposable
{
    private readonly string _dataDirectory =
        Path.Combine(Path.GetTempPath(), "crawlforge-render-log", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task ComposedFactory_LogsRenderFailure_KeepingRawCapture()
    {
        var logs = new CapturingLoggerProvider();
        var failingPool = new FailingRenderingPool();
        await using var target = await SinglePageSite.StartAsync();
        await using var backend = await CrawlForgeBackend.StartAsync(
            [$"--CrawlForge:DataDirectory={_dataDirectory}", "--CrawlForge:Port=0"],
            builder =>
            {
                builder.Logging.AddProvider(logs);
                // Replace ONLY the shared pool; the coordinator factory stays the
                // real composed one (so its logger comes from the composition).
                builder.Services.AddSingleton<IRenderingPool>(failingPool);
            });

        var (projectId, configurationId) = await SeedProjectAsync(backend, target.BaseUrl);
        var execution = backend.App.Services.GetRequiredService<IAuditExecutionService>();
        var auditId = await execution.StartAuditAsync(
            projectId, configurationId, ScheduleTriggerType.Manual,
            new CrawlLimitOverrides(RequestsPerSecond: 50));
        await WaitForStatusAsync(backend, auditId, AuditStatus.Completed, TimeSpan.FromSeconds(60));

        // The override forced a render through the failing shared pool...
        Assert.NotEmpty(failingPool.Requests);

        // ...and the composed factory's logger surfaced the isolation warning.
        Assert.Contains(logs.Entries, entry =>
            entry.Level == LogLevel.Warning &&
            entry.Message.Contains("keeping raw capture", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static async Task<(long ProjectId, long ConfigurationId)> SeedProjectAsync(
        CrawlForgeBackend backend, string seedUrl)
    {
        var projects = backend.App.Services.GetRequiredService<IWriteRepository<ProjectDto>>();
        var project = await projects.CreateAsync(new ProjectDto(
            0, "Render Failure Logging", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));

        var configurations = backend.App.Services.GetRequiredService<IWriteRepository<CrawlConfigurationDto>>();
        var settings = new CaptureSettings(
            PatternOverrides: new[] { new CapturePatternOverride("/*", PatternCaptureMode.Rendered) });
        var configuration = await configurations.CreateAsync(new CrawlConfigurationDto(
            0, project.Id, "default", JsonSerializer.Serialize(new[] { seedUrl }),
            null, null, null, RenderMode.None, null, null, null, null, null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)
        {
            CaptureMode = CaptureMode.NonJs,
            CaptureSettings = settings,
        });
        return (project.Id, configuration.Id);
    }

    private static async Task<AuditDto> WaitForStatusAsync(
        CrawlForgeBackend backend, long auditId, AuditStatus status, TimeSpan timeout)
    {
        var reads = backend.App.Services.GetRequiredService<IReadRepository<AuditDto>>();
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            var audit = await reads.GetByIdAsync(auditId);
            if (audit is not null && audit.Status == status)
            {
                return audit;
            }

            if (audit?.Status == AuditStatus.Failed)
            {
                throw new InvalidOperationException($"Audit {auditId} failed: {audit.CountersJson}");
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Audit {auditId} did not reach {status} within {timeout}.");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dataDirectory))
            {
                Directory.Delete(_dataDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of the per-test temp directory.
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => owner.Entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }

    /// <summary>Shared-pool double that always fails with the real timeout failure.</summary>
    private sealed class FailingRenderingPool : IRenderingPool
    {
        public List<RenderRequest> Requests { get; } = [];

        public Task<RenderedPage> RenderAsync(RenderRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            throw new RenderFailureException(RenderFailureKind.Timeout, "simulated render timeout");
        }
    }

    private sealed class SinglePageSite : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        private SinglePageSite(HttpListener listener, string baseUrl)
        {
            _listener = listener;
            BaseUrl = baseUrl;
            _loop = Task.Run(ServeAsync);
        }

        public string BaseUrl { get; }

        public static async Task<SinglePageSite> StartAsync()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            var listener = new HttpListener();
            var baseUrl = $"http://127.0.0.1:{port}/";
            listener.Prefixes.Add(baseUrl);
            listener.Start();
            await Task.Yield();
            return new SinglePageSite(listener, baseUrl);
        }

        private async Task ServeAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception) when (_cts.IsCancellationRequested)
                {
                    return;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var path = context.Request.Url?.AbsolutePath ?? "/";
                        var bytes = Encoding.UTF8.GetBytes(path == "/robots.txt"
                            ? "User-agent: *\nAllow: /\n"
                            : "<!doctype html><html><head><title>Render Log</title></head><body><p>Page.</p></body></html>");
                        context.Response.StatusCode = 200;
                        context.Response.ContentType = path == "/robots.txt" ? "text/plain" : "text/html";
                        context.Response.ContentLength64 = bytes.Length;
                        await context.Response.OutputStream.WriteAsync(bytes, _cts.Token);
                    }
                    catch (Exception)
                    {
                        // Connection aborted during shutdown.
                    }
                    finally
                    {
                        try
                        {
                            context.Response.Close();
                        }
                        catch (Exception)
                        {
                            // Already closed.
                        }
                    }
                });
            }
        }

        public async ValueTask DisposeAsync()
        {
            _cts.Cancel();
            try
            {
                _listener.Stop();
                _listener.Close();
            }
            catch (Exception)
            {
                // Listener already closed.
            }

            try
            {
                await _loop.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (Exception)
            {
                // Shutdown race.
            }

            _cts.Dispose();
        }
    }
}