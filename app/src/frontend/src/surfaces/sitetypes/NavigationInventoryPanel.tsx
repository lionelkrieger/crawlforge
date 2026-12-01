/**
 * NavigationInventoryPanel — the non-crawlable navigation inventory view
 * (WP-11-04; FS-CRAWL-001 §5.6.4 / §7.19, CAP-A-X17; UI-12 audit-wide view and
 * UI-13 per-page view).
 *
 * Pure presentational and dependency-free (plain HTML + the shared explorer
 * Badge), so it mounts both inside the URL detail panel and standalone as a
 * specialist report surface (WP-11-05 mounts the audit-wide variant). Renders
 * every inventoried control with its producer reason — postbacks, click-only
 * controls, and the destructive controls the engine deliberately NEVER
 * triggered — classified into semantic badges faithful to the engine reasons.
 *
 * @module surfaces/sitetypes/NavigationInventoryPanel
 */

import type { NavigationInventoryRow } from '../../contracts/api/audits';
import { Badge } from '../explorers/cells';
import {
  classifyNavigationReason,
  navigationReasonLabel,
  navigationReasonTone
} from './navigationInventory';
import './sitetypes.css';

/** Panel props. */
export interface NavigationInventoryPanelProps {
  /** The inventory rows to render (already filtered for a per-page view). */
  readonly rows: readonly NavigationInventoryRow[];
  /** Whether a fetch is in flight. */
  readonly loading?: boolean;
  /** Honest error message when the read route failed. */
  readonly error?: string | null;
  /** Show the page column (audit-wide view); hide for a per-page view. */
  readonly showPage?: boolean;
  /** Section heading. */
  readonly title?: string;
  /** Empty-state message. */
  readonly emptyMessage?: string;
  /** Root data-testid. */
  readonly testId?: string;
}

/** The non-crawlable navigation inventory list. */
export function NavigationInventoryPanel({
  rows,
  loading = false,
  error = null,
  showPage = true,
  title = 'Non-crawlable navigation',
  emptyMessage = 'No non-crawlable navigation controls were inventoried.',
  testId = 'navigation-inventory'
}: NavigationInventoryPanelProps) {
  return (
    <section className="cf-sitetypes-section" data-testid={testId} aria-label={title}>
      <h4>
        {title} ({rows.length})
      </h4>
      {loading ? (
        <p className="cf-sitetypes-empty" data-testid={`${testId}-loading`}>Loading navigation inventory…</p>
      ) : error ? (
        <p className="cf-sitetypes-error" data-testid={`${testId}-error`}>{error}</p>
      ) : rows.length === 0 ? (
        <p className="cf-sitetypes-empty" data-testid={`${testId}-empty`}>{emptyMessage}</p>
      ) : (
        <ul className="cf-sitetypes-list">
          {rows.map((row, index) => {
            const kind = classifyNavigationReason(row.reason);
            return (
              <li
                key={`${row.page}-${row.control}-${index}`}
                className="cf-sitetypes-row"
                data-testid={`${testId}-row`}
                data-reason-kind={kind}
                data-page={row.page}
              >
                <span className="cf-sitetypes-control" data-testid={`${testId}-control`} title={row.control}>
                  {row.control}
                </span>
                <Badge tone={navigationReasonTone(kind)} title={row.reason}>
                  {navigationReasonLabel(kind)}
                </Badge>
                <span className="cf-sitetypes-reason" data-testid={`${testId}-reason`}>{row.reason}</span>
                {showPage ? (
                  <span className="cf-sitetypes-page" data-testid={`${testId}-page`}>{row.page}</span>
                ) : null}
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}