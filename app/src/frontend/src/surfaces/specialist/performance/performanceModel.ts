/**
 * Performance specialist aggregation (WP-12-02, UI-16; FS-CRAWL-001 §7.11 /
 * §8.2 "Performance / Core Web Vitals").
 *
 * Pure, local computation over the LOCKED wire shapes the surface reads:
 *  - `audits.chartSeries` points (one point per URL per metric; `dimensions.urlId`
 *    carries the owning URL — the metric_summaries read surface);
 *  - `audits.listFindings` performance rows (budget exceedances and band
 *    findings; `evidence.details` carries metric/value/threshold);
 *  - `audits.listUrls` for canonical URL identity.
 * Builds per-URL vitals with public CWV bands, budget rows, the coverage and
 * composition rollup, and the §7.11 aggregations (worst pages, budget
 * exceedances). No fetch, no contract edit.
 *
 * @module surfaces/specialist/performance/performanceModel
 */

import type { ChartPoint, Finding, UrlRecordSummary } from '../../../contracts/api/audits';
import type { JsonValue } from '../../../contracts/common/primitives';
import {
  PERFORMANCE_METRIC_KEYS,
  PERFORMANCE_RULE_KEYS,
  performanceMetricLabel,
  performanceMetricUnit,
  vitalBand,
  vitalBandRank,
  type MetricUnit,
  type VitalBandName
} from './performanceKeys';

/** One per-URL Core Web Vitals row. */
export interface PerformanceVitalRow {
  readonly urlId: string;
  readonly url: string;
  readonly lcp: number | null;
  readonly cls: number | null;
  readonly inp: number | null;
  readonly ttfb: number | null;
  readonly fcp: number | null;
  readonly tbt: number | null;
  readonly lcpBand: VitalBandName | null;
  readonly clsBand: VitalBandName | null;
  readonly inpBand: VitalBandName | null;
  readonly ttfbBand: VitalBandName | null;
  /** Worst of the four vital bands (null when nothing was measured). */
  readonly worstBand: VitalBandName | null;
  readonly worstBandRank: number;
  /** Budget-exceedance findings for this page. */
  readonly budgetExceeded: number;
}

/** One budget exceedance row (§7.11 performance budgets). */
export interface PerformanceBudgetRow {
  readonly id: string;
  readonly urlId: string | null;
  readonly url: string;
  readonly metric: string;
  readonly metricLabel: string;
  readonly value: number | null;
  readonly threshold: number | null;
  readonly unit: MetricUnit | 'requests' | 'score';
  readonly message: string;
}

/** Coverage + composition rollup across the measured pages (§7.11). */
export interface PerformanceComposition {
  readonly pagesMeasured: number;
  readonly averageLcp: number | null;
  readonly averageCls: number | null;
  readonly averageInp: number | null;
  readonly averageTtfb: number | null;
  readonly worstLcp: number | null;
  readonly worstCls: number | null;
  readonly worstInp: number | null;
  readonly worstTtfb: number | null;
  readonly averageUnusedCodePercent: number | null;
  readonly maxDomNodes: number | null;
  readonly maxDomDepth: number | null;
  readonly maxDomWidth: number | null;
  readonly totalImageCount: number | null;
  readonly totalImageBytes: number | null;
  readonly smallestFontPx: number | null;
  readonly maxPageWeightBytes: number | null;
  readonly averageRequests: number | null;
  readonly totalRenderBlocking: number | null;
}

/** Aggregated performance report surface (UI-16). */
export interface PerformanceSummary extends PerformanceComposition {
  readonly totalFindings: number;
  readonly budgetExceedanceCount: number;
  readonly budgetNotEvaluatedCount: number;
  readonly pagesWithinBudget: number;
  /** Share of measured pages with no budget exceedance (0..1). */
  readonly budgetPassRate: number;
  readonly poorVitalPages: number;
  readonly needsImprovementVitalPages: number;
}

/** Reads a string dimension; null for absent/non-string. */
function dimensionString(point: ChartPoint, key: string): string | null {
  const value = point.dimensions?.[key];
  return typeof value === 'string' ? value : null;
}

/** Reads a numeric detail; null for absent/non-number. */
function detailNumber(details: Readonly<Record<string, JsonValue>> | undefined, key: string): number | null {
  const value = details?.[key];
  return typeof value === 'number' ? value : null;
}

/** Reads a string detail; null for absent/non-string. */
function detailString(details: Readonly<Record<string, JsonValue>> | undefined, key: string): string | null {
  const value = details?.[key];
  return typeof value === 'string' ? value : null;
}

function numberOrNull(value: number | null | undefined): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}

/**
 * Builds the per-URL vitals rows from the chart-series points and the budget
 * findings. `seriesByMetric` maps a metric key to its points; the URL dimension
 * is required (a point without `urlId` cannot be placed per page).
 */
