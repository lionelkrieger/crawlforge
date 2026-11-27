using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Capture;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Crawler.Tests.CaptureModes.TestSupport;
using Xunit;

namespace CrawlForge.Crawler.Tests.CaptureModes;

/// <summary>
/// D2 (WP-10-04 finish): the coordinator's overall render budget must exceed the
/// wait-rule hard cap by the launch/navigation/capture headroom.
/// <see cref="HeadlessRenderingPool"/> applies <see cref="RenderRequest.TimeoutSeconds"/>
/// to the WHOLE render, so a budget equal to the hard cap made every page that
/// settles AT the cap (live-websocket /live/odds.html: DOM mutates every 300ms,
/// faster than the 500ms quiet window, so the wait always runs to the cap) time
/// out once launch overhead is added and silently keep its raw capture. The
/// budget-aware fake pool below mirrors the real pool's CancelAfter(budget)
/// semantics; a render that consumes hard-cap + overhead must now SUCCEED
/// (rendered capture), while a render that exceeds even the headroom budget is
/// still isolated to raw (§5.6.2 — failure isolation is preserved, not weakened).
/// </summary>
public sealed class RenderBudgetHeadroomTests : IClassFixture<CaptureTestStack>
{
    private readonly CaptureTestStack _stack;

    public RenderBudgetHeadroomTests(CaptureTestStack stack) => _stack = stack;

    [Fact]
    public async Task RenderBudget_ExceedsWaitHardCap_ByHeadroom()
    {
        var settings = new CaptureSettings(RenderWaitQuietMs: 500, RenderWaitHardCapMs: 1000);
        UrlRecordDto url = await _stack.CreateUrlAsync("/live/odds.html");
        DomDocument raw = CaptureDomBuilder.WordsPage(url.CanonicalUrl, "Odds", 50);
        var pool = new BudgetAwarePool(TimeSpan.FromMilliseconds(1500)); // hard cap (1s) + 0.5s overhead
        pool.Register(url.CanonicalUrl, "<rendered:budget>");
        var parser = new RegisteredDomParser().Register("<rendered:budget>", CaptureDomBuilder.WordsPage(url.CanonicalUrl, "Odds", 80));
        var coordinator = new CaptureModeCoordinator(CaptureMode.Js, settings, pool, parser, _stack.ContentStore, _stack.Urls, _stack.Urls);

        RenderedCaptureOutcome outcome = await coordinator.CaptureAsync(Request(url, raw, settings));

        // The budget handed to the pool is hard-cap seconds + headroom (> cap)...
        RenderRequest request = Assert.Single(pool.Requests);
        Assert.NotNull(request.TimeoutSeconds);
        Assert.True(request.TimeoutSeconds > settings.RenderWaitHardCapMs / 1000,
            $"render budget {request.TimeoutSeconds}s must exceed the wait hard cap {settings.RenderWaitHardCapMs / 1000}s");

        // ...so a render that settles at the cap plus launch overhead succeeds
        // instead of timing out to raw (the /live/odds.html defect).
        Assert.True(outcome.Rendered);
        Assert.Equal(CaptureSource.Rendered, outcome.CaptureSource);
        Assert.Null(outcome.RenderFailureReason);
        UrlRecordDto? stored = await _stack.Urls.GetByIdAsync(url.Id);
        Assert.Equal(CaptureSource.Rendered, stored!.CaptureSource);
    }

    [Fact]
    public async Task RenderExceedingEvenHeadroomBudget_IsStillIsolatedToRaw()
    {
        var settings = new CaptureSettings(RenderWaitQuietMs: 500, RenderWaitHardCapMs: 1000);
        UrlRecordDto url = await _stack.CreateUrlAsync("/slow/page.html");
        DomDocument raw = CaptureDomBuilder.WordsPage(url.CanonicalUrl, "Slow", 50);
        // 12s > 1s cap + 10s headroom = 11s budget → genuine timeout, isolated.
        var pool = new BudgetAwarePool(TimeSpan.FromSeconds(12));
        var coordinator = new CaptureModeCoordinator(CaptureMode.Js, settings, pool, new RegisteredDomParser(), _stack.ContentStore, _stack.Urls, _stack.Urls);

        RenderedCaptureOutcome outcome = await coordinator.CaptureAsync(Request(url, raw, settings));

        Assert.False(outcome.Rendered);
        Assert.Equal(CaptureSource.Raw, outcome.CaptureSource);
        Assert.NotNull(outcome.RenderFailureReason);
        UrlRecordDto? stored = await _stack.Urls.GetByIdAsync(url.Id);
        Assert.Equal(CaptureSource.Raw, stored!.CaptureSource);
    }

    private RenderedCaptureRequest Request(UrlRecordDto url, DomDocument raw, CaptureSettings settings) =>
        new(_stack.AuditId, url.Id, url.CanonicalUrl, url.Path, url.Depth, raw, 100,
            _stack.NewConfiguration(_stack.ProjectId, CaptureMode.Js, settings), CaptureDefaults.DesktopDevice);

    /// <summary>
    /// Fake pool mirroring <see cref="HeadlessRenderingPool.RenderCoreAsync"/>:
    /// the request's TimeoutSeconds budget covers the WHOLE render (a linked
    /// CancelAfter), and a render that outlives the budget throws the same
    /// <see cref="RenderFailureException"/> (Timeout) the real pool throws.
    /// </summary>
    private sealed class BudgetAwarePool : IRenderingPool
    {
        private readonly TimeSpan _renderDuration;
        private readonly Dictionary<string, string> _pages = new(StringComparer.Ordinal);

        public BudgetAwarePool(TimeSpan renderDuration) => _renderDuration = renderDuration;

        public List<RenderRequest> Requests { get; } = [];

        public void Register(string url, string html) => _pages[url] = html;

        public async Task<RenderedPage> RenderAsync(RenderRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            budget.CancelAfter(TimeSpan.FromSeconds(request.TimeoutSeconds ?? 30));
            try
            {
                await Task.Delay(_renderDuration, budget.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new RenderFailureException(RenderFailureKind.Timeout,
                    $"render exceeded its {request.TimeoutSeconds}s budget");
            }

            string html = _pages.TryGetValue(request.Url, out string? registered)
                ? registered
                : "<html><head><title>identity</title></head><body></body></html>";
            return new RenderedPage(request.Url, html, ReadOnlyMemory<byte>.Empty, Array.Empty<ConsoleMessage>(), null);
        }
    }
}