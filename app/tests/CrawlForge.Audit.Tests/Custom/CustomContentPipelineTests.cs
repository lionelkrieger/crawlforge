using System.Text.Json;
using CrawlForge.Audit.Custom;
using CrawlForge.Audit.Tests.Custom.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Custom;

/// <summary>
/// Per-audit custom content pipeline + single-URL preview (FS-CRAWL-001
/// §7.9/§7.16/§7.17; criteria #24/#30/#31).
/// </summary>
/// <remarks>
/// The pipeline is the engine-side call the Host/Execution wiring seam
/// (WP-12-18) drops in so the richer configuration document reaches the real
/// engines. These tests prove its source selection, path scoping, rendering
/// gate, snippet timeout override and failure isolation over real contexts.
/// </remarks>
public sealed class CustomContentPipelineTests
{
    private static PageAuditContext Context(DomDocument? document, DomDocument? rendered = null, RenderMode mode = RenderMode.None) =>
        CustomContextFactory.Context(document: document, renderedDocument: rendered, renderingMode: mode);

    [Fact]
    public async Task EmptyOrMalformedPayload_YieldsEmptyOutcome()
    {
        foreach (string? json in new string?[] { null, "", "   ", "not-json", "[]" })
        {
            CustomContentOutcome outcome = await new CustomContentPipeline().RunAsync(
                Context(CustomDomBuilder.Document(CustomContextFactory.PageUrl, CustomDomBuilder.Page("P", Array.Empty<DomNode>()))), json);
            Assert.True(outcome.Values.Count == 0 && outcome.Matches.Count == 0 && outcome.Snippets.Count == 0);
            Assert.Empty(outcome.Diagnostics);
        }
    }

    [Fact]
    public async Task PathScope_FromPayload_ExcludesNonMatchingPage()
    {
        DomDocument document = CustomDomBuilder.Document(
            CustomContextFactory.PageUrl,
            CustomDomBuilder.Page("Scoped", new[] { CustomDomBuilder.Text("p", "value") }));

        const string json = """
            { "rules": [ { "name": "scoped", "selector": "p", "pathInclude": ["/blog"] } ] }
            """;

        CustomContentOutcome outcome = await new CustomContentPipeline().RunAsync(Context(document), json);

        Assert.Empty(outcome.Values);
        Assert.Contains(outcome.Diagnostics, d => d.ItemKey == "scoped" && d.Kind == CustomDiagnosticKinds.OutOfScope);
    }

    [Fact]
    public async Task Snippets_AreSkipped_WhenRenderingModeIsNone()
    {
        DomDocument document = CustomDomBuilder.Document(
            CustomContextFactory.PageUrl,
            CustomDomBuilder.Page("Snippet", new[] { CustomDomBuilder.Text("p", "value") }));

        const string json = """
            { "snippets": [ { "key": "s1", "name": "S", "javascript": "cf.submit('v', 1);" } ] }
            """;

        CustomContentOutcome outcome = await new CustomContentPipeline().RunAsync(Context(document), json);

        Assert.Empty(outcome.Snippets);
        Assert.Empty(outcome.Diagnostics);
    }

    [Fact]
    public async Task SnippetTimeoutOverride_FromPayload_IsHonoured()
    {
        DomDocument rendered = CustomDomBuilder.Document(
            CustomContextFactory.PageUrl,
            CustomDomBuilder.Page("Snippet", new[] { CustomDomBuilder.Text("p", "value") }));

        const string json = """
            { "snippets": [ { "key": "loop", "name": "Loop", "javascript": "while (true) {}", "timeoutMs": 50 } ] }
            """;

        CustomContentOutcome outcome = await new CustomContentPipeline().RunAsync(Context(null, rendered, RenderMode.Always), json);

        SnippetResultDraft draft = Assert.Single(outcome.Snippets);
        Assert.Equal("[]", draft.RowsJson);
        Assert.Contains(outcome.Diagnostics, d => d.ItemKey == "loop" && d.Kind == CustomDiagnosticKinds.Timeout);
    }

    [Fact]
    public async Task PayloadOptions_MergeOntoCompositionDefaults()
    {
        var defaults = new CustomExtractionOptions { MaxValuesPerPage = 7, DefaultValueMaxLength = 11, RuleTimeout = TimeSpan.FromSeconds(3) };
        var payload = new CustomDefinitionPayload(
            [new CustomExtractionRuleConfig("r", "p", ExtractedValueType.Text, AllowMultiple: true)],
            [],
            []);

        CustomExtractionOptions merged = payload.MergeExtractionOptions(defaults);

        Assert.Equal(7, merged.MaxValuesPerPage);
        Assert.Equal(11, merged.DefaultValueMaxLength);
        Assert.Equal(TimeSpan.FromSeconds(3), merged.RuleTimeout);
        Assert.Empty(merged.PathScopes);
        Assert.Empty(merged.RuleSources);
    }

    [Fact]
    public async Task Preview_RunsOneRuleOverSampleHtml()
    {
        const string html = "<html><body><span class='price'>19.99</span></body></html>";

        CustomExtractionResult result = await CustomRulePreview.PreviewExtractionAsync(
            html, "https://example.com/products/item", "/products/item",
            new CustomExtractionRule("price", ".price", ExtractedValueType.Number));

        ExtractedValueDraft value = Assert.Single(result.Values);
        Assert.Equal("price", value.RuleName);
        Assert.Equal(19.99m, JsonSerializer.Deserialize<decimal>(value.ValueJson!));
    }

    [Fact]
    public async Task Preview_SearchItem_WithNegativeTerms()
    {
        const string html = "<html><body><p>deal — sold out</p></body></html>";

        var options = new CustomSearchOptions
        {
            NegativeTerms = new Dictionary<string, IReadOnlyList<string>> { ["deal"] = ["sold out"] }
        };
        CustomSearchResult result = await CustomRulePreview.PreviewSearchAsync(
            html, "https://example.com/products/item", "/products/item",
            new CustomSearchItem("deal", "deal"), options: options);

        Assert.Equal(0, Assert.Single(result.Matches).MatchCount);
    }

    [Fact]
    public async Task Preview_Snippet_RequiresRenderingMode()
    {
        const string html = "<html><body><p>value</p></body></html>";

        JsSnippetRunResult result = await CustomRulePreview.PreviewSnippetAsync(
            html, "https://example.com/pages/x", "/pages/x",
            new JsSnippetDefinition("s1", "S", "cf.submit('v', 1);"), renderingMode: RenderMode.None);

        SnippetResultDraft draft = Assert.Single(result.Results);
        Assert.Equal("[]", draft.RowsJson);
        Assert.Contains(result.Diagnostics, d => d.Kind == CustomDiagnosticKinds.OutOfScope);
    }
}
