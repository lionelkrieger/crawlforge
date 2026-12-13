using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Security;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Data.Migrations;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.Audit.Tests.Security.Support;

/// <summary>
/// Real persistence stack for the security suites: temp embedded SQLite, the
/// full migration catalog and the locked generic repositories. No network, no
/// transport — the only faked boundary in the conformance suite is the fetch
/// result the caller supplies (there is no HTTP client here at all).
/// </summary>
public sealed class SecuritySqliteStack : IAsyncLifetime
{
    private string _directory = null!;

    public SqliteDbProvider Provider { get; private set; } = null!;

    public SqlRepository<FindingDto> Findings { get; private set; } = null!;

    public SqlRepository<FindingSuppressionDto> Suppressions { get; private set; } = null!;

    public SqlRepository<AuditDto> Audits { get; private set; } = null!;

    public SqlRepository<ProjectDto> Projects { get; private set; } = null!;

    public SqlRepository<CrawlConfigurationDto> Configurations { get; private set; } = null!;

    public SqlRepository<UrlRecordDto> Urls { get; private set; } = null!;

    public SqlRepository<WafDetectionDto> WafDetections { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _directory = Path.Combine(Path.GetTempPath(), "cf-wp-12-03-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        Provider = new SqliteDbProvider(new SqliteProviderOptions
        {
            DatabasePath = Path.Combine(_directory, "test.db"),
        });
        await new SchemaMigrator(Provider).MigrateAsync();
        Findings = new SqlRepository<FindingDto>(Provider);
        Suppressions = new SqlRepository<FindingSuppressionDto>(Provider);
        Audits = new SqlRepository<AuditDto>(Provider);
        Projects = new SqlRepository<ProjectDto>(Provider);
        Configurations = new SqlRepository<CrawlConfigurationDto>(Provider);
        Urls = new SqlRepository<UrlRecordDto>(Provider);
        WafDetections = new SqlRepository<WafDetectionDto>(Provider);
    }

    public Task DisposeAsync()
    {
        Provider.Dispose();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort temp cleanup; WAL handles may linger briefly on Windows.
        }

        return Task.CompletedTask;
    }

    /// <summary>Creates the project → configuration → audit chain through the real repositories.</summary>
    public async Task<(long AuditId, long ProjectId, long ConfigurationId)> CreateAuditAsync()
    {
        var now = DateTimeOffset.UtcNow;
        var project = await Projects.CreateAsync(new ProjectDto(
            Id: 0,
            Name: "wp-12-03-conformance",
            Description: null,
            TagsJson: null,
            CreatedAt: now,
            UpdatedAt: now,
            ScopeSummary: null,
            IsDeleted: false));
        var configuration = await Configurations.CreateAsync(SecurityContexts.Configuration() with
        {
            Id = 0,
            ProjectId = project.Id,
        });
        var audit = await Audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: project.Id,
            ConfigurationId: configuration.Id,
            ConfigurationSnapshotJson: "{}",
            Status: AuditStatus.Queued,
            Phase: AuditPhase.NotStarted,
            StartedAt: null,
            FinishedAt: null,
            CountersJson: "{}",
            EngineVersion: "wp-12-03-conformance",
            IsDeleted: false));
        return (audit.Id, project.Id, configuration.Id);
    }

    /// <summary>Creates a stored URL record under the audit.</summary>
    public async Task<UrlRecordDto> CreateUrlAsync(
        long auditId,
        string path = "/page",
        string? timingJson = null,
        CrawlStatusClass statusClass = CrawlStatusClass.Success,
        int? finalStatusCode = 200,
        string? redirectTargetUrl = null,
        string? canonicalUrl = null)
    {
        var url = await Urls.CreateAsync(SecurityContexts.Url(0, auditId, canonicalUrl ?? ("https://target.test" + path)) with
        {
            TimingJson = timingJson,
            StatusClass = statusClass,
            FinalStatusCode = finalStatusCode,
            RedirectTargetUrl = redirectTargetUrl,
        });
        return url;
    }
}

