/**
 * GEO readiness data loader (WP-12-11, UI-16).
 *
 * Reads the two locked GEO projections through the typed loopback client:
 *  - `geo.llmsTxt` (per-host llms.txt validation, host filter + pagination);
 *  - `geo.governance` (advisory agent × scope verdicts, filters + pagination).
 * Both are drained through their envelope pagination with a hard page bound.
 * Offline or a failed envelope degrades to an honest empty result with a
 * message, never a thrown error into the surface.
 *
 * @module surfaces/geo/geoData
 */

import type { BotGovernanceRow, LlmsTxtValidation } from '../../contracts/api/geo';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { ApiEnvelope } from '../../contracts/common/envelope';

/** Page size used to drain the GEO routes. */
const DRAIN_PAGE_SIZE = 200;
/** Safety bound on pagination loops. */
const MAX_PAGES = 5000;

/** Loaded GEO readiness data plus an optional transport/envelope error. */
export interface GeoReadinessData {
  readonly llms: readonly LlmsTxtValidation[];
  readonly governance: readonly BotGovernanceRow[];
  readonly error: string | null;
}

/** Drains a locked list route to completion (follows envelope pagination). */
async function drain<TRow>(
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
    offset += batch.length;
    if (batch.length === 0) break;
    const total = envelope.pagination?.total;
    if (typeof total === 'number' && offset >= total) break;
    if (batch.length < DRAIN_PAGE_SIZE && total === undefined) break;
  }
  return { rows, error: null };
}

/**
 * Loads llms.txt validations and governance rows for one audit. A null client
 * or audit id yields an offline diagnostic; each route error short-circuits
 * with whatever was read so far.
 */
export async function loadGeoReadiness(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<GeoReadinessData> {
  if (!api || !auditId) {
    return {
      llms: [],
      governance: [],
      error: api ? null : 'Backend disconnected — GEO readiness is unavailable offline.'
    };
  }

  const llms = await drain<LlmsTxtValidation>(
    (offset, limit) =>
      api.request('geo.llmsTxt', {
        params: { id: auditId },
        query: { offset, limit },
        ...(signal ? { signal } : {})
      }),
    signal
  );
  if (llms.error) return { llms: llms.rows, governance: [], error: llms.error };

  const governance = await drain<BotGovernanceRow>(
    (offset, limit) =>
      api.request('geo.governance', {
        params: { id: auditId },
        query: { offset, limit },
        ...(signal ? { signal } : {})
      }),
    signal
  );
  return { llms: llms.rows, governance: governance.rows, error: governance.error };
}
