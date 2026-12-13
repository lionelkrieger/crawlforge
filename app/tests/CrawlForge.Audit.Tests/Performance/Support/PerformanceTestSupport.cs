using System.Text;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Performance;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Data.ContentStore;
using CrawlForge.Data.Migrations;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.Audit.Tests.Performance.Support;

/// <summary>
/// Configurable <see cref="ILabVitalsProbe"/> double: scripted samples, failure
/// injection and call counting. The probe is the only faked boundary — the
/// analyzers, pipeline, rule host and persistence are the real implementations.
/// </summary>
public sealed class FakeLabVitalsProbe : ILabVitalsProbe
{
    private readonly LabVitalsSample _sample;
    private readonly LabProbeException? _failure;

    public FakeLabVitalsProbe(LabVitalsSample sample) => _sample = sample;

    public FakeLabVitalsProbe(LabProbeException failure)
    {
        _sample = new LabVitalsSample(null, null, null, null, null, null, null);
        _failure = failure;
    }

    public int CallCount { get; private set; }

    public List<string> RequestedUrls { get; } = [];

    public Task<LabVitalsSample> CollectAsync(LabVitalsRequest request, CancellationToken cancellationToken = default)
    {
        CallCount++;
        RequestedUrls.Add(request.Url);
        if (_failure is not null)
        {
            throw _failure;
        }

        return Task.FromResult(_sample);
    }

    public static LabVitalsSample GoodSample() => new(
        LcpMilliseconds: 1200,
        Cls: 0.02,
        InpProxyMilliseconds: 80,
        TbtMilliseconds: 40,
        FcpMilliseconds: 600,
        Coverage: new CodeCoverageSample(
            JsUsedBytes: 400,
            JsTotalBytes: 1000,
            CssUsedBytes: 300,
            CssTotalBytes: 500,
            Entries:
            [
                new CoverageEntry("https://target.test/app.js", "js", 400, 1000),
                new CoverageEntry("https://target.test/site.css", "css", 300, 500),
            ]),
        Composition: new PageCompositionSample(120, 8, 12, 3, 4096, 11.5));

    public static LabVitalsSample PoorSample() => new(
        LcpMilliseconds: 6000,
        Cls: 0.4,
        InpProxyMilliseconds: 900,
        TbtMilliseconds: 800,
        FcpMilliseconds: 3000,
        Coverage: null,
        Composition: null);

    /// <summary>
    /// Good vitals with a genuinely LARGE unused script/stylesheet payload
    /// (300 KB total, 285 KB unused). FS-CRAWL-001 §7.11 emits unused-code
    /// findings only for large unused payloads; the default minimum total is
    /// 100 KB, which the small <see cref="GoodSample"/> payload does not reach.
    /// </summary>
    public static LabVitalsSample LargeUnusedSample() => new(
        LcpMilliseconds: 1200,
        Cls: 0.02,
        InpProxyMilliseconds: 80,
        TbtMilliseconds: 40,
        FcpMilliseconds: 600,
        Coverage: new CodeCoverageSample(
            JsUsedBytes: 10 * 1024,
            JsTotalBytes: 200 * 1024,
            CssUsedBytes: 5 * 1024,
            CssTotalBytes: 100 * 1024,
            Entries:
            [
                new CoverageEntry("https://target.test/app.js", "js", 10 * 1024, 200 * 1024),
                new CoverageEntry("https://target.test/site.css", "css", 5 * 1024, 100 * 1024),
            ]),
        Composition: new PageCompositionSample(120, 8, 12, 3, 4096, 11.5));
}

/// <summary>Builds page contexts with the real tolerant DOM parser.</summary>
public static class PerformanceContexts
{
    public static UrlRecordDto Url(long id = 1, long auditId = 100, string url = "https://target.test/") => new(
        id,
        auditId,
        url,
        "target.test",
        "/",
        Depth: 0,
        DiscoverySource.Seed,
        CrawlStatusClass.Success,
        FinalStatusCode: 200,
        RedirectTargetUrl: null,
        ContentType: "text/html",
        SizeBytes: 1024,
        TimingJson: null,
        RobotsState.Allowed,
        IndexabilityFlags.None,
        IsIndexable: true);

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
        int bodyBytes = 1024,
        int ttfbMs = 120,
        IReadOnlyDictionary<string, string>? headers = null) => new(
        FinalUrl: "https://target.test/",
        StatusCode: 200,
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
        IReadOnlyList<ProxyCapturedRequest>? capturedRequests = null,
        long urlId = 1,
        long auditId = 100)
    {
        DomDocument? document = html is null ? null : Parse(html);
        DomDocument? rendered = renderedHtml is null ? null : Parse(renderedHtml);
        return new PageAuditContext(
            auditId,
            Url(urlId, auditId),
            Configuration(renderingMode),
            fetch,
            document,
            rendered,
            ScopedText: null,
            capturedRequests);
    }

    public static ProxyCapturedRequest Captured(string url, string? contentType = null, int statusCode = 200) => new(
        url,
        "GET",
        statusCode,
        contentType,
        DateTimeOffset.UnixEpoch);
}

