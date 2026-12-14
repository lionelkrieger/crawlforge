using System.Text.Json;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Intelligence;
using CrawlForge.Intelligence.Geo;
using CrawlForge.Intelligence.Tests.Geo.Support;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Geo;

/// <summary>
/// Cross-layer conformance for the GEO surface (FS-CRAWL-002 §13): the engine
/// records that the phase-05 REST/MCP and frontend contracts mirror must keep
/// their locked members, enum values and asset identities. Values are produced
/// by the real analyzer/catalogue where possible, never hand-waved.
/// </summary>
public sealed class GeoConformanceTests
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    private static string[] JsonMembers<T>(T value) =>
        JsonSerializer.SerializeToElement(value, Wire).EnumerateObject().Select(p => p.Name).ToArray();

    private static GeoReadinessAnalyzer CreateAnalyzer() =>
        new(new FakeProvider(), new FakeContentStore(), new TestDomParser());

    [Fact]
    public void LlmsTxtValidation_WireMembersAreLocked()
    {
        var validation = CreateAnalyzer().ValidateLlmsTxt(
            "# Site\n\n> Summary\n\n## Docs\n\n- [Relative](/docs/a)\n",
            baseUrl: null);

        Assert.Equal(["host", "isPresent", "isWellFormed", "brokenLinks", "issues"], JsonMembers(validation));
        Assert.True(validation.IsPresent);
        Assert.True(validation.IsWellFormed);
        Assert.Contains("/docs/a", validation.BrokenLinks, StringComparer.Ordinal);
    }

    [Fact]
    public void ReadinessResult_WireMembersAreLocked()
    {
        var result = new GeoReadinessResult(42.5, [], []);

        Assert.Equal(["readinessScore", "hostResults", "findings"], JsonMembers(result));
        Assert.Equal(42.5, result.ReadinessScore);
    }

    [Fact]
    public void GenerationContracts_WireMembersAreLocked()
    {
        Assert.Equal(["auditId", "outputDirectory", "includeFullVersion"], JsonMembers(new LlmsGenerationRequest(1, ".")));
        Assert.Equal(["writtenFilePaths"], JsonMembers(new LlmsGenerationResult([])));
    }

    [Fact]
    public void GovernanceMatrixRow_WireMembersAreLocked()
    {
        var row = new GovernanceMatrixRowDto(1, 2, "GPTBot", "/private", AiAgentPurpose.Training, GovernanceVerdict.Deny, "{}");

        Assert.Equal(["id", "auditId", "agentName", "scopeValue", "purpose", "verdict", "evidenceJson"], JsonMembers(row));
    }

    [Fact]
    public void GovernanceEnums_AreFrozenForTheWireVocabulary()
    {
        // CR-032/D-041 appended Unreachable=3; existing values stay frozen.
        Assert.Equal(["Unspecified", "Allow", "Deny", "Unreachable"], Enum.GetNames<GovernanceVerdict>());
        Assert.Equal([0, 1, 2, 3], Enum.GetValues<GovernanceVerdict>().Select(v => (int)v).ToArray());
        Assert.Equal(["Search", "Rag", "Training"], Enum.GetNames<AiAgentPurpose>());
        Assert.Equal([0, 1, 2], Enum.GetValues<AiAgentPurpose>().Select(v => (int)v).ToArray());
    }

    [Fact]
    public void BundledAgentCatalogue_ContainsEveryMandatedAgent()
    {
        var catalogue = AiAgentProfileCatalogue.Load(GeoRealStack.AgentProfileAssetPath);

        // FS-CRAWL-002 §13.2 table: the nine mandated agent tokens.
        string[] mandated =
        [
            "Googlebot", "Bingbot", "OAI-SearchBot", "PerplexityBot",
            "GPTBot", "ClaudeBot", "Google-Extended", "CCBot", "Applebot-Extended"
        ];
        var tokens = catalogue.Profiles.Select(p => p.AgentToken).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(mandated, agent => Assert.Contains(agent, tokens));

        var byToken = catalogue.Profiles.ToDictionary(p => p.AgentToken, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(AiAgentPurpose.Search, byToken["Googlebot"].Purpose);
        Assert.Equal(AiAgentPurpose.Search, byToken["Bingbot"].Purpose);
        Assert.Equal(AiAgentPurpose.Rag, byToken["OAI-SearchBot"].Purpose);
        Assert.Equal(AiAgentPurpose.Rag, byToken["PerplexityBot"].Purpose);
        foreach (var training in new[] { "GPTBot", "ClaudeBot", "Google-Extended", "CCBot", "Applebot-Extended" })
        {
            Assert.Equal(AiAgentPurpose.Training, byToken[training].Purpose);
        }
    }

    [Fact]
    public void LlmsTxtParser_ProducesTheDocumentShapeTheValidatorConsumes()
    {
        var document = LlmsTxtParser.Parse(
            "# Site\n\n> Summary\n\n## Docs\n\n- [A](https://example.test/a)\n- [B](/b)\n",
            "https://example.test/llms.txt");

        Assert.Equal("Site", document.Title);
        Assert.Equal("Summary", document.Summary);
        Assert.Equal(2, document.Links.Count);
        Assert.Equal(["Site", "Docs"], document.Sections.Select(s => s.Heading).ToArray());
        Assert.All(document.Links, link => Assert.NotNull(link.ResolvedUrl));
    }

    /// <summary>Minimal provider double for pure-function tests (never opened).</summary>
    private sealed class FakeProvider : Contracts.Persistence.IDbProvider
    {
        public Contracts.Enums.DatabaseProviderKind Kind => Contracts.Enums.DatabaseProviderKind.Sqlite;

        public string Dialect => "fake";

        public Task<System.Data.Common.DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Pure validation must not touch the database.");

        public Task<Contracts.Persistence.DbConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Pure validation must not touch the database.");
    }

    /// <summary>Minimal content-store double for pure-function tests (never opened).</summary>
    private sealed class FakeContentStore : Contracts.Persistence.IContentStore
    {
        public Task<Contracts.Entities.ContentArtifactDto> PutAsync(long auditId, long urlId, Contracts.Enums.ContentArtifactKind kind, Stream content, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Pure validation must not touch the content store.");

        public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Pure validation must not touch the content store.");

        public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Pure validation must not touch the content store.");
    }
}
