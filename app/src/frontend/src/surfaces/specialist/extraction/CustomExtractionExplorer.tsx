/**
 * UI-16 Custom extraction explorer (WP-12-07; FS-CRAWL-001 §7.9 / §8.2
 * "Custom extraction explorer"; FS-CRAWL-002 §8.3 dynamic columns).
 *
 * Presents the persisted extraction dataset with one column per rule — a
 * multi-valued rule expanding to as many columns as the busiest page — plus
 * per-rule match counts and diagnostics. The grid is the accepted virtualized
 * surface (≤50 DOM rows) and its dynamic columns are offered to the query
 * builder (`extract:<ruleKey>:<ordinal>`) and the export handoff. Reads the
 * LOCKED content routes through `extractionData`.
 *
 * @module surfaces/specialist/extraction/CustomExtractionExplorer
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
import { loadExtraction } from './extractionData';
import { dynamicColumnFields, exportColumns } from './dynamicColumns';
import type { DynamicColumnView, ExtractionDataset, ExtractionExplorerRow } from './extractionModel';
import type { ExtractionRuleFormValue } from './extractionPayload';
import '../../explorers/explorers.css';

/** Props for the custom extraction explorer. */
export interface CustomExtractionExplorerProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Configured rules (typed columns); omitted = types inferred from values. */
  readonly configuredRules?: readonly ExtractionRuleFormValue[];
  /** Drill-down handoff: the shell opens the URL detail view. */
  readonly onOpenUrl?: (urlId: string) => void;
  /** Export handoff consumer (shell export flow). */
  readonly onExport?: (handoff: GridExportHandoff) => void;
  readonly height?: number;
}

/** Stable empty row array: a fresh `[]` each render would re-sign the grid cache forever. */
const EMPTY_ROWS: readonly ExtractionExplorerRow[] = [];

/** Builds the explorer columns: URL identity plus one column per dynamic rule. */
export function extractionExplorerColumns(columns: readonly DynamicColumnView[]) {
  return [
    makeColumn<ExtractionExplorerRow, string>('url', 'URL', (row) => row.url, {
      size: 300,
      cell: (value) => <UrlCell url={value} />
    }),
    ...columns.map((column) =>
      makeColumn<ExtractionExplorerRow, ExtractionValue>(column.key, column.label, (row) => row.values[column.key], {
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

/** Query-builder fields for the dynamic extraction columns. */
export function extractionQueryFields(columns: readonly DynamicColumnView[]): QueryFieldDef[] {
  return dynamicColumnFields(columns);
}

/** Export columns for the dynamic extraction dataset. */
export function extractionExportColumns(columns: readonly DynamicColumnView[]) {
  return exportColumns(columns);
}

/** Stable empty configured-rule list (a fresh [] would re-sign the load effect every render). */
const NO_CONFIGURED_RULES: readonly ExtractionRuleFormValue[] = [];

/** The UI-16 custom extraction explorer. */
export function CustomExtractionExplorer({
  api,
  auditId,
  configuredRules = NO_CONFIGURED_RULES,
  onOpenUrl,
  onExport,
  height = 480
}: CustomExtractionExplorerProps) {
  const [dataset, setDataset] = useState<ExtractionDataset | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    (async () => {
      const loaded = await loadExtraction(api, auditId, configuredRules, controller.signal);
      if (controller.signal.aborted) return;
      setDataset(loaded);
      setError(loaded.error);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, auditId, configuredRules]);

  const rows = dataset?.rows ?? EMPTY_ROWS;
  const columns = useMemo(() => extractionExplorerColumns(dataset?.columns ?? []), [dataset]);
  const queryFields = useMemo(() => extractionQueryFields(dataset?.columns ?? []), [dataset]);

  const rowsRef = useRef<readonly ExtractionExplorerRow[]>([]);
  rowsRef.current = rows;
  const source = useMemo<GridDataSource<ExtractionExplorerRow>>(
    () => ({
      sourceKey: `extraction:${auditId ?? 'offline'}`,
      async fetchPage(query): Promise<GridFetchResult<ExtractionExplorerRow>> {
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

  const engine = useGridEngine<ExtractionExplorerRow>({
    source,
    columns,
    rowKey: (row) => row.id,
    queryFields,
    explorerId: 'custom-extraction',
    initialSort: [{ field: 'url', order: 'asc' }],
    onActivateRow: (row) => onOpenUrl?.(row.urlId)
  });

  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);

  const totals = dataset?.totals;
  const exportColumnsList = dataset ? extractionExportColumns(dataset.columns) : [];

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="extraction-offline">
        Backend disconnected — custom extraction is unavailable offline.
      </div>
    );
  }

  return (
    <div className="cf-explorer" data-testid="extraction-explorer">
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count" data-testid="extraction-total">
          {rows.length} page{(rows.length === 1 ? '' : 's')} with extracted values
        </span>
        <span className="cf-explorer-count" data-testid="extraction-columns">
          {dataset?.columns.length ?? 0} dynamic column{(dataset?.columns.length ?? 0) === 1 ? '' : 's'}
        </span>
        <span className="cf-explorer-count" data-testid="extraction-values">
          {totals?.valuesCaptured ?? 0} values captured
        </span>
        <span className="cf-explorer-count" data-testid="extraction-discards">
          {totals?.discards ?? 0} discarded
        </span>
        <span className="cf-explorer-count" data-testid="extraction-truncations">
          {totals?.truncations ?? 0} truncated
        </span>
        {exportColumnsList.length > 0 ? (
          <span className="cf-explorer-count" data-testid="extraction-export-columns">
            {exportColumnsList.length} export column{exportColumnsList.length === 1 ? '' : 's'}
          </span>
        ) : null}
        {loading ? <span className="cf-explorer-count" data-testid="extraction-loading">Loading…</span> : null}
        {error ? <span className="cf-explorer-error" data-testid="extraction-error">{error}</span> : null}
      </div>

      {dataset && dataset.summary.length > 0 ? (
        <div className="cf-explorer-filters" data-testid="extraction-rule-summary">
          {dataset.summary.map((rule) => (
            <span
              className="cf-cell-badges"
              key={rule.ruleKey}
              data-testid={`extraction-rule-${rule.ruleKey}`}
              data-pages={rule.pagesMatched}
              data-values={rule.valuesCaptured}
              title={`${rule.ruleKey}: ${rule.pagesMatched} pages, ${rule.valuesCaptured} values, ${rule.discards} discarded, ${rule.truncations} truncated`}
            >
              <span className="cf-explorer-count">{rule.ruleKey}</span>
              <span className="cf-explorer-count">{rule.pagesMatched} pages</span>
            </span>
          ))}
        </div>
      ) : null}

      {!loading && !error && rows.length === 0 ? (
        <div className="cf-explorer-empty" data-testid="extraction-empty">
          No extracted values in this audit. Create extraction rules in the configuration › Extraction and search tab,
          then re-audit — changed rules re-extract offline from the stored page bodies.
        </div>
      ) : null}

      <DataGrid
        engine={engine}
        label="Custom extraction values"
        onActivateRow={(row) => onOpenUrl?.(row.urlId)}
        {...(onExport ? { onExport } : {})}
        height={height}
      />
    </div>
  );
}
