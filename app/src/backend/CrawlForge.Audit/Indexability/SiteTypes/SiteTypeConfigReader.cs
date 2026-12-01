using System.Text.Json;
using CrawlForge.Contracts.Entities;

namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// Reads the WP-11-A1 (D-028 R4) site-type configuration carriers from the
/// stored configuration behavior document (<c>crawl_configurations.scope_rules_json</c>).
/// The hash-route mode member is a top-level boolean (<c>hashRouteMode</c>,
/// see ProjectWireMapper's behavior-document projection). Absent, null or
/// malformed members preserve the baseline: hash-route mode OFF (§7.19
/// "off by default"; precedence rule 4, baseline-preserving defaults).
/// </summary>
/// <remarks>
/// Pure and offline: a function of the stored configuration snapshot only.
/// This reader never writes configuration and never invents a carrier member.
/// </remarks>
public static class SiteTypeConfigReader
{
    /// <summary>
    /// Whether hash-route mode is enabled on the configuration's behavior
    /// document. Null configuration reproduces the baseline (off).
    /// </summary>
    /// <param name="configuration">The frozen configuration snapshot, when present.</param>
    /// <returns>True only when the stored document carries <c>hashRouteMode: true</c>.</returns>
    public static bool IsHashRouteModeEnabled(CrawlConfigurationDto? configuration) =>
        IsHashRouteModeEnabled(configuration?.ScopeRulesJson);

    /// <summary>
    /// Whether the stored behavior document enables hash-route mode.
    /// Absent/null/non-object/non-boolean members yield false (baseline off).
    /// </summary>
    /// <param name="scopeRulesJson">Raw stored behavior document.</param>
    /// <returns>True only for an explicit boolean true member.</returns>
    public static bool IsHashRouteModeEnabled(string? scopeRulesJson)
    {
        if (string.IsNullOrWhiteSpace(scopeRulesJson))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(scopeRulesJson);
            JsonElement root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("hashRouteMode", out JsonElement value)
                && value.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            // Malformed stored payload: baseline-preserving default (off).
            return false;
        }
    }
}
