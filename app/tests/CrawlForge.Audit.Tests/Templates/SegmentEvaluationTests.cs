using CrawlForge.Audit.Segmentation;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Unit tests for URL segment analysis (§8.7; CAP-H-171): saved URL sets by
/// rule/query, rule matching, aggregates and the segment picker contract.
/// </summary>
public sealed class SegmentEvaluationTests
{
    private static SegmentCandidate Candidate(
        long id,
        string url,
        CrawlStatusClass status = CrawlStatusClass.Success,
        bool indexable = true) =>
        SegmentCandidateFactory.FromUrlRecord(TemplateTestDtos.Url(id, 42, url, status, indexable));

    private static readonly SegmentDefinition PagesSegment = new(
        "pages",
        "Pages",
        [new SegmentRule(SegmentRuleKind.PathPattern, "/pages/*")],
        []);

    [Fact]
    public void PathPatternRule_MatchesSubset()
    {
        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(
            PagesSegment,
            [Candidate(1, "https://fixture.test/pages/one"), Candidate(2, "https://fixture.test/about")]);

        Assert.True(Assert.Single(matches, m => m.UrlId == 1).Included);
        Assert.False(Assert.Single(matches, m => m.UrlId == 2).Included);
    }

    [Fact]
    public void EmptyInclude_MatchesEverythingUnlessExcluded()
    {
        var segment = new SegmentDefinition("all", "All", [], [new SegmentRule(SegmentRuleKind.Indexable, "false")]);
        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(
            segment,
            [Candidate(1, "https://fixture.test/pages/1"), Candidate(2, "https://fixture.test/about/team", indexable: false)]);

        Assert.Single(matches, m => m.Included);
        Assert.Single(matches, m => !m.Included);
        Assert.Equal("Indexable:false", Assert.Single(matches, m => !m.Included).MatchedExclude[0]);
    }

    [Fact]
    public void ExcludeAlwaysWins()
    {
        var segment = new SegmentDefinition(
            "pages-no-errors",
            "Pages without errors",
            [new SegmentRule(SegmentRuleKind.PathPattern, "/pages/*")],
            [new SegmentRule(SegmentRuleKind.Indexable, "false")]);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment, [Candidate(1, "https://fixture.test/pages/one", indexable: false)]);

