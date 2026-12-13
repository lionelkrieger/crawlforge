using System.Data.Common;
using System.Globalization;
using System.Text;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Politeness;
using CrawlForge.Data.ContentStore;
using CrawlForge.Data.Migrations;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.Crawler.Tests.Politeness;

/// <summary>
/// Contract-conformance for robots-body persistence and the last-good lookup
/// (§4.4.1 conditions 1-2, CR-032/D-041) against the REAL persistence stack:
/// migrated SQLite database, the real <see cref="CompressedContentStore"/>,
/// and the real producer (<see cref="RobotsArtifactWriter"/>) feeding the real
/// consumer (<see cref="ContentStoreRobotsLastGoodStore"/>).
/// </summary>
public sealed class RobotsArtifactLastGoodConformanceTests : IAsyncLifetime
{
    private const string Host = "site.example";
    private const string RobotsUrl = "https://site.example/robots.txt";

    private string _directory = null!;
    private SqliteDbProvider _provider = null!;
    private CompressedContentStore _contentStore = null!;

    public async Task InitializeAsync()
    {
        _directory = Path.Combine(Path.GetTempPath(), "cf-wp-12-19-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _provider = new SqliteDbProvider(new SqliteProviderOptions
        {
            DatabasePath = Path.Combine(_directory, "test.db"),
        });
        await new SchemaMigrator(_provider).MigrateAsync();
        _contentStore = new CompressedContentStore(Path.Combine(_directory, "content"), _provider);
    }

