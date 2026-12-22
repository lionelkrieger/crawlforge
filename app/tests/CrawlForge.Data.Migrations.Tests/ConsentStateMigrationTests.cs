using System.Globalization;
using CrawlForge.Data.Migrations;
using CrawlForge.Data.Migrations.Schema;
using CrawlForge.Data.Migrations.Tests.Support;
using MySqlConnector;
using Xunit;
using Xunit.Abstractions;

namespace CrawlForge.Data.Migrations.Tests;

/// <summary>
/// WP-11-A2 (D-029) schema-v7 consent-state migration proof. The additive
/// nullable <c>consent_states_json</c> column lands on BOTH projects and
/// crawl_configurations through a NEW ledger version (7), idempotently on every
/// provider: a fresh database applies it after version 6, an existing v6 database
/// gains it through the new version, and a double-apply is a no-op (criterion #9).
/// No existing column is altered; beacon_patterns_json is untouched. MySql is
/// gated on availability (CF_MYSQL_TEST_HOST), matching the repo live-server convention.
/// </summary>
public sealed class ConsentStateMigrationTests : IAsyncLifetime
{
    private readonly MigrationTestDatabase _db = new();

    /// <summary>Creates the per-test database.</summary>
    /// <returns>A task that completes when the fixture is ready.</returns>
    public Task InitializeAsync() => _db.InitializeAsync();

    /// <summary>Tears down the per-test database.</summary>
    /// <returns>A task that completes when teardown finished.</returns>
    public Task DisposeAsync() => _db.DisposeAsync();

    /// <summary>The catalog declares version 7 with a nullable consent_states_json on both parents.</summary>
    [Fact]
    public void Catalog_Version7_AddsNullableConsentStatesJsonToBothParents()
    {
        SchemaVersionRatchet.AssertNotBelowBaseline();
        var v7 = SchemaCatalog.Migrations.Single(m => m.Version == 7);
        Assert.Equal("consent-state-columns", v7.Name);

        foreach (var table in new[] { "projects", "crawl_configurations" })
        {
            var columns = SchemaCatalog.ConsentStateColumnsByTable[table];
            var column = Assert.Single(columns);
            Assert.Equal("consent_states_json", column.Name);
            Assert.Equal(LogicalType.Json, column.Type);
            Assert.True(column.Nullable);

            // Merged into the final catalog shape...
            var final = SchemaCatalog.AllTables.Single(t => t.Name == table);
            Assert.Contains(final.Columns, c => c.Name == "consent_states_json" && c.Nullable);

            // ...but deliberately excluded from the version-3 FK-rebuild shape.
            var v3 = SchemaCatalog.AdditiveVersionTables.Single(t => t.Name == table);
            Assert.DoesNotContain(v3.Columns, c => c.Name == "consent_states_json");
        }

        // The migration adds exactly the two columns and alters nothing else.
        Assert.Equal(2, v7.Operations.Count);
        Assert.All(v7.Operations, op => Assert.IsType<AddColumnOperation>(op));
    }

    /// <summary>Live Sqlite: both tables carry the nullable column after migration.</summary>
    [Fact]
    public async Task Sqlite_Migrate_CreatesNullableConsentStatesJsonOnBothTables()
    {
        await _db.MigrateAsync();
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());

