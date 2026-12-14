using System.Globalization;
using CrawlForge.Audit.Custom;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Custom;

/// <summary>
/// WP-12-07 dynamic-column conformance (FS-CRAWL-001 §7.9/§7.17, §8.2/§8.4/§8.7;
/// criterion #33). The workpiece's named contract test
/// <c>DynamicColumnConformanceTests</c>.
/// </summary>
/// <remarks>
/// The REAL <see cref="DynamicColumnSchema"/> is the same producer the export
/// dataset reader and the URL-explorer query builder consume. These tests pin
/// the descriptor contract — namespaced keys, ordinal-stable expansion to the
/// busiest page, typed columns, invalid values keeping their column — and the
/// two consumer projections: the locked query-builder field name
/// (<c>extract:&lt;ruleKey&gt;:&lt;column&gt;</c> / <c>snippet:&lt;key&gt;:&lt;column&gt;</c>)
/// and the export column header (<c>custom.&lt;rule&gt;[.ordinal]</c> with the
/// <c>[n]</c> label). The live explorer/query-builder wiring is WP-12-18's seam.
/// </remarks>
public sealed class DynamicColumnConformanceTests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Fact]
    public void SingleValuedRules_ProduceOneColumn_PerRule_InOrder()
    {
        var rules = new[]
        {
            new CustomExtractionRule("price", ".price", ExtractedValueType.Number),
            new CustomExtractionRule("inStock", ".stock", ExtractedValueType.Boolean)
        };
        var values = new[]
        {
            new ExtractedValueDraft("price", 0, "19.99", ExtractedValueType.Number, false, false),
            new ExtractedValueDraft("inStock", 0, "true", ExtractedValueType.Boolean, false, false)
        };

        IReadOnlyList<DynamicColumnDescriptor> columns = DynamicColumnSchema.BuildExtractionColumns(rules, values);

        Assert.Equal(2, columns.Count);
        Assert.Equal("custom.price", columns[0].Key);
        Assert.Equal("number", columns[0].ValueType);
        Assert.Equal("price", columns[0].Source);
        Assert.Equal(0, columns[0].Ordinal);
        Assert.Equal("custom.inStock", columns[1].Key);
        Assert.Equal("boolean", columns[1].ValueType);
    }

    [Fact]
    public void MultiValuedRule_ExpandsToTheBusiestPage_WithStableOrdinals()
    {
        var rules = new[] { new CustomExtractionRule("tags", "li", ExtractedValueType.Text, AllowMultiple: true) };
        var values = new[]
        {
            // Page A: two values
            new ExtractedValueDraft("tags", 0, "\"a\"", ExtractedValueType.Text, false, false),
            new ExtractedValueDraft("tags", 1, "\"b\"", ExtractedValueType.Text, false, false),
            // Page B: three values (busiest)
            new ExtractedValueDraft("tags", 0, "\"c\"", ExtractedValueType.Text, false, false),
            new ExtractedValueDraft("tags", 1, "\"d\"", ExtractedValueType.Text, false, false),
            new ExtractedValueDraft("tags", 2, "\"e\"", ExtractedValueType.Text, false, false)
        };

        IReadOnlyList<DynamicColumnDescriptor> columns = DynamicColumnSchema.BuildExtractionColumns(rules, values);

        Assert.Equal(3, columns.Count);
        Assert.Equal(new[] { "custom.tags.0", "custom.tags.1", "custom.tags.2" }, columns.Select(c => c.Key));
        Assert.Equal(new[] { 0, 1, 2 }, columns.Select(c => c.Ordinal));
        Assert.All(columns, c => Assert.Equal("text", c.ValueType));
    }

    [Fact]
    public void InvalidValues_KeepTheirTypedColumn()
    {
        var rules = new[] { new CustomExtractionRule("count", ".count", ExtractedValueType.Number) };
        var values = new[]
        {
            new ExtractedValueDraft("count", 0, null, ExtractedValueType.Number, IsInvalid: true, IsTruncated: false)
        };

        DynamicColumnDescriptor column = Assert.Single(DynamicColumnSchema.BuildExtractionColumns(rules, values));

        Assert.Equal("custom.count", column.Key);
        Assert.Equal("number", column.ValueType);
    }

    [Fact]
    public void SnippetColumns_UnionAcrossPages_FirstSeenOrder()
    {
        var results = new[]
        {
            new SnippetResultDraft("s1", "[{\"key\":\"a\",\"label\":\"a\",\"valueType\":\"number\"}]", "[{\"a\":1}]", false),
            new SnippetResultDraft("s1", "[{\"key\":\"b\",\"label\":\"b\",\"valueType\":\"string\"},{\"key\":\"a\",\"label\":\"a\",\"valueType\":\"number\"}]", "[{\"a\":2,\"b\":\"x\"}]", false)
        };

        IReadOnlyList<DynamicColumnDescriptor> columns = DynamicColumnSchema.BuildSnippetColumns(results);

        Assert.Equal(2, columns.Count);
        Assert.Equal("snippet.s1.a", columns[0].Key);
        Assert.Equal("snippet.s1.b", columns[1].Key);
        Assert.Equal("number", columns[0].ValueType);
        Assert.Equal("string", columns[1].ValueType);
    }

    /// <summary>
    /// The URL-explorer query builder names a dynamic extraction column
    /// <c>extract:&lt;ruleKey&gt;:&lt;column&gt;</c>, where <c>column</c> is the
    /// value ordinal the content route returns.
    /// </summary>
    [Fact]
    public void QueryFieldNaming_MatchesTheLockedExtractConvention()
    {
        var rules = new[] { new CustomExtractionRule("tags", "li", ExtractedValueType.Text, AllowMultiple: true) };
        var values = new[]
        {
            new ExtractedValueDraft("tags", 0, "\"a\"", ExtractedValueType.Text, false, false),
            new ExtractedValueDraft("tags", 1, "\"b\"", ExtractedValueType.Text, false, false)
        };

        IReadOnlyList<DynamicColumnDescriptor> columns = DynamicColumnSchema.BuildExtractionColumns(rules, values);

        Assert.Equal(new[] { "extract:tags:0", "extract:tags:1" }, columns.Select(c => $"extract:{c.Source}:{c.Ordinal.ToString(Culture)}"));
    }

    /// <summary>
    /// The export dataset reader names a column <c>custom.&lt;rule&gt;</c> (or
    /// <c>custom.&lt;rule&gt;.&lt;ordinal&gt;</c> for expansions) and labels the
    /// expansion <c>&lt;label&gt; [n]</c>.
    /// </summary>
    [Fact]
    public void ExportColumnNaming_MatchesTheLockedExportConvention()
    {
        var rules = new[] { new CustomExtractionRule("tags", "li", ExtractedValueType.Text, AllowMultiple: true) };
        var values = new[]
        {
            new ExtractedValueDraft("tags", 0, "\"a\"", ExtractedValueType.Text, false, false),
            new ExtractedValueDraft("tags", 1, "\"b\"", ExtractedValueType.Text, false, false)
        };

        IReadOnlyList<DynamicColumnDescriptor> columns = DynamicColumnSchema.BuildExtractionColumns(rules, values);

        Assert.Equal("custom.tags.0", columns[0].Key);
        Assert.Equal("custom.tags.1", columns[1].Key);
        Assert.Equal("tags [0]", $"{columns[0].Label} [{columns[0].Ordinal.ToString(Culture)}]");
        Assert.Equal("tags [1]", $"{columns[1].Label} [{columns[1].Ordinal.ToString(Culture)}]");
    }

    /// <summary>Snippet query fields use the submitted column key, not the ordinal.</summary>
    [Fact]
    public void SnippetQueryFieldNaming_UsesTheSubmittedColumnKey()
    {
        var results = new[]
        {
            new SnippetResultDraft("s1", "[{\"key\":\"price\",\"label\":\"price\",\"valueType\":\"number\"}]", "[{\"price\":1}]", false)
        };

        DynamicColumnDescriptor column = Assert.Single(DynamicColumnSchema.BuildSnippetColumns(results));

        Assert.Equal("snippet.s1.price", column.Key);
        Assert.Equal("snippet:s1:price", $"snippet:{column.Source}:{column.Key.Substring("snippet.s1.".Length)}");
    }
}
