using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Custom;

/// <summary>
/// The per-page outcome of the whole custom content family
/// (FS-CRAWL-001 §7.9/§7.16/§7.17): extraction value drafts, search matches,
/// snippet result drafts, and the aggregate local diagnostics. Every list is
/// non-null and empty when the family produced nothing.
/// </summary>
/// <param name="Values">Typed extraction drafts for <c>extracted_content</c>.</param>
/// <param name="Matches">Per-item search matches for <c>content_search_results</c>.</param>
/// <param name="Snippets">Snippet result drafts for <c>snippet_results</c>.</param>
/// <param name="Diagnostics">Rule/item/snippet-level diagnostics.</param>
public sealed record CustomContentOutcome(
    IReadOnlyList<ExtractedValueDraft> Values,
    IReadOnlyList<ContentSearchMatch> Matches,
    IReadOnlyList<SnippetResultDraft> Snippets,
    IReadOnlyList<CustomDiagnostic> Diagnostics)
{
    /// <summary>The empty outcome (no definitions, or every component skipped).</summary>
    public static CustomContentOutcome Empty { get; } = new([], [], [], []);
}

/// <summary>
/// Per-audit runner for the custom content family (FS-CRAWL-001 §7.9/§7.16/§7.17).
/// </summary>
/// <remarks>
/// <para>
/// The audit configuration carries ONE opaque JSON document
/// (<c>crawl_configurations.custom_extraction_rules_json</c>). This runner is
/// the single codec + executor for it: it parses
/// <see cref="CustomDefinitionPayload"/> (rules, search items, snippets),
/// builds per-audit options by merging the payload onto the composition
/// root's documented defaults, and runs the real extractor, search surface and
/// snippet runner over the stored page context. It performs NO network I/O —
/// changed rules re-extract from stored bodies on re-audit (§9.6).
/// </para>
/// <para>
/// The engine's own parser predates the richer payload and reads only the
/// locked records; the Host/Execution call site (WP-12-18's wiring seam) is
/// handed this runner as a drop-in replacement so source selection, path
/// scoping, negative terms and per-snippet timeouts reach the engines.
/// </para>
/// </remarks>
public sealed class CustomContentPipeline
{
    private readonly CustomExtractionOptions _extractionDefaults;
    private readonly CustomSearchOptions _searchDefaults;
    private readonly JsSnippetOptions _snippetDefaults;

    /// <summary>
    /// Creates a runner. The defaults are the composition root's registered
    /// bounds; null uses the documented defaults.
    /// </summary>
    /// <param name="extractionDefaults">DI extractor options (bounds).</param>
    /// <param name="searchDefaults">DI search options (bounds).</param>
    /// <param name="snippetDefaults">DI snippet options (bounds).</param>
    public CustomContentPipeline(
        CustomExtractionOptions? extractionDefaults = null,
        CustomSearchOptions? searchDefaults = null,
        JsSnippetOptions? snippetDefaults = null)
    {
        _extractionDefaults = extractionDefaults ?? new CustomExtractionOptions();
        _searchDefaults = searchDefaults ?? new CustomSearchOptions();
        _snippetDefaults = snippetDefaults ?? new JsSnippetOptions();
    }

    /// <summary>
    /// Runs the configured custom content family over one stored page context.
    /// Never throws for a malformed payload or a failing component — a bad
    /// user payload yields the empty outcome, and component failures are
    /// isolated into diagnostics.
    /// </summary>
    /// <param name="context">Stored page audit context (raw and/or rendered documents).</param>
    /// <param name="payloadJson">The configuration's custom-definition document; null/blank = none.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Drafts plus diagnostics; never null.</returns>
    /// <exception cref="ArgumentNullException">Context is null.</exception>
    public async Task<CustomContentOutcome> RunAsync(
        PageAuditContext context,
        string? payloadJson,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        CustomDefinitionPayload payload = CustomDefinitionPayload.Parse(payloadJson);
        if (payload.IsEmpty)
        {
            return CustomContentOutcome.Empty;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var values = new List<ExtractedValueDraft>();
        var matches = new List<ContentSearchMatch>();
        var snippets = new List<SnippetResultDraft>();
        var diagnostics = new List<CustomDiagnostic>();

        if (payload.Rules.Count > 0)
        {
            var extractor = new CustomContentExtractor(payload.MergeExtractionOptions(_extractionDefaults));
            CustomExtractionResult extraction = await extractor
                .ExtractWithDiagnosticsAsync(context, payload.ToLockedRules(), cancellationToken)
                .ConfigureAwait(false);
            values.AddRange(extraction.Values);
            diagnostics.AddRange(extraction.Diagnostics);
        }

        if (payload.SearchItems.Count > 0)
        {
            var search = new CustomContentSearch(payload.MergeSearchOptions(_searchDefaults));
            CustomSearchResult searchResult = await search
                .SearchWithDiagnosticsAsync(context, payload.ToLockedSearchItems(), cancellationToken)
                .ConfigureAwait(false);
            matches.AddRange(searchResult.Matches);
            diagnostics.AddRange(searchResult.Diagnostics);
        }

        // §7.17 requires rendering mode; a non-rendered audit stores no snippet
        // rows at all (the runner's own gate would only record out-of-scope).
        if (payload.Snippets.Count > 0 && context.Configuration.RenderingMode != RenderMode.None)
        {
            var runner = new JintSnippetRunner(payload.MergeSnippetOptions(_snippetDefaults));
            JsSnippetRunResult runResult = await runner
                .RunWithDiagnosticsAsync(context, payload.ToLockedSnippets(), cancellationToken)
                .ConfigureAwait(false);
            snippets.AddRange(runResult.Results);
            diagnostics.AddRange(runResult.Diagnostics);
        }

        return new CustomContentOutcome(values, matches, snippets, diagnostics);
    }
}
