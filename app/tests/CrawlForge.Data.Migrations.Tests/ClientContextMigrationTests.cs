using System.Data.Common;
using CrawlForge.Data.Migrations.Schema;
using CrawlForge.Data.Migrations.Tests.Support;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CrawlForge.Data.Migrations.Tests;

/// <summary>SQLite upgrade and integrity tests for CR-012.</summary>
public sealed class ClientContextMigrationTests : IAsyncLifetime
{
    private readonly MigrationTestDatabase _db = new();

    /// <inheritdoc />
    public Task InitializeAsync() => _db.InitializeAsync();

    /// <inheritdoc />
    public Task DisposeAsync() => _db.DisposeAsync();

    /// <summary>Existing projects survive and keep independent overrides after migration and reopening.</summary>
    [Fact]
    public async Task Sqlite_UpgradeFromV9_PreservesProjectsAndEnforcesContextCardinality()
    {
        var throughV9 = new SchemaMigrator(_db.Provider, SchemaCatalog.Migrations.TakeWhile(m => m.Version < 10).ToList());
        await throughV9.MigrateAsync();
        Assert.Equal(9, await _db.Migrator.GetCurrentVersionAsync());
        await using (var before = await _db.OpenAsync())
        {
            Assert.DoesNotContain("client_contexts", await SchemaInspector.GetTableNamesAsync(before));
            await ExecuteAsync(before, """
                INSERT INTO projects(id,name,created_at,updated_at,is_deleted)
                VALUES(1,'Existing project A','2026-12-22T00:00:00Z','2026-12-22T00:00:00Z',0),
                      (2,'Existing project B','2026-12-22T00:00:00Z','2026-12-22T00:00:00Z',0),
                      (3,'Existing project C','2026-12-22T00:00:00Z','2026-12-22T00:00:00Z',0);
                """);
        }

        await _db.MigrateAsync();
        Assert.Equal(10, await _db.Migrator.GetCurrentVersionAsync());
        await using (var after = await _db.OpenAsync())
        {
            await ExecuteAsync(after, """
                INSERT INTO client_contexts(id,name,defaults_json) VALUES(1,'Shared','{"targetLocale":"en-US"}');
                INSERT INTO project_client_contexts(project_id,client_context_id,overrides_json)
                VALUES(1,1,'{"targetLocale":"en-GB"}'),(2,1,'{}'),(3,NULL,'{"targetLocale":"fr-FR"}');
                """);
            await Assert.ThrowsAsync<SqliteException>(() => ExecuteAsync(after,
                "INSERT INTO project_client_contexts(project_id,client_context_id,overrides_json) VALUES(1,1,'{}')"));
            await Assert.ThrowsAsync<SqliteException>(() => ExecuteAsync(after,
                "INSERT INTO project_client_contexts(project_id,client_context_id,overrides_json) VALUES(99,1,'{}')"));
            await Assert.ThrowsAsync<SqliteException>(() => ExecuteAsync(after,
                "UPDATE project_client_contexts SET client_context_id=99 WHERE project_id=1"));
        }

        await _db.MigrateAsync();
        await using var reopened = await _db.OpenAsync();
        await using var read = reopened.CreateCommand();
        read.CommandText = """
            SELECT p.name, a.overrides_json, c.defaults_json
            FROM project_client_contexts a JOIN projects p ON p.id = a.project_id
            LEFT JOIN client_contexts c ON c.id = a.client_context_id ORDER BY p.id
            """;
        await using var rows = await read.ExecuteReaderAsync();
        Assert.True(await rows.ReadAsync());
        Assert.Equal("Existing project A", rows.GetString(0));
        Assert.Equal("""{"targetLocale":"en-GB"}""", rows.GetString(1));
        Assert.Equal("""{"targetLocale":"en-US"}""", rows.GetString(2));
        Assert.True(await rows.ReadAsync());
        Assert.Equal("{}", rows.GetString(1));
        Assert.Equal("""{"targetLocale":"en-US"}""", rows.GetString(2));
        Assert.True(await rows.ReadAsync());
        Assert.Equal("""{"targetLocale":"fr-FR"}""", rows.GetString(1));
        Assert.True(rows.IsDBNull(2));
        Assert.False(await rows.ReadAsync());
    }

    private static async Task ExecuteAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
