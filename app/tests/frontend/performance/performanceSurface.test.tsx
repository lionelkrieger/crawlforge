// @vitest-environment jsdom
/**
 * PerformanceSurface component proofs (WP-12-02, UI-16; FS-CRAWL-001 §7.11 /
 * §8.2; FS-CRAWL-002 §7.1 virtualization):
 *  - ≤50 DOM rows at any dataset size with server-true totals and mid-dataset
 *    scroll;
 *  - per-URL vitals render with the CWV bands, and the budget exceedance grid
 *    lists the fixture budget finding;
 *  - row activation drills into the URL detail view;
 *  - offline / empty / envelope-error states.
 * All data flows through the typed loopback client over real wire JSON.
 */

import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  domRowCount,
  mountPerformance,
  seedSeries,
  byTestId,
  click,
  flush,
  render,
  setScrollGeometry,
  installGridStubs
} from './helpers';

afterEach(() => {
  document.body.innerHTML = '';
});

describe('PerformanceSurface — virtualization (FS-CRAWL-002 §7.1)', () => {
  it('keeps ≤50 DOM rows over a 10,000-row dataset with server-true totals', async () => {
    const { view } = await mountPerformance({ series: seedSeries(10000), findings: [] });
    expect(byTestId(view.container, 'performance')).not.toBeNull();
    expect(domRowCount(view.container)).toBeGreaterThan(0);
    expect(domRowCount(view.container)).toBeLessThanOrEqual(50);
    expect(byTestId(view.container, 'cf-grid-total')!.textContent).toMatch(/10[,.]000 rows|10000 rows/);
    view.unmount();
  });

  it('keeps ≤50 DOM rows after scrolling into the middle of the dataset', async () => {
    const { view } = await mountPerformance({ series: seedSeries(10000), findings: [] });
    const body = byTestId(view.container, 'cf-grid-body')!;
    setScrollGeometry(body, { scrollTop: 5000 * 36 });
    await flush(40);
    expect(domRowCount(view.container)).toBeLessThanOrEqual(50);
    expect(byTestId(view.container, 'cf-grid-row-5000')).not.toBeNull();
    expect(byTestId(view.container, 'cf-grid-row-0')).toBeNull();
    view.unmount();
  });
});

describe('PerformanceSurface — vitals + budgets (§7.11)', () => {
  it('renders per-URL vitals with CWV bands and the coverage rollup', async () => {
    const { view } = await mountPerformance();

    expect(byTestId(view.container, 'performance-url-7')).not.toBeNull();
    expect(byTestId(view.container, 'performance-url-7')!.textContent).toContain('/pages/home.html');

    expect(byTestId(view.container, 'performance-pages')!.textContent).toContain('2 pages measured');
    expect(byTestId(view.container, 'performance-avg-lcp')!.textContent).toContain('1900 ms');
    expect(byTestId(view.container, 'performance-avg-cls')!.textContent).toContain('0.070');
    expect(byTestId(view.container, 'performance-poor')!.textContent).toContain('0 poor');
    expect(byTestId(view.container, 'performance-needs-improvement')!.textContent).toContain('1 need improvement');
    expect(byTestId(view.container, 'performance-unused-code')!.textContent).toContain('41.9%');
    expect(byTestId(view.container, 'performance-dom-nodes')!.textContent).toContain('max DOM 840');
    expect(byTestId(view.container, 'performance-min-font')!.textContent).toContain('11.5 px');
    view.unmount();
  });

  it('lists the fixture budget exceedance in the budget grid', async () => {
    const { view } = await mountPerformance();
    expect(byTestId(view.container, 'performance-budget-exceedances')!.textContent).toContain('1 budget exceedance');
    expect(byTestId(view.container, 'performance-budget-header')).not.toBeNull();
    expect(byTestId(view.container, 'performance-budgets-empty')).toBeNull();
    // The budget grid renders the real finding message + LCP metric label.
    expect(view.container.textContent).toContain('Budget exceeded for performance.lcp');
    expect(view.container.textContent).toContain('LCP');
    view.unmount();
  });

  it('drills into the URL detail view through onOpenUrl', async () => {
    const onOpenUrl = vi.fn();
    const { view } = await mountPerformance({}, { onOpenUrl });
    const cell = view.container.querySelector('[data-cf-row="0"][data-cf-col="1"]');
    expect(cell).not.toBeNull();
    click(cell!);
    expect(onOpenUrl).toHaveBeenCalledWith('7');
    view.unmount();
  });
});

describe('PerformanceSurface — empty / offline / error states', () => {
  it('shows the offline state without a backend client', async () => {
    const { PerformanceSurface } = await import('../../../src/frontend/src/surfaces/specialist/performance');
    installGridStubs();
    const view = await render(<PerformanceSurface api={null} auditId="audit-12" />);
    await flush();
    expect(byTestId(view.container, 'performance-offline')).not.toBeNull();
    view.unmount();
  });

  it('shows the empty state when no rendered metrics were collected', async () => {
    const { view } = await mountPerformance({ series: {}, findings: [] });
    expect(byTestId(view.container, 'performance-empty')).not.toBeNull();
    view.unmount();
  });

  it('surfaces findings envelope errors', async () => {
    const { view } = await mountPerformance({ findingsError: 'findings unavailable' });
    expect(byTestId(view.container, 'performance-error')!.textContent).toContain('findings unavailable');
    view.unmount();
  });
});