        await using var connection = await _db.OpenAsync();
        foreach (var table in new[] { "projects", "crawl_configurations" })
        {
            var columns = await SchemaInspector.GetColumnsAsync(connection, table);
            var column = columns.Single(c => c.Name == "consent_states_json");
            Assert.False(column.NotNull);
        }
    }

    /// <summary>Criterion #9: a double-apply leaves the schema byte-identical (column added once).</summary>
    [Fact]
    public async Task Sqlite_DoubleApply_ConsentColumnIsIdempotentNoOp()
    {
        await _db.MigrateAsync();
        var before = await CaptureSchemaAsync();

        await _db.MigrateAsync();

        Assert.Equal(before, await CaptureSchemaAsync());
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());
        await using var connection = await _db.OpenAsync();
        foreach (var table in new[] { "projects", "crawl_configurations" })
        {
            var columns = await SchemaInspector.GetColumnsAsync(connection, table);
            Assert.Single(columns, c => c.Name == "consent_states_json");
        }
    }

    /// <summary>An existing v6 database gains the column through version 7 (incremental ledger path).</summary>
    [Fact]
    public async Task Sqlite_IncrementalV6ThenV7_AddsConsentColumn()
    {
        // Apply versions 1-6 only (the pre-amendment ledger state).
        var throughV6 = new SchemaMigrator(_db.Provider, SchemaCatalog.Migrations.Take(6).ToList());
        await throughV6.MigrateAsync();
        Assert.Equal(6, await _db.Migrator.GetCurrentVersionAsync());

        await using (var connection = await _db.OpenAsync())
        {
            foreach (var table in new[] { "projects", "crawl_configurations" })
            {
                var columns = await SchemaInspector.GetColumnsAsync(connection, table);
                Assert.DoesNotContain(columns, c => c.Name == "consent_states_json");
            }
        }

        // The full catalog run includes version 7 and adds the column.
        await _db.MigrateAsync();
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());
        await using (var connection = await _db.OpenAsync())
        {
            foreach (var table in new[] { "projects", "crawl_configurations" })
            {
                var columns = await SchemaInspector.GetColumnsAsync(connection, table);
                Assert.Single(columns, c => c.Name == "consent_states_json");
            }
        }
    }

    private async Task<string> CaptureSchemaAsync()
    {
        await using var connection = await _db.OpenAsync();
        return await SchemaInspector.GetSchemaSnapshotAsync(connection);
    }
}

/// <summary>
/// WP-11-A2 (D-029) LIVE MySQL consent-state migration proof, gated on
/// CF_MYSQL_TEST_HOST (skipped gracefully when no server is configured). Creates
/// a scratch database, applies the full catalog through the real SchemaMigrator +
/// MySqlDialect, asserts the nullable consent_states_json column on both parents,
/// and an idempotent no-op re-run; drops the scratch database on teardown.
/// </summary>
public sealed class LiveMySqlConsentStateMigrationTests
{
    private readonly ITestOutputHelper _output;

    /// <summary>Creates the test with xunit output capture.</summary>
    /// <param name="output">Test output sink.</param>
    public LiveMySqlConsentStateMigrationTests(ITestOutputHelper output) => _output = output;

    /// <summary>consent_states_json lands nullable on both parents and re-runs as a no-op.</summary>
    [LiveMySqlFact]
    public async Task LiveMySql_ConsentStatesJson_AddedNullableAndIdempotent()
    {
        var settings = LiveMySqlSettings.Create();
        await using var serverConnection = new MySqlConnection(settings.ServerConnectionString);
        await serverConnection.OpenAsync();
        try
        {
            await ExecuteServerAsync(serverConnection, $"DROP DATABASE IF EXISTS `{settings.Database}`;");
            await ExecuteServerAsync(
                serverConnection,
                $"CREATE DATABASE `{settings.Database}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;");

            var provider = new MySqlTestProvider(settings.DatabaseConnectionString);
            var migrator = new SchemaMigrator(provider);
            await migrator.MigrateAsync();
            Assert.Equal(SchemaCatalog.LatestVersion, await migrator.GetCurrentVersionAsync());

            foreach (var table in new[] { "projects", "crawl_configurations" })
            {
                var nullable = await ScalarAsync(
                    provider,
                    "SELECT is_nullable FROM information_schema.columns WHERE table_schema = DATABASE() "
                    + $"AND table_name = '{table}' AND column_name = 'consent_states_json';");
                Assert.Equal("YES", nullable);
            }

            var ledgerCount = await ScalarAsync(provider, "SELECT COUNT(*) FROM schema_migrations;");

            // Idempotent re-run: version and ledger unchanged (criterion #9).
            await migrator.MigrateAsync();
            Assert.Equal(SchemaCatalog.LatestVersion, await migrator.GetCurrentVersionAsync());
            Assert.Equal(ledgerCount, await ScalarAsync(provider, "SELECT COUNT(*) FROM schema_migrations;"));
            _output.WriteLine("LIVE MySQL consent-state proof PASS: nullable column on both parents, idempotent re-run.");
        }
        finally
        {
            await ExecuteServerAsync(serverConnection, $"DROP DATABASE IF EXISTS `{settings.Database}`;");
        }
    }

    private static async Task ExecuteServerAsync(MySqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string?> ScalarAsync(MySqlTestProvider provider, string sql)
    {
        await using var connection = await provider.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? null : Convert.ToString(result, CultureInfo.InvariantCulture);
    }
}
