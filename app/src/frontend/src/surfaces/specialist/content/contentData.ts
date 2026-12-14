/**
 * Content & SEO specialist data access (WP-12-08, UI-16).
 *
 * Typed, bounded loaders over the locked read routes for each specialist
 * surface. Every loader drains envelope pagination with a hard page bound,
 * degrades to an honest error value (never throws), and accepts an abort
 * signal. Offline (null client) yields a diagnostic with no rows.
 *
 * @module surfaces/specialist/content/contentData
 */

import type { LoopbackApiClient } from '../../../contracts/api/client';
import type { ApiEnvelope } from '../../../contracts/common/envelope';
import type { AuditScores, Finding, LinkEdge, UrlRecordSummary } from '../../../contracts/api/audits';
import type { NgramCannibalizationCluster, NgramRow, TopicalGap } from '../../../contracts/api/ngrams';
import type { LinkOpportunity, SemanticCluster } from '../../../contracts/api/semantics';
import type { TechnologyDetection } from '../../../contracts/api/content';
import type { RedirectMatrixResult } from '../../../contracts/api/redirect-matrix';
import type { WafBlock, WafBlocksSummary } from '../../../contracts/api/waf';

/** Default page size for drained list routes. */
const PAGE_SIZE = 200;

/** Banded result base: rows plus an optional envelope/transport error. */
export interface SurfaceData<TRow> {
  readonly rows: readonly TRow[];
  readonly error: string | null;
}

/** N-gram surface data (top rows, cannibalization clusters, topical gaps). */
export interface NgramSurfaceData extends SurfaceData<NgramRow> {
  readonly cannibalization: readonly NgramCannibalizationCluster[];
  readonly gaps: readonly TopicalGap[];
}

/** Semantic surface data (link opportunities + clusters). */
export interface SemanticSurfaceData extends SurfaceData<LinkOpportunity> {
  readonly clusters: readonly SemanticCluster[];
}

/** Structured-data surface data (findings joined to URL summaries). */
export interface StructuredDataSurfaceData extends SurfaceData<Finding> {
  readonly urls: readonly UrlRecordSummary[];
}

/** Link-equity surface data (link edges joined to URL summaries). */
export interface EquitySurfaceData extends SurfaceData<LinkEdge> {
  readonly urls: readonly UrlRecordSummary[];
  /** True when the bounded drain stopped before the server total. */
  readonly truncated: boolean;
}

/** WAF surface data (blocks + live summary). */
export interface WafSurfaceData extends SurfaceData<WafBlock> {
  readonly summary: WafBlocksSummary | null;
}

function offline<T>(): SurfaceData<T> {
  return { rows: [], error: 'Backend disconnected — this specialist surface is unavailable offline.' };
}

function message(error: unknown): string {
  return error instanceof Error ? error.message : 'Backend unreachable';
}

/** Drains a locked list route with a hard page bound. */
async function drain<TRow>(
  fetchPage: (offset: number, limit: number) => Promise<ApiEnvelope<readonly TRow[]>>,
  signal: AbortSignal | undefined,
  maxPages: number
): Promise<{ rows: TRow[]; error: string | null; truncated: boolean }> {
  const rows: TRow[] = [];
  let offset = 0;
  for (let page = 0; page < maxPages; page += 1) {
    if (signal?.aborted) return { rows, error: null, truncated: false };
    let envelope: ApiEnvelope<readonly TRow[]>;
    try {
      envelope = await fetchPage(offset, PAGE_SIZE);
    } catch (error) {
      return { rows, error: message(error), truncated: false };
    }
    if (envelope.error) return { rows, error: envelope.error.message, truncated: false };
    const batch = envelope.data ?? [];
    rows.push(...batch);
    offset += batch.length;
    const total = envelope.pagination?.total;
    if (batch.length === 0) return { rows, error: null, truncated: false };
    if (typeof total === 'number' && offset >= total) return { rows, error: null, truncated: false };
    if (batch.length < PAGE_SIZE && total === undefined) return { rows, error: null, truncated: false };
  }
  return { rows, error: null, truncated: true };
}

/**
 * Derives the segment picker options from the audit's URL tree: distinct
 * first path segments with their URL counts, most frequent first. Bounded to
 * the first 4,000 URLs (20 pages); the picker is a client-side scope, not a
 * server filter.
 */
