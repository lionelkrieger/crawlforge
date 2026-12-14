/**
 * Comparison / history loaders (WP-12-09, UI-15/UI-07; FS-CRAWL-001 §8.2).
 *
 * Every read goes through the LOCKED loopback routes — `audits.list`,
 * `audits.listFindings`, `audits.listUrls`, `audits.compare`, `audits.scores`,
 * `audits.compareContent` — and every failure degrades to an honest null /
 * empty result so the surfaces stay usable offline. No raw-row recomputation
 * happens client-side beyond the pure derivations in `comparisonModel`.
 *
 * @module surfaces/comparison/comparisonData
 */

import type { LoopbackApiClient } from '../../contracts/api/client';
import type {
  AuditScores,
  AuditSummary,
  ChartPoint,
  Finding,
  UrlRecordSummary
} from '../../contracts/api/audits';
import type { ContentCompareResponse } from '../../contracts/api/content';
import type { ApiEnvelope } from '../../contracts/common/envelope';
import type { HostMapping } from '../../contracts/api/projects';
import {
  buildAuditHistory,
  buildDisappearingContent,
  buildHealthTrend,
  buildIssueTrend,
  buildRetentionSummary,
  buildScoreDeltas,
  buildScoreTrend,
  buildStructuralChanges,
  DEFAULT_AUDIT_RETENTION,
  sharedContentUrls,
  toComparisonFinding,
  type AuditComparisonModel,
  type AuditHistoryEntry,
  type AuditRetentionSummary
} from './comparisonModel';

/** Page size used to drain the locked list routes. */
const DRAIN_PAGE_SIZE = 200;
/** Safety bound on pagination loops (500k URLs / 200 = 2500 pages max). */
const MAX_PAGES = 5000;

/** The full audit-comparison model consumed by the UI-15 surface. */
export interface AuditComparisonState extends AuditComparisonModel {
  readonly error: string | null;
}

/** The audit-history model consumed by the UI-07 surface. */
export interface AuditHistoryState {
  readonly entries: readonly AuditHistoryEntry[];
  readonly scoreTrend: readonly ChartPoint[];
  readonly retention: AuditRetentionSummary;
  readonly error: string | null;
}

