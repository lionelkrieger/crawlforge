namespace CrawlForge.Audit.Accessibility;

/// <summary>
/// One element's rendered (computed) style facts used by the color-contrast
/// check (FS-CRAWL-001 §7.10: checks that require layout or computed style run
/// against the rendered tree). Supplied by the host wiring through
/// <see cref="AccessibilityAnalyzerOptions.RenderedStyles"/> — the analyzer
/// never launches a browser and never fetches; a null snapshot means the
/// contrast rule falls back to the rendered document's own inline/embedded
/// declarations and otherwise reports a requires-rendering notice.
/// </summary>
/// <param name="Color">Computed color (any CSS color notation).</param>
/// <param name="BackgroundColor">Computed background-color (any CSS color notation).</param>
/// <param name="FontSizePx">Computed font size in CSS pixels, when measured.</param>
/// <param name="Bold">Computed font weight is bold.</param>
public sealed record RenderedStyleSample(
    string? Color,
    string? BackgroundColor,
    double? FontSizePx,
    bool Bold);

/// <summary>
/// A page's rendered-style snapshot: element locators mapped to their computed
/// style facts. Locators are the analyzer's own CSS-like paths (for example
/// <c>html &gt; body:nth-of-type(1) &gt; p:nth-of-type(2)</c>); an XPath key is
/// also accepted. <see cref="Url"/> is the page the snapshot was captured from
/// (null = unspecified, matched by the caller).
/// </summary>
/// <param name="Url">Page URL the snapshot belongs to, when known.</param>
/// <param name="Source">Local capture source label (for example "rendered-computed-style").</param>
/// <param name="ByLocator">Computed style per element locator.</param>
public sealed record RenderedStyleSnapshot(
    string? Url,
    string Source,
    IReadOnlyDictionary<string, RenderedStyleSample> ByLocator)
{
    /// <summary>True when the snapshot can apply to the given page URL.</summary>
    /// <param name="url">Page URL under analysis.</param>
    /// <returns>True when the snapshot is unspecified or matches the page.</returns>
    public bool IsFor(string? url) =>
        string.IsNullOrWhiteSpace(Url) || string.Equals(Url, url, StringComparison.Ordinal);

    /// <summary>Looks up a computed style by CSS path, then by XPath.</summary>
    /// <param name="cssPath">Analyzer CSS-like locator.</param>
    /// <param name="xPath">Analyzer XPath locator.</param>
    /// <returns>The computed style, or null when the element is absent.</returns>
    public RenderedStyleSample? Find(string? cssPath, string? xPath)
    {
        if (cssPath is not null && ByLocator.TryGetValue(cssPath, out var byCss))
        {
            return byCss;
        }

        return xPath is not null && ByLocator.TryGetValue(xPath, out var byXPath) ? byXPath : null;
    }
}
