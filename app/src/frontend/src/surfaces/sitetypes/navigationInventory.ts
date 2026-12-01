/**
 * Non-crawlable navigation inventory access surface (WP-11-04, UI-12 / UI-13;
 * FS-CRAWL-001 §5.6.4 / §7.19, CAP-A-X17).
 *
 * Binds the LOCKED additive read route `audits.getNavigationInventory`
 * (WP-11-A1 / D-028 R3): GET /api/audits/{id}/navigation-inventory, an enveloped,
 * offset/limit-paged projection of the stored NavigationInventory artifacts. The
 * producers are the click-discovery engine (WP-11-02/05) and the postback
 * detector (WP-11-01); this module is the read consumer only — it performs no
 * writes and starts no rendering.
 *
 * The row shape is the locked `NavigationInventoryRow` {control, reason, page}.
 * Reason classification mirrors the producer reason strings verbatim
 * (ClickDiscoveryEngine.Reason* constants + PostbackNavigationDetector "postback")
 * so the UI badges are faithful to what the engine actually recorded.
 *
 * @module surfaces/sitetypes/navigationInventory
 */

import type { NavigationInventoryRow } from '../../contracts/api/audits';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { BadgeTone } from '../explorers/cells';

/** Page size used when paging through the audit inventory. */
const INVENTORY_PAGE_SIZE = 200;

/** Hard safety cap on accumulated rows (never silently truncate a huge audit). */
const INVENTORY_MAX_ROWS = 20000;

/**
 * Loads the full non-crawlable navigation inventory of an audit through the real
 * read route, paging offset/limit until the server-reported total is reached.
 * Returns null when the route is unavailable or the first page fails (honest
 * offline state); a partial result is returned if a later page fails.
 */
export async function loadNavigationInventory(
  api: LoopbackApiClient,
  auditId: string,
  signal?: AbortSignal
): Promise<readonly NavigationInventoryRow[] | null> {
  const rows: NavigationInventoryRow[] = [];
  let offset = 0;
  for (;;) {
    const result = await api.request('audits.getNavigationInventory', {
      params: { id: auditId },
      query: { offset, limit: INVENTORY_PAGE_SIZE },
      signal
    });
    if (result.error || !result.data) {
      return offset === 0 ? null : rows;
    }
    rows.push(...result.data);
    const total = result.pagination?.total ?? rows.length;
    offset += result.data.length;
    if (result.data.length === 0 || offset >= total || offset >= INVENTORY_MAX_ROWS) {
      break;
    }
  }
  return rows;
}

/**
 * Loader contract for the inventory section: the coordinator (WP-11-05) may
 * inject a pre-bound loader; the default implementation calls the real route.
 * Returns null when nothing was inventoried or the surface is unavailable.
 */
export type NavigationInventoryLoader = (
  auditId: string,
  signal?: AbortSignal
) => Promise<readonly NavigationInventoryRow[] | null>;

/** Filters inventory rows to one page (exact canonical-URL match). */
export function filterInventoryByPage(
  rows: readonly NavigationInventoryRow[],
  pageUrl: string
): readonly NavigationInventoryRow[] {
  return rows.filter((row) => row.page === pageUrl);
}

/** Semantic kind of an inventory reason (producer-faithful classification). */
export type NavigationReasonKind =
  | 'postback'
  | 'destructive'
  | 'discovered'
  | 'click-only'
  | 'budget'
  | 'state-change'
  | 'skipped';

/**
 * Classifies a producer reason string. Mirrors ClickDiscoveryEngine.Reason*
 * constants and the postback detector's "postback" reason; unknown reasons
 * degrade to 'skipped' (the open taxonomy stays legal).
 */
export function classifyNavigationReason(reason: string): NavigationReasonKind {
  const text = reason.toLowerCase();
  if (text.includes('postback')) return 'postback';
  if (text.includes('destructive') || text.includes('form submission')) return 'destructive';
  if (text.includes('discovered by click')) return 'discovered';
  if (text.includes('click-only')) return 'click-only';
  if (text.includes('budget')) return 'budget';
  if (text.includes('state change')) return 'state-change';
  return 'skipped';
}

/** Human label for a reason kind. */
export function navigationReasonLabel(kind: NavigationReasonKind): string {
  switch (kind) {
    case 'postback': return 'Postback';
    case 'destructive': return 'Never triggered';
    case 'discovered': return 'Discovered by click';
    case 'click-only': return 'Click-only';
    case 'budget': return 'Budget';
    case 'state-change': return 'State change';
    default: return 'Skipped';
  }
}

/** Semantic badge tone for a reason kind (shell night/ember/signal language). */
export function navigationReasonTone(kind: NavigationReasonKind): BadgeTone {
  switch (kind) {
    case 'destructive': return 'danger';
    case 'postback': return 'warning';
    case 'discovered': return 'success';
    case 'click-only': return 'info';
    case 'budget': return 'ember';
    case 'state-change': return 'neutral';
    default: return 'neutral';
  }
}

/** True when the row records a control the engine deliberately never triggered. */
export function isNeverTriggered(row: NavigationInventoryRow): boolean {
  const kind = classifyNavigationReason(row.reason);
  return kind === 'destructive' || kind === 'postback';
}