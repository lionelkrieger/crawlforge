using System.Text.Json;
using CrawlForge.Audit.ContentQuality;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Scoping;
using CrawlForge.Audit.Tests.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Data.ContentStore;
using CrawlForge.Data.Repositories;
using Xunit;

namespace CrawlForge.Audit.Tests.Scoping;

/// <summary>
/// Contract conformance for FS-CRAWL-002 §4 (G24): the Scoped Visible Text Tree
/// drives word count and near-duplicate detection, an unconfigured audit
/// reproduces the baseline exactly, and selector validation is enforced — an
/// invalid scope is rejected with descriptive errors and falls back to the
/// baseline instead of silently stripping content.
/// </summary>
public sealed class ScopingEnforcementConformanceTests : IClassFixture<AuditSqliteStackFixture>
{
    private readonly AuditSqliteStackFixture _stack;

    public ScopingEnforcementConformanceTests(AuditSqliteStackFixture stack)
    {
        _stack = stack;
    }

    private static DomDocument Parse(string html) =>
        new AngleSharpDomParser().Parse(html, "https://example.test/page");

    [Fact]
    public void UnconfiguredBaseline_IsIdenticalToFullVisibleText()
    {
        var document = Parse(PipelineTestContext.SampleHtml);
        var resolver = new ContentScopeResolver();

        var baseline = resolver.Resolve(document, null);
        var emptyScope = resolver.Resolve(document, new ContentScopeDefinition([], []));

        Assert.Equal(baseline.Text, emptyScope.Text);
        Assert.Equal(baseline.WordCount, emptyScope.WordCount);
        Assert.Contains("Nav one", baseline.Text, StringComparison.Ordinal);
        Assert.Contains("Footer boilerplate", baseline.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ScopedTree_DrivesWordCount_WithBaselineParity()
    {
        var document = Parse(PipelineTestContext.SampleHtml);
        var resolver = new ContentScopeResolver();
        var scope = new ContentScopeDefinition(["main"], ["nav", "footer"]);

        var scoped = resolver.ResolveDetailed(document, scope);
        Assert.True(scoped.IsValid);
        Assert.Null(scoped.ValidationErrors);
        Assert.Contains("Alpha beta gamma", scoped.VisibleText.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Nav one", scoped.VisibleText.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Footer boilerplate", scoped.VisibleText.Text, StringComparison.Ordinal);
        Assert.True(scoped.ScopedWordCount < scoped.FullWordCount);

        var analyzer = new ContentQualityAnalyzer(scopeResolver: resolver);
        var scopedReport = await analyzer.AnalyzePageAsync(PipelineTestContext.Create(
            document: document,
            config: PipelineTestContext.NewConfig(scope: scope)));
        var baselineReport = await analyzer.AnalyzePageAsync(PipelineTestContext.Create(document: document));

        // Scoped run carries the scoped word-count metric; baseline run does not.
        Assert.Contains(scopedReport.Metrics, m => m.MetricKey == MetricKeys.ScopedWordCount && Math.Abs(m.Value - scoped.ScopedWordCount) < 0.0001);
        Assert.DoesNotContain(baselineReport.Metrics, m => m.MetricKey == MetricKeys.ScopedWordCount);

        var scopedMetrics = Assert.Single(scopedReport.Findings, f => f.RuleKey == ContentQualityRuleKeys.Metrics);
        using var evidence = JsonDocument.Parse(scopedMetrics.EvidenceJson);
        Assert.True(evidence.RootElement.GetProperty("scoped").GetBoolean());
    }

    [Fact]
    public async Task ScopedTree_DrivesNearDuplicateDetection()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cf-wp-12-06-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var contentStore = new CompressedContentStore(directory, _stack.Provider);
        var artifacts = new SqlRepository<ContentArtifactDto>(_stack.Provider);
        var (auditId, _, _) = await _stack.CreateAuditAsync();
        var scope = new ContentScopeDefinition(["main"], ["nav", "footer"]);

        const string main = "alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu";
        var first = await _stack.CreateUrlAsync(auditId, "/first");
        var second = await _stack.CreateUrlAsync(auditId, "/second");
        await StoreAsync(contentStore, auditId, first, $"<html><body><nav>Navigation one</nav><main><p>{main}</p></main><footer>Footer one</footer></body></html>");
        await StoreAsync(contentStore, auditId, second, $"<html><body><nav>Navigation two</nav><main><p>{main}</p></main><footer>Footer two</footer></body></html>");

        var detector = new ShingleNearDuplicateDetector(artifacts, contentStore, new AngleSharpDomParser(), new ContentScopeResolver());

        // Scoped text is identical → near-duplicate at 1.0; the full baseline
        // (navigation/footer differ) stays below the strict threshold.
        var scopedPairs = await detector.FindNearDuplicatesAsync(auditId, 0.99, scope);
        var baselinePairs = await detector.FindNearDuplicatesAsync(auditId, 0.99, null);

        var pair = Assert.Single(scopedPairs);
        Assert.Equal(1.0, pair.Similarity, precision: 6);
        Assert.Empty(baselinePairs);
    }

    [Fact]
    public void InvalidScope_IsRejected_WithDescriptiveErrors_AndBaselineFallback()
    {
        var document = Parse(PipelineTestContext.SampleHtml);
        var resolver = new ContentScopeResolver();
        var baseline = resolver.Resolve(document, null);
        var invalid = new ContentScopeDefinition(["main >> invalid >>>"], ["nav"]);

        var resolution = resolver.ResolveDetailed(document, invalid);

        Assert.False(resolution.IsValid);
        Assert.NotNull(resolution.ValidationErrors);
        Assert.Contains(resolution.ValidationErrors!, error => error.Contains("include[0]", StringComparison.Ordinal));
        Assert.Equal(baseline.Text, resolution.VisibleText.Text);
        Assert.Equal(resolution.FullWordCount, resolution.ScopedWordCount);
        Assert.Contains(resolution.VisibleText.Diagnostics, d => d.Contains("scope-invalid", StringComparison.Ordinal));

        var preview = new ScopePreviewService(resolver).Preview(document, invalid);
        Assert.False(preview.IsValid);
        Assert.NotNull(preview.ValidationErrors);
        Assert.Contains(preview.ValidationErrors!, error => error.Contains("include[0]", StringComparison.Ordinal));
        Assert.Equal(preview.FullWordCount, preview.ScopedWordCount);
    }

    [Fact]
    public async Task ProfileStore_EnforcesValidationAtConfigurationTime()
    {
        var (auditId, projectId, _) = await _stack.CreateAuditAsync();
        Assert.NotEqual(0, auditId);
        var store = new ContentScopeProfileStore(_stack.Profiles, _stack.Profiles);

        var exception = await Assert.ThrowsAsync<ContentScopeValidationException>(() =>
            store.CreateAsync(projectId, "invalid", new ContentScopeDefinition(["main >> invalid >>>"], [])));

        Assert.Contains(exception.EntryErrors, error => error.Contains("include[0]", StringComparison.Ordinal));
        Assert.Empty(await store.ListByProjectAsync(projectId));
    }

    private static async Task StoreAsync(
        CompressedContentStore contentStore,
        long auditId,
        long urlId,
        string html)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html));
        await contentStore.PutAsync(auditId, urlId, ContentArtifactKind.Body, stream);
    }
}
