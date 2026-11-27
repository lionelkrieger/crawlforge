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
using CrawlForge.Host;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// D3 (WP-10-04 finish): sitemap correlation runs against a REAL migrated
/// database. <c>LoadCanonicalTargetsAsync</c> queried the non-existent
/// <c>link_edges.target_canonical_url</c> column (the baseline column is
/// <c>canonical_target_url</c>, SchemaCatalog.Baseline.cs), so every audit's
/// correlation pass threw and the post-crawl try/catch swallowed it as a
/// "Sitemap correlation failed" warning. This test drives a full audit through
/// the composed backend (real SQLite migrations) over a loopback site whose
/// sitemap lists a robots-blocked URL and whose page declares a canonical
/// target through a rel=canonical link edge, then asserts:
///  - the correlation warning is GONE from the audit log;
///  - correlation findings are emitted (sitemap.* rules);
///  - the declared canonical target reaches the correlation evidence
///    (proves the fixed column query actually loaded link_edges targets).
/// </summary>
public sealed class SitemapCorrelationWiringTests : IDisposable
{
    private readonly string _dataDirectory =
        Path.Combine(Path.GetTempPath(), "crawlforge-sitemap-correlation", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task FullAudit_CorrelatesSitemap_WithoutColumnWarning_AndLoadsCanonicalTargets()
    {
        var logs = new CapturingLoggerProvider();
        await using var target = await CorrelationSite.StartAsync();
        await using var backend = await CrawlForgeBackend.StartAsync(
            [$"--CrawlForge:DataDirectory={_dataDirectory}", "--CrawlForge:Port=0"],
            builder => builder.Logging.AddProvider(logs));

        var (projectId, configurationId) = await SeedProjectAsync(backend, target.BaseUrl);
        var execution = backend.App.Services.GetRequiredService<IAuditExecutionService>();
        var auditId = await execution.StartAuditAsync(
            projectId, configurationId, ScheduleTriggerType.Manual,
            new CrawlLimitOverrides(RequestsPerSecond: 50));
        var audit = await WaitForStatusAsync(backend, auditId, AuditStatus.Completed, TimeSpan.FromSeconds(60));
        Assert.Equal(AuditStatus.Completed, audit.Status);

        // D3 proof 1: the swallowed column-mismatch warning must be gone.
        Assert.DoesNotContain(logs.Entries, entry =>
            entry.Level == LogLevel.Warning &&
            entry.Message.Contains("Sitemap correlation failed", StringComparison.Ordinal));

        var findings = backend.App.Services.GetRequiredService<IReadRepository<FindingDto>>();
        var page = await findings.ListAsync(new ListQuery(0, 500,
            new Dictionary<string, string> { ["auditId"] = auditId.ToString() }));
        var sitemapFindings = page.Items.Where(f => f.RuleKey.StartsWith("sitemap.", StringComparison.Ordinal)).ToList();

        // D3 proof 2: correlation ran and emitted findings (the sitemap lists a
        // robots-blocked URL the crawl never fetches).
        Assert.NotEmpty(sitemapFindings);

        // D3 proof 3: the declared canonical target (rel=canonical link edge,
        // relation_flags & 64) was loaded from link_edges.canonical_target_url
        // and reached the correlation evidence for /page-a.
        var canonicalEvidence = sitemapFindings
            .Where(f => f.RuleKey == "sitemap.non-indexable")
            .Select(f => JsonDocument.Parse(f.EvidenceJson).RootElement)
            .FirstOrDefault(e =>
                e.TryGetProperty("url", out var url) &&
                url.GetString() == target.BaseUrl + "page-a" &&
                e.TryGetProperty("canonicalTarget", out var canonical) &&
                canonical.GetString() == target.BaseUrl + "page-b");
        Assert.True(canonicalEvidence.ValueKind == JsonValueKind.Object,
            "Expected sitemap.non-indexable for /page-a carrying canonicalTarget=/page-b " +
            $"(the fixed canonical_target_url query); sitemap findings: " +
            string.Join("; ", sitemapFindings.Select(f => f.RuleKey + " " + f.EvidenceJson)));
        Assert.Contains("canonical-mismatch", canonicalEvidence.GetProperty("reasons").EnumerateArray()
            .Select(r => r.GetString()));
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static async Task<(long ProjectId, long ConfigurationId)> SeedProjectAsync(
        CrawlForgeBackend backend, string seedUrl)
    {
        var projects = backend.App.Services.GetRequiredService<IWriteRepository<ProjectDto>>();
        var project = await projects.CreateAsync(new ProjectDto(
            0, "Sitemap Correlation", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));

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

    /// <summary>Captures every log entry so the test can assert warning absence.</summary>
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

    /// <summary>
    /// Loopback site for correlation: robots.txt disallows /blocked and declares
    /// the sitemap; the sitemap lists /, /page-a, /page-b and /blocked; /page-a
    /// carries a rel=canonical anchor to /page-b (a link edge with
    /// LinkRelationFlags.Canonical = 64 and canonical_target_url set).
    /// </summary>
    private sealed class CorrelationSite : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        private CorrelationSite(HttpListener listener, string baseUrl)
        {
            _listener = listener;
            BaseUrl = baseUrl;
            _loop = Task.Run(ServeAsync);
        }

        public string BaseUrl { get; }

        public static async Task<CorrelationSite> StartAsync()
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
            return new CorrelationSite(listener, baseUrl);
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
                var (body, contentType) = path switch
                {
                    "/robots.txt" => ($"User-agent: *\nAllow: /\nDisallow: /blocked\nSitemap: {BaseUrl}sitemap.xml\n", "text/plain"),
                    "/sitemap.xml" => ($"""
                        <?xml version="1.0" encoding="UTF-8"?>
                        <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                          <url><loc>{BaseUrl}</loc></url>
                          <url><loc>{BaseUrl}page-a</loc></url>
                          <url><loc>{BaseUrl}page-b</loc></url>
                          <url><loc>{BaseUrl}blocked</loc></url>
                        </urlset>
                        """, "application/xml"),
                    "/" => (Page("Home", "<a href='/page-a'>Page A</a>"), "text/html"),
                    "/page-a" => (Page("Page A", "<a href='/page-b' rel='canonical'>Canonical target</a>"), "text/html"),
                    "/page-b" => (Page("Page B", "<p>Canonical target page.</p>"), "text/html"),
                    "/blocked" => (Page("Blocked", "<p>Robots-blocked.</p>"), "text/html"),
                    _ => (Page("Not Found", "<p>Missing.</p>"), "text/html")
                };

                var bytes = Encoding.UTF8.GetBytes(body);
                context.Response.StatusCode = path == "/unknown" ? 404 : 200;
                context.Response.ContentType = contentType;
                context.Response.ContentLength64 = bytes.Length;
                await context.Response.OutputStream.WriteAsync(bytes, _cts.Token);
            }
            catch (Exception)
            {
                // Connection aborted during shutdown — nothing to report.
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

        private static string Page(string title, string content) =>
            $"<!doctype html><html><head><title>{title}</title></head><body>{content}</body></html>";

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
                // Shutdown race — the listener is closed regardless.
            }

            _cts.Dispose();
        }
    }
}