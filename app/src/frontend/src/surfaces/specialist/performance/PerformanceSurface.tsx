/**
 * Performance / Core Web Vitals specialist surface (WP-12-02, UI-16;
 * FS-CRAWL-001 §7.11 / §8.2 "Performance / Core Web Vitals"; CAP-C-082/084/
 * 085/088/089/098, CAP-C-X02/X03/X04).
 *
 * Shows per-URL lab vitals (LCP/INP/CLS/TTFB, plus FCP/TBT) with the public
 * CWV bands, the user's performance budgets (exceedances read from the
 * persisted findings), and the code-coverage / page-composition rollup.
 * Consumes WP-12-01's persisted findings and the metric_summaries chart-series
 * read surface. The per-URL grid uses the accepted virtualized grid (≤50 DOM
 * rows); row activation drills into the URL detail view via `onOpenUrl`.
 *
 * @module surfaces/specialist/performance/PerformanceSurface
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import { GRID_PAGE_SIZE, type GridDataSource, type GridFetchResult } from '../../../grid/types';
import type { QueryFieldDef } from '../../../grid/queryBuilder';
import { useGridEngine } from '../../../grid/useGridEngine';
import { DataGrid } from '../../../grid/DataGrid';
import { makeColumn } from '../../explorers/columnUtils';
import { Badge, UrlCell } from '../../explorers/cells';
import { loadPerformance, type PerformanceResult } from './performanceData';
import type { PerformanceBudgetRow, PerformanceVitalRow } from './performanceModel';
import type { MetricUnit, VitalBandName } from './performanceKeys';
import '../../explorers/explorers.css';

/** Props for the performance specialist surface. */
export interface PerformanceSurfaceProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Drill-down handoff: the shell opens the URL detail view. */
  readonly onOpenUrl?: (urlId: string) => void;
  readonly height?: number;
}

/**
 * Stable empty query-field list. MUST be a constant reference: the grid engine
 * re-signs its cache whenever `queryFields` changes identity.
 */
const NO_QUERY_FIELDS: readonly QueryFieldDef[] = [];

/** Stable empty row arrays: a fresh `[]` each render would re-sign the grid cache forever. */
const EMPTY_ROWS: readonly PerformanceVitalRow[] = [];
const EMPTY_BUDGETS: readonly PerformanceBudgetRow[] = [];

const BAND_TONES: Readonly<Record<VitalBandName, 'success' | 'warning' | 'danger'>> = {
  good: 'success',
  'needs-improvement': 'warning',
  poor: 'danger'
};

/** Formats a metric value with its unit (ms / score / bytes / percent / px / count). */
function formatMetric(value: number | null, unit: MetricUnit): string {
  if (value === null) return '—';
  if (unit === 'bytes') return `${value.toLocaleString(undefined, { maximumFractionDigits: 0 })} B`;
  if (unit === 'percent') return `${value.toFixed(1)}%`;
  if (unit === 'ms') return `${value.toFixed(0)} ms`;
  if (unit === 'px') return `${value.toFixed(1)} px`;
  if (unit === 'score') return value.toFixed(3);
  return value.toLocaleString(undefined, { maximumFractionDigits: 0 });
}

/** Vital cell: value plus its public CWV band badge. */
function VitalCell({ value, band, unit }: { value: number | null; band: VitalBandName | null; unit: MetricUnit }) {
  return (
    <span className="cf-cell-badges">
      <span className="cf-number-cell">{formatMetric(value, unit)}</span>
      {band ? <Badge tone={BAND_TONES[band]}>{band}</Badge> : null}
    </span>
  );
}

