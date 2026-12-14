using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Templates;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Unit tests for template-level aggregation (§7.20; CAP-I-197 issue grouping,
/// CAP-B2-080 structured-data errors, CAP-C-099 performance aggregates) and the
/// audit-level template site pass.
/// </summary>
public sealed class TemplateAggregationTests
{
    private static TemplateGroup PagesTemplate() => new(
        TemplateKey: "/pages/*",
        TemplateName: "/pages/*",
        MemberCount: 2,
        Members:
        [
            new TemplateGroupMember(1, "https://fixture.test/pages/one", "/pages/*"),
            new TemplateGroupMember(2, "https://fixture.test/pages/two", "/pages/*"),
        ],
        DominantPathPatterns: ["/pages/*"],
        SignatureHashes: ["sig-a"],
        Renamed: false);

    [Fact]
    public void GroupIssues_ReportsSharedProblemOnceWithAffectedUrls()
    {
        var aggregator = new TemplateAggregator();
        var groups = aggregator.GroupIssues(
            [PagesTemplate()],
            [
                new TemplateIssueFact("content.duplicate-title", AuditCategory.Content, FindingSeverity.Warning, 1, "https://fixture.test/pages/one"),
                new TemplateIssueFact("content.duplicate-title", AuditCategory.Content, FindingSeverity.Warning, 2, "https://fixture.test/pages/two"),
            ]);

        var group = Assert.Single(groups);
        Assert.Equal("/pages/*", group.TemplateKey);
        Assert.Equal("content.duplicate-title", group.RuleKey);
        Assert.Equal(2, group.AffectedUrlCount);
        Assert.Equal(2, group.FindingCount);
        Assert.Equal([1, 2], group.AffectedUrls.Select(u => u.UrlId).ToArray());
    }

    [Fact]
    public void GroupIssues_SeparatesRulesPerTemplate()
    {
        var aggregator = new TemplateAggregator();
        var groups = aggregator.GroupIssues(
        [
            PagesTemplate(),
            new TemplateGroup("/blog/*", "/blog/*", 1,
            [new TemplateGroupMember(3, "https://fixture.test/blog/first", "/blog/*")],
            ["/blog/*"], ["sig-b"], false),
        ],
        [
            new TemplateIssueFact("content.thin-text", AuditCategory.Content, FindingSeverity.Warning, 1, "https://fixture.test/pages/one"),
            new TemplateIssueFact("content.duplicate-title", AuditCategory.Content, FindingSeverity.Warning, 3, "https://fixture.test/blog/first"),
        ]);

        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, g => g.TemplateKey == "/pages/*" && g.RuleKey == "content.thin-text");
        Assert.Contains(groups, g => g.TemplateKey == "/blog/*" && g.RuleKey == "content.duplicate-title");
    }

    [Fact]
    public void GroupIssues_IgnoresSiteWideFindings()
    {
        var aggregator = new TemplateAggregator();
        var groups = aggregator.GroupIssues(
            [PagesTemplate()],
            [new TemplateIssueFact("content.duplicate-title", AuditCategory.Content, FindingSeverity.Warning, null, null)]);

        Assert.Empty(groups);
    }

    [Fact]
    public void GroupIssues_UsesCatalogMetadataWhenRegistered()
    {
        var catalog = new AuditRuleCatalog();
        catalog.Register(new RuleDefinition(
            "content.duplicate-title",
            AuditCategory.Indexability,
            FindingSeverity.Error,
            "rec.content.duplicate-title",
            77,
            "low"));

        var aggregator = new TemplateAggregator(catalog);
        var groups = aggregator.GroupIssues(
            [PagesTemplate()],
            [new TemplateIssueFact("content.duplicate-title", AuditCategory.Content, FindingSeverity.Warning, 1, "https://fixture.test/pages/one")]);

        var group = Assert.Single(groups);
        Assert.Equal(AuditCategory.Indexability, group.Category);
        Assert.Equal(FindingSeverity.Error, group.Severity);
    }

    [Fact]
    public void GroupIssues_BoundsAffectedUrlsButKeepsCount()
    {
        var members = Enumerable.Range(1, 300)
            .Select(id => new TemplateGroupMember(id, $"https://fixture.test/pages/{id}", "/pages/*"))
            .ToArray();
        var group = PagesTemplate() with { Members = members, MemberCount = members.Length };
        var facts = members
            .Select(m => new TemplateIssueFact("content.thin-text", AuditCategory.Content, FindingSeverity.Warning, m.UrlId, m.Url))
            .ToArray();

        var aggregator = new TemplateAggregator(options: new TemplateAggregationOptions(MaxAffectedUrls: 5));
        var result = aggregator.GroupIssues([group], facts);

        var aggregated = Assert.Single(result);
        Assert.Equal(300, aggregated.AffectedUrlCount);
        Assert.Equal(5, aggregated.AffectedUrls.Count);
    }

    [Fact]
    public void GroupStructuredDataErrors_GroupsByTemplateAndEntityType()
    {
        var aggregator = new TemplateAggregator();
        var groups = aggregator.GroupStructuredDataErrors(
            [PagesTemplate()],
            [
                new StructuredDataErrorFact("/pages/*", 1, "Product", "missing required field"),
                new StructuredDataErrorFact("/pages/*", 2, "Product", "missing required field"),
                new StructuredDataErrorFact("/pages/*", 1, "Product", "invalid value"),
            ]);

        Assert.Equal(2, groups.Count);
        var missing = Assert.Single(groups, g => g.ErrorKind == "missing required field");
        Assert.Equal(2, missing.AffectedUrlCount);
        Assert.Equal(2, missing.BlockCount);
        Assert.Equal("Product", missing.EntityType);
    }

    [Fact]
    public void AggregatePerformance_ComputesStatsAndWorstPage()
    {
        var aggregator = new TemplateAggregator();
        var aggregates = aggregator.AggregatePerformance(
            [PagesTemplate()],
            [
                new TemplateMetricSample("/pages/*", 1, "https://fixture.test/pages/one", "lcp", 1200),
                new TemplateMetricSample("/pages/*", 2, "https://fixture.test/pages/two", "lcp", 1800),
            ]);

        var aggregate = Assert.Single(aggregates);
        Assert.Equal(2, aggregate.SampleCount);
        Assert.Equal(1500d, aggregate.Average);
        Assert.Equal(1200d, aggregate.Minimum);
        Assert.Equal(1800d, aggregate.Maximum);
        Assert.Equal(1500d, aggregate.Median);
        Assert.Equal(2, aggregate.WorstUrlId);
    }

    [Fact]
    public void AggregatePerformance_MedianHandlesOddCounts()
    {
        var aggregator = new TemplateAggregator();
        var aggregates = aggregator.AggregatePerformance(
            [PagesTemplate()],
            [new TemplateMetricSample("/pages/*", 1, "https://fixture.test/pages/one", "lcp", 100)]);

        Assert.Equal(100d, Assert.Single(aggregates).Median);
    }

    [Fact]
    public async Task SitePass_EmitsTemplateIssueGroupsAndAssignments()
    {
        var urls = new InMemoryUrlRepository();
        urls.Add(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one.html"));
        urls.Add(TemplateTestDtos.Url(2, 42, "https://fixture.test/pages/two.html"));
        urls.Add(TemplateTestDtos.Url(3, 42, "https://fixture.test/landing.html"));

        var findings = new InMemoryFindingRepository();
        findings.Add(TemplateTestDtos.Finding(1, 42, "content.duplicate-title", 1, FindingSeverity.Warning, "{\"url\":\"https://fixture.test/pages/one.html\"}"));
        findings.Add(TemplateTestDtos.Finding(2, 42, "content.duplicate-title", 2, FindingSeverity.Warning, "{\"url\":\"https://fixture.test/pages/two.html\"}"));

        var analyzer = new TemplateSiteAnalyzer(urls, findings);
        var result = await analyzer.AnalyzeSiteAsync(42);

        var issueGroups = result.Where(f => f.RuleKey == TemplateRuleKeys.TemplateIssueGroup).ToArray();
        Assert.Single(issueGroups);
        Assert.All(issueGroups, f => Assert.Null(f.UrlId));
        Assert.Contains("\"/pages/*\"", issueGroups[0].EvidenceJson);

        var assignments = result.Where(f => f.RuleKey == TemplateRuleKeys.Assignment).ToArray();
        Assert.Equal(3, assignments.Length);
    }

    [Fact]
    public async Task SitePass_UsesSuppliedFingerprintsOverPathFallback()
    {
        var urls = new InMemoryUrlRepository();
        urls.Add(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one.html"));
        urls.Add(TemplateTestDtos.Url(2, 42, "https://fixture.test/pages/two.html"));

        var findings = new InMemoryFindingRepository();
        var analyzer = new TemplateSiteAnalyzer(
            urls,
            findings,
            options: new TemplateSiteOptions(
                Fingerprints: new Dictionary<long, string> { [1] = "sig-x", [2] = "sig-y" }));

        var result = await analyzer.AnalyzeSiteAsync(42);
        var assignments = result.Where(f => f.RuleKey == TemplateRuleKeys.Assignment).ToArray();

        // Distinct signatures and distinct patterns leave both pages singletons,
        // so no shared template group is emitted.
        Assert.DoesNotContain(result, f => f.RuleKey == TemplateRuleKeys.TemplateIssueGroup);
        Assert.Equal(2, assignments.Length);
    }

    [Fact]
    public async Task SitePass_SkipsNonSuccessUrls()
    {
        var urls = new InMemoryUrlRepository();
        urls.Add(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one.html", CrawlStatusClass.Success));
        urls.Add(TemplateTestDtos.Url(2, 42, "https://fixture.test/pages/two.html", CrawlStatusClass.ClientError));

        var findings = new InMemoryFindingRepository();
        var analyzer = new TemplateSiteAnalyzer(urls, findings);
        var result = await analyzer.AnalyzeSiteAsync(42);

        var assignments = result.Where(f => f.RuleKey == TemplateRuleKeys.Assignment).ToArray();
        Assert.Single(assignments);
        Assert.Equal(1, assignments[0].UrlId);
    }

    [Fact]
    public async Task SitePass_IsDeterministicAcrossRuns()
    {
        var urls = new InMemoryUrlRepository();
        urls.Add(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one.html"));
        urls.Add(TemplateTestDtos.Url(2, 42, "https://fixture.test/pages/two.html"));

        var findings = new InMemoryFindingRepository();
        findings.Add(TemplateTestDtos.Finding(1, 42, "content.thin-text", 1, FindingSeverity.Warning, "{\"url\":\"https://fixture.test/pages/one.html\"}"));

        var analyzer = new TemplateSiteAnalyzer(urls, findings);
        var first = await analyzer.AnalyzeSiteAsync(42);
        var second = await analyzer.AnalyzeSiteAsync(42);

        Assert.Equal(
            first.Select(f => (f.RuleKey, f.UrlId, f.EvidenceJson)).ToArray(),
            second.Select(f => (f.RuleKey, f.UrlId, f.EvidenceJson)).ToArray());
    }
}