/// <summary>In-memory artifact index double for waterfall unit tests.</summary>
public sealed class FakeArtifactRepository : IReadRepository<ContentArtifactDto>
{
    private readonly List<ContentArtifactDto> _items;

    public FakeArtifactRepository(params ContentArtifactDto[] items) => _items = items.ToList();

    public Task<ContentArtifactDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.FirstOrDefault(item => item.Id == id));

    public Task<PagedResult<ContentArtifactDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default)
    {
        var filters = query.Filters ?? new Dictionary<string, string>();
        var matched = _items.Where(item =>
            (!filters.TryGetValue("auditId", out var auditId) || item.AuditId.ToString() == auditId)
            && (!filters.TryGetValue("urlId", out var urlId) || item.UrlId.ToString() == urlId)
            && (!filters.TryGetValue("kind", out var kind) || ((int)item.Kind).ToString() == kind)).ToList();

        return Task.FromResult(new PagedResult<ContentArtifactDto>(
            matched.Skip(query.Offset).Take(query.Limit).ToList(), matched.Count, query.Offset, query.Limit));
    }
}

/// <summary>In-memory content-store double for waterfall unit tests.</summary>
public sealed class FakeContentStore : IContentStore
{
    private readonly Dictionary<string, byte[]> _blobs;

    public FakeContentStore(params (string Key, byte[] Body)[] blobs) =>
        _blobs = blobs.ToDictionary(blob => blob.Key, blob => blob.Body, StringComparer.Ordinal);

    public Task<ContentArtifactDto> PutAsync(
        long auditId, long urlId, ContentArtifactKind kind, Stream content, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The fake store is read-only.");

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(_blobs.TryGetValue(storageKey, out var body) ? new MemoryStream(body) : null);

    public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(_blobs.Remove(storageKey));
}

/// <summary>
/// Real persistence stack for the conformance suites: temp embedded SQLite,
/// the full migration catalog, the locked generic repositories and the real
/// compressed content store. No network, no transport — the lab probe is the
/// only faked boundary.
/// </summary>
public sealed class PerformanceSqliteStack : IAsyncLifetime
{
    private string _directory = null!;

    public SqliteDbProvider Provider { get; private set; } = null!;

    public CompressedContentStore ContentStore { get; private set; } = null!;

    public SqlRepository<FindingDto> Findings { get; private set; } = null!;

    public SqlRepository<FindingSuppressionDto> Suppressions { get; private set; } = null!;

    public SqlRepository<MetricSummaryDto> Metrics { get; private set; } = null!;

    public SqlRepository<ContentArtifactDto> Artifacts { get; private set; } = null!;

    public SqlRepository<AuditDto> Audits { get; private set; } = null!;

    public SqlRepository<ProjectDto> Projects { get; private set; } = null!;

    public SqlRepository<CrawlConfigurationDto> Configurations { get; private set; } = null!;

    public SqlRepository<UrlRecordDto> Urls { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _directory = Path.Combine(Path.GetTempPath(), "cf-wp-12-01-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        Provider = new SqliteDbProvider(new SqliteProviderOptions
        {
            DatabasePath = Path.Combine(_directory, "test.db"),
        });
        await new SchemaMigrator(Provider).MigrateAsync();
        ContentStore = new CompressedContentStore(Path.Combine(_directory, "content-store"), Provider);
        Findings = new SqlRepository<FindingDto>(Provider);
        Suppressions = new SqlRepository<FindingSuppressionDto>(Provider);
        Metrics = new SqlRepository<MetricSummaryDto>(Provider);
        Artifacts = new SqlRepository<ContentArtifactDto>(Provider);
        Audits = new SqlRepository<AuditDto>(Provider);
        Projects = new SqlRepository<ProjectDto>(Provider);
        Configurations = new SqlRepository<CrawlConfigurationDto>(Provider);
        Urls = new SqlRepository<UrlRecordDto>(Provider);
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
            Name: "wp-12-01-conformance",
            Description: null,
            TagsJson: null,
            CreatedAt: now,
            UpdatedAt: now,
            ScopeSummary: null,
            IsDeleted: false));
        var configuration = await Configurations.CreateAsync(PerformanceContexts.Configuration(RenderMode.Always) with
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
            EngineVersion: "wp-12-01-conformance",
            IsDeleted: false));
        return (audit.Id, project.Id, configuration.Id);
    }

    /// <summary>Creates a stored URL record under the audit.</summary>
    public async Task<UrlRecordDto> CreateUrlAsync(long auditId, string path = "/page")
    {
        var url = await Urls.CreateAsync(PerformanceContexts.Url(0, auditId, "https://target.test" + path));
        return url;
    }
}
