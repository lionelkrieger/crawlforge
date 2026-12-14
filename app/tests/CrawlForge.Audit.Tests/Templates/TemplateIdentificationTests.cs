using CrawlForge.Audit.Templates;
using CrawlForge.Contracts.Audit;
using Xunit;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Unit tests for template identification (§7.20): structural fingerprinting,
/// URL path patterns, grouping, dominant-pattern naming and user renames.
/// </summary>
public sealed class TemplateIdentificationTests
{
    [Fact]
    public void Signature_IgnoresContentAndKeepsStructure()
    {
        var a = DomStructureSignatureBuilder.Compute(
            TemplateTestDom.TemplatePage("https://fixture.test/pages/1", "Alpha"));
        var b = DomStructureSignatureBuilder.Compute(
            TemplateTestDom.TemplatePage("https://fixture.test/pages/2", "Beta"));

        Assert.Equal(a.StructureHash, b.StructureHash);
        Assert.Equal(a.Depth, b.Depth);
        Assert.Equal(a.ClassVocabularyHash, b.ClassVocabularyHash);
        Assert.Equal(a.TagCounts, b.TagCounts);
        Assert.True(a.ElementCount > 0);
        Assert.Contains("article", a.TagCounts);
    }

    [Fact]
    public void Signature_IgnoresTextContentOnly()
    {
        var withText = DomStructureSignatureBuilder.Compute(
            TemplateTestDom.TemplatePage("https://fixture.test/pages/1", "Alpha", paragraphCount: 2));
        var withoutText = DomStructureSignatureBuilder.Compute(
            TemplateTestDom.TemplatePage("https://fixture.test/pages/2", "Beta", paragraphCount: 2));

        Assert.Equal(withText.StructureHash, withoutText.StructureHash);
    }

    [Fact]
    public void Signature_ChangesWithStructure()
    {
        var article = DomStructureSignatureBuilder.Compute(
            TemplateTestDom.TemplatePage("https://fixture.test/pages/1", "Alpha"));
        var landing = DomStructureSignatureBuilder.Compute(
            TemplateTestDom.LandingPage("https://fixture.test/", "Home"));

        Assert.NotEqual(article.StructureHash, landing.StructureHash);
        Assert.False(DomStructureSignatureBuilder.StructuralEquals(article, landing));
    }

    [Fact]
    public void Signature_IsBoundedForDeepTrees()
    {
        var deep = BuildDeepTree(5000);
        var signature = DomStructureSignatureBuilder.Compute(deep);

        Assert.True(signature.ElementCount <= DomStructureSignatureBuilder.MaxNodes);
        Assert.True(signature.TagOutline.Length <= DomStructureSignatureBuilder.MaxOutlineChars);
        Assert.Equal(5000, signature.Depth);
    }

    [Fact]
    public void PathPattern_CollapsesVariableSegments()
    {
        Assert.Equal("/pages/*", UrlPathPattern.Extract("https://fixture.test/pages/12").Pattern);
        Assert.Equal("/pages/*", UrlPathPattern.Extract("https://fixture.test/pages/abc").Pattern);
        Assert.Equal("/blog/*/*", UrlPathPattern.Extract("https://fixture.test/blog/2026/01").Pattern);
        Assert.Equal("/", UrlPathPattern.Extract("https://fixture.test/").Pattern);
    }

    [Fact]
    public void PathPattern_ReportsDepthAndQueryParameters()
    {
        var facts = UrlPathPattern.Extract("https://fixture.test/pages/1?utm_source=news&id=7");

        Assert.Equal(2, facts.Depth);
        Assert.True(facts.HasQuery);
        Assert.Equal(["id", "utm_source"], facts.QueryParameterNames);
    }

    [Fact]
    public void PathPattern_HandlesNonHttpUrls()
    {
        var facts = UrlPathPattern.Extract("not-a-url");

        Assert.Equal("/", facts.Pattern);
        Assert.Equal(0, facts.Depth);
        Assert.False(facts.HasQuery);
    }

    [Fact]
    public void IsVariable_DetectsIdentifiersAndNumbers()
    {
        Assert.True(UrlPathPattern.IsVariable("12345"));
        Assert.True(UrlPathPattern.IsVariable("2026-01-02"));
        Assert.True(UrlPathPattern.IsVariable("01J5XYZABCDEFGHJKMNPQRSTVW"));
        Assert.True(UrlPathPattern.IsVariable("deadbeefdeadbeefdeadbeefdeadbeef"));
        Assert.False(UrlPathPattern.IsVariable("pages"));
        Assert.False(UrlPathPattern.IsVariable("about-us"));
    }

