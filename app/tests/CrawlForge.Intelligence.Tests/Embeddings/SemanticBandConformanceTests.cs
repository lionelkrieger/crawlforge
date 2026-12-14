using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Scoping;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Intelligence;
using CrawlForge.Intelligence.Embeddings;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Embeddings;

/// <summary>
/// Contract conformance and G22 regression for the semantic payload
/// (FS-CRAWL-002 §12.4–§12.6): <c>url_embeddings</c> rows plus the specified
/// similarity bands — cannibalization ≥ 0.88, link opportunities 0.75–0.87
/// (upper edge exclusive of the cannibalization threshold), low-relevance
/// existing links &lt; 0.35. Proves the former single 0.5 threshold no longer
/// widens the opportunity band and that cosine runs through the database
/// provider's vector-similarity capability when a store is composed.
/// </summary>
public sealed class SemanticBandConformanceTests : IClassFixture<IntelligenceSqliteStackFixture>
{
    private readonly IntelligenceSqliteStackFixture _stack;

    // Controlled 4-d vectors: cos(A,B)≈0.990 (cluster), cos(A,C)=0.80 and
    // cos(B,C)≈0.876 (opportunity band), cos(A,E)=0.60 (below the band),
    // cos(*,D)=0 (low relevance).
    private static readonly (string, float[])[] Rules =
    [
        ("aardvark", new float[] { 1, 0, 0, 0 }),
        ("buffalo", new float[] { 0.99f, 0.14f, 0, 0 }),
        ("cheetah", new float[] { 0.8f, 0.6f, 0, 0 }),
        ("dolphin", new float[] { 0, 0, 1, 0 }),
        ("elephant", new float[] { 0.6f, 0.8f, 0, 0 }),
    ];

    public SemanticBandConformanceTests(IntelligenceSqliteStackFixture stack)
    {
        _stack = stack;
    }

    private SemanticLinkingPipeline CreatePipeline(
        FakeEmbeddingProvider provider,
        IVectorSimilarityStore? vectorStore = null,
        SemanticPipelineOptions? options = null) =>
        new(provider, new AngleSharpDomParser(), new ContentScopeResolver(),
            _stack.ContentStore, _stack.BuildPersistence(), options, vectorStore: vectorStore);

    private static string Html(string marker) =>
        "<html><head><title>Page " + marker + "</title></head><body><h1>Heading " + marker +
        "</h1><p>" + marker + " content words here.</p></body></html>";

    private async Task<(long AuditId, Dictionary<string, long> Urls)> SeedAsync()
    {
        var (auditId, _, _) = await _stack.CreateAuditAsync();
        var urls = new Dictionary<string, long>();
        foreach (var (marker, _) in Rules)
        {
            var urlId = await _stack.CreateUrlAsync(auditId, "/" + marker);
            await _stack.StoreBodyAsync(auditId, urlId, Html(marker));
            urls[marker] = urlId;
        }

        return (auditId, urls);
    }

    [Fact]
    public async Task SpecifiedBands_Produce_Clusters_Opportunities_AndLowRelevance()
    {
        var (auditId, urls) = await SeedAsync();
        var pipeline = CreatePipeline(new FakeEmbeddingProvider(rules: Rules));

        var result = await pipeline.RunAsync(auditId, new SemanticAnalysisOptions(0.75, 10));

        // Opportunities live in the specified band [0.75, 0.88).
        Assert.NotEmpty(result.Opportunities);
        Assert.All(result.Opportunities, opportunity => Assert.InRange(opportunity.Similarity, 0.75, 0.88));
        Assert.Contains(result.Opportunities, o =>
            o.SourceUrlId == urls["aardvark"] && o.TargetUrlId == urls["cheetah"]);
        Assert.Contains(result.Opportunities, o =>
            o.SourceUrlId == urls["buffalo"] && o.TargetUrlId == urls["cheetah"]);

        // url_embeddings rows are populated with the model tag and a parseable payload.
        var rows = await _stack.Embeddings.ListAsync(new Contracts.Common.ListQuery(
            Filters: new Dictionary<string, string> { ["AuditId"] = auditId.ToString() }));
        Assert.Equal(Rules.Length, rows.TotalCount);
        Assert.All(rows.Items, row =>
        {
            Assert.Equal("fake:model:4", row.ModelTag);
            var payload = EmbeddingPayload.TryParse(row.EmbeddingPayloadJson);
            Assert.NotNull(payload);
            Assert.Equal(4, payload!.Dimensions);
            Assert.Equal(4, payload.Values.Length);
        });

        // Cannibalization cluster at/above 0.88.
        var clusterMembers = result.Clusters.Where(c => c.UrlId == urls["aardvark"] || c.UrlId == urls["buffalo"]).ToArray();
        Assert.Equal(2, clusterMembers.Length);
        Assert.Equal(clusterMembers[0].ClusterId, clusterMembers[1].ClusterId);
        Assert.All(clusterMembers, member => Assert.True(member.CentroidSimilarity >= 0.88));

        // Low-relevance existing link below 0.35 emits a Notice with its score.
        await _stack.CreateLinkAsync(auditId, urls["aardvark"], urls["dolphin"], "unrelated");
        var withLink = CreatePipeline(new FakeEmbeddingProvider(rules: Rules));
        await withLink.RunAsync(auditId, new SemanticAnalysisOptions(0.75, 10));
        var findings = await _stack.Findings.ListAsync(new Contracts.Common.ListQuery(
            Filters: new Dictionary<string, string>
            {
                ["AuditId"] = auditId.ToString(),
                ["RuleKey"] = FindingRuleKeys.LinkingLowRelevanceLink,
            }));
        var finding = Assert.Single(findings.Items);
        Assert.Equal(FindingSeverity.Notice, finding.Severity);
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.True(evidence.RootElement.GetProperty("similarity").GetDouble() < 0.35);
    }

