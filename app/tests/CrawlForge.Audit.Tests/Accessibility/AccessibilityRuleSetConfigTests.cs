using System.Text.Json;
using CrawlForge.Audit.Accessibility;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Accessibility;

/// <summary>
/// Accessibility rule-set configuration/versioning DTO (CAP-D1-X01;
/// FS-CRAWL-001 §7.10: rules individually enable-able and severity-mappable;
/// the rule set ships bundled and versioned). Proves the camelCase document
/// round-trips, forward-compatible merge, and application to analyzer options.
/// </summary>
public sealed class AccessibilityRuleSetConfigTests
{
    [Fact]
    public void Baseline_MirrorsTheBundledRuleSet()
    {
        var baseline = AccessibilityRuleSetConfigSerializer.Baseline();

        Assert.Equal(AccessibilityRuleSet.Version, baseline.Version);
        Assert.Equal(AccessibilityRuleSet.Rules.Count, baseline.Rules.Count);
        Assert.All(baseline.Rules, rule =>
        {
            Assert.True(rule.Enabled);
            Assert.Null(rule.Severity); // null keeps the bundled default
            var descriptor = AccessibilityRuleSet.Find(rule.Key);
            Assert.NotNull(descriptor);
            Assert.Equal(descriptor!.Family, rule.Family);
            Assert.Equal(descriptor.RequiresRendering, rule.RequiresRendering);
            Assert.Equal(descriptor.MachineDetectable, rule.MachineDetectable);
        });
    }

    [Fact]
    public void RoundTrip_PreservesVersionAndEveryRule()
    {
        var config = AccessibilityRuleSetConfigSerializer.Baseline();
        var json = AccessibilityRuleSetConfigSerializer.Serialize(config);
        var parsed = AccessibilityRuleSetConfigSerializer.Deserialize(json);

        Assert.Equal(config.Version, parsed.Version);
        Assert.Equal(config.Rules.Count, parsed.Rules.Count);
        Assert.Equal(
            config.Rules.Select(rule => rule.Key),
            parsed.Rules.Select(rule => rule.Key));
        // camelCase wire document: the keys the UI-04 tab reads.
        using var document = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        Assert.Equal(AccessibilityRuleSet.Version, document.RootElement.GetProperty("version").GetString());
        Assert.Equal("accessibility.image-alt", document.RootElement.GetProperty("rules")[0].GetProperty("key").GetString());
        Assert.Equal("images", document.RootElement.GetProperty("rules")[0].GetProperty("family").GetString());
    }

    [Fact]
    public void Deserialize_MissingMalformedOrEmpty_FallsBackToBaseline()
    {
        var baseline = AccessibilityRuleSetConfigSerializer.Baseline();
        foreach (var json in new string?[] { null, "", "   ", "not-json", "{}", "{\"rules\":[]}" })
        {
            var parsed = AccessibilityRuleSetConfigSerializer.Deserialize(json);
            Assert.Equal(baseline.Version, parsed.Version);
            Assert.Equal(baseline.Rules.Count, parsed.Rules.Count);
        }
    }

    [Fact]
    public void Deserialize_PartialDocument_MergesOntoTheBaseline()
    {
        const string json = """
            {
              "version": "1.1.0",
              "rules": [
                { "key": "accessibility.image-alt", "enabled": false, "severity": "notice" },
                { "key": "accessibility.color-contrast", "enabled": true, "severity": "error" },
                { "key": "accessibility.not-a-rule", "enabled": false }
              ]
            }
            """;

        var parsed = AccessibilityRuleSetConfigSerializer.Deserialize(json);

        Assert.Equal("1.1.0", parsed.Version);
        // Unknown keys are dropped; missing rules keep the baseline.
        Assert.Equal(AccessibilityRuleSet.Rules.Count, parsed.Rules.Count);
        Assert.Null(parsed.Rules.FirstOrDefault(rule => rule.Key == "accessibility.not-a-rule"));

        var imageAlt = parsed.Rules.Single(rule => rule.Key == AccessibilityRuleKeys.ImageAlt);
        Assert.False(imageAlt.Enabled);
        Assert.Equal(FindingSeverity.Notice, imageAlt.Severity);

        var contrast = parsed.Rules.Single(rule => rule.Key == AccessibilityRuleKeys.ColorContrast);
        Assert.True(contrast.Enabled);
        Assert.Equal(FindingSeverity.Error, contrast.Severity);

        // A rule absent from the document keeps the bundled default.
        var formLabel = parsed.Rules.Single(rule => rule.Key == AccessibilityRuleKeys.FormLabel);
        Assert.True(formLabel.Enabled);
        Assert.Null(formLabel.Severity);
    }

