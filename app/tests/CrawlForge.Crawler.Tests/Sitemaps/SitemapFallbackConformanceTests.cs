using CrawlForge.Contracts.Crawl;
using CrawlForge.Crawler.Sitemaps;
using CrawlForge.Crawler.Tests.Sitemaps.TestSupport;
using Xunit;

namespace CrawlForge.Crawler.Tests.Sitemaps;

/// <summary>
/// Contract conformance for the §4.4.1 item 5 sitemap fallback: when robots.txt
/// is unreachable the engine hands the LAST-GOOD robots document to sitemap
/// ingestion, whose <c>Sitemap:</c> lines must still seed discovery alongside
/// BOTH default probes (<c>/sitemap.xml</c> and <c>/sitemap_index.xml</c>).
/// Real producer (<see cref="SitemapDiscoverer"/> with the real robots parser
/// and canonicalizer) into the real consumer (<see cref="SitemapIngestor"/>);
/// only the HTTP transport is scripted.
/// </summary>
public sealed class SitemapFallbackConformanceTests
{
    private const string Base = SitemapTestSupport.Base;

    private static RobotsDocument LastGoodRobots(params string[] sitemaps) =>
        new(Array.Empty<RobotsGroup>(), sitemaps);

    private static RoutingHttpMessageHandler FallbackHandler() =>
        new RoutingHttpMessageHandler()
            .Route(Base + "/robots-declared.xml", 200, SitemapTestSupport.UrlSet(Base + "/from-last-good.xml"), "application/xml")
            .Route(Base + "/sitemap.xml", 200, SitemapTestSupport.UrlSet(Base + "/from-sitemap-probe.xml"), "application/xml")
            .Route(Base + "/sitemap_index.xml", 200, SitemapTestSupport.Index(Base + "/nested-index-child.xml"), "application/xml")
            .Route(Base + "/nested-index-child.xml", 200, SitemapTestSupport.UrlSet(Base + "/from-index-probe.xml"), "application/xml");

    [Fact]
    public async Task LastGoodRobotsSitemapLinesAndBothDefaultProbes_SeedThroughRealIngestor()
    {
        var handler = FallbackHandler();
        var ingestor = SitemapTestSupport.CreateIngestor(handler);
        var request = new SitemapIngestionRequest(
            AuditId: 1,
            SeedUrls: new[] { Base + "/" },
            RobotsByHost: new Dictionary<string, RobotsDocument>(StringComparer.OrdinalIgnoreCase)
            {
                ["site.example"] = LastGoodRobots(Base + "/robots-declared.xml"),
            });

        SitemapIngestionResult result = await ingestor.IngestAsync(request);

        Assert.Equal(
            new[] { Base + "/from-last-good.xml", Base + "/from-sitemap-probe.xml", Base + "/from-index-probe.xml" },
            result.Urls.Select(u => u.DeclaredUrl));
        Assert.Equal(
            new[]
            {
                Base + "/robots-declared.xml",
                Base + "/sitemap.xml",
                Base + "/sitemap_index.xml",
                Base + "/nested-index-child.xml",
            },
            result.Sitemaps.Select(s => s.Url));
        // The supplied last-good document means robots.txt is never re-fetched.
        Assert.DoesNotContain(handler.Requests, r => r.RequestUri!.AbsolutePath == "/robots.txt");
    }

    [Fact]
    public async Task RealDiscovererOutput_FeedsRealIngestor()
    {
        var handler = FallbackHandler();
        var discoverer = SitemapTestSupport.CreateDiscoverer(handler);
        SitemapDiscoveryResult discovery = await discoverer.DiscoverAsync(
            Base + "/", LastGoodRobots(Base + "/robots-declared.xml"));

        Assert.Equal(3, discovery.Sitemaps.Count); // directive + both probes
        Assert.NotNull(discovery.Robots);

        var ingestor = SitemapTestSupport.CreateIngestor(handler);
        SitemapIngestionResult result = await ingestor.IngestAsync(new SitemapIngestionRequest(
            AuditId: 2,
            SeedUrls: new[] { Base + "/" },
            RobotsByHost: new Dictionary<string, RobotsDocument>(StringComparer.OrdinalIgnoreCase)
            {
                ["site.example"] = discovery.Robots!,
            }));

        Assert.All(discovery.Sitemaps, d => Assert.Contains(result.Sitemaps, s => s.Url == d.Url));
        Assert.Equal(3, result.Urls.Count);
    }

    [Fact]
    public async Task NoLastGoodRobots_RobotsUnreachable_BothProbesStillSeed()
    {
        var handler = new RoutingHttpMessageHandler()
            .Route(Base + "/robots.txt", 503, "unavailable", "text/plain")
            .Route(Base + "/sitemap.xml", 200, SitemapTestSupport.UrlSet(Base + "/from-sitemap-probe.xml"), "application/xml")
            .Route(Base + "/sitemap_index.xml", 200, SitemapTestSupport.UrlSet(Base + "/from-index-probe.xml"), "application/xml");
        var ingestor = SitemapTestSupport.CreateIngestor(handler);

        SitemapIngestionResult result = await ingestor.IngestAsync(new SitemapIngestionRequest(3, new[] { Base + "/" }));

        Assert.Equal(
            new[] { Base + "/from-sitemap-probe.xml", Base + "/from-index-probe.xml" },
            result.Urls.Select(u => u.DeclaredUrl));
        Assert.DoesNotContain(result.Sitemaps, s => s.Source == SitemapSourceKind.RobotsDirective);
        Assert.Contains(result.Diagnostics, d => d.Contains("robots.txt", StringComparison.OrdinalIgnoreCase) && d.Contains("503"));
    }

    [Fact]
    public async Task AbsentRobots_4xx_ImposesNoRestriction_AndProbesStillSeed()
    {
        var handler = new RoutingHttpMessageHandler()
            .Route(Base + "/robots.txt", 404, "not found", "text/plain")
            .Route(Base + "/sitemap.xml", 200, SitemapTestSupport.UrlSet(Base + "/from-sitemap-probe.xml"), "application/xml")
            .Route(Base + "/sitemap_index.xml", 404, "not found");
        var ingestor = SitemapTestSupport.CreateIngestor(handler);

        SitemapIngestionResult result = await ingestor.IngestAsync(new SitemapIngestionRequest(4, new[] { Base + "/" }));

        Assert.Equal(new[] { Base + "/from-sitemap-probe.xml" }, result.Urls.Select(u => u.DeclaredUrl));
        Assert.Contains(result.Diagnostics, d => d.Contains("robots.txt", StringComparison.OrdinalIgnoreCase) && d.Contains("404"));
    }
}
