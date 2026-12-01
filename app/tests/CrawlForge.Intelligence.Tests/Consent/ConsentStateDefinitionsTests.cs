using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 Item B — parsing the LOCKED consentStates carrier (WP-11-A2, D-029)
/// into the Intelligence-side definitions. Baseline-preserving: absent/malformed
/// → null; the no-interaction state is always retained first (§14.2.1).
/// </summary>
public sealed class ConsentStateDefinitionsTests
{
    private static readonly string[] NoneAcceptedRejected = ["none", "accepted", "rejected"];
    private static readonly string[] NoneAccepted = ["none", "accepted"];
    private static readonly string[] NoneOnly = ["none"];

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_Absent_ReturnsNull(string? json) =>
        Assert.Null(ConsentStateDefinitions.Parse(json));

    [Theory]
    [InlineData("{not json")]
    [InlineData("[]")]
    [InlineData("\"states\"")]
    public void Parse_MalformedOrNonObject_ReturnsNull(string json) =>
        Assert.Null(ConsentStateDefinitions.Parse(json));

    [Fact]
    public void Parse_ValidDocument_StatesNoneFirst()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":["accepted","rejected","none"],"sampleSize":20,"sampleEveryUrl":false}
            """);
        Assert.NotNull(definitions);
        Assert.Equal(NoneAcceptedRejected, definitions!.States);
        Assert.Equal(20, definitions.SampleSize);
        Assert.False(definitions.SampleEveryUrl);
    }

    [Fact]
    public void Parse_FiltersInvalidTokens_AndDeduplicates()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":["accepted","dismissed","accepted","rejected"]}
            """);
        Assert.NotNull(definitions);
        Assert.Equal(NoneAcceptedRejected, definitions!.States);
    }

    [Fact]
    public void Parse_AlwaysRetainsNone_ForContentAnalysis()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":["accepted"]}
            """);
        Assert.NotNull(definitions);
        Assert.Equal(NoneAccepted, definitions!.States);
    }

    [Fact]
    public void Parse_EmptyStates_DefaultsToNoneOnly()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":[]}
            """);
        Assert.NotNull(definitions);
        Assert.Equal(NoneOnly, definitions!.States);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Parse_NonPositiveSampleSize_Ignored(int size)
    {
        var definitions = ConsentStateDefinitions.Parse($$"""
            {"states":["accepted"],"sampleSize":{{size}}}
            """);
        Assert.NotNull(definitions);
        Assert.Null(definitions!.SampleSize);
    }

    [Fact]
    public void Parse_SampleEveryUrl_True()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":["accepted"],"sampleEveryUrl":true}
            """);
        Assert.NotNull(definitions);
        Assert.True(definitions!.SampleEveryUrl);
    }

    [Fact]
    public void Parse_PlatformSelectors_ReadsCustomEntries()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":["accepted"],"platformSelectors":[
              {"platform":"Cookiebot","acceptSelector":"#a","rejectSelector":"#r"},
              {"platform":"  ","acceptSelector":"#x"},
              {"platform":"Custom","acceptSelector":null,"rejectSelector":"#deny"}
            ]}
            """);
        Assert.NotNull(definitions);
        Assert.Equal(2, definitions!.PlatformSelectors.Count);
        Assert.Equal("Cookiebot", definitions.PlatformSelectors[0].Platform);
        Assert.Equal("#a", definitions.PlatformSelectors[0].AcceptSelector);
        Assert.Equal("#r", definitions.PlatformSelectors[0].RejectSelector);
        Assert.Equal("Custom", definitions.PlatformSelectors[1].Platform);
        Assert.Null(definitions.PlatformSelectors[1].AcceptSelector);
        Assert.Equal("#deny", definitions.PlatformSelectors[1].RejectSelector);
    }

    [Fact]
    public void Parse_NoSelectors_EmptyList()
    {
        var definitions = ConsentStateDefinitions.Parse("""
            {"states":["accepted"]}
            """);
        Assert.NotNull(definitions);
        Assert.Empty(definitions!.PlatformSelectors);
    }
}
