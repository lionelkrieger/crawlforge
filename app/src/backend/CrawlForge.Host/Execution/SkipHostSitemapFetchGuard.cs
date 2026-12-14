using CrawlForge.Contracts.Crawl;
using CrawlForge.Crawler.Fetching;

namespace CrawlForge.Host.Execution;

/// <summary>
/// WP-12-17 corrective (D-050, R2-2): a delegating fetch guard that refuses
/// every sitemap-phase fetch to a host the §4.4.1 strict skip-host policy has
/// blocked (unreachable robots.txt with no usable last-good copy). The crawl
/// loop already stops page fetches for such hosts; this guard closes the
/// sitemap phase — the default <c>/sitemap.xml</c> + <c>/sitemap_index.xml</c>
/// probes, any robots re-fetch, configured seeds and sitemap-document
/// expansion — so a blocked host receives NO fetch until robots.txt recovers.
/// A refused fetch surfaces as <see cref="FetchFailureKind.RobotsBlocked"/>,
/// which the sitemap discoverer/ingestor turn into a diagnostic: never an
/// audit failure and never an outbound request. Hosts not in the blocked set
/// delegate unchanged, so allowed origins keep full sitemap discovery.
/// </summary>
internal sealed class SkipHostSitemapFetchGuard : IHttpFetcher
{
    private readonly IHttpFetcher _inner;
    private readonly IReadOnlySet<string> _blockedHosts;

    /// <summary>Wraps the crawl transport with the skip-host block list.</summary>
    /// <param name="inner">The real fetcher used for every allowed host.</param>
    /// <param name="blockedHosts">Hosts the skip-host policy bars from crawling (host keys, case-insensitive).</param>
    public SkipHostSitemapFetchGuard(IHttpFetcher inner, IReadOnlySet<string> blockedHosts)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _blockedHosts = blockedHosts ?? throw new ArgumentNullException(nameof(blockedHosts));
    }

    /// <inheritdoc />
    public Task<HttpFetchResult> FetchAsync(HttpFetchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
            && _blockedHosts.Contains(uri.Host))
        {
            throw new FetchFailedException(
                FetchFailureKind.RobotsBlocked,
                $"Sitemap-phase fetch to '{uri.Host}' blocked: robots.txt is unreachable under the skip-host policy (§4.4.1); the host is not crawled until robots.txt recovers.");
        }

        return _inner.FetchAsync(request, cancellationToken);
    }
}