        var match = Assert.Single(matches);
        Assert.False(match.Included);
        Assert.Equal(["PathPattern:/pages/*"], match.MatchedInclude);
        Assert.Equal(["Indexable:false"], match.MatchedExclude);
    }

    [Fact]
    public void RegexRule_MatchesCanonicalUrl()
    {
        var segment = new SegmentDefinition(
            "html-pages",
            "HTML pages",
            [new SegmentRule(SegmentRuleKind.Regex, @"\.html$")],
            []);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment,
            [Candidate(1, "https://fixture.test/pages/one.html"), Candidate(2, "https://fixture.test/pages/one")]);

        Assert.True(Assert.Single(matches, m => m.UrlId == 1).Included);
        Assert.False(Assert.Single(matches, m => m.UrlId == 2).Included);
    }

    [Fact]
    public void HostRule_IsCaseInsensitiveByDefault()
    {
        var segment = new SegmentDefinition(
            "host",
            "Host",
            [new SegmentRule(SegmentRuleKind.Host, "FIXTURE.TEST")],
            []);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment, [Candidate(1, "https://fixture.test/pages/one")]);

        Assert.True(Assert.Single(matches).Included);
    }

    [Fact]
    public void QueryParameterRule_ChecksPresenceAndValue()
    {
        var presence = new SegmentDefinition(
            "utm",
            "UTM",
            [new SegmentRule(SegmentRuleKind.QueryParameter, "utm_source")],
            []);
        var value = new SegmentDefinition(
            "utm-news",
            "UTM news",
            [new SegmentRule(SegmentRuleKind.QueryParameter, "utm_source=news")],
            []);

        var evaluator = new SegmentEvaluator();
        var candidates = new[] { Candidate(1, "https://fixture.test/pages/one?utm_source=news") };

        Assert.True(Assert.Single(evaluator.Evaluate(presence, candidates)).Included);
        Assert.True(Assert.Single(evaluator.Evaluate(value, candidates)).Included);
    }

    [Fact]
    public void PathDepthRule_MatchesSegmentCount()
    {
        var segment = new SegmentDefinition(
            "deep",
            "Deep",
            [new SegmentRule(SegmentRuleKind.PathDepth, "2")],
            []);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment,
            [Candidate(1, "https://fixture.test/pages/one"), Candidate(2, "https://fixture.test/about")]);

        Assert.True(Assert.Single(matches, m => m.UrlId == 1).Included);
        Assert.False(Assert.Single(matches, m => m.UrlId == 2).Included);
    }

    [Fact]
    public void StatusRule_MatchesCrawlOutcome()
    {
        var segment = new SegmentDefinition(
            "errors",
            "Errors",
            [new SegmentRule(SegmentRuleKind.StatusClass, "ClientError")],
            []);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment,
            [Candidate(1, "https://fixture.test/a", CrawlStatusClass.ClientError), Candidate(2, "https://fixture.test/b")]);

        Assert.True(Assert.Single(matches, m => m.UrlId == 1).Included);
        Assert.False(Assert.Single(matches, m => m.UrlId == 2).Included);
    }

    [Fact]
    public void NegateRule_InvertsMatch()
    {
        var segment = new SegmentDefinition(
            "not-pages",
            "Not pages",
            [new SegmentRule(SegmentRuleKind.PathPattern, "/pages/*", Negate: true)],
            []);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment,
            [Candidate(1, "https://fixture.test/pages/one"), Candidate(2, "https://fixture.test/about")]);

        Assert.False(Assert.Single(matches, m => m.UrlId == 1).Included);
        Assert.True(Assert.Single(matches, m => m.UrlId == 2).Included);
    }

    [Fact]
    public void InvalidRegex_NeverMatchesAndValidates()
    {
        var segment = new SegmentDefinition(
            "broken",
            "Broken",
            [new SegmentRule(SegmentRuleKind.Regex, "(")],
            []);

        var diagnostics = SegmentEvaluator.Validate(segment);
        Assert.Single(diagnostics);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(segment, [Candidate(1, "https://fixture.test/")]);
        Assert.False(Assert.Single(matches).Included);
    }

    [Fact]
    public void Validate_ReportsBadDepthAndUnknownStatus()
    {
        var segment = new SegmentDefinition(
            "mixed",
            "Mixed",
            [new SegmentRule(SegmentRuleKind.PathDepth, "two")],
            [new SegmentRule(SegmentRuleKind.StatusClass, "Bogus")]);

        var diagnostics = SegmentEvaluator.Validate(segment);
        Assert.Equal(2, diagnostics.Count);
    }

    [Fact]
    public void Aggregate_CountsMembersAndFindings()
    {
        var segment = new SegmentDefinition(
            "pages",
            "Pages",
            [new SegmentRule(SegmentRuleKind.PathPattern, "/pages/*")],
            []);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(
            segment,
            [Candidate(1, "https://fixture.test/pages/one"), Candidate(2, "https://fixture.test/pages/two"), Candidate(3, "https://fixture.test/about")]);

        var aggregate = SegmentEvaluator.Aggregate(
            segment,
            matches,
            findingCounts: new Dictionary<long, FindingTally>
            {
                [1] = new FindingTally(1, 2, 3),
                [2] = new FindingTally(0, 1, 0),
            },
            indexableUrls: new Dictionary<long, bool> { [1] = true, [2] = false, [3] = true },
            templateKeys: new Dictionary<long, string> { [1] = "/pages/*", [2] = "/pages/*", [3] = "/" });

        Assert.Equal(2, aggregate.MatchedUrlCount);
        Assert.Equal(1, aggregate.IndexableUrlCount);
        Assert.Equal(1, aggregate.ErrorCount);
        Assert.Equal(3, aggregate.WarningCount);
        Assert.Equal(3, aggregate.NoticeCount);
        Assert.Equal(2, aggregate.TemplateCounts["/pages/*"]);
    }

    [Fact]
    public void Store_SupportsCrud()
    {
        var store = new SegmentStore();
        store.Save(PagesSegment);

        Assert.Equal(1, store.Count);
        Assert.Equal("Pages", store.Get("pages")?.Name);

        store.Save(PagesSegment with { Name = "All pages" });
        Assert.Equal("All pages", store.Get("pages")?.Name);
        Assert.Equal(1, store.Count);

        Assert.True(store.Delete("pages"));
        Assert.False(store.Delete("pages"));
        Assert.Empty(store.List());
    }

    [Fact]
    public void Store_RejectsEmptyKey()
    {
        var store = new SegmentStore();
        Assert.Throws<ArgumentException>(() => store.Save(new SegmentDefinition("", "No key", [], [])));
    }

    [Fact]
    public async Task SitePass_EmitsMembershipAndSummaryFindings()
    {
        var urls = new InMemoryUrlRepository();
        urls.Add(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one.html"));
        urls.Add(TemplateTestDtos.Url(2, 42, "https://fixture.test/about.html"));

        var findings = new InMemoryFindingRepository();
        findings.Add(TemplateTestDtos.Finding(1, 42, "content.thin-text", 1, FindingSeverity.Warning));

        var analyzer = new SegmentSiteAnalyzer(urls, findings);
        var result = await analyzer.AnalyzeSiteAsync(42, [PagesSegment]);

        var memberships = result.Where(f => f.RuleKey == SegmentRuleKeys.Membership).ToArray();
        Assert.Equal(2, memberships.Length);

        var summary = Assert.Single(result, f => f.RuleKey == SegmentRuleKeys.SegmentSummary);
        Assert.Null(summary.UrlId);
        Assert.Contains("\"matchedUrlCount\":1", summary.EvidenceJson);
    }
}