export async function loadSegmentOptions(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<{ segments: readonly { segment: string; count: number }[]; error: string | null }> {
  if (!api || !auditId) return { segments: [], error: null };
  const urls = await drain<UrlRecordSummary>(
    (offset, limit) =>
      api.request('audits.listUrls', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    20
  );
  const counts = new Map<string, number>();
  for (const url of urls.rows) {
    let segment = '(root)';
    try {
      const first = new URL(url.canonicalUrl).pathname.split('/').filter((part) => part.length > 0)[0];
      if (first) segment = first;
    } catch {
      // Unparseable URLs fold into the root segment.
    }
    counts.set(segment, (counts.get(segment) ?? 0) + 1);
  }
  return {
    segments: [...counts.entries()]
      .map(([segment, count]) => ({ segment, count }))
      .sort((a, b) => b.count - a.count || a.segment.localeCompare(b.segment)),
    error: urls.error
  };
}

/** Loads the n-gram surface: site rows, cannibalization clusters, gaps. */
export async function loadNgramSurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<NgramSurfaceData> {
  if (!api || !auditId) return { ...offline<NgramRow>(), cannibalization: [], gaps: [] };
  const rows = await drain<NgramRow>(
    (offset, limit) => api.request('ngrams.list', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    100
  );
  if (rows.error) return { rows: rows.rows, error: rows.error, cannibalization: [], gaps: [] };
  try {
    const [cannibalization, gaps] = await Promise.all([
      api.request('ngrams.cannibalization', { params: { id: auditId }, query: { offset: 0, limit: 500 }, ...(signal ? { signal } : {}) }),
      api.request('ngrams.gaps', { params: { id: auditId }, query: { offset: 0, limit: 500 }, ...(signal ? { signal } : {}) })
    ]);
    return {
      rows: rows.rows,
      error: cannibalization.error?.message ?? gaps.error?.message ?? null,
      cannibalization: cannibalization.data ?? [],
      gaps: gaps.data ?? []
    };
  } catch (error) {
    return { rows: rows.rows, error: message(error), cannibalization: [], gaps: [] };
  }
}

/** Loads semantic link opportunities and clusters. */
export async function loadSemanticSurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<SemanticSurfaceData> {
  if (!api || !auditId) return { ...offline<LinkOpportunity>(), clusters: [] };
  const rows = await drain<LinkOpportunity>(
    (offset, limit) =>
      api.request('semantics.linkOpportunities', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    100
  );
  const clusters = await drain<SemanticCluster>(
    (offset, limit) =>
      api.request('semantics.clusters', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    100
  );
  return { rows: rows.rows, clusters: clusters.rows, error: rows.error ?? clusters.error };
}

/** Loads structured-data findings plus the URL summaries they join to. */
export async function loadStructuredDataSurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<StructuredDataSurfaceData> {
  if (!api || !auditId) return { ...offline<Finding>(), urls: [] };
  const findings = await drain<Finding>(
    (offset, limit) =>
      api.request('audits.listFindings', {
        params: { id: auditId },
        query: { category: 'structured-data', offset, limit },
        ...(signal ? { signal } : {})
      }),
    signal,
    200
  );
  const urls = await drain<UrlRecordSummary>(
    (offset, limit) =>
      api.request('audits.listUrls', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    2500
  );
  return { rows: findings.rows, urls: urls.rows, error: findings.error ?? urls.error };
}

/** Loads technology detections. */
export async function loadTechnologySurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<SurfaceData<TechnologyDetection>> {
  if (!api || !auditId) return offline<TechnologyDetection>();
  return drain<TechnologyDetection>(
    (offset, limit) =>
      api.request('audits.listTechnologies', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    100
  );
}

/** Loads the audit scores payload (single object, not a list). */
export async function loadScoresSurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<{ scores: AuditScores | null; error: string | null }> {
  if (!api || !auditId) return { scores: null, error: 'Backend disconnected — scores are unavailable offline.' };
  try {
    const envelope = await api.request('audits.scores', { params: { id: auditId }, ...(signal ? { signal } : {}) });
    if (envelope.error) return { scores: null, error: envelope.error.message };
    return { scores: envelope.data, error: null };
  } catch (error) {
    return { scores: null, error: message(error) };
  }
}

/** Loads link edges and URL summaries for the zone-weighted equity view. */
export async function loadEquitySurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<EquitySurfaceData> {
  if (!api || !auditId) return { ...offline<LinkEdge>(), urls: [], truncated: false };
  const links = await drain<LinkEdge>(
    (offset, limit) =>
      api.request('audits.listLinks', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    50
  );
  const urls = await drain<UrlRecordSummary>(
    (offset, limit) =>
      api.request('audits.listUrls', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    2500
  );
  return { rows: links.rows, urls: urls.rows, truncated: links.truncated, error: links.error ?? urls.error };
}

/** Loads redirect-matrix result rows. */
export async function loadMatrixSurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<SurfaceData<RedirectMatrixResult>> {
  if (!api || !auditId) return offline<RedirectMatrixResult>();
  return drain<RedirectMatrixResult>(
    (offset, limit) =>
      api.request('matrix.results', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    100
  );
}

/** Loads WAF blocks and their live summary. */
export async function loadWafSurface(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<WafSurfaceData> {
  if (!api || !auditId) return { ...offline<WafBlock>(), summary: null };
  const rows = await drain<WafBlock>(
    (offset, limit) =>
      api.request('waf.listBlocks', { params: { id: auditId }, query: { offset, limit }, ...(signal ? { signal } : {}) }),
    signal,
    100
  );
  if (rows.error) return { rows: rows.rows, error: rows.error, summary: null };
  try {
    const summary = await api.request('waf.blocksSummary', { params: { id: auditId }, ...(signal ? { signal } : {}) });
    return { rows: rows.rows, error: summary.error?.message ?? null, summary: summary.data };
  } catch (error) {
    return { rows: rows.rows, error: message(error), summary: null };
  }
}
