// @vitest-environment jsdom
/**
 * Container inventory proofs (WP-12-12, UI-16; FS-CRAWL-002 §14.6).
 *
 * Real wire shapes only: the coverage rows are the `ContainerCoverageWire`
 * rows of GET /api/audits/{id}/analytics/coverage (paged, with envelope
 * pagination) and the vendor labels come from the `AnalyticsTagWire` rows of
 * GET /api/audits/{id}/analytics. The suite proves:
 *  - every coverage window is read (never just the first page);
 *  - vendor, container ID, coverage and placement render on the shared grid;
 *  - coverage is one honest percentage over the audit's indexable pages, with the
 *    "X of Y indexable pages" population beside it, and a zero denominator shows
 *    the explicit no-indexable state instead of a percentage;
 *  - the coverage evidence is one compact inline line (percentage, population,
 *    pooling badge) with no full-width meter, so the count and badge keep their
 *    own space; jsdom performs no layout, so the browser geometry check
 *    (scrollWidth vs clientWidth at the default and a narrow viewport) remains
 *    a required separate proof;
 *  - a container ID shared by several vendors keeps every vendor, stays
 *    searchable by each, and shows one pooled figure;
 *  - missing data (no tag row, no indexable pages, no placement member) is
 *    reported as such and never invented;
 *  - an empty audit and a container-filter miss read differently;
 *  - sort, instant filter, container filter and keyboard navigation work.
 */

import { describe, expect, it } from 'vitest';
import type { AnalyticsTag, ContainerCoverage } from '../../../src/frontend/src/contracts/api/analytics';
import { AnalyticsTaggingSurface } from '../../../src/frontend/src/surfaces/martech/AnalyticsTaggingSurface';
import {
  applyInventoryQuery,
  buildContainerInventoryRows
} from '../../../src/frontend/src/surfaces/martech/ContainerInventory';
import { fakeApiClient, render, flush, click, type, keyDown, byTestId, ok, type FetchCall } from '../shell/helpers';
import { installGridStubs, primeGrid } from '../grid/helpers';

/** Two containers as the coverage route reports them (per-container, no directory). */
const COVERAGE: readonly ContainerCoverage[] = [
  { containerId: 'GTM-TEST', containerName: null, indexablePages: 4, pagesWithContainer: 3, coverage: 0.75 },
  { containerId: 'G-12345', containerName: null, indexablePages: 4, pagesWithContainer: 1, coverage: 0.25 }
];

/** Tag rows as the analytics route groups them (vendor label, container, source, count). */
const TAGS: readonly AnalyticsTag[] = [
  { name: 'google-tag-manager', containerId: 'GTM-TEST', kind: 'dom', urlId: null, occurrences: 1 },
  { name: 'google-analytics-4', containerId: 'G-12345', kind: 'both', urlId: null, occurrences: 2 }
];

/** Coverage responder: a deliberately tiny server window, with the route's container filter. */
function coverageRoute(rows: readonly ContainerCoverage[], windowSize = 1) {
  return (call: FetchCall) => {
    const query = new URL(call.url).searchParams;
    const containerId = query.get('containerId');
    const matched = containerId ? rows.filter(row => row.containerId === containerId) : rows;
    const offset = Number(query.get('offset') ?? '0');
    const limit = Math.min(windowSize, Number(query.get('limit') ?? '50'));
    return ok(matched.slice(offset, offset + limit), { offset, limit, total: matched.length });
  };
}

/** Analytics responder: tag rows, consent rollup, no findings. */
function analyticsRoute(tags: readonly AnalyticsTag[]) {
  return (call: FetchCall) => {
    const containerId = new URL(call.url).searchParams.get('containerId');
    return ok({
      tags: containerId ? tags.filter(tag => tag.containerId === containerId) : tags,
      consent: { consentModeV2Present: true, beaconPresent: true, pagesWithConsent: 1, pagesWithoutConsent: 2 },
      findings: []
    });
  };
}

/** Polls under act until the predicate holds (bounded). */
async function waitFor(check: () => boolean, attempts = 25): Promise<void> {
  for (let index = 0; index < attempts && !check(); index += 1) await flush(20);
}

