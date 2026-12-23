/**
 * Container inventory grid (WP-12-12, UI-16; FS-CRAWL-002 §14.6).
 *
 * One row per container on the shared virtualized grid: vendor, container ID,
 * coverage across indexable pages, placement.
 *
 * Data (locked routes only, nothing inferred):
 *  - GET /api/audits/{id}/analytics/coverage — per-container coverage. The
 *    route is paged, so EVERY window is read, never just the first page.
 *  - GET /api/audits/{id}/analytics — the tag rows the surface already loaded;
 *    every distinct `name` the tag rows give for a container ID is kept (an ID
 *    can be shared by several vendors).
 * The coverage route counts distinct indexable pages carrying the container
 * over every indexable page of the audit (D-072), so the cell shows one honest
 * ratio plus the "X of Y indexable pages" population it was measured over.
 * Placement has no member on either response, so that column reports
 * "Not recorded" instead of guessing.
 *
 * The coverage cell is one compact inline line (percentage, population, and
 * the shared-ID pooling badge) rather than the full-width meter: the meter's
 * `width: 100%` consumed the cell and clipped the count and badge. The column
 * is sized to the worst case (six-digit counts plus the pooling badge) so the
 * evidence stays visible without wrapping or hidden overflow.
 *
 * @module surfaces/martech/ContainerInventory
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import type { AnalyticsTag, ContainerCoverage } from '../../contracts/api/analytics';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { EntityId } from '../../contracts/common/primitives';
import { DataGrid } from '../../grid/DataGrid';
import type { QueryFieldDef } from '../../grid/queryBuilder';
import {
  GRID_PAGE_SIZE,
  type GridColumnDef,
  type GridDataSource,
  type GridFetchResult,
  type ServerListQuery
} from '../../grid/types';
import { useGridEngine } from '../../grid/useGridEngine';
import { makeColumn } from '../explorers/columnUtils';
import { Badge, TextCell } from '../explorers/cells';

/** Props of the container inventory. */
export interface ContainerInventoryProps {
  readonly api: LoopbackApiClient;
  readonly auditId: EntityId;
  /** Container filter from the surface's filter form; '' lists every container. */
  readonly containerId: string;
  /** Tag rows of the already-loaded analytics response (vendor labels). */
  readonly tags: readonly AnalyticsTag[];
  /** Bumped by the surface's Refresh control. */
  readonly revision: number;
}

/** One container inventory row. */
export interface ContainerInventoryRow {
  /** Stable row key (the container ID). */
  readonly id: string;
  /**
   * Every distinct vendor label the tag rows give for this container ID, in
   * ordinal order; empty when no tag row names the container. Coverage is
   * pooled by ID, so a shared ID lists several vendors and no per-vendor split.
   */
  readonly vendors: readonly string[];
  readonly containerId: string;
  readonly indexablePages: number;
  readonly pagesWithContainer: number;
  /** Coverage ratio in [0, 1] over the audit's indexable pages (D-072). */
  readonly coverage: number;
  /** Placement (head/body). No contract member carries it, so it is always null. */
  readonly placement: string | null;
}

/** Coverage window requested per page (the route clamps to its own maximum). */
const COVERAGE_PAGE_SIZE = 200;

/** Safety bound on coverage windows; a larger inventory is reported, never truncated silently. */
const MAX_COVERAGE_PAGES = 100;

/** Stable empty query-field list: a fresh `[]` each render would re-sign the grid cache. */
const NO_QUERY_FIELDS: readonly QueryFieldDef[] = [];

/** Stable empty row list (same reason). */
const EMPTY_ROWS: readonly ContainerInventoryRow[] = [];

/**
 * Reads every coverage window of one audit (or of one container when filtered).
 * The server total from the envelope decides when the last window was read.
 */
export async function loadContainerCoverage(
  api: LoopbackApiClient,
  auditId: EntityId,
  containerId: string,
  signal?: AbortSignal
): Promise<readonly ContainerCoverage[]> {
  const rows: ContainerCoverage[] = [];
  let offset = 0;
  let total = Number.POSITIVE_INFINITY;
  let pages = 0;
  while (offset < total) {
    if (pages >= MAX_COVERAGE_PAGES) {
      throw new Error('Container coverage exceeds the inventory window; narrow it with the container filter.');
    }
    pages += 1;
    const result = await api.request('analytics.coverage', {
      params: { id: auditId },
      query: { offset, limit: COVERAGE_PAGE_SIZE, ...(containerId.length > 0 ? { containerId } : {}) },
      ...(signal ? { signal } : {})
    });
    if (result.error || result.data === null) {
      throw new Error(result.error?.message ?? 'No container coverage was returned.');
    }
    if (result.data.length === 0) break;
    rows.push(...result.data);
    offset += result.data.length;
    total = result.pagination?.total ?? rows.length;
  }
  return rows;
}

