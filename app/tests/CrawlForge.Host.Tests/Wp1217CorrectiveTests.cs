using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CrawlForge.Api.Controllers;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Host.Execution;
using CrawlForge.Host.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-17 corrective (D-050, R2-1): the engine reads the additive
/// <c>listBounded</c> snapshot marker so the §10.2 list-bounded start wire is
/// consumed end to end (CAP-A-X05). These tests prove (1) the engine's marker
/// read resolves true/false/absent correctly and (2) the start port persists the
/// marker into the START-TIME snapshot (race-free) and a list-bounded audit
/// crawls only the on-list seeds while discovery still records off-list links.
/// All network I/O stays on 127.0.0.1.
/// </summary>
public sealed class Wp1217CorrectiveTests : IDisposable
{
    private readonly string _dataDirectory =
        Path.Combine(Path.GetTempPath(), "crawlforge-wp1217", Guid.NewGuid().ToString("N"));

    private string[] BuildArgs() =>
    [
        $"--CrawlForge:DataDirectory={_dataDirectory}",
        "--CrawlForge:Port=0"
    ];

    [Fact]
    public async Task ListBoundedMarker_IsReadFromAuditSnapshot()
    {
        await using var backend = await CrawlForgeBackend.StartAsync(BuildArgs());
        var engine = backend.App.Services.GetRequiredService<AuditExecutionEngine>();
        var projects = backend.App.Services.GetRequiredService<IWriteRepository<ProjectDto>>();
        var project = await projects.CreateAsync(new ProjectDto(
            0, "WP-12-17 marker", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));
        var configurations = backend.App.Services.GetRequiredService<IWriteRepository<CrawlConfigurationDto>>();
        var configuration = await configurations.CreateAsync(new CrawlConfigurationDto(
            0, project.Id, "default", JsonSerializer.Serialize(new[] { "http://127.0.0.1/" }),
            null, null, null, RenderMode.None, null, null, null, null, null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        var writes = backend.App.Services.GetRequiredService<IWriteRepository<AuditDto>>();

        async Task<long> SeedAudit(string snapshotJson)
        {
            var row = await writes.CreateAsync(new AuditDto(
                0, project.Id, configuration.Id, snapshotJson, AuditStatus.Queued, AuditPhase.NotStarted,
                null, null, "{}", "test-engine", false));
            return row.Id;
        }

        var trueId = await SeedAudit(new JsonObject { ["listBounded"] = true }.ToJsonString());
        var falseId = await SeedAudit(new JsonObject { ["listBounded"] = false }.ToJsonString());
        var absentId = await SeedAudit("{}");
        var malformedId = await SeedAudit(new JsonObject { ["listBounded"] = "yes" }.ToJsonString());

        var method = engine.GetType().GetMethod(
            "ReadListBoundedMarkerAsync", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(method);

        async Task<bool> Read(long auditId)
        {
            var task = (Task<bool>)method!.Invoke(engine, [auditId, CancellationToken.None])!;
            return await task;
        }

        Assert.True(await Read(trueId), "listBounded=true must resolve to list-bounded discovery.");
        Assert.False(await Read(falseId), "listBounded=false is the list-only baseline.");
        Assert.False(await Read(absentId), "an absent marker is the list-only baseline.");
        Assert.False(await Read(malformedId), "a non-bool marker degrades to the list-only baseline, never fails the audit.");
    }

    [Fact]
    public async Task ListBoundedStart_PersistsMarkerAtStart_AndCrawlsOnlyList()
    {
        await using var target = await LoopbackSite.StartAsync();
        await using var backend = await CrawlForgeBackend.StartAsync(BuildArgs());
        var (projectId, configurationId) = await SeedProjectAsync(backend, target.BaseUrl);

        var port = backend.App.Services.GetRequiredService<IListAuditStartPort>();
        var urlListJson = JsonSerializer.Serialize(new[] { target.BaseUrl });
        var auditId = await port.StartListAuditAsync(
            projectId, configurationId, ScheduleTriggerType.Manual,
            new CrawlLimitOverrides(RequestsPerSecond: 50),
            urlListJson, isListMode: true, CancellationToken.None, listBounded: true);

        // Race-free persist: the marker is in the START-TIME snapshot the engine
        // reads (not only the REST surface's post-start rewrite).
        var reads = backend.App.Services.GetRequiredService<IReadRepository<AuditDto>>();
        var seeded = await reads.GetByIdAsync(auditId);
        var snapshot = JsonNode.Parse(seeded!.ConfigurationSnapshotJson)!.AsObject();
        Assert.True(snapshot["listBounded"]!.GetValue<bool>(),
            "listBounded must be persisted into the start-time snapshot before the engine loop observes it.");

        var final = await WaitForStatusAsync(backend, auditId, AuditStatus.Completed, TimeSpan.FromSeconds(60));
        Assert.Equal(AuditPhase.Finalizing, final.Phase);

        // Only the on-list seed is crawled; off-list discoveries (/a, /b) are
        // recorded as link edges but never enqueued (list-bounded, §10.2).
        var urls = backend.App.Services.GetRequiredService<IReadRepository<UrlRecordDto>>();
        var urlPage = await urls.ListAsync(new ListQuery(0, 100,
            new Dictionary<string, string> { ["auditId"] = auditId.ToString() }));
        var crawled = urlPage.Items.Select(u => u.CanonicalUrl).ToList();
        Assert.All(crawled, c => Assert.Equal(target.BaseUrl, c));
        Assert.Contains(target.BaseUrl, crawled);

        var edges = backend.App.Services.GetRequiredService<IReadRepository<LinkEdgeDto>>();
        var edgePage = await edges.ListAsync(new ListQuery(0, 100,
            new Dictionary<string, string> { ["auditId"] = auditId.ToString() }));
        Assert.True(edgePage.TotalCount >= 2,
            $"list-bounded discovery must record off-list link edges (got {edgePage.TotalCount}); discovery enabled distinguishes it from list-only.");
    }

    private static async Task<(long ProjectId, long ConfigurationId)> SeedProjectAsync(
        CrawlForgeBackend backend, string seedUrl)
    {
        var projects = backend.App.Services.GetRequiredService<IWriteRepository<ProjectDto>>();
        var project = await projects.CreateAsync(new ProjectDto(
            0, "WP-12-17 list-bounded", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));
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

    /// <summary>Loopback target: "/" links to off-list "/a" and "/b".</summary>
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
                catch (Exception)
                {
                    return;
                }

                var path = context.Request.Url?.AbsolutePath ?? "/";
                var body = path switch
                {
                    "/robots.txt" => "User-agent: *\nAllow: /\n",
                    "/" => Page("Home", "<a href='/a'>A</a> <a href='/b'>B</a>"),
                    "/a" => Page("A", "<p>Leaf.</p>"),
                    "/b" => Page("B", "<p>Leaf.</p>"),
                    _ => Page("Missing", "<p>Missing.</p>")
                };
                var bytes = Encoding.UTF8.GetBytes(body);
                context.Response.StatusCode = path is "/" or "/a" or "/b" or "/robots.txt" ? 200 : 404;
                context.Response.ContentType = path == "/robots.txt" ? "text/plain" : "text/html";
                context.Response.ContentLength64 = bytes.Length;
                try
                {
                    await context.Response.OutputStream.WriteAsync(bytes, _cts.Token);
                }
                catch (Exception)
                {
                    // Connection aborted during shutdown.
                }
                finally
                {
                    try { context.Response.Close(); } catch (Exception) { }
                }
            }
        }

        private static string Page(string title, string content) =>
            $"<!doctype html><html><head><title>{title}</title></head><body>{content}</body></html>";

        public async ValueTask DisposeAsync()
        {
            _cts.Cancel();
            try { _listener.Stop(); _listener.Close(); } catch (Exception) { }
            try { await _loop.WaitAsync(TimeSpan.FromSeconds(5)); } catch (Exception) { }
            _cts.Dispose();
        }
    }
}