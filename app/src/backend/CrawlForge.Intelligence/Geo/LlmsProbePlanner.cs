namespace CrawlForge.Intelligence.Geo;

/// <summary>
/// One crawl-time llms.txt probe (FS-CRAWL-002 §13.1): the well-known file on a
/// host, derived from an already in-scope seed URL.
/// </summary>
/// <param name="Host">Host authority (host[:port]) the probe belongs to.</param>
/// <param name="Url">Absolute probe URL on the same origin as the seed.</param>
/// <param name="FileName">Well-known file name (<c>llms.txt</c> or <c>llms-full.txt</c>).</param>
public sealed record LlmsProbeTarget(string Host, string Url, string FileName);

/// <summary>
/// Plans the crawl-time <c>/llms.txt</c> and <c>/llms-full.txt</c> probes
/// (FS-CRAWL-002 §13.1) alongside the robots.txt fetch. The planner is PURE:
/// it never performs I/O or network access. It only derives same-origin
/// well-known URLs from seeds the crawl already accepted, so the probe can
/// never widen crawl scope or contact a host the audit was not given.
/// The frontier/execution wiring that enqueues the targets is owned by the
/// slice wiring workpiece.
/// </summary>
public static class LlmsProbePlanner
{
    /// <summary>Well-known summary file.</summary>
    public const string LlmsTxtFileName = "llms.txt";

    /// <summary>Well-known full-content file.</summary>
    public const string LlmsFullTxtFileName = "llms-full.txt";

    /// <summary>
    /// Builds the deduplicated probe list for the given seed URLs. Only
    /// absolute http/https seeds contribute; each distinct host authority is
    /// probed once (first-seen order preserved), using the seed's own scheme
    /// and authority so the probe stays inside the audit's scope.
    /// </summary>
    /// <param name="seedUrls">Seed URLs already accepted by the crawl.</param>
    /// <param name="includeFullVersion">
    /// Whether to also probe <c>llms-full.txt</c> (the §13.1 companion file).
    /// </param>
    /// <returns>The ordered, deduplicated probe targets.</returns>
    public static IReadOnlyList<LlmsProbeTarget> Build(IEnumerable<string> seedUrls, bool includeFullVersion = true)
    {
        ArgumentNullException.ThrowIfNull(seedUrls);
        var targets = new List<LlmsProbeTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var seed in seedUrls)
        {
            if (string.IsNullOrWhiteSpace(seed))
            {
                continue;
            }

            if (!Uri.TryCreate(seed, UriKind.Absolute, out var uri))
            {
                continue;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                continue;
            }

            if (string.IsNullOrEmpty(uri.Host))
            {
                continue;
            }

            var authority = uri.Authority;
            if (!seen.Add(authority))
            {
                continue;
            }

            var origin = uri.GetLeftPart(UriPartial.Authority);
            targets.Add(new LlmsProbeTarget(authority, $"{origin}/{LlmsTxtFileName}", LlmsTxtFileName));
            if (includeFullVersion)
            {
                targets.Add(new LlmsProbeTarget(authority, $"{origin}/{LlmsFullTxtFileName}", LlmsFullTxtFileName));
            }
        }

        return targets;
    }

    /// <summary>
    /// True when the URL is a well-known llms file on an http(s) origin. Used by
    /// the stored-artifact readers to recognize probed records without fetching.
    /// </summary>
    /// <param name="url">Absolute URL to inspect.</param>
    /// <returns>True for <c>/llms.txt</c> or <c>/llms-full.txt</c>.</returns>
    public static bool IsLlmsFile(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return string.Equals(uri.AbsolutePath, $"/{LlmsTxtFileName}", StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.AbsolutePath, $"/{LlmsFullTxtFileName}", StringComparison.OrdinalIgnoreCase);
    }
}
