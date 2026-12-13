using System.Text.Json;
using System.Text.Json.Serialization;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Accessibility;

/// <summary>
/// One rule's user configuration (FS-CRAWL-001 §7.10: "Rules are individually
/// enable-able and severity-mappable"). A null <see cref="Severity"/> keeps the
/// bundled default; a false <see cref="Enabled"/> disables the rule.
/// </summary>
public sealed record AccessibilityRuleConfig(
    string Key,
    bool Enabled,
    FindingSeverity? Severity,
    bool MachineDetectable,
    string Family,
    bool RequiresRendering,
    string Remediation);

/// <summary>
/// The versioned accessibility rule-set configuration DTO (CAP-D1-X01): the
/// bundled rule catalogue plus per-rule enablement/severity, serialized as a
/// camelCase JSON document for the UI-04 configuration tab and the audit
/// configuration snapshot. The document is local-only; it is never fetched.
/// </summary>
public sealed record AccessibilityRuleSetConfig(
    string Version,
    IReadOnlyList<AccessibilityRuleConfig> Rules);

/// <summary>
/// Builds, serializes and applies <see cref="AccessibilityRuleSetConfig"/>.
/// Pure local computation over the bundled <see cref="AccessibilityRuleSet"/>.
/// </summary>
public static class AccessibilityRuleSetConfigSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>The bundled baseline configuration (all rules enabled, bundled severities).</summary>
    public static AccessibilityRuleSetConfig Baseline() => new(
        AccessibilityRuleSet.Version,
        AccessibilityRuleSet.Rules.Select(rule => new AccessibilityRuleConfig(
            rule.Key,
            Enabled: true,
            Severity: null,
            rule.MachineDetectable,
            rule.Family,
            rule.RequiresRendering,
            rule.Remediation)).ToArray());

    /// <summary>Serializes the configuration to its camelCase JSON document.</summary>
    public static string Serialize(AccessibilityRuleSetConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return JsonSerializer.Serialize(config, JsonOptions);
    }

    /// <summary>
    /// Parses a configuration document. Unknown rule keys are ignored; missing
    /// rules fall back to the bundled baseline, so a document written by an
    /// older product still loads (forward-compatible).
    /// </summary>
    public static AccessibilityRuleSetConfig Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Baseline();
        }

        AccessibilityRuleSetConfig? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<AccessibilityRuleSetConfig>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return Baseline();
        }

        if (parsed is null || parsed.Rules is null || parsed.Rules.Count == 0)
        {
            return Baseline();
        }

        var known = AccessibilityRuleSet.Rules.ToDictionary(rule => rule.Key, StringComparer.Ordinal);
        var merged = new List<AccessibilityRuleConfig>();
        foreach (var rule in AccessibilityRuleSet.Rules)
        {
            var overrideRule = parsed.Rules.FirstOrDefault(candidate =>
                string.Equals(candidate.Key, rule.Key, StringComparison.Ordinal));
            if (overrideRule is null)
            {
                merged.Add(new AccessibilityRuleConfig(
                    rule.Key, true, null, rule.MachineDetectable, rule.Family, rule.RequiresRendering, rule.Remediation));
                continue;
            }

            merged.Add(new AccessibilityRuleConfig(
                rule.Key,
                overrideRule.Enabled,
                overrideRule.Severity,
                rule.MachineDetectable,
                rule.Family,
                rule.RequiresRendering,
                rule.Remediation));
        }

        // Preserve the document's own version when it names a known shape.
        var version = string.IsNullOrWhiteSpace(parsed.Version) ? AccessibilityRuleSet.Version : parsed.Version;
        return new AccessibilityRuleSetConfig(version, merged);
    }

    /// <summary>
    /// Applies the configuration to analyzer options: per-rule enablement and
    /// severity mapping, leaving the category toggle to the audit payload.
    /// </summary>
    public static AccessibilityAnalyzerOptions ToOptions(AccessibilityRuleSetConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var overrides = new Dictionary<string, AccessibilityRuleOverride>(StringComparer.Ordinal);
        foreach (var rule in config.Rules)
        {
            if (!rule.Enabled || rule.Severity is { } severity)
            {
                overrides[rule.Key] = new AccessibilityRuleOverride(rule.Enabled, rule.Severity);
            }
        }

        return new AccessibilityAnalyzerOptions { RuleOverrides = overrides };
    }
}