/** Joins coverage rows with every distinct vendor label of the audit's tag rows. */
export function buildContainerInventoryRows(
  coverage: readonly ContainerCoverage[],
  tags: readonly AnalyticsTag[]
): readonly ContainerInventoryRow[] {
  const vendors = new Map<string, Set<string>>();
  for (const tag of tags) {
    if (tag.containerId === null) continue;
    const names = vendors.get(tag.containerId) ?? new Set<string>();
    names.add(tag.name);
    vendors.set(tag.containerId, names);
  }
  return coverage.map(row => ({
    id: row.containerId,
    vendors: [...(vendors.get(row.containerId) ?? [])].sort((left, right) => (left < right ? -1 : left > right ? 1 : 0)),
    containerId: row.containerId,
    indexablePages: row.indexablePages,
    pagesWithContainer: row.pagesWithContainer,
    coverage: row.coverage,
    placement: null
  }));
}

/** The sortable value of one row field; unknown fields sort as equal. */
function sortValue(row: ContainerInventoryRow, field: string): string | number | null {
  switch (field) {
    case 'vendor': return row.vendors.length > 0 ? row.vendors.join(', ') : null;
    case 'containerId': return row.containerId;
    case 'coverage': return row.coverage;
    case 'pagesWithContainer': return row.pagesWithContainer;
    case 'indexablePages': return row.indexablePages;
    default: return null;
  }
}

/** Ordinal comparison; a missing value counts as greater (so it sorts last ascending). */
function compareValues(left: string | number | null, right: string | number | null): number {
  if (left === null && right === null) return 0;
  if (left === null) return 1;
  if (right === null) return -1;
  if (typeof left === 'number' && typeof right === 'number') return left - right;
  const leftText = String(left);
  const rightText = String(right);
  return leftText < rightText ? -1 : leftText > rightText ? 1 : 0;
}

/**
 * Applies the grid's instant filter and sort chain to the loaded rows. The
 * coverage route accepts neither `search` nor `sort`, so the inventory applies
 * them locally over the complete container list.
 */
export function applyInventoryQuery(
  rows: readonly ContainerInventoryRow[],
  query: ServerListQuery
): readonly ContainerInventoryRow[] {
  const search = typeof query.search === 'string' ? query.search.trim().toLowerCase() : '';
  const filtered = search.length === 0
    ? rows
    : rows.filter(row => row.containerId.toLowerCase().includes(search)
      || row.vendors.some(vendor => vendor.toLowerCase().includes(search)));
  const fields = Array.isArray(query.sort) ? query.sort : typeof query.sort === 'string' ? [query.sort] : [];
  const orders = Array.isArray(query.order) ? query.order : typeof query.order === 'string' ? [query.order] : [];
  if (fields.length === 0) return filtered;
  return [...filtered].sort((left, right) => {
    for (let index = 0; index < fields.length; index += 1) {
      const result = compareValues(sortValue(left, fields[index]), sortValue(right, fields[index]));
      if (result !== 0) return orders[index] === 'desc' ? -result : result;
    }
    return 0;
  });
}

/**
 * Coverage cell. The route counts distinct indexable pages carrying the
 * container over every indexable page of the audit, so the percentage and the
 * "X of Y indexable pages" pair describe the same population (D-072). A zero
 * denominator shows the explicit no-indexable state instead of a percentage.
 *
 * The percentage is a compact tabular label, not the full-width meter: the
 * meter's `width: 100%` filled the cell and pushed the count and the shared-ID
 * badge out of view. Every piece is a visible inline sibling in the shared
 * `cf-cell-badges` cell; nothing is carried by a tooltip, and the ratio is the
 * API-reported value (never recomputed from the loaded rows).
 */
function CoverageCell({ row }: { readonly row: ContainerInventoryRow }) {
  const indexable = row.indexablePages;
  const covered = row.pagesWithContainer;
  const percent = Math.max(0, Math.min(1, row.coverage)) * 100;
  return (
    <span className="cf-cell-badges" data-testid={`container-coverage-${row.containerId}`}>
      {indexable > 0 && (
        <span className="cf-number-cell" data-testid={`container-coverage-percent-${row.containerId}`}>
          {`${percent.toFixed(1)}%`}
        </span>
      )}
      {indexable > 0 && (
        <>
          {' '}
          <span className="cf-number-cell" data-testid={`container-coverage-count-${row.containerId}`}>
            {`${covered.toLocaleString()} of ${indexable.toLocaleString()} indexable pages`}
          </span>
        </>
      )}
      {indexable === 0 && <span className="cf-cell-empty">No indexable pages</span>}
      {row.vendors.length > 1 && (
        <>
          {' '}
          <span data-testid={`container-coverage-shared-${row.containerId}`}>
            <Badge tone="info">{`Shared ID: ${row.vendors.length} vendors pooled`}</Badge>
          </span>
        </>
      )}
    </span>
  );
}

