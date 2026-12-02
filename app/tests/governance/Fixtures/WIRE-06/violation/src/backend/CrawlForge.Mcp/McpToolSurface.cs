namespace Demo.Mcp;

public sealed record McpToolDefinition(string Name, string Description, string Schema);

public sealed class McpToolSurface
{
    public string InvokeToolAsync(string toolName) => toolName switch
    {
        "other-tool" => "done",
        _ => "unknown",
    };

    private static readonly IReadOnlyList<McpToolDefinition> Definitions =
    [
        new("demo-tool", "A demo tool", "{}"),
    ];
}
