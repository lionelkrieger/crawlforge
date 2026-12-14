using CrawlForge.Intelligence.Geo;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Geo;

/// <summary>
/// Crawl-time llms.txt probe planning (FS-CRAWL-002 §13.1): same-origin,
/// deduplicated, scheme-preserving and pure (no I/O). The probe is derived
/// only from seeds the crawl already accepted, so it never widens scope.
/// </summary>
public sealed class LlmsProbePlannerTests
{
    [Fact]
    public void Build_EmitsBothWellKnownFilesPerHost_InOrder()
    {
        var targets = LlmsProbePlanner.Build(["https://example.test/start"]);

        Assert.Equal(2, targets.Count);
        Assert.Equal(new LlmsProbeTarget("example.test", "https://example.test/llms.txt", "llms.txt"), targets[0]);
        Assert.Equal(new LlmsProbeTarget("example.test", "https://example.test/llms-full.txt", "llms-full.txt"), targets[1]);
    }

    [Fact]
    public void Build_DeduplicatesHosts_AndPreservesFirstSeenOrder()
    {
        var targets = LlmsProbePlanner.Build([
            "https://b.example.test/",
            "https://a.example.test/x",
            "https://b.example.test/other",
            "http://c.example.test/",
        ]);

        Assert.Equal(
            ["b.example.test", "b.example.test", "a.example.test", "a.example.test", "c.example.test", "c.example.test"],
            targets.Select(t => t.Host).ToArray());
    }

    [Fact]
    public void Build_PreservesSchemeAndNonDefaultPort()
    {
        var targets = LlmsProbePlanner.Build(["http://127.0.0.1:47311/pages/one.html"]);

        Assert.All(targets, t => Assert.StartsWith("http://127.0.0.1:47311/", t.Url, StringComparison.Ordinal));
        Assert.Equal("127.0.0.1:47311", targets[0].Host);
    }

    [Fact]
    public void Build_IgnoresRelativeMalformedAndNonHttpSeeds()
    {
        var targets = LlmsProbePlanner.Build([
            "/relative/path",
            "not a url",
            "ftp://files.example.test/",
            "file:///C:/local.txt",
            "",
            "   ",
            "https://ok.example.test/",
        ]);

        Assert.Equal(2, targets.Count);
        Assert.All(targets, t => Assert.Equal("ok.example.test", t.Host));
    }

    [Fact]
    public void Build_CanOmitTheFullVersion()
    {
        var targets = LlmsProbePlanner.Build(["https://example.test/"], includeFullVersion: false);

        var target = Assert.Single(targets);
        Assert.Equal("llms.txt", target.FileName);
    }

    [Fact]
    public void Build_NullSeeds_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => LlmsProbePlanner.Build(null!));
    }

    [Theory]
    [InlineData("https://example.test/llms.txt", true)]
    [InlineData("https://example.test/llms-full.txt", true)]
    [InlineData("http://example.test:8080/LLMS.TXT", true)]
    [InlineData("https://example.test/llms.txt?x=1", true)]
    [InlineData("https://example.test/robots.txt", false)]
    [InlineData("https://example.test/docs/llms.txt", false)]
    [InlineData("ftp://example.test/llms.txt", false)]
    [InlineData("/llms.txt", false)]
    [InlineData(null, false)]
    public void IsLlmsFile_RecognizesOnlyWellKnownHttpFiles(string? url, bool expected)
    {
        Assert.Equal(expected, LlmsProbePlanner.IsLlmsFile(url));
    }
}
