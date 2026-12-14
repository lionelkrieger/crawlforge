using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using CrawlForge.Intelligence.NGrams;
using Xunit;

namespace CrawlForge.Intelligence.Tests.NGrams;

/// <summary>
/// Contract conformance for the n-gram payloads (FS-CRAWL-002 §5.4–§5.7):
/// <c>ngram_frequencies</c> rows, the materialized <c>ngram_site_summaries</c>
/// read model, and the cannibalization cluster evidence required by §5.5
/// (shared n-gram, order, zone, competing URL list with per-URL TF, site DF,
/// and canonical targets). Runs the real analyzer + read model over the real
/// SQLite provider — no payload is hand-built.
/// </summary>
public sealed class NGramConformanceTests
{
    [Fact]
    public async Task FrequencyRows_And_SiteSummaries_Match_The_Contract_Shape()
    {
        using var stack = await NGramTestStack.CreateAsync();
        var auditId = await stack.SeedAuditAsync();
        var analyzer = new NGramAnalyzer(stack.Provider, new StopWordFilter());
        var rule = new NGramRuleAnalyzer(analyzer, new StopWordFilter(), stack.Provider);

        var ids = new List<long>();
        for (var i = 1; i <= 2; i++)
        {
            var url = $"https://example.com/page{i}";
            var urlId = await stack.SeedUrlAsync(auditId, url);
            ids.Add(urlId);
            var document = DomBuilder.Page(url, "alpha beta gamma", "alpha heading", "body words for page " + i);
            await rule.AnalyzePageAsync(ContextFactory.Create(auditId, ContextFactory.Url(urlId, auditId, url), document));
        }

        // ngram_frequencies: one row per (audit, URL, zone, order, term) with count + TF.
        var frequencyRows = await stack.ScalarAsync(
            "SELECT COUNT(*) FROM `ngram_frequencies` WHERE `audit_id` = @auditId",
            ("@auditId", auditId));
        Assert.True(Convert.ToInt64(frequencyRows) > 0);

        var badShape = Convert.ToInt64(await stack.ScalarAsync(
            "SELECT COUNT(*) FROM `ngram_frequencies` WHERE `audit_id` = @auditId AND (" +
            "`zone` NOT IN (0, 1, 2, 3) OR `ngram_order` NOT IN (1, 2, 3) OR " +
            "`term` IS NULL OR LENGTH(`term`) = 0 OR `term_count` <= 0 OR " +
            "`term_frequency` <= 0.0 OR `term_frequency` > 1.0)",
            ("@auditId", auditId)));
        Assert.Equal(0, badShape);

        var result = await rule.RunSitePassAsync(auditId);

        // ngram_site_summaries: materialized read model with DF, total, mean TF, primary count.
        Assert.NotEmpty(result.Summaries);
        Assert.All(result.Summaries, row =>
        {
            Assert.True(row.DocumentFrequency >= 1);
            Assert.True(row.TotalFrequency >= row.DocumentFrequency);
            Assert.InRange(row.MeanTermFrequency, 0, 1);
            Assert.True(row.PrimaryTermCount >= 0);
        });

        var readModel = new NGramReadModel(stack.Provider);
        var siteRows = await readModel.ListAsync(auditId, new NgramListQuery(Scope: "site", Limit: 1000));
        Assert.Equal(result.Summaries.Count, siteRows.TotalCount);
        Assert.All(siteRows.SiteItems, row => Assert.Contains(result.Summaries, s => s.Term == row.Term && s.Order == row.Order));

        // Per-URL scope returns the persisted frequency rows for one URL.
        var urlRows = await readModel.ListAsync(auditId, new NgramListQuery(Scope: "url", UrlId: ids[0], Limit: 1000));
        Assert.NotEmpty(urlRows.UrlItems);
        Assert.All(urlRows.UrlItems, row => Assert.Equal(ids[0], row.UrlId));
    }

