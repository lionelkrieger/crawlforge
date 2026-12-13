/**
 * Performance specialist data loader (WP-12-02, UI-16).
 *
 * Reads the surface through LOCKED routes only:
 *  - `audits.chartSeries` once per bundled performance metric key — the
 *    metric_summaries read surface (per-URL points carry `dimensions.urlId`);
 *  - `audits.listFindings` filtered by `category=performance` (budgets, band
 *    findings, coverage findings);
 *  - `audits.listUrls` for canonical URL identity.
 * Offline a null client or any envelope error degrades to an honest empty
 * result with a message — never a thrown error into the surface.
 *
 * @module surfaces/specialist/performance/performanceData
 */

import type { ChartPoint, Finding, UrlRecordSummary } from '../../../contracts/api/audits';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import type { ApiEnvelope } from '../../../contracts/common/envelope';
import { PERFORMANCE_SURFACE_METRIC_KEYS } from './performanceKeys';
import {
  buildBudgetRows,
  buildPerformanceSummary,
  buildVitalRows,
  type PerformanceBudgetRow,
  type PerformanceSummary,
  type PerformanceVitalRow
} from './performanceModel';

/** Page size used to drain the locked list routes. */
const DRAIN_PAGE_SIZE = 200;
/** Safety bound on pagination loops. */
const MAX_PAGES = 5000;

/** Result of loading the performance surface. */
export interface PerformanceResult {
  readonly rows: readonly PerformanceVitalRow[];
  readonly budgets: readonly PerformanceBudgetRow[];
  readonly summary: PerformanceSummary;
  readonly error: string | null;
}

/** Drains a locked list route to completion (follows envelope pagination). */
async function drainList<TRow>(
  fetchPage: (offset: number, limit: number) => Promise<ApiEnvelope<readonly TRow[]>>,
  signal?: AbortSignal
): Promise<{ rows: TRow[]; error: string | null }> {
  const rows: TRow[] = [];
  let offset = 0;
  for (let page = 0; page < MAX_PAGES; page += 1) {
    if (signal?.aborted) return { rows, error: null };
    let envelope: ApiEnvelope<readonly TRow[]>;
    try {
      envelope = await fetchPage(offset, DRAIN_PAGE_SIZE);
    } catch (error) {
      return { rows, error: error instanceof Error ? error.message : 'Backend unreachable' };
    }
    if (envelope.error) return { rows, error: envelope.error.message };
    const batch = envelope.data ?? [];
    rows.push(...batch);
    const total = envelope.pagination?.total;
    offset += batch.length;
    if (batch.length === 0) break;
    if (typeof total === 'number' && offset >= total) break;
    if (batch.length < DRAIN_PAGE_SIZE && total === undefined) break;
  }
  return { rows, error: null };
}

/** Reads one metric's chart series (the metric_summaries read surface). */
async function loadSeries(
  api: LoopbackApiClient,
  auditId: string,
  metric: string,
  signal?: AbortSignal
): Promise<{ points: readonly ChartPoint[]; error: string | null }> {
  try {
    const envelope = await api.request('audits.chartSeries', {
      params: { id: auditId, metric },
      ...(signal ? { signal } : {})
    });
    if (envelope.error) return { points: [], error: envelope.error.message };
    return { points: envelope.data?.points ?? [], error: null };
  } catch (error) {
    return { points: [], error: error instanceof Error ? error.message : 'Backend unreachable' };
  }
}

/**
 * Loads the performance report surface through the locked routes. Metric
 * series are read in parallel; a failing metric degrades that metric to empty
 * while the rest of the surface still renders.
 */
export async function loadPerformance(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<PerformanceResult> {
  const emptySummary = buildPerformanceSummary([], {}, []);
  const empty: PerformanceResult = { rows: [], budgets: [], summary: emptySummary, error: null };
  if (!api || !auditId) {
    return { ...empty, error: api ? null : 'Backend disconnected — performance is unavailable offline.' };
  }

  const seriesByMetric: Record<string, readonly ChartPoint[]> = {};
  const seriesResults = await Promise.all(
    PERFORMANCE_SURFACE_METRIC_KEYS.map((metric) => loadSeries(api, auditId, metric, signal))
  );
  let firstError: string | null = null;
  for (let index = 0; index < PERFORMANCE_SURFACE_METRIC_KEYS.length; index += 1) {
    const metric = PERFORMANCE_SURFACE_METRIC_KEYS[index];
    const result = seriesResults[index];
    seriesByMetric[metric] = result.points;
    if (result.error && firstError === null) firstError = result.error;
  }

  const findings = await drainList<Finding>(
    (offset, limit) =>
      api.request('audits.listFindings', {
        params: { id: auditId },
        query: { category: 'performance', offset, limit },
        ...(signal ? { signal } : {})
      }),
    signal
  );
  if (findings.error) return { ...empty, error: findings.error };

  const urls = await drainList<UrlRecordSummary>(
    (offset, limit) =>
      api.request('audits.listUrls', {
        params: { id: auditId },
        query: { offset, limit },
        ...(signal ? { signal } : {})
      }),
    signal
  );
  if (urls.error) return { ...empty, error: urls.error };

  const rows = buildVitalRows(seriesByMetric, urls.rows, findings.rows);
  const budgets = buildBudgetRows(findings.rows, urls.rows);
  const summary = buildPerformanceSummary(rows, seriesByMetric, findings.rows);
  return { rows, budgets, summary, error: firstError };
}
