using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Capture;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Crawler.Tests.CaptureModes.TestSupport;
using Xunit;

namespace CrawlForge.Crawler.Tests.CaptureModes;

/// <summary>
/// A2a (WP-10-04 finish) capture-persistence proofs against the REAL persistence
/// stack (temp SQLite + Brotli content store): the coordinator persists the
/// captured console messages as the ConsoleLog artifact (consumed by the
/// URL-detail artifact loader), and stamps the resolved local browser identity
/// on every rendered URL record (§5.6.3). The pool boundary is faked — no browser
/// is launched; the browser-identity assertion is relative to the same local
/// resolver the coordinator uses, so it holds whether or not a browser exists.
/// </summary>
public sealed class ConsoleLogAndBrowserIdentityTests : IClassFixture<CaptureTestStack>
{
    private readonly CaptureTestStack _stack;

    public ConsoleLogAndBrowserIdentityTests(CaptureTestStack stack) => _stack = stack;

    [Fact]
    public async Task RenderedCapture_PersistsConsoleLogArtifact_WithCapturedMessages()
    {
        UrlRecordDto url = await _stack.CreateUrlAsync("/console/page");
        DomDocument raw = CaptureDomBuilder.WordsPage(url.CanonicalUrl, "T", 50);
        var messages = new[]
        {
            new ConsoleMessage("log", "hello from the page", DateTimeOffset.UtcNow),
            new ConsoleMessage("error", "boom", DateTimeOffset.UtcNow),
        };
        var pool = new ConsoleRenderingPool(messages);
        pool.Register(url.CanonicalUrl, "<rendered:console>");
        var parser = new RegisteredDomParser().Register("<rendered:console>", CaptureDomBuilder.WordsPage(url.CanonicalUrl, "T", 50));
        var coordinator = new CaptureModeCoordinator(CaptureMode.Js, null, pool, parser, _stack.ContentStore, _stack.Urls, _stack.Urls);

        await coordinator.CaptureAsync(Request(url, raw));

        var artifacts = await _stack.Artifacts.ListAsync(new ListQuery(0, 50,
            new Dictionary<string, string> { ["auditId"] = _stack.AuditId.ToString(), ["urlId"] = url.Id.ToString() }));
        ContentArtifactDto row = Assert.Single(artifacts.Items, a => a.Kind == ContentArtifactKind.ConsoleLog);
        await using Stream? stream = await _stack.ContentStore.OpenReadAsync(row.StorageKey);
        Assert.NotNull(stream);
        using var memory = new MemoryStream();
        await stream!.CopyToAsync(memory);
        var stored = JsonSerializer.Deserialize<List<ConsoleMessage>>(memory.ToArray(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(stored);
        Assert.Equal(2, stored!.Count);
        Assert.Equal("hello from the page", stored[0].Text);
        Assert.Equal("error", stored[1].Level);
    }

    [Fact]
    public async Task SilentPage_WritesNoConsoleLogArtifact()
    {
        UrlRecordDto url = await _stack.CreateUrlAsync("/silent/page");
        DomDocument raw = CaptureDomBuilder.WordsPage(url.CanonicalUrl, "T", 50);
        var pool = new ConsoleRenderingPool(Array.Empty<ConsoleMessage>());
        pool.Register(url.CanonicalUrl, "<rendered:silent>");
        var parser = new RegisteredDomParser().Register("<rendered:silent>", CaptureDomBuilder.WordsPage(url.CanonicalUrl, "T", 50));
        var coordinator = new CaptureModeCoordinator(CaptureMode.Js, null, pool, parser, _stack.ContentStore, _stack.Urls, _stack.Urls);

        await coordinator.CaptureAsync(Request(url, raw));

        var artifacts = await _stack.Artifacts.ListAsync(new ListQuery(0, 50,
            new Dictionary<string, string> { ["auditId"] = _stack.AuditId.ToString(), ["urlId"] = url.Id.ToString() }));
        Assert.DoesNotContain(artifacts.Items, a => a.Kind == ContentArtifactKind.ConsoleLog);
        Assert.Contains(artifacts.Items, a => a.Kind == ContentArtifactKind.RenderedDom);
    }

    [Fact]
    public async Task RenderedCapture_StampsBrowserIdentity_MatchingTheLocalResolver()
    {
        UrlRecordDto url = await _stack.CreateUrlAsync("/identity/page");
        DomDocument raw = CaptureDomBuilder.WordsPage(url.CanonicalUrl, "T", 50);
        var pool = new ConsoleRenderingPool(Array.Empty<ConsoleMessage>());
        pool.Register(url.CanonicalUrl, "<rendered:identity>");
        var parser = new RegisteredDomParser().Register("<rendered:identity>", CaptureDomBuilder.WordsPage(url.CanonicalUrl, "T", 50));
        var coordinator = new CaptureModeCoordinator(CaptureMode.Js, null, pool, parser, _stack.ContentStore, _stack.Urls, _stack.Urls);

        await coordinator.CaptureAsync(Request(url, raw));

        UrlRecordDto? stored = await _stack.Urls.GetByIdAsync(url.Id);
        Assert.Equal(CaptureSource.Rendered, stored!.CaptureSource);

        // The stamp must equal the coordinator's lazy resolver output. On a host
        // with a local browser both product and version are recorded; with none,
        // both stay null (baseline-preserving). Either way the wiring is proven.
        ResolvedBrowser? expected = BrowserProvisioning.TryResolve();
        if (expected is not null)
        {
            Assert.Equal(expected.Product, stored.RenderBrowserProduct);
            Assert.Equal(expected.Version, stored.RenderBrowserVersion);
        }
        else
        {
            Assert.Null(stored.RenderBrowserProduct);
            Assert.Null(stored.RenderBrowserVersion);
        }
    }

    private RenderedCaptureRequest Request(UrlRecordDto url, DomDocument raw) =>
        new(_stack.AuditId, url.Id, url.CanonicalUrl, url.Path, url.Depth, raw, 100,
            _stack.NewConfiguration(_stack.ProjectId, CaptureMode.Js, null), CaptureDefaults.DesktopDevice);

    /// <summary>Fake pool returning registered HTML plus a fixed console capture.</summary>
    private sealed class ConsoleRenderingPool : IRenderingPool
    {
        private readonly Dictionary<string, string> _pages = new(StringComparer.Ordinal);
        private readonly IReadOnlyList<ConsoleMessage> _messages;

        public ConsoleRenderingPool(IReadOnlyList<ConsoleMessage> messages) => _messages = messages;

        public void Register(string url, string html) => _pages[url] = html;

        public Task<RenderedPage> RenderAsync(RenderRequest request, CancellationToken cancellationToken = default)
        {
            string html = _pages.TryGetValue(request.Url, out var registered)
                ? registered
                : "<html><head><title>identity</title></head><body></body></html>";
            return Task.FromResult(new RenderedPage(
                request.Url, html, ReadOnlyMemory<byte>.Empty, _messages, PostRenderWafVerdict: null));
        }
    }
}