export function buildVitalRows(
  seriesByMetric: Readonly<Record<string, readonly ChartPoint[]>>,
  urls: readonly UrlRecordSummary[],
  budgetFindings: readonly Finding[]
): readonly PerformanceVitalRow[] {
  const urlById = new Map<string, UrlRecordSummary>();
  for (const record of urls) urlById.set(record.id, record);

  const budgetByUrl = new Map<string, number>();
  for (const finding of budgetFindings) {
    if (finding.ruleKey !== PERFORMANCE_RULE_KEYS.BudgetExceeded || !finding.urlId) continue;
    budgetByUrl.set(finding.urlId, (budgetByUrl.get(finding.urlId) ?? 0) + 1);
  }

  const metricKeys = [
    PERFORMANCE_METRIC_KEYS.Lcp,
    PERFORMANCE_METRIC_KEYS.Cls,
    PERFORMANCE_METRIC_KEYS.InpProxy,
    PERFORMANCE_METRIC_KEYS.Ttfb,
    PERFORMANCE_METRIC_KEYS.Fcp,
    PERFORMANCE_METRIC_KEYS.Tbt
  ];
  const byUrl = new Map<string, Map<string, number>>();
  for (const metricKey of metricKeys) {
    for (const point of seriesByMetric[metricKey] ?? []) {
      const urlId = dimensionString(point, 'urlId');
      if (urlId === null) continue;
      let bucket = byUrl.get(urlId);
      if (!bucket) {
        bucket = new Map<string, number>();
        byUrl.set(urlId, bucket);
      }
      bucket.set(metricKey, point.value);
    }
  }

  const rows: PerformanceVitalRow[] = [];
  for (const [urlId, values] of byUrl) {
    const lcp = numberOrNull(values.get(PERFORMANCE_METRIC_KEYS.Lcp));
    const cls = numberOrNull(values.get(PERFORMANCE_METRIC_KEYS.Cls));
    const inp = numberOrNull(values.get(PERFORMANCE_METRIC_KEYS.InpProxy));
    const ttfb = numberOrNull(values.get(PERFORMANCE_METRIC_KEYS.Ttfb));
    const lcpBand = lcp === null ? null : vitalBand(PERFORMANCE_METRIC_KEYS.Lcp, lcp);
    const clsBand = cls === null ? null : vitalBand(PERFORMANCE_METRIC_KEYS.Cls, cls);
    const inpBand = inp === null ? null : vitalBand(PERFORMANCE_METRIC_KEYS.InpProxy, inp);
    const ttfbBand = ttfb === null ? null : vitalBand(PERFORMANCE_METRIC_KEYS.Ttfb, ttfb);

    const bands = [lcpBand, clsBand, inpBand, ttfbBand];
    let worstBand: VitalBandName | null = null;
    let worstRank = -1;
    for (const band of bands) {
      const rank = vitalBandRank(band);
      if (rank > worstRank) {
        worstRank = rank;
        worstBand = band;
      }
    }

    rows.push({
      urlId,
      url: urlById.get(urlId)?.canonicalUrl ?? urlId,
      lcp,
      cls,
      inp,
      ttfb,
      fcp: numberOrNull(values.get(PERFORMANCE_METRIC_KEYS.Fcp)),
      tbt: numberOrNull(values.get(PERFORMANCE_METRIC_KEYS.Tbt)),
      lcpBand,
      clsBand,
      inpBand,
      ttfbBand,
      worstBand: worstBand,
      worstBandRank: worstBand === null ? Number.MAX_SAFE_INTEGER : worstRank,
      budgetExceeded: budgetByUrl.get(urlId) ?? 0
    });
  }

  rows.sort(
    (a, b) =>
      a.worstBandRank - b.worstBandRank ||
      (b.lcp ?? Number.NEGATIVE_INFINITY) - (a.lcp ?? Number.NEGATIVE_INFINITY) ||
      a.url.localeCompare(b.url)
  );
  return rows;
}

/** Normalizes the engine's budget unit token to the surface's unit enum. */
function normalizeBudgetUnit(raw: string | null, metric: string): PerformanceBudgetRow['unit'] {
  switch (raw) {
    case 'milliseconds':
    case 'ms':
      return 'ms';
    case 'bytes':
      return 'bytes';
    case 'requests':
    case 'count':
      return 'requests';
    case 'score':
      return 'score';
    case 'percent':
      return 'percent';
    default:
      return performanceMetricUnit(metric);
  }
}