/** Mounts the surface over the fake wire and primes the grid viewport. */
async function mount(coverage: readonly ContainerCoverage[], tags: readonly AnalyticsTag[]) {
  installGridStubs();
  const { api, calls } = fakeApiClient({
    '/api/audits/7/analytics/coverage': coverageRoute(coverage),
    '/api/audits/7/analytics': analyticsRoute(tags)
  });
  const view = await render(<AnalyticsTaggingSurface api={api} auditId="7" />);
  await waitFor(() => view.container.querySelector('[data-testid="cf-grid-body"]') !== null
    || view.container.querySelector('[data-testid="container-inventory-empty"]') !== null);
  await primeGrid(view.container);
  await flush(40);
  return { view, calls };
}

function cell(container: HTMLElement, row: number, col: number): HTMLElement {
  const element = container.querySelector<HTMLElement>(`[data-cf-row="${row}"][data-cf-col="${col}"]`);
  if (!element) throw new Error(`No grid cell at row ${row} col ${col}`);
  return element;
}

/** The coverage evidence cell (percentage + population + pooling badge) of one row. */
function coverageSpan(container: HTMLElement, row: number, col: number, containerId: string): HTMLElement {
  const span = cell(container, row, col).querySelector<HTMLElement>(`[data-testid="container-coverage-${containerId}"]`);
  if (!span) throw new Error(`No coverage span for ${containerId}`);
  return span;
}

function coverageCalls(calls: readonly FetchCall[]): URLSearchParams[] {
  return calls
    .filter(call => call.url.includes('/analytics/coverage'))
    .map(call => new URL(call.url).searchParams);
}

