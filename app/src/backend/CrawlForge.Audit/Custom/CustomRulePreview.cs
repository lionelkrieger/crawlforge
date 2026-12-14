using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Custom;

/// <summary>
/// Single-URL preview of one custom definition (FS-CRAWL-001 §7.9: rules are
/// managed "with a live preview against a sample URL before the crawl starts";
/// §7.16/§7.17 single-URL test mode).
/// </summary>
/// <remarks>
/// Pure and offline: the caller supplies the already-fetched/stored HTML, so
/// the preview performs no network I/O and can run before a crawl. The result
/// is exactly what the audit would persist for that page, plus the local
/// diagnostics — a failing rule reports its diagnostic, never an exception.
/// The REST route that fetches the sample URL is the Api wiring seam
/// (WP-12-18); this class is the engine-side call.
/// </remarks>
public static class CustomRulePreview
{
    /// <summary>
    /// Previews one extraction rule against a sample document.
    /// </summary>
    /// <param name="html">Sample response HTML.</param>
    /// <param name="baseUrl">Document base URL (absolute-form resolution).</param>
    /// <param name="path">URL path (path-scope evaluation).</param>
    /// <param name="rule">The rule to evaluate.</param>
    /// <param name="renderedHtml">Optional post-render HTML (rendered source).</param>
    /// <param name="renderingMode">The audit's rendering mode.</param>
    /// <param name="options">Optional per-preview bounds/source overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Values plus diagnostics.</returns>
    public static async Task<CustomExtractionResult> PreviewExtractionAsync(
        string html,
        string baseUrl,
        string path,
        CustomExtractionRule rule,
        string? renderedHtml = null,
        RenderMode renderingMode = RenderMode.None,
        CustomExtractionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(rule);

        ITolerantDomParser parser = new AngleSharpDomParser();
        DomDocument? document = parser.Parse(html, baseUrl);
        DomDocument? rendered = renderedHtml is null ? null : parser.Parse(renderedHtml, baseUrl);
        PageAuditContext context = BuildContext(baseUrl, path, document, rendered, renderingMode);

        var extractor = new CustomContentExtractor(options);
        return await extractor.ExtractWithDiagnosticsAsync(context, [rule], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Previews one custom search item against a sample document.
    /// </summary>
    /// <param name="html">Sample response HTML.</param>
    /// <param name="baseUrl">Document base URL.</param>
    /// <param name="path">URL path (path-scope evaluation).</param>
    /// <param name="item">The search item to evaluate.</param>
    /// <param name="renderedHtml">Optional post-render HTML.</param>
    /// <param name="renderingMode">The audit's rendering mode.</param>
    /// <param name="options">Optional bounds/negative-term/targeting overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matches plus diagnostics.</returns>
    public static async Task<CustomSearchResult> PreviewSearchAsync(
        string html,
        string baseUrl,
        string path,
        CustomSearchItem item,
        string? renderedHtml = null,
        RenderMode renderingMode = RenderMode.None,
        CustomSearchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(item);

        ITolerantDomParser parser = new AngleSharpDomParser();
        DomDocument? document = parser.Parse(html, baseUrl);
        DomDocument? rendered = renderedHtml is null ? null : parser.Parse(renderedHtml, baseUrl);
        PageAuditContext context = BuildContext(baseUrl, path, document, rendered, renderingMode);

        var search = new CustomContentSearch(options);
        return await search.SearchWithDiagnosticsAsync(context, [item], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Previews one JavaScript snippet against a sample document. Requires a
    /// rendering mode; a non-rendered preview reports the runner's out-of-scope
    /// diagnostic and an empty result.
    /// </summary>
    /// <param name="html">Sample response HTML.</param>
    /// <param name="baseUrl">Document base URL.</param>
    /// <param name="path">URL path (path-scope evaluation).</param>
    /// <param name="snippet">The snippet to evaluate.</param>
    /// <param name="renderedHtml">Optional post-render HTML.</param>
    /// <param name="renderingMode">The audit's rendering mode.</param>
    /// <param name="options">Optional bounds/timeout overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Results plus diagnostics.</returns>
    public static async Task<JsSnippetRunResult> PreviewSnippetAsync(
        string html,
        string baseUrl,
        string path,
        JsSnippetDefinition snippet,
        string? renderedHtml = null,
        RenderMode renderingMode = RenderMode.None,
        JsSnippetOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(snippet);

        ITolerantDomParser parser = new AngleSharpDomParser();
        DomDocument? document = parser.Parse(html, baseUrl);
        DomDocument? rendered = renderedHtml is null ? null : parser.Parse(renderedHtml, baseUrl);
        PageAuditContext context = BuildContext(baseUrl, path, document, rendered, renderingMode);

        var runner = new JintSnippetRunner(options);
        return await runner.RunWithDiagnosticsAsync(context, [snippet], cancellationToken).ConfigureAwait(false);
    }

    private static PageAuditContext BuildContext(
        string baseUrl,
        string path,
        DomDocument? document,
        DomDocument? rendered,
        RenderMode renderingMode)
    {
        var uri = new Uri(baseUrl);
        var url = new UrlRecordDto(
            Id: 0,
            AuditId: 0,
            CanonicalUrl: baseUrl,
            Host: uri.Host,
            Path: path,
            Depth: 0,
            DiscoverySource: DiscoverySource.Seed,
            StatusClass: CrawlStatusClass.Success,
            FinalStatusCode: 200,
            RedirectTargetUrl: null,
            ContentType: "text/html",
            SizeBytes: null,
            TimingJson: null,
            RobotsState: RobotsState.Allowed,
            IndexabilityFlags: IndexabilityFlags.None,
            IsIndexable: true);

        var configuration = new CrawlConfigurationDto(
            Id: 0,
            ProjectId: 0,
            Name: "preview",
            SeedsJson: "[\"" + baseUrl + "\"]",
            ScopeRulesJson: null,
            Depth: null,
            LimitOverrides: null,
            RenderingMode: renderingMode,
            PolitenessJson: null,
            ProxyRoutingJson: null,
            CustomExtractionRulesJson: null,
            HeadersJson: null,
            CookiesJson: null,
            CreatedAt: DateTimeOffset.UnixEpoch,
            UpdatedAt: DateTimeOffset.UnixEpoch);

        return new PageAuditContext(
            AuditId: 0,
            Url: url,
            Configuration: configuration,
            Fetch: new HttpFetchResult(
                FinalUrl: baseUrl,
                StatusCode: 200,
                Headers: new Dictionary<string, string>(),
                Body: Array.Empty<byte>(),
                Ttfb: TimeSpan.Zero,
                TotalDuration: TimeSpan.Zero),
            Document: document,
            RenderedDocument: rendered,
            ScopedText: null,
            CapturedRequests: null);
    }
}
