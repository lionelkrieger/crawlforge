// @vitest-environment jsdom
/**
 * Audit comparison / history component proofs (WP-12-09, UI-15/UI-07): real
 * locked wire JSON through the fake loopback client, derived deltas, offline
 * content comparison, retention reporting, and honest empty/offline/error
 * states. Charts run through the mock renderer port — jsdom never touches
 * canvas.
 */

import { afterEach, describe, expect, it } from 'vitest';
import { AuditComparisonSurface } from '../../../src/frontend/src/surfaces/comparison/AuditComparisonSurface';
import { AuditHistorySurface } from '../../../src/frontend/src/surfaces/comparison/AuditHistorySurface';
import { createMockChartFactory } from '../charts/helpers';
import {
  BASE_AUDIT,
  PROJECT,
  TARGET_AUDIT,
  auditSummaries,
  comparisonClient,
  flush,
  byTestId,
  render
} from './helpers';

afterEach(() => {
  document.body.innerHTML = '';
});

describe('AuditComparisonSurface — UI-15', () => {
  it('shows the offline state without a backend client', async () => {
    const view = await render(<AuditComparisonSurface api={null} projectId={PROJECT} />);
    await flush();
    expect(byTestId(view.container, 'audit-comparison-offline')).not.toBeNull();
    view.unmount();
  });

  it('derives the issue trend, structural changes, disappearing content and health', async () => {
    const { api, calls } = comparisonClient();
    const view = await render(
      <AuditComparisonSurface
        api={api}
        projectId={PROJECT}
        baseAuditId={BASE_AUDIT}
        targetAuditId={TARGET_AUDIT}
      />
    );
    await flush(20);

    expect(byTestId(view.container, 'audit-comparison')).not.toBeNull();
    expect(byTestId(view.container, 'audit-comparison-new')!.textContent).toContain('1');
    expect(byTestId(view.container, 'audit-comparison-resolved')!.textContent).toContain('1');
    expect(byTestId(view.container, 'audit-comparison-remaining')!.textContent).toContain('1');
    expect(byTestId(view.container, 'audit-comparison-health-delta')!.textContent).toContain('-10');
    expect(byTestId(view.container, 'audit-comparison-structural-added')!.textContent).toContain('added URLs (1)');
    expect(byTestId(view.container, 'audit-comparison-structural-removed')!.textContent).toContain('removed URLs (1)');
    expect(byTestId(view.container, 'audit-comparison-disappearing')!.textContent).toContain('Disappearing content (1)');
    expect(byTestId(view.container, 'audit-comparison-health-deteriorating')!.textContent).toContain('content');
    // The locked compare route plus both findings/urls/scores reads.
    expect(calls.some((call) => call.url.includes('/compare'))).toBe(true);
    expect(calls.filter((call) => call.url.includes('/findings')).length).toBeGreaterThanOrEqual(2);
    expect(calls.filter((call) => call.url.includes('/urls')).length).toBeGreaterThanOrEqual(2);
    view.unmount();
  });

  it('runs the offline content comparison for a shared URL', async () => {
    const { api, calls } = comparisonClient();
    const view = await render(
      <AuditComparisonSurface
        api={api}
        projectId={PROJECT}
        baseAuditId={BASE_AUDIT}
        targetAuditId={TARGET_AUDIT}
        initialContentUrl="https://test/one"
      />
    );
    await flush(20);

    const panel = byTestId(view.container, 'audit-comparison-content-diff');
    expect(panel).not.toBeNull();
    expect(panel!.textContent).toContain('New title');
    expect(panel!.textContent).toContain('metaDescription');
    expect(calls.some((call) => call.url.includes('/compare/content'))).toBe(true);
    view.unmount();
  });

  it('surfaces an envelope error from the comparison route', async () => {
    const { api } = comparisonClient({ compare: null, compareError: 'One or both audits do not exist.' });
    const view = await render(
      <AuditComparisonSurface api={api} projectId={PROJECT} baseAuditId={BASE_AUDIT} targetAuditId={TARGET_AUDIT} />
    );
    await flush(20);
    expect(byTestId(view.container, 'audit-comparison-error')!.textContent).toContain('do not exist');
    view.unmount();
  });

  it('shows the empty state when fewer than two audits are stored', async () => {
    const { api } = comparisonClient({ audits: auditSummaries.slice(0, 1) });
    const view = await render(<AuditComparisonSurface api={api} projectId={PROJECT} />);
    await flush(20);
    expect(byTestId(view.container, 'audit-comparison-empty')).not.toBeNull();
    view.unmount();
  });
});

describe('AuditHistorySurface — UI-07', () => {
  it('lists both audits with retention info and the score trend', async () => {
    const { api } = comparisonClient();
    const { factory } = createMockChartFactory();
    const view = await render(<AuditHistorySurface api={api} projectId={PROJECT} factory={factory} />);
    await flush(20);

    expect(byTestId(view.container, 'audit-history')).not.toBeNull();
    expect(byTestId(view.container, 'audit-history-count')!.textContent).toContain('2 stored audits');
    expect(byTestId(view.container, 'audit-history-retention')!.textContent).toContain('last 10');
    expect(byTestId(view.container, `audit-history-row-${BASE_AUDIT}`)).not.toBeNull();
    expect(byTestId(view.container, `audit-history-row-${TARGET_AUDIT}`)).not.toBeNull();
    // Retention slot badges: both audits are within the default window.
    expect(byTestId(view.container, `audit-history-row-${TARGET_AUDIT}`)!.textContent).toContain('retained');
    // Score trend renders through the accepted chart surface.
    expect(byTestId(view.container, 'cf-score-surface')).not.toBeNull();
    view.unmount();
  });

  it('shows the offline state without a backend client', async () => {
    const view = await render(<AuditHistorySurface api={null} projectId={PROJECT} />);
    await flush();
    expect(byTestId(view.container, 'audit-history-offline')).not.toBeNull();
    view.unmount();
  });

  it('shows the empty state when no audits are stored', async () => {
    const { api } = comparisonClient({ audits: [] });
    const view = await render(<AuditHistorySurface api={api} projectId={PROJECT} />);
    await flush(20);
    expect(byTestId(view.container, 'audit-history-empty')).not.toBeNull();
    view.unmount();
  });
});