describe('ContainerInventory — real routes (FS-CRAWL-002 §14.6)', () => {
  it('reads every coverage window and lists vendor, ID, coverage and placement', async () => {
    const { view, calls } = await mount(COVERAGE, TAGS);
    try {
      // The server window is one row: both windows must have been requested.
      expect(coverageCalls(calls).map(query => query.get('offset'))).toEqual(['0', '1']);
      expect(coverageCalls(calls).every(query => query.get('limit') === '200')).toBe(true);

      const grid = view.container.querySelector('[role="grid"]');
      expect(grid?.getAttribute('aria-label')).toBe('Container inventory');
      expect(grid?.getAttribute('aria-rowcount')).toBe('3');
      expect(byTestId(view.container, 'cf-grid-total')?.textContent).toContain('2 rows');

      // Initial sort: container ID ascending (G-12345 before GTM-TEST).
      expect(cell(view.container, 0, 0).textContent).toBe('google-analytics-4');
      expect(cell(view.container, 0, 1).textContent).toBe('G-12345');
      // One honest ratio plus the population it was measured over, as compact
      // inline siblings; the full-width meter is gone.
      const firstCoverage = coverageSpan(view.container, 0, 2, 'G-12345');
      expect(firstCoverage.querySelector('.cf-percent-cell')).toBeNull();
      expect(byTestId(firstCoverage, 'container-coverage-percent-G-12345')?.textContent).toBe('25.0%');
      expect(byTestId(firstCoverage, 'container-coverage-count-G-12345')?.textContent).toBe('1 of 4 indexable pages');
      expect(byTestId(firstCoverage, 'container-coverage-shared-G-12345')).toBeNull();
      expect(cell(view.container, 0, 3).textContent).toBe('Not recorded');
      expect(cell(view.container, 1, 0).textContent).toBe('google-tag-manager');
      expect(cell(view.container, 1, 1).textContent).toBe('GTM-TEST');
      const secondCoverage = coverageSpan(view.container, 1, 2, 'GTM-TEST');
      expect(secondCoverage.querySelector('.cf-percent-cell')).toBeNull();
      expect(byTestId(secondCoverage, 'container-coverage-percent-GTM-TEST')?.textContent).toBe('75.0%');
      expect(byTestId(secondCoverage, 'container-coverage-count-GTM-TEST')?.textContent).toBe('3 of 4 indexable pages');
      expect(cell(view.container, 1, 3).textContent).toBe('Not recorded');

      // The column is a plain coverage ratio; the old API-reported label is gone.
      expect(byTestId(view.container, 'cf-grid-header-coverage')?.textContent).toContain('Coverage');
      expect(byTestId(view.container, 'cf-grid-header-coverage')?.textContent).not.toContain('API-reported');
      // The placement column has no data and says so; nothing is invented.
      expect(byTestId(view.container, 'container-inventory-placement-note')?.textContent)
        .toContain('Placement is not exposed by the analytics API');
      // The existing observed-tags table still renders.
      expect(view.container.querySelector('table caption')?.textContent).toBe('Observed tags');
    } finally {
      view.unmount();
    }
  });

  it('reports missing data instead of guessing', async () => {
    const { view } = await mount(
      [{ containerId: 'AW-999', containerName: null, indexablePages: 0, pagesWithContainer: 0, coverage: 0 }],
      [{ name: 'custom:Fixture beacon', containerId: null, kind: 'proxy', urlId: null, occurrences: 3 }]
    );
    try {
      expect(byTestId(view.container, 'cf-grid-total')?.textContent).toContain('1 rows');
      // No tag row names AW-999: the vendor cell is empty, not a guessed label.
      expect(cell(view.container, 0, 0).textContent).toBe('—');
      expect(cell(view.container, 0, 1).textContent).toBe('AW-999');
      // A zero denominator is not a 0% coverage claim.
      const coverageCell = coverageSpan(view.container, 0, 2, 'AW-999');
      expect(coverageCell.textContent).toContain('No indexable pages');
      expect(coverageCell.textContent).not.toContain('%');
      expect(coverageCell.querySelector('.cf-percent-cell')).toBeNull();
      expect(byTestId(coverageCell, 'container-coverage-percent-AW-999')).toBeNull();
      expect(byTestId(coverageCell, 'container-coverage-count-AW-999')).toBeNull();
      expect(cell(view.container, 0, 3).textContent).toBe('Not recorded');
    } finally {
      view.unmount();
    }
  });

  it('renders one percentage for a container on every indexable page', async () => {
    const { view } = await mount(
      [{ containerId: 'GTM-TEST', containerName: null, indexablePages: 1, pagesWithContainer: 1, coverage: 1 }],
      TAGS
    );
    try {
      const coverageCell = coverageSpan(view.container, 0, 2, 'GTM-TEST');
      expect(coverageCell.textContent).toContain('100.0%');
      expect(coverageCell.textContent).toContain('1 of 1 indexable pages');
      expect(byTestId(coverageCell, 'container-coverage-percent-GTM-TEST')?.textContent).toBe('100.0%');
      expect(coverageCell.querySelector('.cf-percent-cell')).toBeNull();
      // The removed inconsistent-counts badge no longer exists.
      expect(coverageCell.textContent).not.toContain('Inconsistent counts');
      expect(coverageCell.querySelector('.cf-badge-warning')).toBeNull();
    } finally {
      view.unmount();
    }
  });

  it('shows zero indexable coverage for a container absent from indexable pages', async () => {
    const { view } = await mount(
      [{ containerId: 'G-12345', containerName: null, indexablePages: 2, pagesWithContainer: 0, coverage: 0 }],
      TAGS
    );
    try {
      const coverageCell = coverageSpan(view.container, 0, 2, 'G-12345');
      expect(coverageCell.textContent).toContain('0.0%');
      expect(coverageCell.textContent).toContain('0 of 2 indexable pages');
      expect(coverageCell.textContent).not.toContain('No indexable pages');
      expect(byTestId(coverageCell, 'container-coverage-percent-G-12345')?.textContent).toBe('0.0%');
      expect(coverageCell.querySelector('.cf-percent-cell')).toBeNull();
    } finally {
      view.unmount();
    }
  });

  it('keeps every vendor of a shared container ID and makes each searchable', async () => {
    // Meta Pixel and LinkedIn Insight both accept a bare numeric ID (MarTechCatalogue.cs:79-89).
    const shared: readonly AnalyticsTag[] = [
      { name: 'meta-pixel', containerId: '123456', kind: 'dom', urlId: null, occurrences: 1 },
      { name: 'meta-pixel', containerId: '123456', kind: 'proxy', urlId: null, occurrences: 2 },
      { name: 'linkedin-insight', containerId: '123456', kind: 'dom', urlId: null, occurrences: 1 }
    ];
    const { view } = await mount(
      [{ containerId: '123456', containerName: null, indexablePages: 4, pagesWithContainer: 2, coverage: 0.5 }],
      shared
    );
    try {
      expect(cell(view.container, 0, 0).textContent).toBe('linkedin-insight, meta-pixel');
      const coverageCell = coverageSpan(view.container, 0, 2, '123456');
      expect(coverageCell.textContent).toContain('Shared ID: 2 vendors pooled');
      // One pooled figure only: no per-vendor percentage is invented.
      expect(byTestId(coverageCell, 'container-coverage-percent-123456')?.textContent).toBe('50.0%');
      expect(byTestId(coverageCell, 'container-coverage-count-123456')?.textContent).toBe('2 of 4 indexable pages');
      expect(coverageCell.querySelectorAll('.cf-percent-cell')).toHaveLength(0);
      // The pooling label is visible badge text, not a tooltip.
      const shared = byTestId(coverageCell, 'container-coverage-shared-123456');
      expect(shared?.textContent).toBe('Shared ID: 2 vendors pooled');
      expect(shared?.querySelector('.cf-badge-info')).not.toBeNull();

      const filter = view.container.querySelector<HTMLInputElement>('[aria-label="Instant filter for Container inventory"]')!;
      type(filter, 'linkedin');
      await flush(320);
      expect(byTestId(view.container, 'cf-grid-total')?.textContent).toContain('1 rows');
      expect(cell(view.container, 0, 0).textContent).toBe('linkedin-insight, meta-pixel');
      type(filter, 'meta-pixel');
      await flush(320);
      expect(byTestId(view.container, 'cf-grid-total')?.textContent).toContain('1 rows');
      expect(cell(view.container, 0, 1).textContent).toBe('123456');
    } finally {
      view.unmount();
    }
  });

  it('keeps percentage, population and pooling visible for six-digit counts', async () => {
    const { view } = await mount(
      [{ containerId: '123456', containerName: null, indexablePages: 654321, pagesWithContainer: 123456, coverage: 123456 / 654321 }],
      [
        { name: 'meta-pixel', containerId: '123456', kind: 'dom', urlId: null, occurrences: 1 },
        { name: 'linkedin-insight', containerId: '123456', kind: 'proxy', urlId: null, occurrences: 1 }
      ]
    );
    try {
      const coverageCell = coverageSpan(view.container, 0, 2, '123456');
      const percent = byTestId(coverageCell, 'container-coverage-percent-123456');
      const count = byTestId(coverageCell, 'container-coverage-count-123456');
      const shared = byTestId(coverageCell, 'container-coverage-shared-123456');
      // All three evidence pieces are visible siblings in one compact inline cell.
      expect(percent?.parentElement).toBe(coverageCell);
      expect(count?.parentElement).toBe(coverageCell);
      expect(shared?.parentElement).toBe(coverageCell);
      expect(coverageCell.querySelector('.cf-percent-cell')).toBeNull();
      expect(percent?.textContent).toBe(`${(123456 / 654321 * 100).toFixed(1)}%`);
      expect(count?.textContent).toBe(`${(123456).toLocaleString()} of ${(654321).toLocaleString()} indexable pages`);
      expect(shared?.textContent).toBe('Shared ID: 2 vendors pooled');
    } finally {
      view.unmount();
    }
  });

  it('shows the empty state for an audit with no containers', async () => {
    const { view, calls } = await mount([], []);
    try {
      expect(coverageCalls(calls)).toHaveLength(1);
      expect(byTestId(view.container, 'container-inventory-empty')?.textContent)
        .toBe('No containers were recorded for this audit.');
      expect(byTestId(view.container, 'cf-grid')).toBeNull();
      expect(view.container.textContent).toContain('No tags were recorded for this selection.');
    } finally {
      view.unmount();
    }
  });

  it('tells a container-filter miss apart from an empty audit', async () => {
    const { view, calls } = await mount(COVERAGE, TAGS);
    try {
      const input = view.container.querySelector<HTMLInputElement>('input[name=container]')!;
      const form = view.container.querySelector('form')!;
      type(input, 'GTM-NOPE');
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
      await waitFor(() => view.container.querySelector('[data-testid="container-inventory-empty"]') !== null);
      expect(coverageCalls(calls).some(query => query.get('containerId') === 'GTM-NOPE')).toBe(true);
      expect(byTestId(view.container, 'container-inventory-empty')?.textContent)
        .toBe('No containers match the container filter "GTM-NOPE" in this audit.');
      expect(byTestId(view.container, 'cf-grid')).toBeNull();

      // Clearing the filter brings the audit's containers back.
      type(input, '');
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
      await waitFor(() => view.container.querySelector('[data-testid="cf-grid-body"]') !== null);
      await primeGrid(view.container);
      await flush(40);
      expect(byTestId(view.container, 'container-inventory-empty')).toBeNull();
      expect(byTestId(view.container, 'cf-grid-total')?.textContent).toContain('2 rows');
    } finally {
      view.unmount();
    }
  });

  it('surfaces a coverage envelope error', async () => {
    installGridStubs();
    const { api } = fakeApiClient({
      '/api/audits/7/analytics/coverage': () => ({ data: null, error: { code: 'internal', message: 'coverage unavailable' } }),
      '/api/audits/7/analytics': analyticsRoute(TAGS)
    });
    const view = await render(<AnalyticsTaggingSurface api={api} auditId="7" />);
    await waitFor(() => view.container.querySelector('[data-testid="container-inventory-error"]') !== null);
    try {
      expect(byTestId(view.container, 'container-inventory-error')?.textContent).toBe('coverage unavailable');
      expect(byTestId(view.container, 'cf-grid')).toBeNull();
    } finally {
      view.unmount();
    }
  });
});

