namespace CrawlForge.Audit.Performance;

/// <summary>
/// Stable performance metric keys (FS-CRAWL-001 §7.11) contributed to
/// metric_summaries. Additive-only: existing keys are never repurposed.
/// Documented here for phase-05 aggregation (histograms, worst pages,
/// budget pass-rate).
/// </summary>
public static class PerformanceMetricKeys
{
    /// <summary>Largest Contentful Paint, milliseconds.</summary>
    public const string Lcp = "performance.lcp";

    /// <summary>Cumulative Layout Shift, unitless score.</summary>
    public const string Cls = "performance.cls";

    /// <summary>Interaction to Next Paint lab proxy, milliseconds.</summary>
    public const string InpProxy = "performance.inp-proxy";

    /// <summary>Time to First Byte, milliseconds (from the fetch).</summary>
    public const string Ttfb = "performance.ttfb";

    /// <summary>First Contentful Paint, milliseconds.</summary>
    public const string Fcp = "performance.fcp";

    /// <summary>Total Blocking Time, milliseconds.</summary>
    public const string Tbt = "performance.tbt";

    /// <summary>Used script + stylesheet bytes during render.</summary>
    public const string CoverageUsedBytes = "performance.code-coverage-used-bytes";

    /// <summary>Total fetched script + stylesheet bytes.</summary>
    public const string CoverageTotalBytes = "performance.code-coverage-total-bytes";

    /// <summary>Unused code percentage (0–100).</summary>
    public const string CoverageUnusedPercent = "performance.code-coverage-unused-percent";

    /// <summary>Total DOM element nodes.</summary>
    public const string DomNodes = "performance.dom-nodes";

    /// <summary>Maximum DOM tree depth.</summary>
    public const string DomMaxDepth = "performance.dom-max-depth";

    /// <summary>Maximum DOM tree width (children of one node).</summary>
    public const string DomMaxWidth = "performance.dom-max-width";

    /// <summary>Image element count.</summary>
    public const string ImageCount = "performance.image-count";

    /// <summary>Transferred image bytes (resource timing).</summary>
    public const string ImageBytes = "performance.image-bytes";

    /// <summary>Smallest rendered font size, CSS pixels.</summary>
    public const string MinFontSizePx = "performance.min-font-size-px";

    /// <summary>Total transferred page bytes (document body).</summary>
    public const string TotalBytes = "performance.total-bytes";

    /// <summary>Proxy-captured request count for the page.</summary>
    public const string RequestCount = "performance.request-count";

    /// <summary>Waterfall entries observed for the page (subresources).</summary>
    public const string ResourceCount = "performance.resource-count";

    /// <summary>Total transferred subresource bytes (waterfall).</summary>
    public const string ResourceBytes = "performance.resource-bytes";

    /// <summary>Total page weight: document body plus transferred subresources.</summary>
    public const string PageWeightBytes = "performance.page-weight-bytes";

    /// <summary>Transferred script bytes (waterfall).</summary>
    public const string ScriptBytes = "performance.script-bytes";

    /// <summary>Transferred stylesheet bytes (waterfall).</summary>
    public const string StylesheetBytes = "performance.stylesheet-bytes";

    /// <summary>Transferred font bytes (waterfall).</summary>
    public const string FontBytes = "performance.font-bytes";

    /// <summary>Transferred media (audio/video) bytes (waterfall).</summary>
    public const string MediaBytes = "performance.media-bytes";

    /// <summary>Render-blocking scripts/stylesheets detected in the document.</summary>
    public const string RenderBlockingCount = "performance.render-blocking-count";

    /// <summary>Transferred bytes of images above the large-image threshold.</summary>
    public const string LargeImageBytes = "performance.large-image-bytes";

    /// <summary>Slowest observed response time, milliseconds.</summary>
    public const string SlowestResponseMs = "performance.slowest-response-ms";

    /// <summary>Text-like response bytes served without a compression encoding.</summary>
    public const string UncompressedTextBytes = "performance.uncompressed-text-bytes";
}

/// <summary>
/// Stable performance finding rule keys (FS-CRAWL-001 §7.11). Additive-only.
/// </summary>
public static class PerformanceRuleKeys
{
    /// <summary>LCP band finding (good/needs-improvement/poor).</summary>
    public const string Lcp = "performance.lcp";

    /// <summary>CLS band finding (good/needs-improvement/poor).</summary>
    public const string Cls = "performance.cls";

    /// <summary>INP-proxy band finding (good/needs-improvement/poor).</summary>
    public const string Inp = "performance.inp";

    /// <summary>A user-defined performance budget was exceeded.</summary>
    public const string BudgetExceeded = "performance.budget-exceeded";

    /// <summary>A budget metric could not be evaluated for the page.</summary>
    public const string BudgetNotEvaluated = "performance.budget-not-evaluated";

    /// <summary>A large unused script/stylesheet payload was measured.</summary>
    public const string UnusedCode = "performance.unused-code";

    /// <summary>Render-dependent measurement was skipped (rendering off).</summary>
    public const string RequiresRendering = "performance.requires-rendering";

    /// <summary>The lab probe could not measure the page (local failure).</summary>
    public const string ProbeUnavailable = "performance.probe-unavailable";

    /// <summary>A render-blocking script or stylesheet was detected.</summary>
    public const string RenderBlocking = "performance.render-blocking";

    /// <summary>A text-like response was served without compression.</summary>
    public const string CompressionMissing = "performance.compression-missing";

    /// <summary>A response carried no caching policy (Cache-Control/Expires/ETag).</summary>
    public const string CachingMissing = "performance.caching-missing";

    /// <summary>A response exceeded the slow-response threshold.</summary>
    public const string SlowResponse = "performance.slow-response";

    /// <summary>An image exceeded the large-image byte threshold.</summary>
    public const string LargeImage = "performance.large-image";

    /// <summary>Every performance rule key (host/catalog registration surface).</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Lcp,
        Cls,
        Inp,
        BudgetExceeded,
        BudgetNotEvaluated,
        UnusedCode,
        RequiresRendering,
        ProbeUnavailable,
        RenderBlocking,
        CompressionMissing,
        CachingMissing,
        SlowResponse,
        LargeImage,
    ];
}
