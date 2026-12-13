using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Politeness;
using Xunit;

namespace CrawlForge.Crawler.Tests.Politeness;

/// <summary>
/// Contract-conformance for RFC 9309 §2.2.1 duplicate-group merging
/// (FS-CRAWL-001 §4.4, CR-032/D-041): the real producer
/// (<see cref="RobotsTxtParser.Parse"/>) feeds every real consumer of group
/// selection (<see cref="RobotsTxtParser.Evaluate"/>, crawl-delay lookup,
/// <see cref="RobotsBlockFindingFactory"/>).
/// </summary>
public sealed class RobotsGroupMergeConformanceTests
{
    private const string UserAgent = "CrawlForge";
    private readonly RobotsTxtParser _parser = new();

    [Fact]
    public void DuplicateWildcardGroups_MergeRules()
    {
        var document = _parser.Parse(
            "User-agent: *\nDisallow: /a\n\n" +
            "User-agent: *\nDisallow: /b\n");

        Assert.Equal(2, document.Groups.Count);
        Assert.False(_parser.Evaluate(document, "https://site.example/a/x", UserAgent).Allowed);
        Assert.False(_parser.Evaluate(document, "https://site.example/b/x", UserAgent).Allowed);
        Assert.True(_parser.Evaluate(document, "https://site.example/c/x", UserAgent).Allowed);
    }

    [Fact]
    public void DuplicateSpecificGroups_MergeRulesCaseInsensitively()
    {
        var document = _parser.Parse(
            "User-agent: CrawlForge\nDisallow: /one\n\n" +
            "User-agent: crawlforge\nDisallow: /two\n");

        var group = RobotsTxtParser.SelectGroup(document, UserAgent);

        Assert.NotNull(group);
        Assert.Equal(2, group.Rules.Count);
        Assert.False(_parser.Evaluate(document, "https://site.example/one", UserAgent).Allowed);
        Assert.False(_parser.Evaluate(document, "https://site.example/two", UserAgent).Allowed);
    }

    [Fact]
    public void SpecificGroupWinsOverWildcard_NoMergeAcrossDifferentTokens()
    {
        var document = _parser.Parse(
            "User-agent: *\nDisallow: /wildcard\n\n" +
            "User-agent: CrawlForge\nDisallow: /specific\n");

        Assert.True(_parser.Evaluate(document, "https://site.example/wildcard", UserAgent).Allowed);
        Assert.False(_parser.Evaluate(document, "https://site.example/specific", UserAgent).Allowed);
        Assert.False(_parser.Evaluate(document, "https://site.example/wildcard", "OtherBot").Allowed);
    }

    [Fact]
    public void MergedGroup_ExposesUnionOfUserAgentsAndAllRulesInDocumentOrder()
    {
        var document = _parser.Parse(
            "User-agent: CrawlForge\nDisallow: /first\n\n" +
            "User-agent: CrawlForge\nDisallow: /second\n");

        var group = RobotsTxtParser.SelectGroup(document, UserAgent);

        Assert.NotNull(group);
        Assert.Equal(new[] { "CrawlForge" }, group.UserAgents);
        Assert.Equal(new[] { "/first", "/second" }, group.Rules.Select(rule => rule.PathPattern));
    }

    [Fact]
    public void MergedGroup_CrawlDelayUsesFirstDeclaredValue()
    {
        var document = _parser.Parse(
            "User-agent: *\nCrawl-delay: 2\n\n" +
            "User-agent: *\nCrawl-delay: 9\n");

        var group = RobotsTxtParser.SelectGroup(document, UserAgent);

        Assert.NotNull(group);
        Assert.Equal(2, group.CrawlDelaySeconds);
    }

    [Fact]
    public void MergedGroup_AllowFromLaterDuplicateBreaksLengthTie()
    {
        var document = _parser.Parse(
            "User-agent: *\nDisallow: /tie\n\n" +
            "User-agent: *\nAllow: /tie\n");

        Assert.True(_parser.Evaluate(document, "https://site.example/tie", UserAgent).Allowed);
    }

    [Fact]
    public void RobotsBlockFindingFactory_SelectsMergedGroupForEvidence()
    {
        var document = _parser.Parse(
            "User-agent: CrawlForge\nDisallow: /elsewhere\n\n" +
            "User-agent: CrawlForge\nDisallow: /blocked\nCrawl-delay: 4\n");
        var verdict = _parser.Evaluate(document, "https://site.example/blocked", UserAgent);
        Assert.False(verdict.Allowed);

        var finding = RobotsBlockFindingFactory.Create(
            11, "https://site.example/blocked", verdict, document, UserAgent, "https://site.example/robots.txt");

        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Contains("\"crawlDelaySeconds\":4", finding.EvidenceJson);
        Assert.Contains("/blocked", finding.EvidenceJson);
    }

    [Fact]
    public void NoMatchingGroup_ReturnsNull()
    {
        var document = _parser.Parse("User-agent: Googlebot\nDisallow: /\n");

        Assert.Null(RobotsTxtParser.SelectGroup(document, UserAgent));
    }
}
