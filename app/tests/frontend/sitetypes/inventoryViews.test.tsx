// @vitest-environment jsdom
/**
 * Component proofs for the WP-11-04 inventory + findings views (UI-12/13/16):
 * NavigationInventoryPanel (presentational), NavigationInventorySection (real
 * route fetch + per-page filter), the UrlDetailPanel integration (discovered-by-
 * click badge + honest bare degradation), and SiteTypeFindingsPanel (rule-key
 * filter + evidence + drill-down).
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { NavigationInventoryPanel } from '../../../src/frontend/src/surfaces/sitetypes/NavigationInventoryPanel';
import { NavigationInventorySection } from '../../../src/frontend/src/surfaces/sitetypes/NavigationInventorySection';
import { SiteTypeFindingsPanel } from '../../../src/frontend/src/surfaces/sitetypes/SiteTypeFindingsPanel';
import { UrlDetailPanel } from '../../../src/frontend/src/surfaces/explorers/urls/UrlDetailPanel';
import { makeDetail } from '../urls/helpers';
import {
  FIXTURE_BASE,
  byTestId,
  byTestIdAll,
  click,
  fakeApiClient,
  flush,
  installDomStubs,
  inventoryRouteFakes,
  producerInventoryRows,
  producerSiteTypeFindings,
  render,
  textOf,
  waitFor,
  type Mounted
} from './helpers';

let mounted: Mounted | null = null;

beforeEach(() => {
  document.body.replaceChildren();
  installDomStubs();
});

afterEach(() => {
  mounted?.unmount();
  mounted = null;
});

describe('NavigationInventoryPanel (UI-12 audit-wide view)', () => {
  it('renders every control with a producer-faithful reason badge', async () => {
    mounted = await render(<NavigationInventoryPanel rows={producerInventoryRows()} />);
    const rows = byTestIdAll(mounted.container, 'navigation-inventory-row');
    expect(rows).toHaveLength(7);
    expect(rows[0].getAttribute('data-reason-kind')).toBe('destructive');
    expect(textOf(byTestId(rows[0], 'navigation-inventory-control'))).toBe('Place bet');
    expect(rows[2].getAttribute('data-reason-kind')).toBe('postback');
    expect(rows[3].getAttribute('data-reason-kind')).toBe('discovered');
    // Audit-wide view shows the page column.
    expect(byTestId(rows[0], 'navigation-inventory-page')).not.toBeNull();
  });

  it('renders an honest empty state', async () => {
    mounted = await render(<NavigationInventoryPanel rows={[]} />);
    expect(byTestId(mounted.container, 'navigation-inventory-empty')).not.toBeNull();
  });

  it('renders loading and error states', async () => {
    mounted = await render(<NavigationInventoryPanel rows={[]} loading />);
    expect(byTestId(mounted.container, 'navigation-inventory-loading')).not.toBeNull();
    mounted.unmount();
    mounted = await render(<NavigationInventoryPanel rows={[]} error="route failed" />);
    expect(textOf(byTestId(mounted.container, 'navigation-inventory-error'))).toBe('route failed');
  });
});

describe('NavigationInventorySection (UI-13 per-page fetch)', () => {
  it('fetches the real route and filters to the current page', async () => {
    const { api, calls } = fakeApiClient(inventoryRouteFakes());
    mounted = await render(<NavigationInventorySection auditId="11" pageUrl={`${FIXTURE_BASE}/spa/`} api={api} />);
    await waitFor(() => byTestIdAll(mounted!.container, 'url-detail-navigation-row').length > 0);
    const rows = byTestIdAll(mounted.container, 'url-detail-navigation-row');
    expect(rows).toHaveLength(4); // Results/Promotions/Load more/Toggle view
    expect(rows.every((row) => row.getAttribute('data-page') === `${FIXTURE_BASE}/spa/`)).toBe(true);
    // Per-page view hides the redundant page column.
    expect(byTestId(rows[0], 'url-detail-navigation-page')).toBeNull();
    expect(calls[0].url).toContain('/api/audits/11/navigation-inventory');
  });

  it('shows an honest unavailable note with no client and no loader', async () => {
    mounted = await render(<NavigationInventorySection auditId="11" pageUrl={`${FIXTURE_BASE}/spa/`} />);
    await flush();
    expect(byTestId(mounted.container, 'url-detail-navigation-unavailable')).not.toBeNull();
    expect(byTestIdAll(mounted.container, 'url-detail-navigation-row')).toHaveLength(0);
  });

  it('accepts an injected loader (WP-11-05 binding)', async () => {
    const loader = vi.fn(async () => producerInventoryRows());
    mounted = await render(<NavigationInventorySection auditId="11" pageUrl={`${FIXTURE_BASE}/postback.aspx`} loader={loader} />);
    await waitFor(() => byTestIdAll(mounted!.container, 'url-detail-navigation-row').length > 0);
    expect(loader).toHaveBeenCalledWith('11', expect.anything());
    const rows = byTestIdAll(mounted.container, 'url-detail-navigation-row');
    expect(rows).toHaveLength(1);
    expect(rows[0].getAttribute('data-reason-kind')).toBe('postback');
  });
});

describe('UrlDetailPanel integration (explorer seam)', () => {
  it('shows the discovered-by-click badge and the per-page inventory', async () => {
    const { api } = fakeApiClient(inventoryRouteFakes());
    const detail = makeDetail({ id: 'url-spa', canonicalUrl: `${FIXTURE_BASE}/spa/`, discoverySource: 'click' });
    mounted = await render(<UrlDetailPanel detail={detail} auditId="11" api={api} />);
    expect(byTestId(mounted.container, 'url-detail-discovery-click')).not.toBeNull();
    await waitFor(() => byTestIdAll(mounted!.container, 'url-detail-navigation-row').length > 0);
    expect(byTestIdAll(mounted.container, 'url-detail-navigation-row')).toHaveLength(4);
  });

  it('degrades honestly bare-mounted (no client) and hides the click badge when not click-discovered', async () => {
    const detail = makeDetail({ id: 'url-home', canonicalUrl: `${FIXTURE_BASE}/`, discoverySource: 'link' });
    mounted = await render(<UrlDetailPanel detail={detail} auditId="11" />);
    await flush();
    expect(byTestId(mounted.container, 'url-detail-discovery-click')).toBeNull();
    expect(byTestId(mounted.container, 'url-detail-navigation-unavailable')).not.toBeNull();
    // The existing detail sections still render.
    expect(byTestId(mounted.container, 'url-detail-inventory')).not.toBeNull();
  });
});

describe('SiteTypeFindingsPanel (UI-12/16 evidence view)', () => {
  it('filters to the site-type / consent rule keys and renders labels + evidence', async () => {
    mounted = await render(<SiteTypeFindingsPanel findings={producerSiteTypeFindings()} />);
    const findings = byTestIdAll(mounted.container, 'site-type-findings-finding');
    expect(findings).toHaveLength(4); // title.missing excluded
    const keys = findings.map((node) => node.getAttribute('data-rule-key'));
    expect(keys).toEqual(['spa.hash-route', 'navigation.postback', 'render.service-worker-registered', 'analytics.consent-mode-missing']);
    expect(textOf(byTestId(findings[0], 'site-type-findings-rule'))).toBe('Hash route');
    expect(byTestId(mounted.container, 'site-type-findings-finding-f-hash-details')).not.toBeNull();
  });

  it('drills down to the affected URL', async () => {
    const onOpenUrl = vi.fn();
    mounted = await render(<SiteTypeFindingsPanel findings={producerSiteTypeFindings()} onOpenUrl={onOpenUrl} />);
    const button = byTestId(mounted.container, 'site-type-findings-open-url')!;
    click(button);
    await flush();
    expect(onOpenUrl).toHaveBeenCalledWith('url-spa');
  });

  it('can render an unfiltered finding list', async () => {
    mounted = await render(<SiteTypeFindingsPanel findings={producerSiteTypeFindings()} filterToSiteTypes={false} />);
    expect(byTestIdAll(mounted.container, 'site-type-findings-finding')).toHaveLength(5);
  });
});