/// <summary>Builds page contexts with the real tolerant DOM parser.</summary>
public static class SecurityContexts
{
    public static UrlRecordDto Url(
        long id = 1,
        long auditId = 100,
        string url = "https://target.test/",
        string? timingJson = null,
        string? redirectTargetUrl = null,
        CrawlStatusClass statusClass = CrawlStatusClass.Success,
        int? finalStatusCode = 200)
    {
        var uri = new Uri(url);
        return new UrlRecordDto(
            id,
            auditId,
            url,
            uri.Host,
            uri.AbsolutePath,
            Depth: 0,
            DiscoverySource.Seed,
            statusClass,
            finalStatusCode,
            redirectTargetUrl,
            ContentType: "text/html",
            SizeBytes: 1024,
            TimingJson: timingJson,
            RobotsState.Allowed,
            IndexabilityFlags.None,
            IsIndexable: true);
    }

    public static CrawlConfigurationDto Configuration(RenderMode renderingMode = RenderMode.None) => new(
        Id: 10,
        ProjectId: 1,
        Name: "test-config",
        SeedsJson: "[\"https://target.test/\"]",
        ScopeRulesJson: null,
        Depth: null,
        LimitOverrides: null,
        RenderingMode: renderingMode,
        PolitenessJson: null,
        ProxyRoutingJson: null,
        CustomExtractionRulesJson: null,
        HeadersJson: null,
        CookiesJson: null,
        CreatedAt: DateTimeOffset.UnixEpoch,
        UpdatedAt: DateTimeOffset.UnixEpoch);

    public static HttpFetchResult Fetch(
        string finalUrl = "https://target.test/",
        int statusCode = 200,
        int bodyBytes = 1024,
        int ttfbMs = 120,
        IReadOnlyDictionary<string, string>? headers = null) => new(
        FinalUrl: finalUrl,
        StatusCode: statusCode,
        Headers: headers ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["content-type"] = "text/html",
        },
        Body: new ReadOnlyMemory<byte>(new byte[bodyBytes]),
        Ttfb: TimeSpan.FromMilliseconds(ttfbMs),
        TotalDuration: TimeSpan.FromMilliseconds(ttfbMs + 50));

    public static DomDocument Parse(string html, string url = "https://target.test/") =>
        new AngleSharpDomParser().Parse(html, url);

    public static PageAuditContext Create(
        string? html = null,
        string? renderedHtml = null,
        RenderMode renderingMode = RenderMode.None,
        HttpFetchResult? fetch = null,
        UrlRecordDto? url = null,
        long urlId = 1,
        long auditId = 100)
    {
        DomDocument? document = html is null ? null : Parse(html);
        DomDocument? rendered = renderedHtml is null ? null : Parse(renderedHtml);
        return new PageAuditContext(
            auditId,
            url ?? Url(urlId, auditId),
            Configuration(renderingMode),
            fetch,
            document,
            rendered,
            ScopedText: null,
            CapturedRequests: null);
    }

    /// <summary>
    /// A response header set that satisfies every bundled security-header
    /// requirement (used to keep header findings out of unrelated assertions).
    /// </summary>
    public static IReadOnlyDictionary<string, string> FullHeaderSet() =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["content-type"] = "text/html",
            ["strict-transport-security"] = "max-age=15552000",
            ["content-security-policy"] = "default-src 'self'",
            ["x-content-type-options"] = "nosniff",
            ["x-frame-options"] = "DENY",
            ["referrer-policy"] = "strict-origin",
            ["permissions-policy"] = "geolocation=()",
        };

    /// <summary>
    /// The timing payload the execution engine stores on a URL record
    /// (<c>url_records.timing_json</c>): ttfbMs/totalMs/headers plus the observed
    /// final URL after redirects. The security family reads
    /// <c>finalUrl</c> from it.
    /// </summary>
    public static string Timing(string finalUrl, IReadOnlyDictionary<string, string>? headers = null) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            ttfbMs = 120,
            totalMs = 170,
            headers = headers ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["content-type"] = "text/html",
            },
            finalUrl,
            finalStatusCode = 200,
        });
}