/** Columns over the per-URL vitals row. */
function performanceColumns() {
  return [
    makeColumn<PerformanceVitalRow, string>('url', 'URL', (row) => row.url, {
      size: 340,
      cell: (value, row) => (
        <span data-testid={`performance-url-${row.urlId}`}>
          <UrlCell url={value} />
        </span>
      )
    }),
    makeColumn<PerformanceVitalRow, number | null>('lcp', 'LCP', (row) => row.lcp, {
      size: 190,
      meta: { numeric: true },
      cell: (_value, row) => <VitalCell value={row.lcp} band={row.lcpBand} unit="ms" />
    }),
    makeColumn<PerformanceVitalRow, number | null>('cls', 'CLS', (row) => row.cls, {
      size: 190,
      meta: { numeric: true },
      cell: (_value, row) => <VitalCell value={row.cls} band={row.clsBand} unit="score" />
    }),
    makeColumn<PerformanceVitalRow, number | null>('inp', 'INP', (row) => row.inp, {
      size: 190,
      meta: { numeric: true },
      cell: (_value, row) => <VitalCell value={row.inp} band={row.inpBand} unit="ms" />
    }),
    makeColumn<PerformanceVitalRow, number | null>('ttfb', 'TTFB', (row) => row.ttfb, {
      size: 190,
      meta: { numeric: true },
      cell: (_value, row) => <VitalCell value={row.ttfb} band={row.ttfbBand} unit="ms" />
    }),
    makeColumn<PerformanceVitalRow, number | null>('fcp', 'FCP', (row) => row.fcp, {
      size: 130,
      meta: { numeric: true },
      cell: (value) => <span className="cf-number-cell">{formatMetric(value, 'ms')}</span>
    }),
    makeColumn<PerformanceVitalRow, number | null>('tbt', 'TBT', (row) => row.tbt, {
      size: 130,
      meta: { numeric: true },
      cell: (value) => <span className="cf-number-cell">{formatMetric(value, 'ms')}</span>
    }),
    makeColumn<PerformanceVitalRow, number>('budgetExceeded', 'Budgets exceeded', (row) => row.budgetExceeded, {
      size: 140,
      meta: { numeric: true },
      cell: (value) => (
        <Badge tone={value > 0 ? 'warning' : 'success'}>{value > 0 ? `${value} over` : 'within'}</Badge>
      )
    })
  ];
}

/** Columns over the budget-exceedance rows. */
function budgetColumns() {
  return [
    makeColumn<PerformanceBudgetRow, string>('url', 'URL', (row) => row.url, {
      size: 320,
      cell: (value) => <UrlCell url={value} />
    }),
    makeColumn<PerformanceBudgetRow, string>('metricLabel', 'Metric', (row) => row.metricLabel, {
      size: 180,
      cell: (value, row) => <span className="cf-cell-text" title={row.metric}>{value}</span>
    }),
    makeColumn<PerformanceBudgetRow, number | null>('value', 'Measured', (row) => row.value, {
      size: 140,
      meta: { numeric: true },
      cell: (value, row) => (
        <span className="cf-number-cell">{formatMetric(value, row.unit === 'requests' ? 'count' : row.unit)}</span>
      )
    }),
    makeColumn<PerformanceBudgetRow, number | null>('threshold', 'Budget', (row) => row.threshold, {
      size: 140,
      meta: { numeric: true },
      cell: (value, row) => (
        <span className="cf-number-cell">{formatMetric(value, row.unit === 'requests' ? 'count' : row.unit)}</span>
      )
    }),
    makeColumn<PerformanceBudgetRow, string>('message', 'Observation', (row) => row.message, {
      size: 360,
      cell: (value) => <span className="cf-cell-text">{value}</span>
    })
  ];
}

