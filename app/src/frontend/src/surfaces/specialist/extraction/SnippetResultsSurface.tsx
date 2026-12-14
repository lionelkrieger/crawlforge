/**
 * UI-16 Snippet results surface (WP-12-07; FS-CRAWL-001 §7.17 / §8.2
 * "Snippet results").
 *
 * Joins custom JavaScript snippet outputs to URLs with dynamic typed columns
 * and bounded row counts. Reads the LOCKED `audits.listSnippetResults` route;
 * the dynamic columns are offered to the query builder
 * (`snippet:<snippetKey>:<column>`) and the export handoff.
 *
 * @module surfaces/specialist/extraction/SnippetResultsSurface
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import type { ExtractionValue } from '../../../contracts/api/content';
import { GRID_PAGE_SIZE, type GridDataSource, type GridExportHandoff, type GridFetchResult } from '../../../grid/types';
import type { QueryFieldDef } from '../../../grid/queryBuilder';
import { useGridEngine } from '../../../grid/useGridEngine';
import { DataGrid } from '../../../grid/DataGrid';
import { makeColumn } from '../../explorers/columnUtils';
import { ExtractionValueCell, UrlCell } from '../../explorers/cells';
import { loadSnippets } from './extractionData';
import { dynamicColumnFields, exportColumns } from './dynamicColumns';
import type { DynamicColumnView, SnippetDataset, SnippetExplorerRow } from './extractionModel';
import '../../explorers/explorers.css';

/** Props for the snippet results surface. */
export interface SnippetResultsSurfaceProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Drill-down handoff: the shell opens the URL detail view. */
  readonly onOpenUrl?: (urlId: string) => void;
  readonly onExport?: (handoff: GridExportHandoff) => void;
  readonly height?: number;
}

const EMPTY_ROWS: readonly SnippetExplorerRow[] = [];

/** Builds the surface columns: URL identity plus one column per snippet column. */
export function snippetColumns(columns: readonly DynamicColumnView[]) {
  return [
    makeColumn<SnippetExplorerRow, string>('url', 'URL', (row) => row.url, {
      size: 300,
      cell: (value) => <UrlCell url={value} />
    }),
    ...columns.map((column) =>
      makeColumn<SnippetExplorerRow, ExtractionValue>(column.key, column.label, (row) => row.values[column.key], {
        size: 170,
        meta: {
          queryable: true,
          valueKind: column.valueType === 'number' ? 'number' : column.valueType === 'boolean' ? 'boolean' : 'text',
          dynamicOrigin: column.source,
          numeric: column.valueType === 'number'
        },
        cell: (value) => <ExtractionValueCell value={value} />
      })
    )
  ];
}

/** Query-builder fields for the dynamic snippet columns. */
export function snippetQueryFields(columns: readonly DynamicColumnView[]): QueryFieldDef[] {
  return dynamicColumnFields(columns);
}

/** Export columns for the dynamic snippet dataset. */
export function snippetExportColumns(columns: readonly DynamicColumnView[]) {
  return exportColumns(columns);
}

/** The UI-16 snippet results surface. */
export function SnippetResultsSurface({ api, auditId, onOpenUrl, onExport, height = 480 }: SnippetResultsSurfaceProps) {
  const [dataset, setDataset] = useState<SnippetDataset | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    (async () => {
      const loaded = await loadSnippets(api, auditId, controller.signal);
      if (controller.signal.aborted) return;
      setDataset(loaded);
      setError(loaded.error);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, auditId]);

  const rows = dataset?.rows ?? EMPTY_ROWS;
  const columns = useMemo(() => snippetColumns(dataset?.columns ?? []), [dataset]);
  const queryFields = useMemo(() => snippetQueryFields(dataset?.columns ?? []), [dataset]);

  const rowsRef = useRef<readonly SnippetExplorerRow[]>([]);
  rowsRef.current = rows;
  const source = useMemo<GridDataSource<SnippetExplorerRow>>(
    () => ({
      sourceKey: `snippet-results:${auditId ?? 'offline'}`,
      async fetchPage(query): Promise<GridFetchResult<SnippetExplorerRow>> {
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

  const engine = useGridEngine<SnippetExplorerRow>({
    source,
    columns,
    rowKey: (row) => row.id,
    queryFields,
    explorerId: 'snippet-results',
    initialSort: [{ field: 'url', order: 'asc' }],
    onActivateRow: (row) => onOpenUrl?.(row.urlId)
  });

  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="snippet-results-offline">
        Backend disconnected — snippet results are unavailable offline.
      </div>
    );
  }

  return (
    <div className="cf-explorer" data-testid="snippet-results">
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count" data-testid="snippet-results-total">
          {rows.length} page{(rows.length === 1 ? '' : 's')} with snippet output
        </span>
        <span className="cf-explorer-count" data-testid="snippet-results-columns">
          {dataset?.columns.length ?? 0} dynamic column{(dataset?.columns.length ?? 0) === 1 ? '' : 's'}
        </span>
        {dataset && dataset.columns.length > 0 ? (
          <span className="cf-explorer-count" data-testid="snippet-results-export-columns">
            {snippetExportColumns(dataset.columns).length} export column
            {snippetExportColumns(dataset.columns).length === 1 ? '' : 's'}
          </span>
        ) : null}
        {loading ? <span className="cf-explorer-count" data-testid="snippet-results-loading">Loading…</span> : null}
        {error ? <span className="cf-explorer-error" data-testid="snippet-results-error">{error}</span> : null}
      </div>

      {!loading && !error && rows.length === 0 ? (
        <div className="cf-explorer-empty" data-testid="snippet-results-empty">
          No snippet output in this audit. JavaScript snippets require rendering mode; define them in the configuration ›
          Extraction and search tab.
        </div>
      ) : null}

      <DataGrid
        engine={engine}
        label="Snippet results"
        onActivateRow={(row) => onOpenUrl?.(row.urlId)}
        {...(onExport ? { onExport } : {})}
        height={height}
      />
    </div>
  );
}