    [Fact]
    public async Task CannibalizationEvidence_Carries_All_Specified_Fields()
    {
        using var stack = await NGramTestStack.CreateAsync();
        var auditId = await stack.SeedAuditAsync();
        var analyzer = new NGramAnalyzer(stack.Provider, new StopWordFilter());
        var rule = new NGramRuleAnalyzer(analyzer, new StopWordFilter(), stack.Provider);

        var ids = new List<long>();
        for (var i = 1; i <= 2; i++)
        {
            var url = $"https://example.com/dup{i}";
            var urlId = await stack.SeedUrlAsync(auditId, url);
            ids.Add(urlId);
            var document = DomBuilder.Page(url, "duplicate title", null, "distinct body " + i);
            await rule.AnalyzePageAsync(ContextFactory.Create(auditId, ContextFactory.Url(urlId, auditId, url), document));
        }

        var result = await rule.RunSitePassAsync(auditId);

        var cluster = Assert.Single(result.Clusters);
        Assert.Equal("duplicate title", cluster.Term);
        Assert.Equal(TextZone.Title, cluster.Zone);
        Assert.Equal(2, cluster.Order);
        Assert.Equal(2, cluster.SiteDocumentFrequency);
        Assert.False(cluster.SameCanonicalTarget);
        Assert.Null(cluster.SharedCanonicalTarget);
        Assert.Equal(2, cluster.Members.Count);
        Assert.All(cluster.Members, member =>
        {
            Assert.Contains(member.UrlId, ids);
            Assert.False(string.IsNullOrEmpty(member.CanonicalUrl));
            Assert.InRange(member.TermFrequency, 0, 1);
        });

        var finding = Assert.Single(result.Findings, f => f.RuleKey == FindingRuleKeys.ContentKeywordCannibalization);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        var root = evidence.RootElement;
        Assert.Equal("duplicate title", root.GetProperty("term").GetString());
        Assert.Equal(2, root.GetProperty("order").GetInt32());
        Assert.Equal("title", root.GetProperty("zone").GetString());
        Assert.Equal(2, root.GetProperty("siteDf").GetInt64());
        Assert.False(root.GetProperty("sameCanonicalTarget").GetBoolean());
        Assert.Equal(2, root.GetProperty("members").GetArrayLength());
        foreach (var member in root.GetProperty("members").EnumerateArray())
        {
            Assert.True(member.GetProperty("urlId").GetInt64() != 0);
            Assert.False(string.IsNullOrEmpty(member.GetProperty("url").GetString()));
            Assert.InRange(member.GetProperty("tf").GetDouble(), 0, 1);
        }

        // The read model round-trips the complete evidence from persisted findings.
        var readModel = new NGramReadModel(stack.Provider);
        await stack.SeedFindingAsync(auditId, FindingRuleKeys.ContentKeywordCannibalization, finding.EvidenceJson);
        var readBack = await readModel.ListClustersAsync(auditId);
        var readCluster = Assert.Single(readBack);
        Assert.Equal(cluster.Term, readCluster.Term);
        Assert.Equal(cluster.SiteDocumentFrequency, readCluster.SiteDocumentFrequency);
        Assert.Equal(cluster.Members.Count, readCluster.Members.Count);
    }

    [Fact]
    public async Task UniformCanonicalTarget_Completes_The_NoticeEvidence()
    {
        using var stack = await NGramTestStack.CreateAsync();
        var auditId = await stack.SeedAuditAsync();
        var analyzer = new NGramAnalyzer(stack.Provider, new StopWordFilter());
        var rule = new NGramRuleAnalyzer(analyzer, new StopWordFilter(), stack.Provider);
        const string shared = "https://example.com/consolidated";

        for (var i = 1; i <= 2; i++)
        {
            var url = $"https://example.com/dup{i}";
            var urlId = await stack.SeedUrlAsync(auditId, url);
            var document = DomBuilder.Page(url, "duplicate title", null, "distinct body " + i, canonicalHref: shared);
            await rule.AnalyzePageAsync(ContextFactory.Create(auditId, ContextFactory.Url(urlId, auditId, url), document));
        }

        var result = await rule.RunSitePassAsync(auditId);

        var cluster = Assert.Single(result.Clusters);
        Assert.True(cluster.SameCanonicalTarget);
        Assert.Equal(shared, cluster.SharedCanonicalTarget);
        var finding = Assert.Single(result.Findings, f => f.RuleKey == FindingRuleKeys.ContentKeywordCannibalization);
        Assert.Equal(FindingSeverity.Notice, finding.Severity);
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(shared, evidence.RootElement.GetProperty("canonicalTarget").GetString());
    }

    [Fact]
    public async Task Bounds_Discard_And_Count_Never_Fail()
    {
        using var stack = await NGramTestStack.CreateAsync();
        var auditId = await stack.SeedAuditAsync();
        var options = new NGramAnalyzerOptions(TopKPerUrlZoneOrder: 2, SiteMinDocumentFrequency: 2, TopMSiteTerms: 3);
        var analyzer = new NGramAnalyzer(stack.Provider, new StopWordFilter(), options: options);
        var rule = new NGramRuleAnalyzer(analyzer, new StopWordFilter(), stack.Provider, options: options);

        var url = "https://example.com/bounded";
        var urlId = await stack.SeedUrlAsync(auditId, url);
        var document = DomBuilder.Page(url, "alpha beta gamma delta", "alpha beta gamma", "alpha beta gamma delta epsilon");
        var analysis = await rule.AnalyzePageAsync(ContextFactory.Create(auditId, ContextFactory.Url(urlId, auditId, url), document));

        Assert.NotNull(analysis);
        Assert.True(analysis.Counters.AnyDiscarded);
        Assert.True(analysis.Counters.TailTermsDiscarded > 0);

        var site = await rule.RunSitePassAsync(auditId);
        Assert.True(site.Counters.AnyDiscarded);
    }
}
