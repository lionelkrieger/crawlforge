using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Pipeline;

/// <summary>
/// Maps the rule catalog's remediation-difficulty tokens onto the typed
/// <see cref="FindingRemediationEffort"/> contract member (FS-CRAWL-001 §7.5,
/// CR-020/D-019). Tokens are the catalog convention (low/medium/high); any
/// unknown or absent token maps to null so the baseline is preserved.
/// </summary>
public static class FindingPriorityMapping
{
    /// <summary>Maps a difficulty token to the typed effort indicator.</summary>
    /// <param name="difficulty">Catalog difficulty token (low/medium/high), when present.</param>
    /// <returns>The typed effort, or null when absent/unknown.</returns>
    public static FindingRemediationEffort? FromDifficulty(string? difficulty) =>
        difficulty?.Trim().ToLowerInvariant() switch
        {
            "low" => FindingRemediationEffort.Low,
            "medium" => FindingRemediationEffort.Medium,
            "high" => FindingRemediationEffort.High,
            _ => null,
        };
}