describe('ContainerInventory — labelled controls and keyboard access', () => {
  it('sorts, filters and moves focus from the keyboard', async () => {
    const { view } = await mount(COVERAGE, TAGS);
    try {
      const grid = view.container;
      expect(grid.querySelector('[aria-label="Instant filter for Container inventory"]')).not.toBeNull();
      expect(grid.querySelector('[aria-label="Row density"]')).not.toBeNull();

      // Sort by coverage: ascending keeps G-12345 first, descending flips it.
      click(byTestId(grid, 'cf-grid-sort-coverage')!);
      await flush(40);
      expect(cell(grid, 0, 1).textContent).toBe('G-12345');
      click(byTestId(grid, 'cf-grid-sort-coverage')!);
      await flush(40);
      expect(cell(grid, 0, 1).textContent).toBe('GTM-TEST');
      expect(cell(grid, 1, 1).textContent).toBe('G-12345');

      // Keyboard: ArrowDown / ArrowUp move the focused cell.
      const body = byTestId(grid, 'cf-grid-body')!;
      keyDown(body, 'ArrowDown');
      await flush(20);
      expect(cell(grid, 1, 0).getAttribute('tabindex')).toBe('0');
      expect(cell(grid, 1, 0).className).toContain('cf-grid-cell-focused');
      keyDown(body, 'ArrowUp');
      await flush(20);
      expect(cell(grid, 0, 0).getAttribute('tabindex')).toBe('0');

      // Instant filter (debounced) narrows to the matching container.
      const filter = grid.querySelector<HTMLInputElement>('[aria-label="Instant filter for Container inventory"]')!;
      type(filter, 'tag-manager');
      await flush(320);
      expect(byTestId(grid, 'cf-grid-total')?.textContent).toContain('1 rows');
      expect(cell(grid, 0, 1).textContent).toBe('GTM-TEST');
      type(filter, '');
      await flush(320);
      expect(byTestId(grid, 'cf-grid-total')?.textContent).toContain('2 rows');
    } finally {
      view.unmount();
    }
  });

  it('applies the surface container filter to the coverage route', async () => {
    const { view, calls } = await mount(COVERAGE, TAGS);
    try {
      type(view.container.querySelector<HTMLInputElement>('input[name=container]')!, 'GTM-TEST');
      view.container.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
      await flush(60);
      await primeGrid(view.container);
      await flush(40);
      const filtered = coverageCalls(calls).filter(query => query.get('containerId') === 'GTM-TEST');
      expect(filtered.length).toBeGreaterThan(0);
      expect(byTestId(view.container, 'cf-grid-total')?.textContent).toContain('1 rows');
      expect(cell(view.container, 0, 1).textContent).toBe('GTM-TEST');
      expect(cell(view.container, 0, 0).textContent).toBe('google-tag-manager');
    } finally {
      view.unmount();
    }
  });
});

