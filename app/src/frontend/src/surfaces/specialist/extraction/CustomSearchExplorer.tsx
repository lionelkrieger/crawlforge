/**
 * UI-16 Custom search explorer (WP-12-07; FS-CRAWL-001 §7.16 / §8.2
 * "Custom search").
 *
 * Joins the configured search items with per-URL match counts and bounded
 * matched snippets. Reads the LOCKED `audits.listSearchResults` route; the
 * per-item overview is rebuilt from the drained rows so it stays correct under
 * envelope pagination. Offline it degrades to an honest empty state.
 *
 * @module surfaces/specialist/extraction/CustomSearchExplorer
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import { GRID_PAGE_SIZE, type GridDataSource, type GridExportHandoff, type GridFetchResult } from '../../../grid/types';
import type { QueryFieldDef } from '../../../grid/queryBuilder';
import { useGridEngine } from '../../../grid/useGridEngine';
import { DataGrid } from '../../../grid/DataGrid';
import { makeColumn } from '../../explorers/columnUtils';
import { NumberCell, UrlCell } from '../../explorers/cells';
import { loadSearch } from './extractionData';
import type { SearchDataset, SearchExplorerRow } from './extractionModel';
import '../../explorers/explorers.css';

/** Props for the custom search explorer. */
export interface CustomSearchExplorerProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Drill-down handoff: the shell opens the URL detail view. */
  readonly onOpenUrl?: (urlId: string) => void;
  readonly onExport?: (handoff: GridExportHandoff) => void;
  readonly height?: number;
}

const NO_QUERY_FIELDS: readonly QueryFieldDef[] = [];
const EMPTY_ROWS: readonly SearchExplorerRow[] = [];

/** Columns over the search match row. */
export function searchExplorerColumns() {
  return [
    makeColumn<SearchExplorerRow, string>('item', 'Search item', (row) => row.item, { size: 180 }),
    makeColumn<SearchExplorerRow, string>('url', 'URL', (row) => row.url, {
      size: 320,
      cell: (value) => <UrlCell url={value} />
    }),
    makeColumn<SearchExplorerRow, number>('occurrences', 'Matches', (row) => row.occurrences, {
      size: 100,
      meta: { numeric: true },
      cell: (value) => <NumberCell value={value} />
    }),
    makeColumn<SearchExplorerRow, string>('snippet', 'Matched snippet', (row) => row.snippet ?? '', {
      size: 420,
      cell: (value, row) => (
        <span className="cf-cell-text" title={row.snippet ?? undefined} data-testid={`search-snippet-${row.id}`}>
          {value || '—'}
        </span>
      )
    })
  ];
}

/** The UI-16 custom search explorer. */
export function CustomSearchExplorer({ api, auditId, onOpenUrl, onExport, height = 480 }: CustomSearchExplorerProps) {
  const [dataset, setDataset] = useState<SearchDataset | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    (async () => {
      const loaded = await loadSearch(api, auditId, controller.signal);
      if (controller.signal.aborted) return;
      setDataset(loaded);
      setError(loaded.error);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, auditId]);

  const rows = dataset?.rows ?? EMPTY_ROWS;
  const columns = useMemo(() => searchExplorerColumns(), []);

  const rowsRef = useRef<readonly SearchExplorerRow[]>([]);
  rowsRef.current = rows;
  const source = useMemo<GridDataSource<SearchExplorerRow>>(
    () => ({
      sourceKey: `custom-search:${auditId ?? 'offline'}`,
      async fetchPage(query): Promise<GridFetchResult<SearchExplorerRow>> {
        const all = rowsRef.current;
        const offset = query.offset ?? 0;
        const limit = query.limit ?? GRID_PAGE_SIZE;
        return {
          ok: true,
          page: { offset, limit, total: all.length, rows: all.slice(offset, offset + limit), fetchedAt: Date.now() }
        };
      }
    }),
    [auditId]
  );

  const engine = useGridEngine<SearchExplorerRow>({
    source,
    columns,
    rowKey: (row) => row.id,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'custom-search',
    initialSort: [{ field: 'occurrences', order: 'desc' }],
    onActivateRow: (row) => onOpenUrl?.(row.urlId)
  });

  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="custom-search-offline">
        Backend disconnected — custom search is unavailable offline.
      </div>
    );
  }

  return (
    <div className="cf-explorer" data-testid="custom-search-explorer">
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count" data-testid="custom-search-items">
          {dataset?.totals.itemCount ?? 0} search item{(dataset?.totals.itemCount ?? 0) === 1 ? '' : 's'}
        </span>
        <span className="cf-explorer-count" data-testid="custom-search-matches">
          {dataset?.totals.matches ?? 0} matches
        </span>
        <span className="cf-explorer-count" data-testid="custom-search-urls">
          {dataset?.totals.urlCount ?? 0} affected URLs
        </span>
        {loading ? <span className="cf-explorer-count" data-testid="custom-search-loading">Loading…</span> : null}
        {error ? <span className="cf-explorer-error" data-testid="custom-search-error">{error}</span> : null}
      </div>

      {dataset && dataset.overview.length > 0 ? (
        <div className="cf-explorer-filters" data-testid="custom-search-overview">
          {dataset.overview.map((entry) => (
            <span
              className="cf-cell-badges"
              key={entry.item}
              data-testid={`custom-search-item-${entry.item}`}
              data-matches={entry.matchCount}
              data-urls={entry.urlCount}
              title={`${entry.item}: ${entry.matchCount} matches on ${entry.urlCount} URLs`}
            >
              <span className="cf-explorer-count">{entry.item}</span>
              <span className="cf-explorer-count">{entry.matchCount} matches</span>
              <span className="cf-explorer-count">{entry.urlCount} URLs</span>
            </span>
          ))}
        </div>
      ) : null}

      {!loading && !error && rows.length === 0 ? (
        <div className="cf-explorer-empty" data-testid="custom-search-empty">
          No custom search matches in this audit. Define search items in the configuration › Extraction and search tab.
        </div>
      ) : null}

      <DataGrid
        engine={engine}
        label="Custom search matches"
        onActivateRow={(row) => onOpenUrl?.(row.urlId)}
        {...(onExport ? { onExport } : {})}
        height={height}
      />
    </div>
  );
}
