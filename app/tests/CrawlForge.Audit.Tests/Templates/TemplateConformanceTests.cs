using System.Text.Json;
using CrawlForge.Audit.CustomRules;
using CrawlForge.Audit.Segmentation;
using CrawlForge.Audit.Templates;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Contract-conformance tests for the WP-12-05 wire payloads: template rows,
/// template-level issue groups, template-level performance aggregates, segment
/// definitions and custom issue rules. Each test asserts the exact camelCase
/// shape the locked consumers expect, and proves the template group-stability
/// invariant across re-audits.
/// </summary>
public sealed class TemplateConformanceTests
{
    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [Fact]
    public void TemplateRowWireShape_IsCamelCaseAndStable()
    {
        var group = new TemplateGroup(
            TemplateKey: "/pages/*",
            TemplateName: "/pages/*",
            MemberCount: 2,
            Members:
            [
                new TemplateGroupMember(1, "https://fixture.test/pages/one", "/pages/*"),
                new TemplateGroupMember(2, "https://fixture.test/pages/two", "/pages/*"),
            ],
            DominantPathPatterns: ["/pages/*"],
            SignatureHashes: ["abcdef0123456789"],
            Renamed: false);

        var json = TemplateJson.Serialize(group);
        var root = Parse(json);

        Assert.Equal("/pages/*", root.GetProperty("templateKey").GetString());
        Assert.Equal("/pages/*", root.GetProperty("templateName").GetString());
        Assert.Equal(2, root.GetProperty("memberCount").GetInt32());
        Assert.False(root.GetProperty("renamed").GetBoolean());
        Assert.Equal("abcdef0123456789", root.GetProperty("signatureHashes")[0].GetString());

        var members = root.GetProperty("members");
        Assert.Equal(2, members.GetArrayLength());
        Assert.Equal(1, members[0].GetProperty("urlId").GetInt64());
        Assert.Equal("https://fixture.test/pages/one", members[0].GetProperty("url").GetString());
        Assert.Equal("/pages/*", members[0].GetProperty("pathPattern").GetString());
    }

    [Fact]
    public void TemplateIssueGroupWireShape_CarriesRuleEvidence()
    {
        var group = new TemplateIssueGroup(
            TemplateKey: "/pages/*",
            TemplateName: "/pages/*",
            RuleKey: "content.duplicate-title",
            Category: AuditCategory.Content,
            Severity: FindingSeverity.Warning,
            AffectedUrlCount: 2,
            FindingCount: 2,
            AffectedUrls:
            [
                new TemplateIssueUrl(1, "https://fixture.test/pages/one"),
                new TemplateIssueUrl(2, "https://fixture.test/pages/two"),
            ]);

        var json = TemplateJson.Serialize(group);
        var root = Parse(json);

        Assert.Equal("/pages/*", root.GetProperty("templateKey").GetString());
        Assert.Equal("content.duplicate-title", root.GetProperty("ruleKey").GetString());
        Assert.Equal((int)AuditCategory.Content, root.GetProperty("category").GetInt32());
        Assert.Equal((int)FindingSeverity.Warning, root.GetProperty("severity").GetInt32());
        Assert.Equal(2, root.GetProperty("affectedUrlCount").GetInt32());
        Assert.Equal(2, root.GetProperty("findingCount").GetInt32());
        Assert.Equal(1, root.GetProperty("affectedUrls")[0].GetProperty("urlId").GetInt64());
    }

    [Fact]
    public void TemplatePerformanceAggregateWireShape_CarriesMetricStats()
    {
        var aggregate = new TemplateMetricAggregate(
            TemplateKey: "/pages/*",
            TemplateName: "/pages/*",
            MetricKey: "largest-contentful-paint",
            SampleCount: 2,
            Average: 1500,
            Minimum: 1200,
            Maximum: 1800,
            Median: 1500,
            WorstUrlId: 2,
            WorstUrl: "https://fixture.test/pages/two");

        var json = TemplateJson.Serialize(aggregate);
        var root = Parse(json);

        Assert.Equal("largest-contentful-paint", root.GetProperty("metricKey").GetString());
        Assert.Equal(2, root.GetProperty("sampleCount").GetInt32());
        Assert.Equal(1500d, root.GetProperty("average").GetDouble());
        Assert.Equal(1200d, root.GetProperty("minimum").GetDouble());
        Assert.Equal(1800d, root.GetProperty("maximum").GetDouble());
        Assert.Equal(1500d, root.GetProperty("median").GetDouble());
        Assert.Equal(2, root.GetProperty("worstUrlId").GetInt64());
        Assert.Equal("https://fixture.test/pages/two", root.GetProperty("worstUrl").GetString());
    }

