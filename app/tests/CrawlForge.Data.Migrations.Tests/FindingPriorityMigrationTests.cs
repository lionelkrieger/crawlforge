using CrawlForge.Data.Migrations;
using CrawlForge.Data.Migrations.Schema;
using CrawlForge.Data.Migrations.Tests.Support;
using Xunit;

namespace CrawlForge.Data.Migrations.Tests;

/// <summary>
/// WP-12-A3 (D-052, CR-020/D-019) schema-v9 finding-priority migration proof.
/// The additive nullable <c>business_importance</c> / <c>remediation_effort</c>
/// columns land on findings through a NEW ledger version (9), idempotently: a
/// fresh database applies them after version 8, an existing v8 database gains
/// them through the new version, and a double-apply is a no-op. No existing
/// column is altered. Live MySQL coverage is provided by
/// LiveMySqlMigrationTests, which asserts the full catalog dynamically.
/// </summary>
public sealed class FindingPriorityMigrationTests : IAsyncLifetime
{
    private readonly MigrationTestDatabase _db = new();

    /// <summary>Creates the per-test database.</summary>
    /// <returns>A task that completes when the fixture is ready.</returns>
    public Task InitializeAsync() => _db.InitializeAsync();

    /// <summary>Tears down the per-test database.</summary>
    /// <returns>A task that completes when teardown finished.</returns>
    public Task DisposeAsync() => _db.DisposeAsync();

    /// <summary>The catalog declares version 9 with two nullable findings columns.</summary>
    [Fact]
    public void Catalog_Version9_AddsNullableFindingPriorityColumns()
    {
        SchemaVersionRatchet.AssertNotBelowBaseline();
        var v9 = SchemaCatalog.Migrations.Single(m => m.Version == 9);
        Assert.Equal("finding-priority-columns", v9.Name);

        var columns = SchemaCatalog.FindingPriorityColumnsByTable["findings"];
        Assert.Equal(2, columns.Count);
        var importance = columns.Single(c => c.Name == "business_importance");
        Assert.Equal(LogicalType.Int32, importance.Type);
        Assert.True(importance.Nullable);
        var effort = columns.Single(c => c.Name == "remediation_effort");
        Assert.Equal(LogicalType.Int32, effort.Type);
        Assert.True(effort.Nullable);

        // Merged into the final catalog shape...
        var final = SchemaCatalog.AllTables.Single(t => t.Name == "findings");
        Assert.Contains(final.Columns, c => c.Name == "business_importance" && c.Nullable);
        Assert.Contains(final.Columns, c => c.Name == "remediation_effort" && c.Nullable);

        // ...but deliberately excluded from the version-3 FK-rebuild shape.
        var v3 = SchemaCatalog.AdditiveVersionTables.Single(t => t.Name == "findings");
        Assert.DoesNotContain(v3.Columns, c => c.Name == "business_importance");
        Assert.DoesNotContain(v3.Columns, c => c.Name == "remediation_effort");

        // The migration adds exactly the two columns and alters nothing else.
        Assert.Equal(2, v9.Operations.Count);
        Assert.All(v9.Operations, op => Assert.IsType<AddColumnOperation>(op));
    }

    /// <summary>Live Sqlite: findings carries both nullable columns after migration.</summary>
    [Fact]
    public async Task Sqlite_Migrate_CreatesNullableFindingPriorityColumns()
    {
        await _db.MigrateAsync();
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());

        await using var connection = await _db.OpenAsync();
        var columns = await SchemaInspector.GetColumnsAsync(connection, "findings");
        Assert.False(columns.Single(c => c.Name == "business_importance").NotNull);
        Assert.False(columns.Single(c => c.Name == "remediation_effort").NotNull);
    }

    /// <summary>A double-apply leaves the schema byte-identical (columns added once).</summary>
    [Fact]
    public async Task Sqlite_DoubleApply_FindingPriorityColumnsAreIdempotentNoOp()
    {
        await _db.MigrateAsync();
        var before = await CaptureSchemaAsync();

        await _db.MigrateAsync();

        Assert.Equal(before, await CaptureSchemaAsync());
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());
        await using var connection = await _db.OpenAsync();
        var columns = await SchemaInspector.GetColumnsAsync(connection, "findings");
        Assert.Single(columns, c => c.Name == "business_importance");
        Assert.Single(columns, c => c.Name == "remediation_effort");
    }

    /// <summary>An existing v8 database gains the columns through version 9 (incremental ledger path).</summary>
    [Fact]
    public async Task Sqlite_IncrementalV8ThenV9_AddsFindingPriorityColumns()
    {
        // Apply versions 1-8 only (the pre-amendment ledger state).
        var throughV8 = new SchemaMigrator(_db.Provider, SchemaCatalog.Migrations.Take(8).ToList());
        await throughV8.MigrateAsync();
        Assert.Equal(8, await _db.Migrator.GetCurrentVersionAsync());

        await using (var connection = await _db.OpenAsync())
        {
            var columns = await SchemaInspector.GetColumnsAsync(connection, "findings");
            Assert.DoesNotContain(columns, c => c.Name == "business_importance");
            Assert.DoesNotContain(columns, c => c.Name == "remediation_effort");
        }

        // The full catalog run includes version 9 and adds the columns.
        await _db.MigrateAsync();
        Assert.Equal(SchemaCatalog.LatestVersion, await _db.Migrator.GetCurrentVersionAsync());
        await using (var connection = await _db.OpenAsync())
        {
            var columns = await SchemaInspector.GetColumnsAsync(connection, "findings");
            Assert.Single(columns, c => c.Name == "business_importance");
            Assert.Single(columns, c => c.Name == "remediation_effort");
        }
    }

    private async Task<string> CaptureSchemaAsync()
    {
        await using var connection = await _db.OpenAsync();
        return await SchemaInspector.GetSchemaSnapshotAsync(connection);
    }
}