/** Degrades any loader failure to null (offline-first, never throws). */
async function safe<T>(load: () => Promise<T>): Promise<T | null> {
  try {
    return await load();
  } catch {
    return null;
  }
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

/** Lists the audits of a project (newest-first), for the selector surfaces. */
export async function loadAuditOptions(
  api: LoopbackApiClient | null,
  projectId: string | null,
  signal?: AbortSignal
): Promise<readonly AuditSummary[]> {
  if (!api || !projectId) return [];
  const result = await drainList<AuditSummary>(
    (offset, limit) =>
      api.request('audits.list', {
        query: { projectId, offset, limit, sort: 'startedAt', order: 'desc' },
        ...(signal ? { signal } : {})
      }),
    signal
  );
  return result.rows;
}

/** Loads the audit history + score trend for one project (UI-07). */
export async function loadAuditHistory(
  api: LoopbackApiClient | null,
  projectId: string | null,
  signal?: AbortSignal
): Promise<AuditHistoryState> {
  if (!api || !projectId) {
    return { entries: [], scoreTrend: [], retention: emptyRetention(), error: null };
  }
  const audits = await drainList<AuditSummary>(
    (offset, limit) =>
      api.request('audits.list', {
        query: { projectId, offset, limit, sort: 'startedAt', order: 'desc' },
        ...(signal ? { signal } : {})
      }),
    signal
  );
  if (audits.error) {
    return { entries: [], scoreTrend: [], retention: emptyRetention(), error: audits.error };
  }

  const scores = new Map<string, AuditScores | null>();
  await Promise.all(
    audits.rows.map(async (audit) => {
      const envelope = await safe(async () =>
        api.request('audits.scores', { params: { id: audit.id }, ...(signal ? { signal } : {}) })
      );
      scores.set(audit.id, envelope?.data ?? null);
    })
  );

  const entries = buildAuditHistory(audits.rows, scores);
  return {
    entries,
    scoreTrend: buildScoreTrend(entries),
    retention: buildRetentionSummary(entries),
    error: null
  };
}

/** Loads the full change-detection model for two audits (UI-15). */
export async function loadAuditComparison(
  api: LoopbackApiClient | null,
  baseAuditId: string | null,
  targetAuditId: string | null,
  hostMappings?: readonly HostMapping[] | null,
  signal?: AbortSignal
): Promise<AuditComparisonState> {
  if (!api || !baseAuditId || !targetAuditId) {
    return emptyComparison(baseAuditId, targetAuditId, api ? null : 'Backend disconnected — comparison is unavailable offline.');
  }

  const comparison = await safe(async () =>
    api.request('audits.compare', {
      query: { auditIdA: baseAuditId, auditIdB: targetAuditId, hostMapping: false },
      ...(signal ? { signal } : {})
    })
  );
  if (!comparison || comparison.error) {
    return emptyComparison(baseAuditId, targetAuditId, comparison?.error?.message ?? 'Comparison is unavailable offline.');
  }

  const [baseFindings, targetFindings, baseUrls, targetUrls, baseScores, targetScores] = await Promise.all([
    drainList<Finding>(
      (offset, limit) =>
        api.request('audits.listFindings', {
          params: { id: baseAuditId },
          query: { offset, limit },
          ...(signal ? { signal } : {})
        }),
      signal
    ),
    drainList<Finding>(
      (offset, limit) =>
        api.request('audits.listFindings', {
          params: { id: targetAuditId },
          query: { offset, limit },
          ...(signal ? { signal } : {})
        }),
      signal
    ),
    drainList<UrlRecordSummary>(
      (offset, limit) =>
        api.request('audits.listUrls', {
          params: { id: baseAuditId },
          query: { offset, limit },
          ...(signal ? { signal } : {})
        }),
      signal
    ),
    drainList<UrlRecordSummary>(
      (offset, limit) =>
        api.request('audits.listUrls', {
          params: { id: targetAuditId },
          query: { offset, limit },
          ...(signal ? { signal } : {})
        }),
      signal
    ),
    safe(async () => api.request('audits.scores', { params: { id: baseAuditId }, ...(signal ? { signal } : {}) })),
    safe(async () => api.request('audits.scores', { params: { id: targetAuditId }, ...(signal ? { signal } : {}) }))
  ]);

  const firstError = [baseFindings.error, targetFindings.error, baseUrls.error, targetUrls.error].find(
    (message): message is string => message !== null
  );
  if (firstError) {
    return emptyComparison(baseAuditId, targetAuditId, firstError);
  }

  const baseUrlMap = new Map(baseUrls.rows.map((url) => [url.id, url]));
  const targetUrlMap = new Map(targetUrls.rows.map((url) => [url.id, url]));

  const issues = buildIssueTrend(
    baseFindings.rows.map((finding) => toComparisonFinding(finding, baseUrlMap)),
    targetFindings.rows.map((finding) => toComparisonFinding(finding, targetUrlMap))
  );
  const structural = buildStructuralChanges(baseUrls.rows, targetUrls.rows, hostMappings);
  const scoreDeltas =
    baseScores?.data && targetScores?.data ? buildScoreDeltas(baseScores.data, targetScores.data) : [];
  const health = buildHealthTrend(scoreDeltas, comparison.data?.metricDeltas ?? []);

  return {
    baseAuditId,
    targetAuditId,
    issues,
    structural,
    disappearingContent: buildDisappearingContent(baseUrls.rows, targetUrls.rows, hostMappings),
    health,
    contentUrls: sharedContentUrls(baseUrls.rows, targetUrls.rows, hostMappings),
    error: null
  };
}

/** Loads the offline content comparison for one shared URL (UI-15). */
export async function loadContentComparison(
  api: LoopbackApiClient | null,
  baseAuditId: string | null,
  targetAuditId: string | null,
  canonicalUrl: string | null,
  hostMapping = false,
  signal?: AbortSignal
): Promise<{ data: ContentCompareResponse | null; error: string | null }> {
  if (!api || !baseAuditId || !targetAuditId || !canonicalUrl) {
    return { data: null, error: api ? null : 'Backend disconnected — content comparison is unavailable offline.' };
  }
  const envelope = await safe(async () =>
    api.request('audits.compareContent', {
      query: { auditIdA: baseAuditId, auditIdB: targetAuditId, canonicalUrl, hostMapping },
      ...(signal ? { signal } : {})
    })
  );
  if (!envelope) {
    return { data: null, error: 'Content comparison is unavailable offline.' };
  }
  if (envelope.error) {
    return { data: null, error: envelope.error.message };
  }
  return { data: envelope.data ?? null, error: null };
}

function emptyRetention(): AuditRetentionSummary {
  return {
    storedCount: 0,
    defaultKeepLast: DEFAULT_AUDIT_RETENTION,
    oldestStartedAt: null,
    newestStartedAt: null
  };
}

function emptyComparison(
  baseAuditId: string | null,
  targetAuditId: string | null,
  error: string | null
): AuditComparisonState {
  return {
    baseAuditId: baseAuditId ?? '',
    targetAuditId: targetAuditId ?? '',
    issues: { newFindings: [], resolvedFindings: [], remainingFindings: [] },
    structural: { addedUrls: [], removedUrls: [] },
    disappearingContent: [],
    health: { overallScoreDelta: null, deterioratingCategories: [], worseningMetrics: [] },
    contentUrls: [],
    error
  };
}
