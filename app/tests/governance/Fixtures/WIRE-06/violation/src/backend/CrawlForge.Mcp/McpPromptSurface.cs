namespace Demo.Mcp;

public sealed record McpPromptDefinition(string Name, string? Description);

public sealed class McpPromptSurface
{
    public string GetPromptAsync(string name) => name switch
    {
        "demo-prompt" => "prompt",
        _ => "unknown",
    };

    private static readonly IReadOnlyList<McpPromptDefinition> Definitions =
    [
        new("demo-prompt", "A demo prompt"),
    ];
}
