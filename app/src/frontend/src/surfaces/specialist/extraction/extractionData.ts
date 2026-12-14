/**
 * Data loaders for the UI-16 custom extraction / search / snippet surfaces
 * (WP-12-07). Reads the LOCKED content routes only and drains their envelope
 * pagination; offline a null client or any envelope error degrades to an
 * honest empty result with a message — never a thrown error into the surface.
 *
 * @module surfaces/specialist/extraction/extractionData
 */

import type {
  ExtractionRuleSummary,
  ExtractedContentResponse,
  SearchItemOverview,
  SearchResultsResponse,
  SnippetResultsResponse
} from '../../../contracts/api/content';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import type { ApiEnvelope } from '../../../contracts/common/envelope';
import type { ExtractionRuleFormValue } from './extractionPayload';
import {
  buildExtractionDataset,
  buildSearchDataset,
  buildSnippetDataset,
  type ExtractionDataset,
  type SearchDataset,
  type SnippetDataset
} from './extractionModel';

/** Page size used to drain the locked list routes. */
const DRAIN_PAGE_SIZE = 200;
/** Safety bound on pagination loops (500k URLs / 200 = 2500 pages max). */
const MAX_PAGES = 5000;

/** Drains a locked list route to completion (follows envelope pagination). */
async function drainDataset<TRow, TResponse>(
  fetchPage: (offset: number, limit: number) => Promise<ApiEnvelope<TResponse>>,
  selectRows: (data: TResponse) => readonly TRow[],
  signal?: AbortSignal
): Promise<{ rows: TRow[]; error: string | null; data: TResponse | null }> {
  const rows: TRow[] = [];
  let offset = 0;
  let data: TResponse | null = null;
  for (let page = 0; page < MAX_PAGES; page += 1) {
    if (signal?.aborted) return { rows, error: null, data };
    let envelope: ApiEnvelope<TResponse>;
    try {
      envelope = await fetchPage(offset, DRAIN_PAGE_SIZE);
    } catch (error) {
      return { rows, error: error instanceof Error ? error.message : 'Backend unreachable', data };
    }
    if (envelope.error) return { rows, error: envelope.error.message, data };
    data = envelope.data as TResponse;
    const batch = selectRows(envelope.data as TResponse) ?? [];
    rows.push(...batch);
    const total = envelope.pagination?.total;
    offset += batch.length;
    if (batch.length === 0) break;
    if (typeof total === 'number' && offset >= total) break;
    if (batch.length < DRAIN_PAGE_SIZE && total === undefined) break;
  }
  return { rows, error: null, data };
}

/** Loads the custom extraction explorer through the locked routes. */
export async function loadExtraction(
  api: LoopbackApiClient | null,
  auditId: string | null,
  configuredRules: readonly ExtractionRuleFormValue[] = [],
  signal?: AbortSignal
): Promise<ExtractionDataset & { readonly error: string | null }> {
  const empty: ExtractionDataset & { readonly error: string | null } = {
    columns: [],
    rows: [],
    summary: [],
    totals: { pagesMatched: 0, valuesCaptured: 0, discards: 0, truncations: 0, ruleCount: 0 },
    error: null
  };
  if (!api || !auditId) {
    return { ...empty, error: api ? null : 'Backend disconnected — custom extraction is unavailable offline.' };
  }

  const rows = await drainDataset<ExtractedContentResponse['rows'][number], ExtractedContentResponse>(
    (offset, limit) =>
      api.request('audits.listExtractedContent', {
        params: { id: auditId },
        query: { offset, limit },
        ...(signal ? { signal } : {})
      }),
    (data) => data.rows,
    signal
  );
  if (rows.error) return { ...empty, error: rows.error };

  let summary: readonly ExtractionRuleSummary[] = [];
  try {
    const envelope = await api.request('audits.extractionSummary', {
      params: { id: auditId },
      ...(signal ? { signal } : {})
    });
    if (envelope.error) return { ...empty, error: envelope.error.message };
    summary = envelope.data?.rules ?? [];
  } catch (error) {
    return { ...empty, error: error instanceof Error ? error.message : 'Backend unreachable' };
  }

  return { ...buildExtractionDataset({ columns: [], rows: rows.rows }, summary, configuredRules), error: null };
}

/** Loads the custom search explorer through the locked route. */
export async function loadSearch(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<SearchDataset & { readonly error: string | null }> {
  const empty: SearchDataset & { readonly error: string | null } = {
    overview: [],
    rows: [],
    totals: { matches: 0, urlCount: 0, itemCount: 0 },
    error: null
  };
  if (!api || !auditId) {
    return { ...empty, error: api ? null : 'Backend disconnected — custom search is unavailable offline.' };
  }

  const matches = await drainDataset<SearchResultsResponse['matches'][number], SearchResultsResponse>(
    (offset, limit) =>
      api.request('audits.listSearchResults', {
        params: { id: auditId },
        query: { offset, limit },
        ...(signal ? { signal } : {})
      }),
    (data) => data.matches,
    signal
  );
  if (matches.error) return { ...empty, error: matches.error };

  // The server overview is authoritative (it carries zero-match items too);
  // drained rows add any item the overview omitted (forward compatibility).
  const overview: SearchItemOverview[] = [...(matches.data?.overview ?? [])];
  const known = new Set(overview.map((entry) => entry.item));
  const byItem = new Map<string, { matchCount: number; urlIds: Set<string> }>();
  for (const match of matches.rows) {
    if (known.has(match.item)) continue;
    const entry = byItem.get(match.item) ?? { matchCount: 0, urlIds: new Set<string>() };
    entry.matchCount += match.occurrences;
    entry.urlIds.add(match.urlId);
    byItem.set(match.item, entry);
  }
  for (const [item, entry] of byItem) {
    overview.push({ item, matchCount: entry.matchCount, urlCount: entry.urlIds.size });
  }
  overview.sort((a, b) => a.item.localeCompare(b.item));

  return { ...buildSearchDataset({ overview, matches: matches.rows }), error: null };
}

/** Loads the snippet results explorer through the locked route. */
export async function loadSnippets(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<SnippetDataset & { readonly error: string | null }> {
  const empty: SnippetDataset & { readonly error: string | null } = { columns: [], rows: [], error: null };
  if (!api || !auditId) {
    return { ...empty, error: api ? null : 'Backend disconnected — snippet results are unavailable offline.' };
  }

  const rows = await drainDataset<SnippetResultsResponse['rows'][number], SnippetResultsResponse>(
    (offset, limit) =>
      api.request('audits.listSnippetResults', {
        params: { id: auditId },
        query: { offset, limit },
        ...(signal ? { signal } : {})
      }),
    (data) => data.rows,
    signal
  );
  if (rows.error) return { ...empty, error: rows.error };

  // The effective column order is derived from the drained rows (first-seen).
  const columns: string[] = [];
  for (const row of rows.rows) {
    for (const key of Object.keys(row.values)) {
      if (!columns.includes(key)) columns.push(key);
    }
  }

  return { ...buildSnippetDataset({ columns, rows: rows.rows }), error: null };
}