/** Columns over the container inventory row. */
function inventoryColumns(): readonly GridColumnDef<ContainerInventoryRow>[] {
  const placement = makeColumn<ContainerInventoryRow, string | null>('placement', 'Placement', row => row.placement, {
    size: 160,
    cell: value => (value === null ? <span className="cf-cell-empty">Not recorded</span> : <TextCell value={value} />)
  });
  return [
    makeColumn<ContainerInventoryRow, readonly string[]>('vendor', 'Vendor', row => row.vendors, {
      size: 260,
      cell: value => (value.length === 0
        ? <span className="cf-cell-empty">—</span>
        : <span className="cf-text-cell" title={value.join(', ')}>{value.join(', ')}</span>)
    }),
    makeColumn<ContainerInventoryRow, string>('containerId', 'Container ID', row => row.containerId, {
      size: 160,
      cell: value => <TextCell value={value} mono />
    }),
    makeColumn<ContainerInventoryRow, number>('coverage', 'Coverage', row => row.coverage, {
      // Sized for the worst case: six-digit counts plus the shared-ID pooling
      // badge. Narrower widths clip the evidence (the grid scrolls horizontally
      // below the total, but a too-narrow column hides it).
      size: 560,
      meta: { numeric: true },
      cell: (_value, row) => <CoverageCell row={row} />
    }),
    // No placement data exists, so the header offers no sort (nothing to sort by).
    { ...placement, size: 120, enableSorting: false }
  ];
}

type CoverageState =
  | { readonly kind: 'loading' }
  | { readonly kind: 'error'; readonly message: string }
  | { readonly kind: 'ready'; readonly rows: readonly ContainerCoverage[] };

/** The container inventory on the shared virtualized grid. */
export function ContainerInventory({ api, auditId, containerId, tags, revision }: ContainerInventoryProps) {
  const [state, setState] = useState<CoverageState>({ kind: 'loading' });

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    void loadContainerCoverage(api, auditId, containerId, controller.signal)
      .then(rows => {
        if (!controller.signal.aborted) setState({ kind: 'ready', rows });
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          setState({
            kind: 'error',
            message: error instanceof Error ? error.message : 'Could not load container coverage.'
          });
        }
      });
    return () => controller.abort();
  }, [api, auditId, containerId, revision]);

  const rows = useMemo(
    () => (state.kind === 'ready' ? buildContainerInventoryRows(state.rows, tags) : EMPTY_ROWS),
    [state, tags]
  );

  // Stable ref-backed source (the grid page cache is constructed ONCE).
  const rowsRef = useRef<readonly ContainerInventoryRow[]>(EMPTY_ROWS);
  rowsRef.current = rows;

  const source = useMemo<GridDataSource<ContainerInventoryRow>>(() => ({
    sourceKey: 'martech-container-inventory',
    async fetchPage(query: ServerListQuery): Promise<GridFetchResult<ContainerInventoryRow>> {
      const all = applyInventoryQuery(rowsRef.current, query);
      const offset = query.offset ?? 0;
      const limit = query.limit ?? GRID_PAGE_SIZE;
      return {
        ok: true,
        page: { offset, limit, total: all.length, rows: all.slice(offset, offset + limit), fetchedAt: Date.now() }
      };
    }
  }), []);

  const columns = useMemo(() => inventoryColumns(), []);
  const engine = useGridEngine<ContainerInventoryRow>({
    source,
    columns,
    rowKey: row => row.id,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'martech-container-inventory',
    initialSort: [{ field: 'containerId', order: 'asc' }]
  });

  // Rows arrive asynchronously after mount; invalidate the page cache.
  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);

  return (
    <section aria-label="Container inventory" data-testid="container-inventory">
      <h3>Container inventory</h3>
      {state.kind === 'loading' && (
        <p role="status" data-testid="container-inventory-loading">Loading container coverage…</p>
      )}
      {state.kind === 'error' && (
        <p role="alert" data-testid="container-inventory-error">{state.message}</p>
      )}
      {state.kind === 'ready' && rows.length === 0 && (
        <p data-testid="container-inventory-empty">
          {containerId.length > 0
            ? `No containers match the container filter "${containerId}" in this audit.`
            : 'No containers were recorded for this audit.'}
        </p>
      )}
      {state.kind === 'ready' && rows.length > 0 && (
        <>
          <DataGrid
            engine={engine}
            label="Container inventory"
            height={Math.min(480, Math.max(160, rows.length * 36 + 96))}
          />
          <p data-testid="container-inventory-placement-note">
            Placement is not exposed by the analytics API, so that column has no values.
          </p>
        </>
      )}
    </section>
  );
}
