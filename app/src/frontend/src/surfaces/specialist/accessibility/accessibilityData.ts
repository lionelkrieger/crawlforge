/**
 * Accessibility specialist data loader (WP-12-02, UI-16).
 *
 * Reads the surface through the LOCKED query surface only:
 *  - `audits.listFindings` filtered by `category=accessibility` (the server
 *    does the category filter; the surface never scans the full finding set);
 *  - `audits.listUrls` for URL identity (canonical URL join).
 * Both list routes are drained through their envelope pagination. Offline a
 * null client or any envelope error degrades to an honest empty result with a
 * message — never a thrown error into the surface.
 *
 * @module surfaces/specialist/accessibility/accessibilityData
 */

import type { Finding, UrlRecordSummary } from '../../../contracts/api/audits';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import type { ApiEnvelope } from '../../../contracts/common/envelope';
import { buildAccessibilityRows, buildAccessibilitySummary, type AccessibilitySummary, type AccessibilityViolationRow } from './accessibilityModel';

/** Page size used to drain the locked list routes. */
const DRAIN_PAGE_SIZE = 200;
/** Safety bound on pagination loops (500k URLs / 200 = 2500 pages max). */
const MAX_PAGES = 5000;

/** Result of loading the accessibility surface. */
export interface AccessibilityResult {
  readonly rows: readonly AccessibilityViolationRow[];
  readonly summary: AccessibilitySummary;
  /** Envelope/transport error message, or null on success. */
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

/**
 * Loads the accessibility report surface through the locked query surface.
 * A null client yields an honest offline result; an envelope error yields the
 * message with whatever rows were read.
 */
export async function loadAccessibility(
  api: LoopbackApiClient | null,
  auditId: string | null,
  signal?: AbortSignal
): Promise<AccessibilityResult> {
  const empty = { rows: [], summary: buildAccessibilitySummary([]) } as const;
  if (!api || !auditId) {
    return { ...empty, error: api ? null : 'Backend disconnected — accessibility is unavailable offline.' };
  }

  const findings = await drainList<Finding>(
    (offset, limit) =>
      api.request('audits.listFindings', {
        params: { id: auditId },
        query: { category: 'accessibility', offset, limit },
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

  const rows = buildAccessibilityRows(findings.rows, urls.rows);
  return { rows, summary: buildAccessibilitySummary(rows), error: null };
}
