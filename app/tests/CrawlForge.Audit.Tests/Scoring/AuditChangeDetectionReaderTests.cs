using CrawlForge.Audit.Scoring;
using CrawlForge.Audit.Tests.Scoring.Support;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Repositories;
using Xunit;

namespace CrawlForge.Audit.Tests.Scoring;

/// <summary>
/// Change-detection suite (FS-CRAWL-001 §8.2 "Audit comparison" / §8.1 trend):
/// issue trend (new/resolved/remaining), structural URL changes, disappearing
/// indexable content, and deteriorating health. Real stack: migrated SQLite.
/// </summary>
public class AuditChangeDetectionReaderTests
{
    private static async Task<long> FindUrlIdAsync(ScoringRealStack stack, long auditId, string suffix)
    {
        var urls = await new SqlRepository<UrlRecordDto>(stack.Provider)
            .ListAsync(new Contracts.Common.ListQuery(0, 100));
        return urls.Items.Single(u => u.AuditId == auditId && u.CanonicalUrl.EndsWith(suffix, StringComparison.Ordinal)).Id;
    }

    [Fact]
    public async Task Detect_IssueTrend_NewResolvedRemaining()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId; // seeded with /one, /two, /three
        var targetAudit = await stack.AddAuditAsync();
        var baseUrl = await FindUrlIdAsync(stack, baseAudit, "/one");
        var targetUrl = (await stack.AddUrlAsync(targetAudit, "https://example.test/one")).Id;

        await stack.AddFindingAsync(baseAudit, "rule.persisting", AuditCategory.Content, FindingSeverity.Warning, baseUrl);
        await stack.AddFindingAsync(baseAudit, "rule.resolved", AuditCategory.Content, FindingSeverity.Error, baseUrl);
        await stack.AddFindingAsync(targetAudit, "rule.persisting", AuditCategory.Content, FindingSeverity.Warning, targetUrl);
        await stack.AddFindingAsync(targetAudit, "rule.new", AuditCategory.Linking, FindingSeverity.Notice, targetUrl);

        var result = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        Assert.Equal("rule.new", Assert.Single(result.Issues.NewFindings).RuleKey);
        Assert.Equal("rule.resolved", Assert.Single(result.Issues.ResolvedFindings).RuleKey);
        var remaining = Assert.Single(result.Issues.RemainingFindings);
        Assert.Equal("rule.persisting", remaining.RuleKey);
        Assert.Equal("https://example.test/one", remaining.CanonicalUrl);
    }

    [Fact]
    public async Task Detect_StructuralChanges_AddedAndRemovedUrls()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId; // /one, /two, /three
        var targetAudit = await stack.AddAuditAsync();
        await stack.AddUrlAsync(targetAudit, "https://example.test/one");
        await stack.AddUrlAsync(targetAudit, "https://example.test/four");

        var result = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        var added = Assert.Single(result.Structural.AddedUrls);
        Assert.Equal("https://example.test/four", added.CanonicalUrl);
        Assert.Equal(2, result.Structural.RemovedUrls.Count);
        Assert.Contains(result.Structural.RemovedUrls, u => u.CanonicalUrl == "https://example.test/two");
        Assert.Contains(result.Structural.RemovedUrls, u => u.CanonicalUrl == "https://example.test/three");
    }

    [Fact]
    public async Task Detect_DisappearingContent_OnlyIndexableRemovedUrls()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId; // /one, /two, /three (all indexable)
        var targetAudit = await stack.AddAuditAsync();
        await stack.AddUrlAsync(targetAudit, "https://example.test/one");
        // /two and /three were indexable content in the base and are gone now.
        var result = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        Assert.Equal(2, result.DisappearingContent.Count);
        Assert.All(result.DisappearingContent, u => Assert.True(u.IsIndexable));
        Assert.Contains(result.DisappearingContent, u => u.CanonicalUrl == "https://example.test/two");
        Assert.Contains(result.DisappearingContent, u => u.CanonicalUrl == "https://example.test/three");
    }

    [Fact]
    public async Task Detect_DisappearingContent_IgnoresNonIndexableRemovedUrls()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId;
        await stack.AddUrlAsync(baseAudit, "https://example.test/blocked", isIndexable: false);
        var targetAudit = await stack.AddAuditAsync();
        await stack.AddUrlAsync(targetAudit, "https://example.test/one");

        var result = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        Assert.DoesNotContain(result.DisappearingContent, u => u.CanonicalUrl == "https://example.test/blocked");
        Assert.Contains(result.Structural.RemovedUrls, u => u.CanonicalUrl == "https://example.test/blocked");
    }

    [Fact]
    public async Task Detect_HealthTrend_DeterioratingCategoryAndWorseningMetrics()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId;
        var targetAudit = await stack.AddAuditAsync();
        var targetUrl = (await stack.AddUrlAsync(targetAudit, "https://example.test/one")).Id;
        await stack.AddFindingAsync(targetAudit, "r.e", AuditCategory.Content, FindingSeverity.Error, targetUrl);

        var scoring = new AuditScoringService(stack.Provider);
        var recorder = new AuditScoreRecorder(stack.Provider);
        await recorder.RecordAsync(baseAudit, await scoring.ComputeAsync(baseAudit));
        await recorder.RecordAsync(targetAudit, await scoring.ComputeAsync(targetAudit));

        var result = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        Assert.NotNull(result.Health.OverallScoreDelta);
        Assert.True(result.Health.OverallScoreDelta < 0);
        Assert.Contains(result.Health.DeterioratingCategories, c => c.Category == AuditCategory.Content);
        Assert.Contains(result.Health.WorseningMetrics, m => m.MetricKey == ScoringMetricKeys.FindingsTotal && m.Delta > 0);
    }

    [Fact]
    public async Task Detect_ExcludesSuppressedFindings()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var baseAudit = stack.AuditId;
        var targetAudit = await stack.AddAuditAsync();
        var baseUrl = await FindUrlIdAsync(stack, baseAudit, "/one");
        await stack.AddUrlAsync(targetAudit, "https://example.test/one");
        await stack.AddFindingAsync(baseAudit, "rule.hidden", AuditCategory.Content, FindingSeverity.Error, baseUrl, isSuppressed: true);

        var result = await new AuditChangeDetectionReader(stack.Provider).DetectAsync(baseAudit, targetAudit);

        Assert.Empty(result.Issues.ResolvedFindings);
        Assert.Empty(result.Issues.NewFindings);
        Assert.Empty(result.Issues.RemainingFindings);
    }

    [Fact]
    public void IsWorsening_ClassifiesKnownMetricDirections()
    {
        Assert.True(AuditChangeDetectionReader.IsWorsening(new MetricDelta(ScoringMetricKeys.FindingsTotal, "{}", 1, 2, 1)));
        Assert.True(AuditChangeDetectionReader.IsWorsening(new MetricDelta(ScoringMetricKeys.UrlsIndexable, "{}", 5, 3, -2)));
        Assert.False(AuditChangeDetectionReader.IsWorsening(new MetricDelta(ScoringMetricKeys.FindingsTotal, "{}", 2, 1, -1)));
        Assert.False(AuditChangeDetectionReader.IsWorsening(new MetricDelta("unknown.metric", "{}", 1, 2, 1)));
        Assert.False(AuditChangeDetectionReader.IsWorsening(new MetricDelta(ScoringMetricKeys.FindingsTotal, "{}", 1, null, null)));
    }
}
