/**
 * Performance specialist vocabulary (WP-12-02, UI-16; FS-CRAWL-001 §7.11 /
 * §8.2 "Performance / Core Web Vitals"; CAP-C-082/084/085/088/089/098,
 * CAP-C-X02/X03/X04).
 *
 * Every metric key mirrors the BUNDLED backend metric catalogue
 * (`CrawlForge.Audit.Performance.PerformanceMetricKeys`); every rule key mirrors
 * `PerformanceRuleKeys`. The CWV bands are the publicly documented thresholds
 * (web.dev) that the backend analyzer also uses (PerformanceAnalyzerOptions).
 * This module only labels and bands those locked keys for the report surface.
 *
 * @module surfaces/specialist/performance/performanceKeys
 */

/** Stable performance metric keys (mirror of the bundled backend catalogue). */
export const PERFORMANCE_METRIC_KEYS = {
  Lcp: 'performance.lcp',
  Cls: 'performance.cls',
  InpProxy: 'performance.inp-proxy',
  Ttfb: 'performance.ttfb',
  Fcp: 'performance.fcp',
  Tbt: 'performance.tbt',
  CoverageUsedBytes: 'performance.code-coverage-used-bytes',
  CoverageTotalBytes: 'performance.code-coverage-total-bytes',
  CoverageUnusedPercent: 'performance.code-coverage-unused-percent',
  DomNodes: 'performance.dom-nodes',
  DomMaxDepth: 'performance.dom-max-depth',
  DomMaxWidth: 'performance.dom-max-width',
  ImageCount: 'performance.image-count',
  ImageBytes: 'performance.image-bytes',
  MinFontSizePx: 'performance.min-font-size-px',
  TotalBytes: 'performance.total-bytes',
  RequestCount: 'performance.request-count',
  ResourceCount: 'performance.resource-count',
  ResourceBytes: 'performance.resource-bytes',
  PageWeightBytes: 'performance.page-weight-bytes',
  ScriptBytes: 'performance.script-bytes',
  StylesheetBytes: 'performance.stylesheet-bytes',
  FontBytes: 'performance.font-bytes',
  MediaBytes: 'performance.media-bytes',
  RenderBlockingCount: 'performance.render-blocking-count',
  LargeImageBytes: 'performance.large-image-bytes',
  SlowestResponseMs: 'performance.slowest-response-ms',
  UncompressedTextBytes: 'performance.uncompressed-text-bytes'
} as const;

/** Stable performance finding rule keys (mirror of the backend catalogue). */
export const PERFORMANCE_RULE_KEYS = {
  Lcp: 'performance.lcp',
  Cls: 'performance.cls',
  Inp: 'performance.inp',
  BudgetExceeded: 'performance.budget-exceeded',
  BudgetNotEvaluated: 'performance.budget-not-evaluated',
  UnusedCode: 'performance.unused-code',
  RequiresRendering: 'performance.requires-rendering',
  ProbeUnavailable: 'performance.probe-unavailable',
  RenderBlocking: 'performance.render-blocking',
  CompressionMissing: 'performance.compression-missing',
  CachingMissing: 'performance.caching-missing',
  SlowResponse: 'performance.slow-response',
  LargeImage: 'performance.large-image'
} as const;

/** The four per-URL Core Web Vitals the surface leads with (§7.11). */
export const VITAL_METRIC_KEYS = [
  PERFORMANCE_METRIC_KEYS.Lcp,
  PERFORMANCE_METRIC_KEYS.Cls,
  PERFORMANCE_METRIC_KEYS.InpProxy,
  PERFORMANCE_METRIC_KEYS.Ttfb
] as const;

/** Lab-only vitals surfaced as secondary columns. */
export const LAB_METRIC_KEYS = [PERFORMANCE_METRIC_KEYS.Fcp, PERFORMANCE_METRIC_KEYS.Tbt] as const;

