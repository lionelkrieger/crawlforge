// @vitest-environment jsdom
/**
 * Navigation-inventory read-surface proofs (WP-11-04, UI-12/13). Feeds the REAL
 * producer rows + the locked audits.getNavigationInventory route through the
 * real typed client (real-producer → real-consumer; NavigationInventoryWireTests
 * frontend counterpart).
 */

import { describe, expect, it } from 'vitest';
import type { NavigationInventoryRow } from '../../../src/frontend/src/contracts/api/audits';
import {
  classifyNavigationReason,
  filterInventoryByPage,
  isNeverTriggered,
  loadNavigationInventory,
  navigationReasonLabel,
  navigationReasonTone
} from '../../../src/frontend/src/surfaces/sitetypes/navigationInventory';
import { FIXTURE_BASE, fakeApiClient, inventoryRouteFakes, ok, err, producerInventoryRows } from './helpers';

describe('loadNavigationInventory (real route consumer)', () => {
  it('reads the enveloped rows through audits.getNavigationInventory', async () => {
    const { api, calls } = fakeApiClient(inventoryRouteFakes());
    const rows = await loadNavigationInventory(api, '11');
    expect(rows).toEqual(producerInventoryRows());
    expect(calls).toHaveLength(1);
    expect(calls[0].url).toContain('/api/audits/11/navigation-inventory');
    expect(calls[0].url).toContain('offset=0');
    expect(calls[0].url).toContain('limit=200');
    expect(calls[0].method).toBe('GET');
  });

  it('pages offset/limit until the server total is reached', async () => {
    const many: NavigationInventoryRow[] = Array.from({ length: 250 }, (_, i) => ({
      control: `control-${i}`, reason: 'click-only route (discovered by click)', page: `${FIXTURE_BASE}/page/${i}`
    }));
    const { api, calls } = fakeApiClient(inventoryRouteFakes(many));
    const rows = await loadNavigationInventory(api, '11');
    expect(rows).toHaveLength(250);
    expect(calls).toHaveLength(2); // 200 + 50
    expect(calls[1].url).toContain('offset=200');
  });

  it('returns null when the first page fails (honest offline state)', async () => {
    const { api } = fakeApiClient({ '/navigation-inventory': () => err('not-found', 'Audit 11 does not exist.') });
    expect(await loadNavigationInventory(api, '11')).toBeNull();
  });

  it('returns the partial result when a later page fails', async () => {
    const many: NavigationInventoryRow[] = Array.from({ length: 250 }, (_, i) => ({
      control: `control-${i}`, reason: 'postback', page: `${FIXTURE_BASE}/page/${i}`
    }));
    let call = 0;
    const { api } = fakeApiClient({
      '/navigation-inventory': (c) => {
        call += 1;
        if (call === 2) return err('server-error', 'Injected later-page failure');
        const url = new URL(c.url);
        const offset = Number.parseInt(url.searchParams.get('offset') ?? '0', 10);
        return ok(many.slice(offset, offset + 200), { offset, limit: 200, total: many.length });
      }
    });
    const rows = await loadNavigationInventory(api, '11');
    expect(rows).toHaveLength(200);
  });
});

describe('filterInventoryByPage', () => {
  it('keeps only the rows whose page matches exactly', () => {
    const rows = producerInventoryRows();
    const spa = filterInventoryByPage(rows, `${FIXTURE_BASE}/spa/`);
    expect(spa).toHaveLength(4);
    expect(spa.every((row) => row.page === `${FIXTURE_BASE}/spa/`)).toBe(true);
    expect(filterInventoryByPage(rows, `${FIXTURE_BASE}/postback.aspx`)).toHaveLength(1);
    expect(filterInventoryByPage(rows, `${FIXTURE_BASE}/absent`)).toHaveLength(0);
  });
});

describe('reason classification (producer-faithful)', () => {
  it('classifies every producer reason string', () => {
    expect(classifyNavigationReason('postback')).toBe('postback');
    expect(classifyNavigationReason('destructive-action pattern: never triggered')).toBe('destructive');
    expect(classifyNavigationReason('form submission control: never triggered')).toBe('destructive');
    expect(classifyNavigationReason('click-only route (discovered by click)')).toBe('discovered');
    expect(classifyNavigationReason('click-only route (click discovery disabled)')).toBe('click-only');
    expect(classifyNavigationReason('per-page click budget exceeded')).toBe('budget');
    expect(classifyNavigationReason('per-page time budget exceeded')).toBe('budget');
    expect(classifyNavigationReason('state change without URL change')).toBe('state-change');
    expect(classifyNavigationReason('duplicate control (already triggered this audit)')).toBe('skipped');
    expect(classifyNavigationReason('something unknown')).toBe('skipped');
  });

  it('labels and tones are semantic', () => {
    expect(navigationReasonLabel('destructive')).toBe('Never triggered');
    expect(navigationReasonTone('destructive')).toBe('danger');
    expect(navigationReasonTone('discovered')).toBe('success');
    expect(navigationReasonTone('postback')).toBe('warning');
  });

  it('isNeverTriggered marks destructive + postback controls', () => {
    const rows = producerInventoryRows();
    expect(isNeverTriggered(rows[0])).toBe(true); // Place bet
    expect(isNeverTriggered(rows[2])).toBe(true); // postback
    expect(isNeverTriggered(rows[3])).toBe(false); // discovered
  });
});