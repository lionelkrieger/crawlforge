namespace CrawlForge.Data.Migrations.Schema;

public static partial class SchemaCatalog
{
    /// <summary>CR-012 shared client defaults and project-local associations introduced by v10.</summary>
    public static IReadOnlyList<TableDefinition> ClientContextTables => ClientContextTablesLazy.Value;

    private static readonly Lazy<IReadOnlyList<TableDefinition>> ClientContextTablesLazy = new(() =>
    [
        Table("client_contexts",
        [
            Col("name", LogicalType.Varchar, length: 200),
            Col("defaults_json", LogicalType.Json),
        ]),
        Table("project_client_contexts",
        [
            Col("project_id", LogicalType.Int64),
            Col("client_context_id", LogicalType.Int64, nullable: true),
            Col("overrides_json", LogicalType.Json),
        ],
        foreignKeys: [Fk("project_id", "projects"), Fk("client_context_id", "client_contexts")],
        indexes: [Ux("project_client_contexts", Asc("project_id")), Idx("project_client_contexts", Asc("client_context_id"))]),
    ]);
}