describe('ContainerInventory — row model', () => {
  it('keeps every distinct vendor of a container ID and never invents placement', () => {
    const rows = buildContainerInventoryRows(COVERAGE, [
      { name: 'zz-loader', containerId: 'GTM-TEST', kind: 'dom', urlId: null, occurrences: 1 },
      { name: 'google-tag-manager', containerId: 'GTM-TEST', kind: 'proxy', urlId: null, occurrences: 4 },
      { name: 'google-tag-manager', containerId: 'GTM-TEST', kind: 'dom', urlId: null, occurrences: 2 },
      { name: 'custom:beacon', containerId: null, kind: 'proxy', urlId: null, occurrences: 9 }
    ]);
    expect(rows.map(row => row.id)).toEqual(['GTM-TEST', 'G-12345']);
    // Repeated sources for one vendor collapse; distinct vendors all stay.
    expect(rows[0]?.vendors).toEqual(['google-tag-manager', 'zz-loader']);
    expect(rows[1]?.vendors).toEqual([]);
    expect(rows.every(row => row.placement === null)).toBe(true);
    expect(rows[0]?.coverage).toBe(0.75);
  });

  it('finds a container by any of its vendors and sorts by the grid sort chain', () => {
    const rows = buildContainerInventoryRows(COVERAGE, [
      { name: 'meta-pixel', containerId: 'GTM-TEST', kind: 'dom', urlId: null, occurrences: 1 },
      { name: 'linkedin-insight', containerId: 'GTM-TEST', kind: 'proxy', urlId: null, occurrences: 1 },
      ...TAGS.filter(tag => tag.containerId === 'G-12345')
    ]);
    expect(applyInventoryQuery(rows, { search: 'linkedin' }).map(row => row.containerId)).toEqual(['GTM-TEST']);
    expect(applyInventoryQuery(rows, { search: 'meta-pixel' }).map(row => row.containerId)).toEqual(['GTM-TEST']);
    expect(applyInventoryQuery(rows, { search: 'g-123' }).map(row => row.containerId)).toEqual(['G-12345']);
    expect(applyInventoryQuery(rows, { search: '  ' }).map(row => row.containerId)).toEqual(['GTM-TEST', 'G-12345']);
    expect(applyInventoryQuery(rows, { sort: 'coverage', order: 'asc' }).map(row => row.containerId))
      .toEqual(['G-12345', 'GTM-TEST']);
    expect(applyInventoryQuery(rows, { sort: 'coverage', order: 'desc' }).map(row => row.containerId))
      .toEqual(['GTM-TEST', 'G-12345']);
    // Vendor sort uses the joined label: "linkedin-insight, meta-pixel" > "google-analytics-4".
    expect(applyInventoryQuery(rows, { sort: 'vendor', order: 'asc' }).map(row => row.containerId))
      .toEqual(['G-12345', 'GTM-TEST']);
    expect(applyInventoryQuery(rows, { sort: ['vendor', 'containerId'], order: ['desc', 'asc'] }).map(row => row.containerId))
      .toEqual(['GTM-TEST', 'G-12345']);
    // An unknown field (the data-less placement column) leaves the order untouched.
    expect(applyInventoryQuery(rows, { sort: 'placement', order: 'desc' }).map(row => row.containerId))
      .toEqual(['GTM-TEST', 'G-12345']);
  });

  it('sorts rows without a vendor last when ascending', () => {
    const rows = buildContainerInventoryRows(COVERAGE, [TAGS[1]]);
    expect(applyInventoryQuery(rows, { sort: 'vendor', order: 'asc' }).map(row => row.vendors))
      .toEqual([['google-analytics-4'], []]);
    expect(applyInventoryQuery(rows, { sort: 'vendor', order: 'desc' }).map(row => row.vendors))
      .toEqual([[], ['google-analytics-4']]);
  });
});