/** Builds the budget-exceedance rows from the performance findings. */
export function buildBudgetRows(
  findings: readonly Finding[],
  urls: readonly UrlRecordSummary[]
): readonly PerformanceBudgetRow[] {
  const urlById = new Map<string, UrlRecordSummary>();
  for (const record of urls) urlById.set(record.id, record);

  const rows: PerformanceBudgetRow[] = [];
  for (const finding of findings) {
    if (finding.ruleKey !== PERFORMANCE_RULE_KEYS.BudgetExceeded) continue;
    const details = finding.evidence?.details;
    const metric = detailString(details, 'metric') ?? finding.ruleKey;
    const nestedUnit = details?.details;
    const unitValue = nestedUnit && typeof nestedUnit === 'object'
      ? (nestedUnit as Readonly<Record<string, JsonValue>>).unit
      : null;
    rows.push({
      id: finding.id,
      urlId: finding.urlId,
      url: (finding.urlId && urlById.get(finding.urlId)?.canonicalUrl) || finding.urlId || '—',
      metric,
      metricLabel: performanceMetricLabel(metric),
      value: detailNumber(details, 'value'),
      threshold: detailNumber(details, 'threshold'),
      unit: normalizeBudgetUnit(typeof unitValue === 'string' ? unitValue : null, metric),
      message: finding.message
    });
  }

  rows.sort((a, b) => a.metricLabel.localeCompare(b.metricLabel) || a.url.localeCompare(b.url) || a.id.localeCompare(b.id));
  return rows;
}

function average(values: readonly number[]): number | null {
  if (values.length === 0) return null;
  return values.reduce((sum, value) => sum + value, 0) / values.length;
}

function max(values: readonly number[]): number | null {
  return values.length === 0 ? null : Math.max(...values);
}

function min(values: readonly number[]): number | null {
  return values.length === 0 ? null : Math.min(...values);
}

function sum(values: readonly number[]): number | null {
  return values.length === 0 ? null : values.reduce((total, value) => total + value, 0);
}

/** Builds the coverage/composition rollup and the surface summary. */
export function buildPerformanceSummary(
  rows: readonly PerformanceVitalRow[],
  compositionSeries: Readonly<Record<string, readonly ChartPoint[]>>,
  findings: readonly Finding[]
): PerformanceSummary {
  const lcps = rows.map((row) => row.lcp).filter((value): value is number => value !== null);
  const clss = rows.map((row) => row.cls).filter((value): value is number => value !== null);
  const inps = rows.map((row) => row.inp).filter((value): value is number => value !== null);
  const ttfbs = rows.map((row) => row.ttfb).filter((value): value is number => value !== null);

  const points = (key: string): number[] =>
    (compositionSeries[key] ?? [])
      .map((point) => point.value)
      .filter((value) => Number.isFinite(value));

  const unused = points(PERFORMANCE_METRIC_KEYS.CoverageUnusedPercent);
  const domNodes = points(PERFORMANCE_METRIC_KEYS.DomNodes);
  const domDepth = points(PERFORMANCE_METRIC_KEYS.DomMaxDepth);
  const domWidth = points(PERFORMANCE_METRIC_KEYS.DomMaxWidth);
  const imageCount = points(PERFORMANCE_METRIC_KEYS.ImageCount);
  const imageBytes = points(PERFORMANCE_METRIC_KEYS.ImageBytes);
  const fonts = points(PERFORMANCE_METRIC_KEYS.MinFontSizePx);
  const pageWeight = points(PERFORMANCE_METRIC_KEYS.PageWeightBytes);
  const requests = points(PERFORMANCE_METRIC_KEYS.RequestCount);
  const renderBlocking = points(PERFORMANCE_METRIC_KEYS.RenderBlockingCount);

  const budgetExceedanceCount = findings.filter(
    (finding) => finding.ruleKey === PERFORMANCE_RULE_KEYS.BudgetExceeded
  ).length;
  const budgetNotEvaluatedCount = findings.filter(
    (finding) => finding.ruleKey === PERFORMANCE_RULE_KEYS.BudgetNotEvaluated
  ).length;
  const affectedPages = new Set(
    findings
      .filter((finding) => finding.ruleKey === PERFORMANCE_RULE_KEYS.BudgetExceeded && finding.urlId)
      .map((finding) => finding.urlId as string)
  ).size;
  const pagesWithinBudget = Math.max(0, rows.length - affectedPages);

  const poorVitalPages = rows.filter((row) => row.worstBand === 'poor').length;
  const needsImprovementVitalPages = rows.filter((row) => row.worstBand === 'needs-improvement').length;

  return {
    pagesMeasured: rows.length,
    averageLcp: average(lcps),
    averageCls: average(clss),
    averageInp: average(inps),
    averageTtfb: average(ttfbs),
    worstLcp: max(lcps),
    worstCls: max(clss),
    worstInp: max(inps),
    worstTtfb: max(ttfbs),
    averageUnusedCodePercent: average(unused),
    maxDomNodes: max(domNodes),
    maxDomDepth: max(domDepth),
    maxDomWidth: max(domWidth),
    totalImageCount: sum(imageCount),
    totalImageBytes: sum(imageBytes),
    smallestFontPx: min(fonts),
    maxPageWeightBytes: max(pageWeight),
    averageRequests: average(requests),
    totalRenderBlocking: sum(renderBlocking),
    totalFindings: findings.length,
    budgetExceedanceCount,
    budgetNotEvaluatedCount,
    pagesWithinBudget,
    budgetPassRate: rows.length === 0 ? 0 : pagesWithinBudget / rows.length,
    poorVitalPages,
    needsImprovementVitalPages
  };
}
