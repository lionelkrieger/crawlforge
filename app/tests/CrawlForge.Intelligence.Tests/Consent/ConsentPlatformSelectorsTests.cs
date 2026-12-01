using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 Item B — the built-in platform selector catalog (§14.2.1) and custom
/// override resolution. Custom selectors win; unknown platforms yield null selectors.
/// </summary>
public sealed class ConsentPlatformSelectorsTests
{
    [Fact]
    public void BuiltIn_CoversTheFiveSpecifiedPlatforms()
    {
        Assert.Equal(5, ConsentPlatformSelectors.BuiltIn.Count);
        foreach (var platform in new[] { "Cookiebot", "OneTrust", "CookieYes", "Complianz", "Agency Support Consent" })
        {
            Assert.True(ConsentPlatformSelectors.IsBuiltIn(platform));
            var (accept, reject) = ConsentPlatformSelectors.Resolve(platform, []);
            Assert.False(string.IsNullOrWhiteSpace(accept));
            Assert.False(string.IsNullOrWhiteSpace(reject));
        }
    }

    [Fact]
    public void Resolve_IsCaseInsensitive()
    {
        var (accept, _) = ConsentPlatformSelectors.Resolve("cookiebot", []);
        Assert.Equal("#CybotCookiebotDialogBodyButtonAccept", accept);
    }

    [Fact]
    public void Resolve_CustomSelectorOverridesBuiltIn()
    {
        var custom = new[] { new ConsentPlatformSelector("Cookiebot", "#custom-accept", "#custom-reject") };
        var (accept, reject) = ConsentPlatformSelectors.Resolve("Cookiebot", custom);
        Assert.Equal("#custom-accept", accept);
        Assert.Equal("#custom-reject", reject);
    }

    [Fact]
    public void Resolve_PartialCustom_FallsBackToBuiltInForNullSelector()
    {
        var custom = new[] { new ConsentPlatformSelector("OneTrust", "#my-accept", null) };
        var (accept, reject) = ConsentPlatformSelectors.Resolve("OneTrust", custom);
        Assert.Equal("#my-accept", accept);
        Assert.Equal("#onetrust-reject-all-handler", reject);
    }

    [Fact]
    public void Resolve_UnknownPlatformWithCustom_UsesCustom()
    {
        var custom = new[] { new ConsentPlatformSelector("MyCMP", "#agree", "#disagree") };
        var (accept, reject) = ConsentPlatformSelectors.Resolve("MyCMP", custom);
        Assert.Equal("#agree", accept);
        Assert.Equal("#disagree", reject);
        Assert.False(ConsentPlatformSelectors.IsBuiltIn("MyCMP"));
    }

    [Fact]
    public void Resolve_UnknownPlatformNoCustom_NullSelectors()
    {
        var (accept, reject) = ConsentPlatformSelectors.Resolve("UnknownCMP", []);
        Assert.Null(accept);
        Assert.Null(reject);
    }
}