    [Fact]
    public async Task StaleThreshold05_Does_Not_Widen_TheOpportunityBand()
    {
        var (auditId, urls) = await SeedAsync();
        var pipeline = CreatePipeline(new FakeEmbeddingProvider(rules: Rules));

        // The former controller default was a single 0.5 threshold; the specified
        // band must still apply (G22 regression).
        var result = await pipeline.RunAsync(auditId, new SemanticAnalysisOptions(0.5, 10));

        Assert.DoesNotContain(result.Opportunities, o =>
            (o.SourceUrlId == urls["aardvark"] && o.TargetUrlId == urls["elephant"]) ||
            (o.SourceUrlId == urls["elephant"] && o.TargetUrlId == urls["aardvark"]));
        Assert.All(result.Opportunities, opportunity => Assert.InRange(opportunity.Similarity, 0.75, 0.88));
        Assert.Contains(result.Opportunities, o =>
            o.SourceUrlId == urls["aardvark"] && o.TargetUrlId == urls["cheetah"]);
    }

    [Fact]
    public async Task DatabaseVectorStore_ExecutesCosineThroughTheProviderCapability()
    {
        var (auditId, urls) = await SeedAsync();
        var store = new DbVectorSimilarityStore(_stack.Provider);
        var pipeline = CreatePipeline(new FakeEmbeddingProvider(rules: Rules), vectorStore: store);

        var result = await pipeline.RunAsync(auditId, new SemanticAnalysisOptions(0.75, 10));

        // Same bands as the in-memory path.
        Assert.All(result.Opportunities, opportunity => Assert.InRange(opportunity.Similarity, 0.75, 0.88));
        Assert.Contains(result.Opportunities, o =>
            o.SourceUrlId == urls["aardvark"] && o.TargetUrlId == urls["cheetah"]);
        var clusterMembers = result.Clusters.Where(c => c.UrlId == urls["aardvark"] || c.UrlId == urls["buffalo"]).ToArray();
        Assert.Equal(2, clusterMembers.Length);

        // The store reads the specified window from url_embeddings via vec_cosine.
        var pairs = await store.LoadPairsAsync(auditId, 0.75, 1.0 + 1e-9);
        Assert.NotEmpty(pairs);
        Assert.All(pairs, pair => Assert.InRange(pair.Similarity, 0.75, 1.0));
        var ac = Assert.Single(pairs, p =>
            (p.SourceUrlId == Math.Min(urls["aardvark"], urls["cheetah"]) &&
             p.TargetUrlId == Math.Max(urls["aardvark"], urls["cheetah"])));
        Assert.InRange(ac.Similarity, 0.79, 0.81);

        // Out-of-window pairs are not returned (bounded query, not a full cross join).
        var below = await store.LoadPairsAsync(auditId, 0.75, 0.88);
        Assert.DoesNotContain(below, p => p.Similarity >= 0.88);

        // Edge scoring is pair-specific and provider-executed.
        var edgeScores = await store.LoadEdgeSimilaritiesAsync(
            auditId, [(urls["aardvark"], urls["dolphin"])]);
        Assert.True(edgeScores.TryGetValue((urls["aardvark"], urls["dolphin"]), out var score));
        Assert.True(score < 0.35);
    }

    [Fact]
    public async Task VectorStoreFailure_IsIsolatedAndNeverFailsTheAudit()
    {
        var (auditId, urls) = await SeedAsync();
        var pipeline = CreatePipeline(
            new FakeEmbeddingProvider(rules: Rules),
            vectorStore: new ThrowingVectorStore());

        var result = await pipeline.RunAsync(auditId, new SemanticAnalysisOptions(0.75, 10));

        // The in-memory fallback keeps producing the specified bands.
        Assert.Contains(result.Opportunities, o =>
            o.SourceUrlId == urls["aardvark"] && o.TargetUrlId == urls["cheetah"]);
        Assert.All(result.Opportunities, opportunity => Assert.InRange(opportunity.Similarity, 0.75, 0.88));

        var findings = await _stack.Findings.ListAsync(new Contracts.Common.ListQuery(
            Filters: new Dictionary<string, string>
            {
                ["AuditId"] = auditId.ToString(),
                ["RuleKey"] = "intelligence.embedding-failures",
            }));
        var diagnostic = Assert.Single(findings.Items);
        Assert.Contains("vector-store", diagnostic.EvidenceJson, StringComparison.Ordinal);
    }

    private sealed class ThrowingVectorStore : IVectorSimilarityStore
    {
        public Task<IReadOnlyList<VectorSimilarityPair>> LoadPairsAsync(
            long auditId, double minSimilarity, double maxSimilarityExclusive, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vector store unavailable");

        public Task<IReadOnlyDictionary<(long Source, long Target), double>> LoadEdgeSimilaritiesAsync(
            long auditId, IReadOnlyCollection<(long Source, long Target)> edges, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vector store unavailable");
    }
}