    [Fact]
    public void SegmentWireShape_IsCamelCase()
    {
        var segment = new SegmentDefinition(
            "pages",
            "Pages",
            [new SegmentRule(SegmentRuleKind.PathPattern, "/pages/*")],
            [new SegmentRule(SegmentRuleKind.Indexable, "false")]);

        var json = SegmentJson.Serialize(segment);
        var root = Parse(json);

        Assert.Equal("pages", root.GetProperty("key").GetString());
        Assert.Equal("Pages", root.GetProperty("name").GetString());
        Assert.Equal(1, root.GetProperty("include").GetArrayLength());
        Assert.Equal((int)SegmentRuleKind.PathPattern, root.GetProperty("include")[0].GetProperty("kind").GetInt32());
        Assert.Equal("/pages/*", root.GetProperty("include")[0].GetProperty("value").GetString());
        Assert.Equal(1, root.GetProperty("exclude").GetArrayLength());
        Assert.Equal((int)SegmentRuleKind.Indexable, root.GetProperty("exclude")[0].GetProperty("kind").GetInt32());
    }

    [Fact]
    public void CustomRuleWireShape_IsCamelCase()
    {
        var rule = new CustomIssueRule(
            "missing-h1",
            "Missing H1",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present)],
            CustomRuleMatchMode.All,
            FindingSeverity.Warning,
            AuditCategory.Custom,
            CustomRuleScope.Page);

        var json = CustomRuleJson.Serialize(rule);
        var root = Parse(json);

        Assert.Equal("missing-h1", root.GetProperty("key").GetString());
        Assert.Equal("Missing H1", root.GetProperty("name").GetString());
        Assert.Equal((int)CustomRuleMatchMode.All, root.GetProperty("matchMode").GetInt32());
        Assert.Equal((int)FindingSeverity.Warning, root.GetProperty("severity").GetInt32());
        Assert.Equal((int)CustomRuleScope.Page, root.GetProperty("scope").GetInt32());
        Assert.Equal((int)CustomRuleField.Title, root.GetProperty("conditions")[0].GetProperty("field").GetInt32());
        Assert.Equal((int)CustomRuleOperator.Present, root.GetProperty("conditions")[0].GetProperty("operator").GetInt32());
    }

    /// <summary>
    /// The segment-payload conformance test named by the phase-12 plan
    /// (<c>SegmentConformanceTests</c>): the saved-segment wire shape and the
    /// segment-filtered query contract.
    /// </summary>
    [Fact]
    public void SegmentConformance_PickerContract()
    {
        var segment = new SegmentDefinition(
            "pages",
            "Pages",
            [new SegmentRule(SegmentRuleKind.PathPattern, "/pages/*")],
            [new SegmentRule(SegmentRuleKind.Indexable, "false")]);

        var evaluator = new SegmentEvaluator();
        var matches = evaluator.Evaluate(
            segment,
            [SegmentCandidateFactory.FromUrlRecord(TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/1"))]);

        var match = Assert.Single(matches);
        Assert.True(match.Included);
        Assert.Equal("pages", match.SegmentKey);
        Assert.Equal("PathPattern:/pages/*", match.MatchedInclude[0]);
    }

    /// <summary>
    /// The custom-issue-rule conformance test named by the phase-12 plan
    /// (<c>CustomIssueRuleConformanceTests</c>): a rule definition produces a
    /// finding carrying its rule evidence.
    /// </summary>
    [Fact]
    public void CustomRulesConformance_FindingCarriesRuleEvidence()
    {
        var rule = new CustomIssueRule(
            "title-too-long",
            "Title too long",
            [new CustomRuleCondition(CustomRuleField.Title, CustomRuleOperator.Present)],
            CustomRuleMatchMode.All,
            FindingSeverity.Warning,
            AuditCategory.Custom,
            CustomRuleScope.Page);

        var match = new CustomRuleEvaluator().Evaluate(
            rule,
            ContextWithTitle("A very long title"));
        var finding = CustomRuleFinding.ForMatch(rule, match);

        Assert.Equal("custom.title-too-long", finding.RuleKey);

        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal("custom.title-too-long", evidence.RootElement.GetProperty("ruleKey").GetString());
        Assert.Equal("Title too long", evidence.RootElement.GetProperty("ruleName").GetString());
        Assert.Equal("Present", evidence.RootElement.GetProperty("conditions")[0].GetProperty("op").GetString());
    }

    private static PageAuditContext ContextWithTitle(string title) =>
        new(
            AuditId: 42,
            Url: TemplateTestDtos.Url(1, 42, "https://fixture.test/pages/1"),
            Configuration: null!,
            Fetch: null,
            Document: TemplateTestDom.TemplatePage("https://fixture.test/pages/1", title),
            RenderedDocument: null,
            ScopedText: null,
            CapturedRequests: null);

    /// <summary>
    /// The contract conformance target: template groups are STABLE across
    /// re-audits. Two pages built from the same template (different content)
    /// group together; re-identifying twice yields identical groups; and a
    /// shuffled input order yields the same groups (deterministic ordering).
    /// </summary>
    [Fact]
    public void TemplateGroups_AreStableAcrossReAudits()
    {
        var first = TemplateTestDom.TemplatePage("https://fixture.test/pages/one", "First");
        var second = TemplateTestDom.TemplatePage("https://fixture.test/pages/two", "Second");
        var landing = TemplateTestDom.LandingPage("https://fixture.test/", "Home");

        var fingerprints = new[]
        {
            TemplateTestDtos.Fingerprint(1, first),
            TemplateTestDtos.Fingerprint(2, second),
            TemplateTestDtos.Fingerprint(3, landing),
        };

        var identifier = new TemplateIdentifier();
        var firstRun = identifier.Identify(fingerprints);
        var secondRun = identifier.Identify(fingerprints);
        var shuffledRun = identifier.Identify(fingerprints.OrderByDescending(f => f.UrlId).ToArray());

        Assert.Equal(SerializeGroups(firstRun), SerializeGroups(secondRun));
        Assert.Equal(SerializeGroups(firstRun), SerializeGroups(shuffledRun));

        var pagesTemplate = Assert.Single(firstRun, g => g.TemplateKey == "/pages/*");
        Assert.Equal(2, pagesTemplate.MemberCount);
        Assert.Equal([1, 2], pagesTemplate.Members.Select(m => m.UrlId).ToArray());

        // Content differences do not change the structural signature.
        Assert.Equal(
            DomStructureSignatureBuilder.Compute(first).StructureHash,
            DomStructureSignatureBuilder.Compute(second).StructureHash);
        Assert.NotEqual(
            DomStructureSignatureBuilder.Compute(first).StructureHash,
            DomStructureSignatureBuilder.Compute(landing).StructureHash);
    }

    /// <summary>
    /// A re-audit that adds a new page to an existing template keeps the
    /// template key and the existing members' assignments unchanged.
    /// </summary>
    [Fact]
    public void TemplateAssignment_IsStableWhenTemplateGainsAPage()
    {
        var identifier = new TemplateIdentifier();
        var initial = identifier.Assign(
        [
            TemplateTestDtos.Fingerprint(1, TemplateTestDom.TemplatePage("https://fixture.test/pages/one", "One")),
        ]);

        var after = identifier.Assign(
        [
            TemplateTestDtos.Fingerprint(1, TemplateTestDom.TemplatePage("https://fixture.test/pages/one", "One")),
            TemplateTestDtos.Fingerprint(2, TemplateTestDom.TemplatePage("https://fixture.test/pages/two", "Two")),
        ]);

        var before = Assert.Single(initial);
        var afterEntry = Assert.Single(after, a => a.UrlId == 1);
        Assert.Equal(before.TemplateKey, afterEntry.TemplateKey);
        Assert.Equal(before.TemplateName, afterEntry.TemplateName);
        Assert.Equal("/pages/*", before.TemplateKey);
    }

    private static string SerializeGroups(IReadOnlyList<TemplateGroup> groups) =>
        TemplateJson.Serialize(groups.Select(g => new
        {
            g.TemplateKey,
            g.TemplateName,
            g.MemberCount,
            Members = g.Members.Select(m => new { m.UrlId, m.Url, m.PathPattern }).ToArray(),
            g.DominantPathPatterns,
            g.SignatureHashes,
        }).ToArray());
}