    [Fact]
    public void Identify_GroupsPagesSharingSignatureAndPattern()
    {
        var identifier = new TemplateIdentifier();
        var groups = identifier.Identify(
        [
            TemplateTestDtos.Fingerprint(1, "https://fixture.test/pages/1", "sig-a"),
            TemplateTestDtos.Fingerprint(2, "https://fixture.test/pages/2", "sig-a"),
            TemplateTestDtos.Fingerprint(3, "https://fixture.test/blog/1", "sig-b"),
        ]);

        var pages = Assert.Single(groups, g => g.TemplateKey == "/pages/*");
        Assert.Equal(2, pages.MemberCount);
        Assert.Equal(["/pages/*"], pages.DominantPathPatterns);
    }

    [Fact]
    public void Identify_KeepsDistinctTemplatesApart()
    {
        var identifier = new TemplateIdentifier();
        var groups = identifier.Identify(
        [
            TemplateTestDtos.Fingerprint(1, "https://fixture.test/pages/1", "sig-a"),
            TemplateTestDtos.Fingerprint(2, "https://fixture.test/pages/2", "sig-a"),
            TemplateTestDtos.Fingerprint(3, "https://fixture.test/blog/1", "sig-b"),
            TemplateTestDtos.Fingerprint(4, "https://fixture.test/blog/2", "sig-b"),
        ]);

        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, g => g.TemplateKey == "/pages/*" && g.MemberCount == 2);
        Assert.Contains(groups, g => g.TemplateKey == "/blog/*" && g.MemberCount == 2);
    }

    [Fact]
    public void Identify_AppliesUserRenames()
    {
        var identifier = new TemplateIdentifier(new TemplateIdentificationOptions(
            Renames: new Dictionary<string, string> { ["/pages/*"] = "Paginated article" }));
        var groups = identifier.Identify(
        [
            TemplateTestDtos.Fingerprint(1, "https://fixture.test/pages/1", "sig-a"),
            TemplateTestDtos.Fingerprint(2, "https://fixture.test/pages/2", "sig-a"),
        ]);

        var group = Assert.Single(groups);
        Assert.Equal("/pages/*", group.TemplateKey);
        Assert.Equal("Paginated article", group.TemplateName);
        Assert.True(group.Renamed);
    }

    [Fact]
    public void Identify_OmitsSingletonsByDefault()
    {
        var identifier = new TemplateIdentifier();
        var groups = identifier.Identify(
        [
            TemplateTestDtos.Fingerprint(1, "https://fixture.test/pages/1", "sig-a"),
            TemplateTestDtos.Fingerprint(2, "https://fixture.test/pages/2", "sig-a"),
            TemplateTestDtos.Fingerprint(3, "https://fixture.test/unique", "sig-c"),
        ]);

        Assert.Single(groups);
        Assert.Equal(2, groups[0].MemberCount);
    }

    [Fact]
    public void Assign_CoversEveryUrlIncludingSingletons()
    {
        var identifier = new TemplateIdentifier();
        var assignments = identifier.Assign(
        [
            TemplateTestDtos.Fingerprint(1, "https://fixture.test/pages/1", "sig-a"),
            TemplateTestDtos.Fingerprint(2, "https://fixture.test/pages/2", "sig-a"),
            TemplateTestDtos.Fingerprint(3, "https://fixture.test/unique", "sig-c"),
        ]);

        Assert.Equal(3, assignments.Count);
        Assert.All(assignments, a => Assert.False(string.IsNullOrWhiteSpace(a.TemplateKey)));
    }

    [Fact]
    public void Identify_EmptyInput_ReturnsEmpty()
    {
        var identifier = new TemplateIdentifier();
        Assert.Empty(identifier.Identify([]));
        Assert.Empty(identifier.Assign([]));
    }

    private static DomDocument BuildDeepTree(int depth)
    {
        DomNode current = TemplateTestDom.Node("div");
        for (var i = 0; i < depth; i++)
        {
            current = TemplateTestDom.Node("div", children: [current]);
        }

        return TemplateTestDom.Document("https://fixture.test/deep", current);
    }
}