/** The UI-16 performance specialist surface. */
export function PerformanceSurface({ api, auditId, onOpenUrl, height = 480 }: PerformanceSurfaceProps) {
  const [result, setResult] = useState<PerformanceResult | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    (async () => {
      const loaded = await loadPerformance(api, auditId, controller.signal);
      if (controller.signal.aborted) return;
      setResult(loaded);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, auditId]);

  const rows = result?.rows ?? EMPTY_ROWS;
  const budgets = result?.budgets ?? EMPTY_BUDGETS;
  const summary = result?.summary ?? null;
  const error = result?.error ?? null;
  const columns = useMemo(() => performanceColumns(), []);
  const budgetCols = useMemo(() => budgetColumns(), []);

  // Stable ref-backed sources (the grid page cache is constructed ONCE).
  const rowsRef = useRef<readonly PerformanceVitalRow[]>([]);
  rowsRef.current = rows;
  const budgetsRef = useRef<readonly PerformanceBudgetRow[]>([]);
  budgetsRef.current = budgets;

  const source = useMemo<GridDataSource<PerformanceVitalRow>>(
    () => ({
      sourceKey: 'performance-vitals',
      async fetchPage(query): Promise<GridFetchResult<PerformanceVitalRow>> {
        const all = rowsRef.current;
        const offset = query.offset ?? 0;
        const limit = query.limit ?? GRID_PAGE_SIZE;
        return {
          ok: true,
          page: { offset, limit, total: all.length, rows: all.slice(offset, offset + limit), fetchedAt: Date.now() }
        };
      }
    }),
    []
  );
  const engine = useGridEngine<PerformanceVitalRow>({
    source,
    columns,
    rowKey: (row) => row.urlId,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'performance-vitals',
    initialSort: [{ field: 'lcp', order: 'asc' }],
    onActivateRow: (row) => onOpenUrl?.(row.urlId)
  });

  const budgetSource = useMemo<GridDataSource<PerformanceBudgetRow>>(
    () => ({
      sourceKey: 'performance-budgets',
      async fetchPage(query): Promise<GridFetchResult<PerformanceBudgetRow>> {
        const all = budgetsRef.current;
        const offset = query.offset ?? 0;
        const limit = query.limit ?? GRID_PAGE_SIZE;
        return {
          ok: true,
          page: { offset, limit, total: all.length, rows: all.slice(offset, offset + limit), fetchedAt: Date.now() }
        };
      }
    }),
    []
  );
  const budgetEngine = useGridEngine<PerformanceBudgetRow>({
    source: budgetSource,
    columns: budgetCols,
    rowKey: (row) => row.id,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'performance-budgets',
    initialSort: [{ field: 'metricLabel', order: 'asc' }]
  });

  // Rows arrive asynchronously after mount; invalidate both caches.
  const refresh = engine.refresh;
  const refreshBudgets = budgetEngine.refresh;
  useEffect(() => {
    refresh();
    refreshBudgets();
  }, [rows, budgets, refresh, refreshBudgets]);

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="performance-offline">
        Backend disconnected — performance is unavailable offline.
      </div>
    );
  }

  return (
    <div className="cf-explorer" data-testid="performance">
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count" data-testid="performance-pages">{summary?.pagesMeasured ?? 0} pages measured</span>
        <span className="cf-explorer-count" data-testid="performance-avg-lcp">
          avg LCP {formatMetric(summary?.averageLcp ?? null, 'ms')}
        </span>
        <span className="cf-explorer-count" data-testid="performance-avg-cls">
          avg CLS {formatMetric(summary?.averageCls ?? null, 'score')}
        </span>
        <span className="cf-explorer-count" data-testid="performance-avg-inp">
          avg INP {formatMetric(summary?.averageInp ?? null, 'ms')}
        </span>
        <span className="cf-explorer-count" data-testid="performance-avg-ttfb">
          avg TTFB {formatMetric(summary?.averageTtfb ?? null, 'ms')}
        </span>
        <span className="cf-explorer-count" data-testid="performance-poor">{summary?.poorVitalPages ?? 0} poor</span>
        <span className="cf-explorer-count" data-testid="performance-needs-improvement">
          {summary?.needsImprovementVitalPages ?? 0} need improvement
        </span>
        <span className="cf-explorer-count" data-testid="performance-budget-pass">
          budget pass {(summary?.budgetPassRate ?? 0).toFixed(2)}
        </span>
        <span className="cf-explorer-count" data-testid="performance-budget-exceedances">
          {summary?.budgetExceedanceCount ?? 0} budget exceedance{(summary?.budgetExceedanceCount ?? 0) === 1 ? '' : 's'}
        </span>
        <span className="cf-explorer-count" data-testid="performance-unused-code">
          unused code {formatMetric(summary?.averageUnusedCodePercent ?? null, 'percent')}
        </span>
        <span className="cf-explorer-count" data-testid="performance-dom-nodes">
          max DOM {summary?.maxDomNodes ?? '—'}
        </span>
        <span className="cf-explorer-count" data-testid="performance-min-font">
          min font {formatMetric(summary?.smallestFontPx ?? null, 'px')}
        </span>
        {loading ? <span className="cf-explorer-count" data-testid="performance-loading">Loading…</span> : null}
        {error ? (
          <span className="cf-explorer-error" data-testid="performance-error">{error}</span>
        ) : null}
      </div>

      {!loading && !error && rows.length === 0 ? (
        <div className="cf-explorer-empty" data-testid="performance-empty">
          No rendered performance measurements in this audit — run a rendered audit (or enable the Performance category) to collect lab Core Web Vitals.
        </div>
      ) : null}

      <DataGrid
        engine={engine}
        label="Performance vitals"
        onActivateRow={(row) => onOpenUrl?.(row.urlId)}
        height={height}
      />

      <div className="cf-explorer-filters" data-testid="performance-budget-header">
        <span className="cf-explorer-count">Performance budgets ({budgets.length})</span>
        <span className="cf-explorer-count">exceedances only — a page with no row is within every configured budget</span>
      </div>
      {budgets.length === 0 ? (
        <div className="cf-explorer-empty" data-testid="performance-budgets-empty">
          No performance budget exceedances in this audit.
        </div>
      ) : (
        <DataGrid engine={budgetEngine} label="Performance budget exceedances" height={Math.min(240, Math.max(120, budgets.length * 36 + 80))} />
      )}
    </div>
  );
}