/** Coverage + composition metrics aggregated in the summary panel. */
export const COMPOSITION_METRIC_KEYS = [
  PERFORMANCE_METRIC_KEYS.CoverageUnusedPercent,
  PERFORMANCE_METRIC_KEYS.DomNodes,
  PERFORMANCE_METRIC_KEYS.DomMaxDepth,
  PERFORMANCE_METRIC_KEYS.DomMaxWidth,
  PERFORMANCE_METRIC_KEYS.ImageCount,
  PERFORMANCE_METRIC_KEYS.ImageBytes,
  PERFORMANCE_METRIC_KEYS.MinFontSizePx,
  PERFORMANCE_METRIC_KEYS.PageWeightBytes,
  PERFORMANCE_METRIC_KEYS.TotalBytes,
  PERFORMANCE_METRIC_KEYS.RequestCount,
  PERFORMANCE_METRIC_KEYS.ResourceCount,
  PERFORMANCE_METRIC_KEYS.RenderBlockingCount
] as const;

/** Every metric key the surface reads through `audits.chartSeries`. */
export const PERFORMANCE_SURFACE_METRIC_KEYS = [
  ...VITAL_METRIC_KEYS,
  ...LAB_METRIC_KEYS,
  ...COMPOSITION_METRIC_KEYS
] as const;

/** Human labels for the metric keys. */
export const PERFORMANCE_METRIC_LABELS: Readonly<Record<string, string>> = {
  [PERFORMANCE_METRIC_KEYS.Lcp]: 'LCP',
  [PERFORMANCE_METRIC_KEYS.Cls]: 'CLS',
  [PERFORMANCE_METRIC_KEYS.InpProxy]: 'INP (lab proxy)',
  [PERFORMANCE_METRIC_KEYS.Ttfb]: 'TTFB',
  [PERFORMANCE_METRIC_KEYS.Fcp]: 'FCP',
  [PERFORMANCE_METRIC_KEYS.Tbt]: 'TBT',
  [PERFORMANCE_METRIC_KEYS.CoverageUsedBytes]: 'Used code bytes',
  [PERFORMANCE_METRIC_KEYS.CoverageTotalBytes]: 'Total code bytes',
  [PERFORMANCE_METRIC_KEYS.CoverageUnusedPercent]: 'Unused code %',
  [PERFORMANCE_METRIC_KEYS.DomNodes]: 'DOM nodes',
  [PERFORMANCE_METRIC_KEYS.DomMaxDepth]: 'Max DOM depth',
  [PERFORMANCE_METRIC_KEYS.DomMaxWidth]: 'Max DOM width',
  [PERFORMANCE_METRIC_KEYS.ImageCount]: 'Images',
  [PERFORMANCE_METRIC_KEYS.ImageBytes]: 'Image bytes',
  [PERFORMANCE_METRIC_KEYS.MinFontSizePx]: 'Min font size',
  [PERFORMANCE_METRIC_KEYS.TotalBytes]: 'Document bytes',
  [PERFORMANCE_METRIC_KEYS.RequestCount]: 'Requests',
  [PERFORMANCE_METRIC_KEYS.ResourceCount]: 'Resources',
  [PERFORMANCE_METRIC_KEYS.ResourceBytes]: 'Resource bytes',
  [PERFORMANCE_METRIC_KEYS.PageWeightBytes]: 'Page weight',
  [PERFORMANCE_METRIC_KEYS.ScriptBytes]: 'Script bytes',
  [PERFORMANCE_METRIC_KEYS.StylesheetBytes]: 'Stylesheet bytes',
  [PERFORMANCE_METRIC_KEYS.FontBytes]: 'Font bytes',
  [PERFORMANCE_METRIC_KEYS.MediaBytes]: 'Media bytes',
  [PERFORMANCE_METRIC_KEYS.RenderBlockingCount]: 'Render-blocking',
  [PERFORMANCE_METRIC_KEYS.LargeImageBytes]: 'Large-image bytes',
  [PERFORMANCE_METRIC_KEYS.SlowestResponseMs]: 'Slowest response',
  [PERFORMANCE_METRIC_KEYS.UncompressedTextBytes]: 'Uncompressed text bytes'
};