    [Fact]
    public void ToOptions_AppliesEnablementAndSeverityMapping()
    {
        var config = AccessibilityRuleSetConfigSerializer.Baseline() with
        {
            Rules = AccessibilityRuleSetConfigSerializer.Baseline().Rules
                .Select(rule => rule.Key == AccessibilityRuleKeys.ImageAlt
                    ? rule with { Enabled = false }
                    : rule.Key == AccessibilityRuleKeys.ColorContrast
                        ? rule with { Severity = FindingSeverity.Error }
                        : rule)
                .ToArray()
        };

        var options = AccessibilityRuleSetConfigSerializer.ToOptions(config);

        Assert.False(options.IsRuleEnabled(AccessibilityRuleKeys.ImageAlt));
        Assert.True(options.IsRuleEnabled(AccessibilityRuleKeys.FormLabel));
        Assert.Equal(
            FindingSeverity.Error,
            options.ResolveSeverity(AccessibilityRuleSet.Find(AccessibilityRuleKeys.ColorContrast)!));
        // Unmapped rule keeps the bundled default.
        Assert.Equal(
            AccessibilityRuleSet.Find(AccessibilityRuleKeys.FormLabel)!.DefaultSeverity,
            options.ResolveSeverity(AccessibilityRuleSet.Find(AccessibilityRuleKeys.FormLabel)!));
    }

    [Fact]
    public void FromRuleSetConfig_CombinesRuleConfigWithTheCategoryToggle()
    {
        const string configJson = """
            { "version": "1.1.0", "rules": [ { "key": "accessibility.image-alt", "enabled": false } ] }
            """;

        var enabled = AccessibilityAnalyzerOptions.FromRuleSetConfig(configJson, "{\"accessibility\":true}");
        Assert.True(enabled.Enabled);
        Assert.False(enabled.IsRuleEnabled(AccessibilityRuleKeys.ImageAlt));

        var categoryOff = AccessibilityAnalyzerOptions.FromRuleSetConfig(configJson, "{\"accessibility\":false}");
        Assert.False(categoryOff.Enabled);
        Assert.False(categoryOff.IsRuleEnabled(AccessibilityRuleKeys.FormLabel));

        // Absent configuration keeps the baseline defaults.
        var baseline = AccessibilityAnalyzerOptions.FromRuleSetConfig(null);
        Assert.True(baseline.Enabled);
        Assert.True(baseline.IsRuleEnabled(AccessibilityRuleKeys.ImageAlt));
    }

    [Fact]
    public void Evidence_CarriesTheRuleSetVersionAndAssessmentKind()
    {
        var descriptor = AccessibilityRuleSet.Find(AccessibilityRuleKeys.LinkGenericText)!;
        Assert.False(descriptor.MachineDetectable);
        Assert.False(string.IsNullOrWhiteSpace(descriptor.HumanAssessment));

        var machineDescriptor = AccessibilityRuleSet.Find(AccessibilityRuleKeys.ImageAlt)!;
        Assert.True(machineDescriptor.MachineDetectable);
        Assert.Null(machineDescriptor.HumanAssessment);
    }
}
