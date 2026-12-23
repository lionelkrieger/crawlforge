using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CrawlForge.Api.Metrics;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Contracts.Security;
using CrawlForge.Data.ContentStore;
using CrawlForge.Data.Migrations;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using CrawlForge.Host;
using CrawlForge.Security.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-14 (G7/G8): the two metric families whose ground truth never crosses
/// the hub are recorded at their real producers — <see cref="SqlRepository{TDto}"/>
/// for database operation latency and <see cref="CompressedContentStore"/> for
/// compressed store size — and land in the real loopback exposition
/// (<see cref="PrometheusMetricsExposition"/>, served at GET /metrics). The
/// crash-hook wiring is proven against a composed backend.
/// </summary>
public sealed class DataLayerMetricConformanceTests : IDisposable
{
    private readonly string _dataDirectory =
        Path.Combine(Path.GetTempPath(), "crawlforge-datalayer-metrics", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task RealRepositoryOperation_RecordsDbOperationDurationSeconds_InRealExposition()
    {
        var metrics = new PrometheusMetricsExposition();
        using var database = await CreateDatabaseAsync();
        var repository = new SqlRepository<ProjectDto>(database, metrics);

        var created = await repository.CreateAsync(new ProjectDto(
            0, "Metric Probe", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));
        Assert.True(created.Id > 0);
        await repository.ListAsync(new ListQuery(0, 10));

        var text = metrics.Render();
        Assert.Contains("# HELP db_operation_duration_seconds Database operation latency in seconds.", text, StringComparison.Ordinal);
        Assert.Contains("# TYPE db_operation_duration_seconds gauge", text, StringComparison.Ordinal);

        var line = text.Split('\n').First(l => l.StartsWith("db_operation_duration_seconds ", StringComparison.Ordinal));
        var value = double.Parse(line.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(value >= 0, $"Observed latency must be non-negative, got {value}.");
    }

    [Fact]
    public async Task RealContentStorePut_RecordsContentStoreBytes_InRealExposition()
    {
        var metrics = new PrometheusMetricsExposition();
        using var database = await CreateDatabaseAsync();
        var store = new CompressedContentStore(Path.Combine(_dataDirectory, "content-store"), database, metrics);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "<!doctype html><html><head><title>Metric</title></head><body>probe</body></html>"));
        var artifact = await store.PutAsync(1, 1, ContentArtifactKind.Body, stream);
        Assert.True(artifact.SizeBytes > 0);

        var text = metrics.Render();
        Assert.Contains("# HELP content_store_bytes Compressed content-store size in bytes.", text, StringComparison.Ordinal);
        Assert.Contains("# TYPE content_store_bytes gauge", text, StringComparison.Ordinal);

        // The gauge reports the real stored total for the store, not a fabricated value.
        var expected = $"content_store_bytes {artifact.SizeBytes}";
        Assert.Contains(expected, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RealAudit_PushesHubAndRuntimeFamiliesIntoRealExposition()
    {
        await using var target = await LoopbackSite.StartAsync();
        await using var backend = await CrawlForgeBackend.StartAsync(
            [$"--CrawlForge:DataDirectory={_dataDirectory}", "--CrawlForge:Port=0"]);

        var (projectId, configurationId) = await SeedProjectAsync(backend, target.BaseUrl);
        var execution = backend.App.Services.GetRequiredService<IAuditExecutionService>();
        var auditId = await execution.StartAuditAsync(
            projectId, configurationId, ScheduleTriggerType.Manual,
            new CrawlLimitOverrides(RequestsPerSecond: 50));
        var audit = await WaitForStatusAsync(backend, auditId, AuditStatus.Completed, TimeSpan.FromSeconds(60));
        Assert.Equal(AuditStatus.Completed, audit.Status);

        var text = backend.App.Services.GetRequiredService<IMetricsExposition>().Render();

        // Hub-derived families (real producer payloads crossing RealtimeHubService).
        Assert.Contains("crawl_urls_total{", text, StringComparison.Ordinal);
        Assert.Contains("crawl_throughput_per_second{", text, StringComparison.Ordinal);
        Assert.Contains("frontier_depth{", text, StringComparison.Ordinal);
        Assert.Contains("audit_phase_duration_seconds{", text, StringComparison.Ordinal);

        // Render-time runtime families (refreshed from the health sampler).
        Assert.Contains("process_working_set_bytes ", text, StringComparison.Ordinal);
        Assert.Contains("process_managed_heap_bytes ", text, StringComparison.Ordinal);
        Assert.Contains("gc_collections_total{", text, StringComparison.Ordinal);
        Assert.Contains("sqlite_wal_bytes ", text, StringComparison.Ordinal);

        // The two data-layer families recorded by the audit's own DB/content work.
        Assert.Contains("db_operation_duration_seconds ", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BackendStartup_InstallsManagedAndNativeCrashHooks()
    {
        await using var backend = await CrawlForgeBackend.StartAsync(
            [$"--CrawlForge:DataDirectory={_dataDirectory}", "--CrawlForge:Port=0"]);

        var handler = backend.App.Services.GetRequiredService<ICrashDumpHandler>();
        var minidump = Assert.IsType<MinidumpCrashHandler>(handler);
        Assert.True(minidump.IsCrashHooksInstalled, "production startup must install the crash hooks.");

        if (OperatingSystem.IsWindows())
        {
            Assert.True(minidump.IsNativeFaultHandlerInstalled, "Windows startup must install the native fault handler.");
        }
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

    private async Task<SqliteDbProvider> CreateDatabaseAsync()
    {
        Directory.CreateDirectory(_dataDirectory);
        var provider = new SqliteDbProvider(new SqliteProviderOptions
        {
            DatabasePath = Path.Combine(_dataDirectory, $"db-{Guid.NewGuid():N}.db")
        });
        var migrator = new SchemaMigrator(provider);
        await migrator.MigrateAsync();
        return provider;
    }

    private static async Task<(long ProjectId, long ConfigurationId)> SeedProjectAsync(
        CrawlForgeBackend backend, string seedUrl)
    {
        var projects = backend.App.Services.GetRequiredService<IWriteRepository<ProjectDto>>();
        var project = await projects.CreateAsync(new ProjectDto(
            0, "Metric Parity", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));

        var configurations = backend.App.Services.GetRequiredService<IWriteRepository<CrawlConfigurationDto>>();
        var configuration = await configurations.CreateAsync(new CrawlConfigurationDto(
            0, project.Id, "default", JsonSerializer.Serialize(new[] { seedUrl }),
            null, null, null, RenderMode.None, null, null, null, null, null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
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
                throw new InvalidOperationException($"Audit {auditId} failed while waiting for {status}.");
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Audit {auditId} did not reach {status} within {timeout}.");
    }

    /// <summary>Minimal loopback-only two-page crawl target for the parity audit.</summary>
    private sealed class LoopbackSite : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        private LoopbackSite(HttpListener listener, string baseUrl)
        {
            _listener = listener;
            BaseUrl = baseUrl;
            _loop = Task.Run(ServeAsync);
        }

        public string BaseUrl { get; }

        public static async Task<LoopbackSite> StartAsync()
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
            return new LoopbackSite(listener, baseUrl);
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

                _ = Task.Run(() => HandleAsync(context));
            }
        }

        private async Task HandleAsync(HttpListenerContext context)
        {
            try
            {
                var path = context.Request.Url?.AbsolutePath ?? "/";
                var body = path == "/"
                    ? "<!doctype html><html><head><title>Home</title></head><body><a href='/a'>A</a></body></html>"
                    : "<!doctype html><html><head><title>A</title></head><body><a href='/'>Home</a></body></html>";
                var bytes = Encoding.UTF8.GetBytes(body);
                context.Response.StatusCode = path is "/" or "/a" ? 200 : 404;
                context.Response.ContentType = "text/html";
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
        }
    }
}