    public Task DisposeAsync()
    {
        _provider.Dispose();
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

    [Fact]
    public async Task Writer_PersistsRobotsTxtArtifactAttachedToMaterializedRobotsUrlRecord()
    {
        var (auditId, urlId) = await SeedAuditAsync(project: "writer", DateTimeOffset.UtcNow);

        var artifact = await RobotsArtifactWriter.PersistAsync(_contentStore, auditId, urlId, "User-agent: *\nDisallow: /x");

        Assert.Equal(ContentArtifactKind.RobotsTxt, artifact.Kind);
        Assert.Equal(auditId, artifact.AuditId);
        Assert.Equal(urlId, artifact.UrlId);
        await using var stream = await _contentStore.OpenReadAsync(artifact.StorageKey);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!, Encoding.UTF8);
        Assert.Equal("User-agent: *\nDisallow: /x", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task LastGood_FindsRobotsCopyFromAnEarlierAuditOfTheSameProject()
    {
        var finishedAt = DateTimeOffset.UtcNow.AddDays(-10);
        var (earlierAuditId, urlId) = await SeedAuditAsync(project: "lastgood", finishedAt);
        await SeedRobotsBodyAsync(earlierAuditId, urlId, "User-agent: *\nDisallow: /stale");
        var (currentAuditId, _) = await SeedAuditAsync(project: "lastgood", finishedAt: null);

        var store = new ContentStoreRobotsLastGoodStore(_provider, _contentStore);
        var copy = await store.FindAsync(currentAuditId, Host);

        Assert.NotNull(copy);
        Assert.Equal("User-agent: *\nDisallow: /stale", copy.Body);
        Assert.Equal(earlierAuditId, copy.AuditId);
        Assert.Equal(urlId, copy.RobotsUrlId);
        Assert.Equal(finishedAt.ToUnixTimeSeconds(), copy.FetchedAt.ToUnixTimeSeconds());
    }

    [Fact]
    public async Task LastGood_IgnoresOtherProjectsAndTheCurrentAudit()
    {
        var (otherProjectAudit, otherUrl) = await SeedAuditAsync(project: "other-project", DateTimeOffset.UtcNow.AddDays(-1));
        await SeedRobotsBodyAsync(otherProjectAudit, otherUrl, "User-agent: *\nDisallow: /other-project");
        var (currentAuditId, currentUrl) = await SeedAuditAsync(project: "current", finishedAt: null);
        await SeedRobotsBodyAsync(currentAuditId, currentUrl, "User-agent: *\nDisallow: /current-audit");

        var store = new ContentStoreRobotsLastGoodStore(_provider, _contentStore);

        Assert.Null(await store.FindAsync(currentAuditId, Host));
    }

    [Fact]
    public async Task LastGood_ComposesWithTheCacheFreshnessWindow()
    {
        // ManualTimeProvider starts at 2026-01-01; a copy fetched 31 days before that is stale.
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var (staleAuditId, staleUrlId) = await SeedAuditAsync(project: "stale", now.AddDays(-31));
        await SeedRobotsBodyAsync(staleAuditId, staleUrlId, "User-agent: *\nDisallow: /");
        var (currentAuditId, _) = await SeedAuditAsync(project: "stale", finishedAt: null);

        var fetcher = new UnreachableFetcher();
        var cache = new RobotsCache(
            fetcher,
            new RobotsTxtParser(),
            timeProvider: new CrawlForge.Crawler.Tests.Limits.ManualTimeProvider(),
            lastGoodStore: new ContentStoreRobotsLastGoodStore(_provider, _contentStore),
            delayAsync: (_, _) => Task.CompletedTask);

        var outcome = await cache.GetOutcomeAsync(Host, currentAuditId);
        var decision = RobotsUnreachableDecision.Decide(outcome);

        Assert.Equal(RobotsFetchStatus.Unreachable, outcome.Status);
        Assert.Null(outcome.LastGoodDocument);
        Assert.True(decision.RunWithoutRobotsRules);
    }

    private async Task<(long AuditId, long RobotsUrlId)> SeedAuditAsync(string project, DateTimeOffset? finishedAt)
    {
        await using var connection = await _provider.OpenConnectionAsync();
        var now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        var projectId = await EnsureProjectAsync(connection, "wp-12-19-" + project, now);
        var configurationId = await InsertAsync(
            connection,
            "INSERT INTO crawl_configurations (project_id, name, seeds_json, rendering_mode, created_at, updated_at) VALUES (@projectId, @name, @seeds, 0, @now, @now)",
            ("projectId", projectId),
            ("name", "cfg"),
            ("seeds", "[\"https://site.example/\"]"),
            ("now", now));
        var auditId = await InsertAsync(
            connection,
            "INSERT INTO audits (project_id, configuration_id, configuration_snapshot_json, status, phase, counters_json, engine_version, is_deleted, started_at, finished_at) " +
            "VALUES (@projectId, @configId, '{}', 0, 0, '{}', 'tests', 0, @started, @finished)",
            ("projectId", projectId),
            ("configId", configurationId),
            ("started", (finishedAt ?? DateTimeOffset.UtcNow).AddMinutes(-5).ToString("O", CultureInfo.InvariantCulture)),
            ("finished", finishedAt?.ToString("O", CultureInfo.InvariantCulture) ?? (object)DBNull.Value));
        var urlId = await InsertAsync(
            connection,
            "INSERT INTO url_records (audit_id, canonical_url, host, path, depth, discovery_source, status_class, final_status_code, robots_state, indexability_flags, is_indexable) " +
            "VALUES (@auditId, @url, @host, '/robots.txt', 0, 0, 0, 200, 0, 0, 1)",
            ("auditId", auditId),
            ("url", RobotsUrl),
            ("host", Host));
        return (auditId, urlId);
    }

    private async Task SeedRobotsBodyAsync(long auditId, long urlId, string body)
    {
        await RobotsArtifactWriter.PersistAsync(_contentStore, auditId, urlId, body);
    }

    private static async Task<long> EnsureProjectAsync(DbConnection connection, string name, string now)
    {
        await using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT id FROM projects WHERE name = @name";
            var parameter = select.CreateParameter();
            parameter.ParameterName = "@name";
            parameter.Value = name;
            select.Parameters.Add(parameter);
            var existing = await select.ExecuteScalarAsync();
            if (existing is not null and not DBNull)
            {
                return Convert.ToInt64(existing, CultureInfo.InvariantCulture);
            }
        }

        return await InsertAsync(
            connection,
            "INSERT INTO projects (name, created_at, updated_at, is_deleted) VALUES (@name, @now, @now, 0)",
            ("name", name),
            ("now", now));
    }

    private static async Task<long> InsertAsync(DbConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = sql;
            foreach (var (name, value) in parameters)
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@" + name;
                parameter.Value = value;
                command.Parameters.Add(parameter);
            }

            await command.ExecuteNonQueryAsync();
        }

        await using var idCommand = connection.CreateCommand();
        idCommand.CommandText = "SELECT last_insert_rowid()";
        return Convert.ToInt64(await idCommand.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private sealed class UnreachableFetcher : CrawlForge.Contracts.Crawl.IHttpFetcher
    {
        public Task<CrawlForge.Contracts.Crawl.HttpFetchResult> FetchAsync(
            CrawlForge.Contracts.Crawl.HttpFetchRequest request,
            CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("connection refused");
    }
}
