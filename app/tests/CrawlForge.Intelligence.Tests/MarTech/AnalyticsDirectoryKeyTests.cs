using CrawlForge.Crawler.Canonicalization;
using CrawlForge.Intelligence.MarTech;
using Xunit;

namespace CrawlForge.Intelligence.Tests.MarTech;

/// <summary>
/// Pure directory-coverage key tests (CR-035 §2). Every URL is first passed
/// through the real crawler normalizer (<see cref="UrlCanonicalizer"/>), the
/// producer of <c>url_records.canonical_url</c>, so the derivation is exercised
/// on the representation it will actually consume. The derivation never reads a
/// declared <c>rel=canonical</c> target.
/// </summary>
public sealed class AnalyticsDirectoryKeyTests
{
    private static readonly UrlCanonicalizer Canonicalizer = new();

    private static AnalyticsDirectoryKey Derive(string rawUrl) =>
        AnalyticsDirectoryKey.Derive(Canonicalizer.Canonicalize(rawUrl));

    // ── Root and direct children ─────────────────────────────────────────────

    [Theory]
    [InlineData("https://example.com/", "https://example.com", "/")]
    [InlineData("https://example.com/offer", "https://example.com", "/")]
    [InlineData("https://example.com/blog", "https://example.com", "/")]
    [InlineData("https://example.com/offer?ref=a", "https://example.com", "/")]
    public void RootAndDirectChildren_BelongToRoot(string rawUrl, string expectedOrigin, string expectedDirectory)
    {
        var key = Derive(rawUrl);

        Assert.Equal(expectedOrigin, key.Origin);
        Assert.Equal(expectedDirectory, key.Directory);
    }

    // ── Directory pages and their direct children ────────────────────────────

    [Theory]
    [InlineData("https://example.com/blog/", "https://example.com", "/blog/")]
    [InlineData("https://example.com/blog/post", "https://example.com", "/blog/")]
    [InlineData("https://example.com/blog/post?ref=a#top", "https://example.com", "/blog/")]
    public void DirectoryAndChild_BelongToDirectory(string rawUrl, string expectedOrigin, string expectedDirectory)
    {
        var key = Derive(rawUrl);

        Assert.Equal(expectedOrigin, key.Origin);
        Assert.Equal(expectedDirectory, key.Directory);
    }

    [Theory]
    [InlineData("https://example.com/blog/post/", "/blog/post/")]
    [InlineData("https://example.com/a/b/c/", "/a/b/c/")]
    public void NestedTrailingSlash_BelongsToItsOwnDirectory(string rawUrl, string expectedDirectory)
    {
        Assert.Equal(expectedDirectory, Derive(rawUrl).Directory);
    }

    [Fact]
    public void TrailingSlashSibling_IsNotMergedIntoParent()
    {
        var blog = Derive("https://example.com/blog/");
        var blogger = Derive("https://example.com/blogger/");

        Assert.Equal("/blog/", blog.Directory);
        Assert.Equal("/blogger/", blogger.Directory);
        Assert.NotEqual(blog, blogger);
    }

    // ── Case sensitivity ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("https://example.com/Blog/Post", "/Blog/")]
    [InlineData("https://example.com/blog/Post", "/blog/")]
    public void PathCaseIsPreserved(string rawUrl, string expectedDirectory)
    {
        Assert.Equal(expectedDirectory, Derive(rawUrl).Directory);
    }

    [Fact]
    public void PathCaseDifference_ChangesTheKey()
    {
        Assert.NotEqual(
            Derive("https://example.com/blog/post"),
            Derive("https://example.com/Blog/Post"));
    }

    // ── Escaped separators stay escaped ──────────────────────────────────────

    [Theory]
    [InlineData("https://example.com/a%2Fb", "/")]
    [InlineData("https://example.com/blog/a%2Fb", "/blog/")]
    [InlineData("https://example.com/blog%2Fpost", "/")]
    public void EscapedSlash_DoesNotBecomeASeparator(string rawUrl, string expectedDirectory)
    {
        Assert.Equal(expectedDirectory, Derive(rawUrl).Directory);
    }

    // ── Query and fragment ───────────────────────────────────────────────────

    [Theory]
    [InlineData("https://example.com/blog/post?x=1", "/blog/")]
    [InlineData("https://example.com/blog/post#section", "/blog/")]
    [InlineData("https://example.com/blog/post?utm_source=news", "/blog/")]
    public void QueryAndFragment_AreIgnoredForGrouping(string rawUrl, string expectedDirectory)
    {
        Assert.Equal(expectedDirectory, Derive(rawUrl).Directory);
    }

    // ── Origin boundaries ────────────────────────────────────────────────────

    [Fact]
    public void SecondHost_IsADifferentOrigin()
    {
        var first = Derive("https://example.com/blog/");
        var second = Derive("https://other.example.com/blog/");

        Assert.Equal("https://other.example.com", second.Origin);
        Assert.Equal("/blog/", second.Directory);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Scheme_IsPartOfOrigin()
    {
        var http = Derive("http://example.com/blog/");
        var https = Derive("https://example.com/blog/");

        Assert.Equal("http://example.com", http.Origin);
        Assert.Equal("https://example.com", https.Origin);
        Assert.NotEqual(http, https);
    }

    [Theory]
    [InlineData("http://example.com:80/a", "http://example.com")]
    [InlineData("http://example.com:8080/a", "http://example.com:8080")]
    [InlineData("https://example.com:443/a", "https://example.com")]
    [InlineData("https://example.com:8443/a", "https://example.com:8443")]
    public void DefaultPortIsOmitted_AndNondefaultPortIsKept(string rawUrl, string expectedOrigin)
    {
        Assert.Equal(expectedOrigin, Derive(rawUrl).Origin);
    }

    // ── Shared key without deduplication ─────────────────────────────────────

    [Fact]
    public void DistinctUrlIds_ShareAKey_WithoutDeduplicatingPages()
    {
        var firstUrl = Canonicalizer.Canonicalize("https://example.com/blog/post?ref=a");
        var secondUrl = Canonicalizer.Canonicalize("https://example.com/blog/post?ref=b");

        Assert.NotEqual(firstUrl, secondUrl);
        Assert.Equal(
            AnalyticsDirectoryKey.Derive(firstUrl),
            AnalyticsDirectoryKey.Derive(secondUrl));
    }

    [Fact]
    public void Derivation_IsPure_AndIdempotent()
    {
        var url = Canonicalizer.Canonicalize("https://example.com/blog/post?ref=a#top");

        Assert.Equal(AnalyticsDirectoryKey.Derive(url), AnalyticsDirectoryKey.Derive(url));
    }

    // ── Rejected input ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/relative/path")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    public void RejectsNonAbsoluteOrNonHttpInput(string rawUrl)
    {
        Assert.Throws<ArgumentException>(() => AnalyticsDirectoryKey.Derive(rawUrl));
    }
}
