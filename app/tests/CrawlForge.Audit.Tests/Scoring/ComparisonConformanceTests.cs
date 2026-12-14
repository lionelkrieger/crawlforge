using System.Text.Json;
using System.Text.Json.Serialization;
using CrawlForge.Audit.Scoring;
using CrawlForge.Audit.Tests.Scoring.Support;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Scoring;

/// <summary>
/// Audit-comparison wire-conformance suite (FS-CRAWL-001 §8.2; contract_tests
/// payload "audit comparison payload"). Feeds the REAL comparison engine
/// output (<see cref="AuditComparisonReader"/> + <see cref="AuditChangeDetectionReader"/>)
/// through a wire projection that mirrors the locked contracts
/// (<c>AuditCompareResponse</c>/<c>Finding</c>/<c>MetricDelta</c> in
/// <c>contracts/api/audits.ts</c>, produced by Api's <c>AuditCompareResponse</c>)
/// and asserts the exact camelCase JSON field names and value mapping. The
/// canonical producer is the Api controller; this test locks the shape the
/// engine must supply so the two layers cannot drift.
/// </summary>
public class ComparisonConformanceTests
{
    private static readonly JsonSerializerOptions WireOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Locked wire finding shape (<c>FindingWire</c>).</summary>
    private sealed record FindingWire(string Id, string RuleKey, string Severity, string Category, string? UrlId, string Message);

    /// <summary>Locked wire metric-delta shape (<c>MetricDeltaWire</c>).</summary>
    private sealed record MetricDeltaWire(string Metric, double Before, double After, double Delta);

    /// <summary>Locked compare response shape (<c>AuditCompareResponse</c>).</summary>
    private sealed record AuditCompareResponseWire(
        IReadOnlyList<FindingWire> NewFindings,
        IReadOnlyList<FindingWire> ResolvedFindings,
        IReadOnlyList<MetricDeltaWire> MetricDeltas);

    [Fact]
    public async Task ComparisonPayload_UsesLockedWireFieldNames()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId; // seeded with /one
        var targetAudit = await stack.AddAuditAsync();
        var urls = await new Data.Repositories.SqlRepository<Contracts.Entities.UrlRecordDto>(stack.Provider)
            .ListAsync(new Contracts.Common.ListQuery(0, 100));
        var baseUrl = urls.Items.Single(u => u.AuditId == baseAudit && u.CanonicalUrl.EndsWith("/one", StringComparison.Ordinal)).Id;
        var targetUrl = (await stack.AddUrlAsync(targetAudit, "https://example.test/one")).Id;
        await stack.AddFindingAsync(baseAudit, "rule.resolved", AuditCategory.Content, FindingSeverity.Error, baseUrl);
        await stack.AddFindingAsync(targetAudit, "rule.new", AuditCategory.Linking, FindingSeverity.Notice, targetUrl);

        var comparison = await new AuditComparisonReader(stack.Provider).CompareAsync(baseAudit, targetAudit);
        var detection = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        var wire = new AuditCompareResponseWire(
            comparison.NewFindings.Select(f => new FindingWire(
                f.UrlId?.ToString() ?? string.Empty,
                f.RuleKey,
                ApiSeverity(f.Severity),
                ApiCategory(f.Category),
                f.UrlId?.ToString(),
                f.RuleKey.Replace('.', ' ').Replace('-', ' '))).ToArray(),
            comparison.ResolvedFindings.Select(f => new FindingWire(
                f.UrlId?.ToString() ?? string.Empty,
                f.RuleKey,
                ApiSeverity(f.Severity),
                ApiCategory(f.Category),
                f.UrlId?.ToString(),
                f.RuleKey.Replace('.', ' ').Replace('-', ' '))).ToArray(),
            comparison.MetricDeltas.Select(d => new MetricDeltaWire(d.MetricKey, d.BaseValue ?? 0, d.TargetValue ?? 0, d.Delta ?? 0)).ToArray());

        using var node = JsonDocument.Parse(JsonSerializer.Serialize(wire, WireOptions));
        var root = node.RootElement;
        Assert.True(root.TryGetProperty("newFindings", out var newFindings));
        Assert.True(root.TryGetProperty("resolvedFindings", out var resolvedFindings));
        Assert.True(root.TryGetProperty("metricDeltas", out var metricDeltas));
        Assert.Equal(JsonValueKind.Array, metricDeltas.ValueKind);
        Assert.Equal("rule.new", newFindings[0].GetProperty("ruleKey").GetString());
        Assert.Equal("notice", newFindings[0].GetProperty("severity").GetString());
        Assert.Equal("linking", newFindings[0].GetProperty("category").GetString());
        Assert.Equal("rule.resolved", resolvedFindings[0].GetProperty("ruleKey").GetString());
        Assert.Equal(JsonValueKind.Array, newFindings.ValueKind);
        Assert.Equal(3, root.EnumerateObject().Count());
        // The change-detection engine supplies the derived fields the UI needs.
        Assert.NotEmpty(detection.Issues.NewFindings);
        Assert.NotEmpty(detection.Issues.ResolvedFindings);
        Assert.NotNull(detection.Health);
    }

    [Fact]
    public async Task ComparisonPayload_MetricDelta_MapsBaseAndTargetToBeforeAndAfter()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId;
        var targetAudit = await stack.AddAuditAsync();
        await new Data.Repositories.SqlRepository<Contracts.Entities.MetricSummaryDto>(stack.Provider)
            .CreateAsync(new Contracts.Entities.MetricSummaryDto(0, baseAudit, "scoring.findings.total", "{}", 2));
        await new Data.Repositories.SqlRepository<Contracts.Entities.MetricSummaryDto>(stack.Provider)
            .CreateAsync(new Contracts.Entities.MetricSummaryDto(0, targetAudit, "scoring.findings.total", "{}", 5));

        var comparison = await new AuditComparisonReader(stack.Provider).CompareAsync(baseAudit, targetAudit);
        var delta = Assert.Single(comparison.MetricDeltas);
        Assert.Equal("scoring.findings.total", delta.MetricKey);
        Assert.Equal(2, delta.BaseValue);
        Assert.Equal(5, delta.TargetValue);
        Assert.Equal(3, delta.Delta);

        var wire = new MetricDeltaWire(delta.MetricKey, delta.BaseValue ?? 0, delta.TargetValue ?? 0, delta.Delta ?? 0);
        using var node = JsonDocument.Parse(JsonSerializer.Serialize(wire, WireOptions));
        var root = node.RootElement;
        Assert.Equal("scoring.findings.total", root.GetProperty("metric").GetString());
        Assert.Equal(2, root.GetProperty("before").GetDouble());
        Assert.Equal(5, root.GetProperty("after").GetDouble());
        Assert.Equal(3, root.GetProperty("delta").GetDouble());
        Assert.Equal(4, root.EnumerateObject().Count());
    }

    private static string ApiSeverity(FindingSeverity severity) => severity.ToString().ToLowerInvariant();

    private static string ApiCategory(AuditCategory category) => category.ToString().ToLowerInvariant();
}
