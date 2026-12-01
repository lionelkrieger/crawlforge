/**
 * NavigationInventorySection — the UI-13 per-page navigation inventory loader
 * (WP-11-04; FS-CRAWL-001 §5.6.4 / §7.19, CAP-A-X17).
 *
 * Data-fetching wrapper mounted inside UrlDetailPanel: resolves the audit-wide
 * inventory through the locked `audits.getNavigationInventory` read route (or an
 * injected loader), filters it to the current page, and renders the
 * presentational NavigationInventoryPanel. Dependency-free, so it mounts bare
 * (no shell / no Mantine) exactly like the rest of the URL detail panel.
 *
 * Honest degradation: with neither an injected loader nor a loopback client the
 * section shows an explicit unavailable note (never a fake empty inventory).
 * The hook count is stable across provider-less and shell mounts.
 *
 * @module surfaces/sitetypes/NavigationInventorySection
 */

import { useEffect, useState } from 'react';
import type { NavigationInventoryRow } from '../../contracts/api/audits';
import type { LoopbackApiClient } from '../../contracts/api/client';
import { NavigationInventoryPanel } from './NavigationInventoryPanel';
import {
  filterInventoryByPage,
  loadNavigationInventory,
  type NavigationInventoryLoader
} from './navigationInventory';
import './sitetypes.css';

/** Section props. */
export interface NavigationInventorySectionProps {
  /** Owning audit (route path parameter). */
  readonly auditId: string;
  /** The page whose controls are shown (canonical URL; exact match). */
  readonly pageUrl: string;
  /**
   * Loopback client for the read route. Optional: when omitted (and no loader is
   * injected) the section shows its honest unavailable state.
   */
  readonly api?: LoopbackApiClient | null;
  /** Optional pre-bound loader (WP-11-05 / tests); wins over the api client. */
  readonly loader?: NavigationInventoryLoader;
  /** Root data-testid. */
  readonly testId?: string;
}

interface InventoryState {
  readonly rows: readonly NavigationInventoryRow[];
  readonly loading: boolean;
  readonly error: string | null;
  readonly unavailable: boolean;
}

const INITIAL_STATE: InventoryState = { rows: [], loading: false, error: null, unavailable: false };

/** Per-page non-crawlable navigation inventory with real-route loading. */
export function NavigationInventorySection({
  auditId,
  pageUrl,
  api = null,
  loader,
  testId = 'url-detail-navigation'
}: NavigationInventorySectionProps) {
  const [state, setState] = useState<InventoryState>(INITIAL_STATE);

  useEffect(() => {
    const fetcher: NavigationInventoryLoader | null =
      loader ?? (api ? (id, signal) => loadNavigationInventory(api, id, signal) : null);
    if (!fetcher) {
      setState({ rows: [], loading: false, error: null, unavailable: true });
      return;
    }
    const controller = new AbortController();
    let active = true;
    setState({ rows: [], loading: true, error: null, unavailable: false });
    fetcher(auditId, controller.signal)
      .then((rows) => {
        if (!active) return;
        setState({ rows: filterInventoryByPage(rows ?? [], pageUrl), loading: false, error: null, unavailable: false });
      })
      .catch((error: unknown) => {
        if (!active || controller.signal.aborted) return;
        const message = error instanceof Error ? error.message : String(error);
        setState({ rows: [], loading: false, error: message, unavailable: false });
      });
    return () => {
      active = false;
      controller.abort();
    };
  }, [auditId, pageUrl, api, loader]);

  if (state.unavailable) {
    return (
      <section className="cf-sitetypes-section" data-testid={`${testId}-unavailable`} aria-label="Non-crawlable navigation">
        <h4>Non-crawlable navigation</h4>
        <p className="cf-sitetypes-empty">
          The navigation inventory needs the loopback client; it is unavailable in this context.
        </p>
      </section>
    );
  }

  return (
    <NavigationInventoryPanel
      rows={state.rows}
      loading={state.loading}
      error={state.error}
      showPage={false}
      title="Non-crawlable navigation"
      emptyMessage="No non-crawlable navigation controls were inventoried for this page."
      testId={testId}
    />
  );
}