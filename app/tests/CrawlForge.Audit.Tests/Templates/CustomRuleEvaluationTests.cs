using System.Text.Json;
using CrawlForge.Audit.CustomRules;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Unit tests for the custom issue rules engine (§7.5/§7.6; CAP-H-172):
/// user-defined match conditions produce findings with rule evidence, at page
/// and site scope.
/// </summary>
public sealed class CustomRulesEngineTests
{
    private static PageAuditContext ContextFor(UrlRecordDto url, DomDocument document) => new(
        AuditId: 42,
        Url: url,
        Configuration: null!,
        Fetch: null,
        Document: document,
        RenderedDocument: null,
        ScopedText: null,
        CapturedRequests: null);

    private static PageAuditContext TitleContext(string title, string url = "https://fixture.test/pages/one") =>
        ContextFor(
            TemplateTestDtos.Url(1, 42, url),
            TemplateTestDom.TemplatePage(url, title));

    [Fact]
    public void PresentCondition_FiresOnTitle()
    {
        var rule = new CustomIssueRule(
            "has-title",
            "Has title",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present)]);

        var match = new CustomRuleEvaluator().Evaluate(rule, TitleContext("A title"));

        Assert.True(match.Matched);
        Assert.Equal("custom.has-title", match.RuleKey);
        Assert.Equal("Title", match.Conditions[0].Field.ToString());
    }

    [Fact]
    public void AbsentCondition_FiresOnMissingTitle()
    {
        var rule = new CustomIssueRule(
            "missing-title",
            "Missing title",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Absent)]);

        var evaluator = new CustomRuleEvaluator();
        var document = TemplateTestDom.TemplatePage("https://fixture.test/pages/one", "");
        var context = ContextFor(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one"), document);

        Assert.True(evaluator.Evaluate(rule, context).Matched);
        Assert.False(evaluator.Evaluate(rule, TitleContext("Present")).Matched);
    }

    [Fact]
    public void ContainsCondition_IsCaseInsensitiveByDefault()
    {
        var rule = new CustomIssueRule(
            "brand-title",
            "Brand title",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Contains, "ACME")]);

        Assert.True(new CustomRuleEvaluator().Evaluate(rule, TitleContext("Welcome to acme")).Matched);
        Assert.False(new CustomRuleEvaluator().Evaluate(rule, TitleContext("Other")).Matched);
    }

    [Fact]
    public void RegexCondition_MatchesTitle()
    {
        var rule = new CustomIssueRule(
            "numeric-title",
            "Numeric title",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Regex, @"^\d+")]);

        var evaluator = new CustomRuleEvaluator();
        Assert.True(evaluator.Evaluate(rule, TitleContext("2026 report")).Matched);
        Assert.False(evaluator.Evaluate(rule, TitleContext("Report 2026")).Matched);
    }

    [Fact]
    public void NumericOperators_CompareWordCount()
    {
        var thin = new CustomIssueRule(
            "thin",
            "Thin page",
            [new CustomRuleCondition(CustomRuleField.WordCount, CustomRuleOperator.LessThan, "50")]);

        var evaluator = new CustomRuleEvaluator();
        var thinContext = ContextFor(
            TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/one"),
            TemplateTestDom.TemplatePage("https://fixture.test/pages/one", "T"));

        var match = evaluator.Evaluate(thin, thinContext);
        Assert.True(match.Matched);
        Assert.True(match.Conditions[0].Matched);
    }

    [Fact]
    public void BetweenCondition_UsesBothBounds()
    {
        var rule = new CustomIssueRule(
            "mid-depth",
            "Mid depth",
            [new CustomRuleCondition(CustomRuleField.PathDepth, CustomRuleOperator.Between, "1", "3")]);

        var evaluator = new CustomRuleEvaluator();
        var shallow = evaluator.Evaluate(rule, TitleContext("T", "https://fixture.test/one"));
        var deep = evaluator.Evaluate(rule, TitleContext("T", "https://fixture.test/a/b/c/d"));

        Assert.True(shallow.Matched);
        Assert.False(deep.Matched);
    }

    [Fact]
    public void InSetCondition_MatchesAnyEntry()
    {
        var rule = new CustomIssueRule(
            "section",
            "Section",
            [new CustomRuleCondition(CustomRuleField.Path, CustomRuleOperator.InSet, "/about,/contact")]);

        var evaluator = new CustomRuleEvaluator();
        Assert.True(evaluator.Evaluate(rule, TitleContext("T", "https://fixture.test/about")).Matched);
        Assert.False(evaluator.Evaluate(rule, TitleContext("T", "https://fixture.test/blog/1")).Matched);
    }

    [Fact]
    public void AllMode_RequiresEveryCondition()
    {
        var rule = new CustomIssueRule(
            "strict",
            "Strict",
            [
                new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present),
                new CustomRuleCondition(CustomRuleField.Indexable, CustomRuleOperator.Equals, "True"),
            ],
            CustomRuleMatchMode.All);

        var evaluator = new CustomRuleEvaluator();
        Assert.True(evaluator.Evaluate(rule, TitleContext("T", "https://fixture.test/pages/one")).Matched);
    }

    [Fact]
    public void AnyMode_RequiresOneCondition()
    {
        var rule = new CustomIssueRule(
            "loose",
            "Loose",
            [
                new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present),
                new CustomRuleCondition(CustomRuleField.PathDepth, CustomRuleOperator.GreaterThan, "9"),
            ],
            CustomRuleMatchMode.Any);

        Assert.True(new CustomRuleEvaluator().Evaluate(rule, TitleContext("T")).Matched);
    }

    [Fact]
    public void TemplateCondition_ReadsOptionMap()
    {
        var rule = new CustomIssueRule(
            "template-pages",
            "Template pages",
            [new CustomRuleCondition(CustomRuleField.TemplateKey, CustomRuleOperator.Equals, "/pages/*")]);

        var options = new CustomRuleOptions(
            TemplateKeys: new Dictionary<long, string> { [1] = "/pages/*" });
        var match = new CustomRuleEvaluator().Evaluate(rule, TitleContext("T"), options);

        Assert.True(match.Matched);
        Assert.Equal("/pages/*", match.Conditions[0].Actual);
    }

    [Fact]
    public void SegmentCondition_ReadsMembershipMap()
    {
        var rule = new CustomIssueRule(
            "in-segment",
            "In segment",
            [new CustomRuleCondition(CustomRuleField.SegmentMembership, CustomRuleOperator.Equals, "True")]);

        var options = new CustomRuleOptions(
            SegmentMembers: new Dictionary<long, bool> { [1] = true });

        Assert.True(new CustomRuleEvaluator().Evaluate(rule, TitleContext("T"), options).Matched);
        Assert.False(new CustomRuleEvaluator().Evaluate(rule, TitleContext("T")).Matched);
    }

    [Fact]
    public void Validate_ReportsInvalidConditions()
    {
        var rule = new CustomIssueRule(
            "broken",
            "Broken",
            [
                new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Contains, ""),
                new CustomRuleCondition(CustomRuleField.PathDepth, CustomRuleOperator.Between, "x", "y"),
                new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Regex, "("),
            ]);

        var diagnostics = CustomRuleEvaluator.Validate(rule);
        Assert.Equal(3, diagnostics.Count);
    }

    [Fact]
    public void Validate_ReportsRuleWithoutConditions()
    {
        var rule = new CustomIssueRule("empty", "Empty", []);
        Assert.Single(CustomRuleEvaluator.Validate(rule));
    }

    [Fact]
    public void Finding_CarriesRuleEvidence()
    {
        var rule = new CustomIssueRule(
            "has-title",
            "Has title",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present)],
            CustomRuleMatchMode.All,
            FindingSeverity.Notice);

        var match = new CustomRuleEvaluator().Evaluate(rule, TitleContext("A title"));
        var finding = CustomRuleFinding.ForMatch(rule, match);

        Assert.Equal("custom.has-title", finding.RuleKey);
        Assert.Equal(FindingSeverity.Notice, finding.Severity);
        Assert.Equal(AuditCategory.Custom, finding.Category);
        Assert.Equal(1, finding.UrlId);

        using var document = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal("custom.has-title", document.RootElement.GetProperty("ruleKey").GetString());
        Assert.Equal("Has title", document.RootElement.GetProperty("ruleName").GetString());
        Assert.Equal("All", document.RootElement.GetProperty("matchMode").GetString());
        Assert.Equal("Present", document.RootElement.GetProperty("conditions")[0].GetProperty("op").GetString());
        Assert.True(document.RootElement.GetProperty("conditions")[0].GetProperty("matched").GetBoolean());
    }

    [Fact]
    public async Task Host_FiresOnUserRule()
    {
        var rule = new CustomIssueRule(
            "internal-host",
            "Internal host",
            [new CustomRuleCondition(CustomRuleField.Host, CustomRuleOperator.Equals, "fixture.test")]);

        var host = new CustomRuleHost([rule]);
        Assert.Equal(["custom.internal-host"], host.SupportedRuleKeys);

        var findings = await host.AnalyzeAsync(TitleContext("T"));
        var finding = Assert.Single(findings);
        Assert.Equal("custom.internal-host", finding.RuleKey);
    }

    [Fact]
    public async Task Host_SkipsDisabledAndSiteScopedRules()
    {
        var rules = new[]
        {
            new CustomIssueRule("on", "On", [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present)]),
            new CustomIssueRule("off", "Off", [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present)], Enabled: false),
            new CustomIssueRule("site", "Site", [new CustomRuleCondition(CustomRuleField.Url, CustomRuleOperator.Present)], Scope: CustomRuleScope.Site),
        };

        var host = new CustomRuleHost(rules);
        Assert.Equal(["custom.on"], host.SupportedRuleKeys);
        var findings = await host.AnalyzeAsync(TitleContext("T"));
        Assert.Single(findings);
    }

    [Fact]
    public void SiteEvaluator_ReadsAggregateValues()
    {
        var rule = new CustomIssueRule(
            "many-errors",
            "Many errors",
            [new CustomRuleCondition(CustomRuleField.StructuredDataErrorCount, CustomRuleOperator.GreaterThan, "5")],
            Scope: CustomRuleScope.Site);

        var evaluator = new CustomRuleSiteEvaluator();
        var values = new Dictionary<string, double>
        {
            [CustomRuleSiteEvaluator.SiteValueKey(CustomRuleField.StructuredDataErrorCount)] = 12,
        };

        var match = evaluator.Evaluate(rule, values);
        Assert.True(match.Matched);
        Assert.Equal("12", match.Conditions[0].Actual);
        Assert.Equal(0, match.UrlId);
    }

    [Fact]
    public void SiteEvaluator_DoesNotFireBelowThreshold()
    {
        var rule = new CustomIssueRule(
            "many-errors",
            "Many errors",
            [new CustomRuleCondition(CustomRuleField.StructuredDataErrorCount, CustomRuleOperator.GreaterThan, "5")],
            Scope: CustomRuleScope.Site);

        var evaluator = new CustomRuleSiteEvaluator();
        var match = evaluator.Evaluate(
            rule,
            new Dictionary<string, double> { ["structuredDataErrorCount"] = 2 });

        Assert.False(match.Matched);
    }
}
