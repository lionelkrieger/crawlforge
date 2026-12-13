using System.Text.Json;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Intelligence;
using CrawlForge.Crawler.Politeness;
using CrawlForge.Intelligence.Geo;
using CrawlForge.Intelligence.Tests.Geo.Support;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Geo;

/// <summary>
/// Contract conformance: real persisted unreachable robots state (url_records
/// with 429/5xx/network outcomes, exactly as <see cref="AiBotGovernanceMatrix"/>
/// reads them) -> real matrix. When a host's robots.txt is unreachable the
/// matrix must report the first-class <see cref="GovernanceVerdict.Unreachable"/>
/// verdict for every agent, scope and purpose, stating status/error and time,
/// and must never predict per-bot allow/deny from an empty document
/// (FS-CRAWL-001 §4.4.1, FS-CRAWL-002 §13.2, CR-032/D-041). The fetched and
/// absent (4xx except 429) paths keep their normal rule-based verdicts.
/// </summary>
public sealed class GovernanceUnreachableVerdictConformanceTests
{
    private const string Host = "example.test";
    private const string RobotsUrl = "https://example.test/robots.txt";
    private const string AuditTimestampPrefix = "2026-01-01T00:00:00";

    private static AiBotGovernanceMatrix CreateMatrix(GeoRealStack stack) =>
        new(stack.Provider, stack.ContentStore, new RobotsTxtParser(),
            AiAgentProfileCatalogue.Load(GeoRealStack.AgentProfileAssetPath), new TestDomParser());

    [Theory]
    [InlineData(503, CrawlStatusClass.ServerError, null)]
    [InlineData(500, CrawlStatusClass.ServerError, null)]
    [InlineData(429, CrawlStatusClass.ClientError, null)]
    [InlineData(null, CrawlStatusClass.FetchError, "NameResolutionError")]
    public async Task UnreachableRobots_ReportsUnreachableForEveryAgentScopeAndPurpose(
        int? statusCode, CrawlStatusClass statusClass, string? blockReason)
    {
        await using var stack = await GeoRealStack.CreateAsync();
        await stack.AddRobotsUrlAsync(RobotsUrl, statusCode, statusClass, blockReason);
        await stack.AddUrlAsync("https://example.test/private/secret");
        await stack.AddUrlAsync("https://example.test/public/page");
        var matrix = CreateMatrix(stack);

        var rows = await matrix.EvaluateAsync(stack.AuditId);

        Assert.NotEmpty(rows);
        // No per-bot prediction from an empty document: EVERY row is unreachable.
        Assert.All(rows, r => Assert.Equal(GovernanceVerdict.Unreachable, r.Verdict));

        // Both scope kinds are covered, for all three purposes.
        foreach (var scopeKind in new[] { "prefix", "url" })
        {
            var scoped = rows.Where(r => ScopeKind(r) == scopeKind).ToArray();
            Assert.NotEmpty(scoped);
            Assert.Equal(
                new[] { AiAgentPurpose.Rag, AiAgentPurpose.Search, AiAgentPurpose.Training }.OrderBy(p => p),
                scoped.Select(r => r.Purpose).Distinct().OrderBy(p => p));
        }

        // Status/error and the observed time ride in every row's evidence.
        foreach (var row in rows)
        {
            using var evidence = JsonDocument.Parse(row.EvidenceJson);
            var root = evidence.RootElement;
            Assert.True(root.GetProperty("unreachable").GetBoolean());
            Assert.Equal(Host, root.GetProperty("host").GetString());
            if (statusCode is null)
            {
                Assert.Equal(JsonValueKind.Null, root.GetProperty("statusCode").ValueKind);
                Assert.Equal(blockReason, root.GetProperty("error").GetString());
            }
            else
            {
                Assert.Equal(statusCode, root.GetProperty("statusCode").GetInt32());
            }

            var observedAt = root.GetProperty("observedAt").GetString();
            Assert.NotNull(observedAt);
            Assert.StartsWith(AuditTimestampPrefix, observedAt);
        }
    }

    [Fact]
    public async Task UnreachableRobots_IsNotInferredFromPlain4xx_AndNoDocumentIsParsed()
    {
        await using var stack = await GeoRealStack.CreateAsync();
        // 404 robots.txt: "no robots.txt" (no restrictions), cached normally.
        await stack.AddUrlAsync(RobotsUrl, statusCode: 404, isIndexable: false, contentType: "text/plain");
        await stack.AddUrlAsync("https://example.test/private/secret");
        var matrix = CreateMatrix(stack);

        var rows = await matrix.EvaluateAsync(stack.AuditId);

        Assert.DoesNotContain(rows, r => r.Verdict == GovernanceVerdict.Unreachable);
        Assert.All(rows, r => Assert.Equal(GovernanceVerdict.Unspecified, r.Verdict));
    }

    [Fact]
    public async Task FetchedRobots_KeepsRuleBasedVerdicts_NoUnreachableRows()
    {
        await using var stack = await GeoRealStack.CreateAsync();
        var robots = await stack.AddRobotsUrlAsync(RobotsUrl, 200, CrawlStatusClass.Success);
        await stack.StoreBodyAsync(robots.Id, "User-agent: *\nDisallow: /private/\n", kind: ContentArtifactKind.RobotsTxt);
        await stack.AddUrlAsync("https://example.test/private/secret");
        var matrix = CreateMatrix(stack);

        var rows = await matrix.EvaluateAsync(stack.AuditId);

        Assert.DoesNotContain(rows, r => r.Verdict == GovernanceVerdict.Unreachable);
        var privateRows = rows.Where(r => r.ScopeValue == $"{Host}/private/").ToArray();
        Assert.NotEmpty(privateRows);
        Assert.All(privateRows, r => Assert.Equal(GovernanceVerdict.Deny, r.Verdict));
        var rootRows = rows.Where(r => r.ScopeValue == $"{Host}/").ToArray();
        Assert.NotEmpty(rootRows);
        Assert.All(rootRows, r => Assert.Equal(GovernanceVerdict.Unspecified, r.Verdict));
    }

    [Fact]
    public async Task UnreachableRobots_ReportsNoGovernanceConflictFindings()
    {
        await using var stack = await GeoRealStack.CreateAsync();
        await stack.AddRobotsUrlAsync(RobotsUrl, 503, CrawlStatusClass.ServerError);
        var page = await stack.AddUrlAsync("https://example.test/public/page");
        await stack.AddElementAsync(page.Id, "header_directives", "{\"xRobotsTag\":\"noai\"}");
        var matrix = CreateMatrix(stack);

        var (rows, findings) = await matrix.EvaluateWithFindingsAsync(stack.AuditId);

        Assert.All(rows, r => Assert.Equal(GovernanceVerdict.Unreachable, r.Verdict));
        Assert.Empty(findings); // no allow/deny prediction -> no contradiction to report
    }

    private static string? ScopeKind(GovernanceMatrixRowDto row)
    {
        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        return evidence.RootElement.GetProperty("scopeKind").GetString();
    }
}
