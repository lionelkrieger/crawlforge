using CrawlForge.Audit.Security;
using CrawlForge.Audit.Tests.Security.Support;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// Unit tests for the reference-only DOM scan: which tags/attributes are
/// subresources, their kind and active/passive context, and what is deliberately
/// excluded (anchor navigation).
/// </summary>
public sealed class SecurityResourceScannerTests
{
    private static IReadOnlyList<SecurityResourceReference> Scan(string html) =>
        SecurityResourceScanner.Scan(SecurityContexts.Parse(html));

    [Fact]
    public void Scan_CoversTheDocumentResourceTags()
    {
        const string html = """
            <html><head>
              <link rel="stylesheet" href="https://cdn.test/a.css">
              <link rel="icon" href="https://cdn.test/favicon.ico">
              <link rel="preconnect" href="https://cdn.test">
            </head><body>
              <img src="https://cdn.test/a.png" srcset="https://cdn.test/a-2x.png 2x">
              <script src="https://cdn.test/a.js"></script>
              <iframe src="https://cdn.test/frame"></iframe>
              <object data="https://cdn.test/o.swf"></object>
              <embed src="https://cdn.test/e.swf">
              <video src="https://cdn.test/v.mp4" poster="https://cdn.test/p.jpg"></video>
              <audio src="https://cdn.test/a.mp3"></audio>
              <track src="https://cdn.test/t.vtt">
              <input type="image" src="https://cdn.test/i.png">
              <form action="https://cdn.test/submit"></form>
            </body></html>
            """;

        var references = Scan(html);
        Assert.Contains(references, reference =>
            reference.Tag == "img" && reference.Attribute == "src" && reference.Kind == SecurityResourceKind.Image);
        Assert.Contains(references, reference =>
            reference.Tag == "img" && reference.Attribute == "srcset" && reference.Kind == SecurityResourceKind.Image);
        Assert.Contains(references, reference =>
            reference.Tag == "script" && reference.Context == SecurityResourceContext.Active);
        Assert.Contains(references, reference =>
            reference.Tag == "link" && reference.Kind == SecurityResourceKind.StyleSheet && reference.Context == SecurityResourceContext.Active);
        Assert.Contains(references, reference =>
            reference.Tag == "link" && reference.Kind == SecurityResourceKind.Icon && reference.Context == SecurityResourceContext.Passive);
        Assert.Contains(references, reference =>
            reference.Tag == "link" && reference.Kind == SecurityResourceKind.Prefetch);
        Assert.Contains(references, reference =>
            reference.Tag == "iframe" && reference.Kind == SecurityResourceKind.Frame);
        Assert.Contains(references, reference =>
            reference.Tag == "object" && reference.Attribute == "data");
        Assert.Contains(references, reference =>
            reference.Tag == "video" && reference.Attribute == "poster" && reference.Kind == SecurityResourceKind.Image);
        Assert.Contains(references, reference =>
            reference.Tag == "input" && reference.Kind == SecurityResourceKind.Image);
        Assert.Contains(references, reference =>
            reference.Tag == "form" && reference.Kind == SecurityResourceKind.FormAction && reference.Context == SecurityResourceContext.Active);
    }

    [Fact]
    public void Scan_ExcludesAnchorNavigation()
    {
        const string html = """
            <html><body><a href="http://cdn.test/page">link</a></body></html>
            """;
        Assert.Empty(Scan(html));
    }

    [Fact]
    public void Scan_ExpandsSrcsetCandidates()
    {
        const string html = """
            <html><body><img src="/a.png" srcset="http://cdn.test/a-1x.png 1x, http://cdn.test/a-2x.png 2x"></body></html>
            """;
        var srcset = Scan(html).Where(reference => reference.Attribute == "srcset").ToArray();
        Assert.Equal(2, srcset.Length);
        Assert.Equal("http://cdn.test/a-1x.png", srcset[0].RawValue);
        Assert.Equal("http://cdn.test/a-2x.png", srcset[1].RawValue);
    }

    [Fact]
    public void Scan_IgnoresEmptyAttributesAndUnknownLinkRelations()
    {
        const string html = """
            <html><head><link rel="canonical" href="https://target.test/x"></head>
            <body><img src="" alt="empty"><script></script></body></html>
            """;
        Assert.Empty(Scan(html));
    }

    [Fact]
    public void Scan_PreservesDocumentOrder()
    {
        const string html = """
            <html><body>
              <img src="http://cdn.test/1.png" alt="1">
              <img src="http://cdn.test/2.png" alt="2">
            </body></html>
            """;
        var references = Scan(html);
        Assert.Equal(["1.png", "2.png"], references.Select(reference => reference.RawValue.Split('/').Last()));
    }
}
