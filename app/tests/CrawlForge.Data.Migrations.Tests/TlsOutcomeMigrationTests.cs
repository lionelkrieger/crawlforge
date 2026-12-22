using CrawlForge.Data.Migrations;
using CrawlForge.Data.Migrations.Schema;
using CrawlForge.Data.Migrations.Tests.Support;
using Xunit;

namespace CrawlForge.Data.Migrations.Tests;

/// <summary>
/// WP-12-A2 (D-046) schema-v8 TLS-outcome migration proof. The additive nullable
/// <c>tls_outcome_json</c> column lands on url_records through a NEW ledger
/// version (8), idempotently: a fresh database applies it after version 7, an
/// existing v7 database gains it through the new version, and a double-apply is
/// a no-op. No existing column is altered. Live MySQL coverage is provided by
/// LiveMySqlMigrationTests, which asserts the full catalog dynamically.
/// </summary>
public sealed class TlsOutcomeMigrationTests : IAsyncLifetime
{
    private readonly MigrationTestDatabase _db = new();

    /// <summary>Creates the per-test database.</summary>
    /// <returns>A task that completes when the fixture is ready.</returns>
    public Task InitializeAsync() => _db.InitializeAsync();

    /// <summary>Tears down the per-test database.</summary>
    /// <returns>A task that completes when teardown finished.</returns>
    public Task DisposeAsync() => _db.DisposeAsync();

    /// <summary>The catalog declares version 8 with a single nullable tls_outcome_json column.</summary>
    [Fact]
    public void Catalog_Version8_AddsNullableTlsOutcomeJsonToUrlRecords()
    {
        SchemaVersionRatchet.AssertNotBelowBaseline();
        var v8 = SchemaCatalog.Migrations.Single(m => m.Version == 8);
        Assert.Equal("tls-outcome-columns", v8.Name);

        var columns = SchemaCatalog.TlsOutcomeColumnsByTable["url_records"];
        var column = Assert.Single(columns);
        Assert.Equal("tls_outcome_json", column.Name);
        Assert.Equal(LogicalType.Json, column.Type);
        Assert.True(column.Nullable);

        // Merged into the final catalog shape...
        var final = SchemaCatalog.AllTables.Single(t => t.Name == "url_records");
        Assert.Contains(final.Columns, c => c.Name == "tls_outcome_json" && c.Nullable);

        // ...but deliberately excluded from the version-3 FK-rebuild shape.
        var v3 = SchemaCatalog.AdditiveVersionTables.Single(t => t.Name == "url_records");
        Assert.DoesNotContain(v3.Columns, c => c.Name == "tls_outcome_json");

        // The migration adds exactly one column and alters nothing else.
        var operation = Assert.Single(v8.Operations);
        Assert.IsType<AddColumnOperation>(operation);
    }

    /// <summary>Live Sqlite: url_records carries the nullable column after migration.</summary>
    [Fact]
    public async Task Sqlite_Migrate_CreatesNullableTlsOutcomeJson()
    {
        await _db.MigrateAsync();
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());

        await using var connection = await _db.OpenAsync();
        var columns = await SchemaInspector.GetColumnsAsync(connection, "url_records");
        var column = columns.Single(c => c.Name == "tls_outcome_json");
        Assert.False(column.NotNull);
    }

    /// <summary>A double-apply leaves the schema byte-identical (column added once).</summary>
    [Fact]
    public async Task Sqlite_DoubleApply_TlsOutcomeColumnIsIdempotentNoOp()
    {
        await _db.MigrateAsync();
        var before = await CaptureSchemaAsync();

        await _db.MigrateAsync();

        Assert.Equal(before, await CaptureSchemaAsync());
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());
        await using var connection = await _db.OpenAsync();
        var columns = await SchemaInspector.GetColumnsAsync(connection, "url_records");
        Assert.Single(columns, c => c.Name == "tls_outcome_json");
    }

    /// <summary>An existing v7 database gains the column through version 8 (incremental ledger path).</summary>
    [Fact]
    public async Task Sqlite_IncrementalV7ThenV8_AddsTlsOutcomeColumn()
    {
        // Apply versions 1-7 only (the pre-amendment ledger state).
        var throughV7 = new SchemaMigrator(_db.Provider, SchemaCatalog.Migrations.Take(7).ToList());
        await throughV7.MigrateAsync();
        Assert.Equal(7, await _db.Migrator.GetCurrentVersionAsync());

        await using (var connection = await _db.OpenAsync())
        {
            var columns = await SchemaInspector.GetColumnsAsync(connection, "url_records");
            Assert.DoesNotContain(columns, c => c.Name == "tls_outcome_json");
        }

        // The full catalog run includes version 8 and adds the column.
        await _db.MigrateAsync();
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());
        await using (var connection = await _db.OpenAsync())
        {
            var columns = await SchemaInspector.GetColumnsAsync(connection, "url_records");
            Assert.Single(columns, c => c.Name == "tls_outcome_json");
        }
    }

    private async Task<string> CaptureSchemaAsync()
    {
        await using var connection = await _db.OpenAsync();
        return await SchemaInspector.GetSchemaSnapshotAsync(connection);
    }
}