/** Human labels for the finding rule keys. */
export const PERFORMANCE_RULE_LABELS: Readonly<Record<string, string>> = {
  [PERFORMANCE_RULE_KEYS.Lcp]: 'LCP band',
  [PERFORMANCE_RULE_KEYS.Cls]: 'CLS band',
  [PERFORMANCE_RULE_KEYS.Inp]: 'INP band',
  [PERFORMANCE_RULE_KEYS.BudgetExceeded]: 'Budget exceeded',
  [PERFORMANCE_RULE_KEYS.BudgetNotEvaluated]: 'Budget not evaluated',
  [PERFORMANCE_RULE_KEYS.UnusedCode]: 'Unused code',
  [PERFORMANCE_RULE_KEYS.RequiresRendering]: 'Needs rendering',
  [PERFORMANCE_RULE_KEYS.ProbeUnavailable]: 'Probe unavailable',
  [PERFORMANCE_RULE_KEYS.RenderBlocking]: 'Render blocking',
  [PERFORMANCE_RULE_KEYS.CompressionMissing]: 'Compression missing',
  [PERFORMANCE_RULE_KEYS.CachingMissing]: 'Caching missing',
  [PERFORMANCE_RULE_KEYS.SlowResponse]: 'Slow response',
  [PERFORMANCE_RULE_KEYS.LargeImage]: 'Large image'
};

/** CWV band name. */
export type VitalBandName = 'good' | 'needs-improvement' | 'poor';

/** Public CWV thresholds (web.dev; mirror PerformanceAnalyzerOptions defaults). */
export const VITAL_BANDS: Readonly<Record<string, { readonly good: number; readonly poor: number }>> = {
  [PERFORMANCE_METRIC_KEYS.Lcp]: { good: 2500, poor: 4000 },
  [PERFORMANCE_METRIC_KEYS.Cls]: { good: 0.1, poor: 0.25 },
  [PERFORMANCE_METRIC_KEYS.InpProxy]: { good: 200, poor: 500 },
  // TTFB reference bands (web.dev: 800 / 1800 ms).
  [PERFORMANCE_METRIC_KEYS.Ttfb]: { good: 800, poor: 1800 }
};

/** Bands a measured vital value; null when the metric has no public band. */
export function vitalBand(metricKey: string, value: number): VitalBandName | null {
  const band = VITAL_BANDS[metricKey];
  if (!band) return null;
  if (value <= band.good) return 'good';
  if (value <= band.poor) return 'needs-improvement';
  return 'poor';
}

/** Sort rank of a band (lower = better); unknown bands sort last. */
export function vitalBandRank(band: VitalBandName | null): number {
  if (band === 'good') return 0;
  if (band === 'needs-improvement') return 1;
  if (band === 'poor') return 2;
  return 3;
}

/** Human label for a metric key (falls back to the raw key). */
export function performanceMetricLabel(metricKey: string): string {
  return PERFORMANCE_METRIC_LABELS[metricKey] ?? metricKey;
}

/** Human label for a rule key (falls back to the raw key). */
export function performanceRuleLabel(ruleKey: string): string {
  return PERFORMANCE_RULE_LABELS[ruleKey] ?? ruleKey;
}

/** Formatting hints per metric key (vital ms / score / bytes / percent / count). */
export type MetricUnit = 'ms' | 'score' | 'bytes' | 'percent' | 'count' | 'px';

/** Unit used to format a metric value on the surface. */
export function performanceMetricUnit(metricKey: string): MetricUnit {
  if (metricKey === PERFORMANCE_METRIC_KEYS.Cls) return 'score';
  if (metricKey === PERFORMANCE_METRIC_KEYS.CoverageUnusedPercent) return 'percent';
  if (
    metricKey === PERFORMANCE_METRIC_KEYS.TotalBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.ResourceBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.PageWeightBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.ScriptBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.StylesheetBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.FontBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.MediaBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.LargeImageBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.ImageBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.CoverageUsedBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.CoverageTotalBytes ||
    metricKey === PERFORMANCE_METRIC_KEYS.UncompressedTextBytes
  ) {
    return 'bytes';
  }
  if (metricKey === PERFORMANCE_METRIC_KEYS.MinFontSizePx) return 'px';
  if (
    metricKey === PERFORMANCE_METRIC_KEYS.Lcp ||
    metricKey === PERFORMANCE_METRIC_KEYS.InpProxy ||
    metricKey === PERFORMANCE_METRIC_KEYS.Ttfb ||
    metricKey === PERFORMANCE_METRIC_KEYS.Fcp ||
    metricKey === PERFORMANCE_METRIC_KEYS.Tbt ||
    metricKey === PERFORMANCE_METRIC_KEYS.SlowestResponseMs
  ) {
    return 'ms';
  }
  return 'count';
}
