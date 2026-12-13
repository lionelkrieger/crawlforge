/**
 * Accessibility specialist surface (WP-12-02, UI-16; FS-CRAWL-001 §7.10 / §8.2
 * "Accessibility"; CAP-D1-100…110, CAP-D1-X01).
 *
 * Lists every accessibility violation with its element locator and remediation
 * guidance, aggregates by rule, distinguishes machine-detectable violations
 * from heuristic signals that need human assessment, and reports the §8.1 score
 * impact. Data is read through the LOCKED findings/URL query surface and the
 * accepted virtualized grid (≤50 DOM rows). Row activation drills into the URL
 * detail view via `onOpenUrl` (coordinator wiring).
 *
 * @module surfaces/specialist/accessibility/AccessibilitySurface
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import { GRID_PAGE_SIZE, type GridDataSource, type GridFetchResult } from '../../../grid/types';
import type { QueryFieldDef } from '../../../grid/queryBuilder';
import { useGridEngine } from '../../../grid/useGridEngine';
import { DataGrid } from '../../../grid/DataGrid';
import { makeColumn } from '../../explorers/columnUtils';
import { Badge, NumberCell, UrlCell, severityTone } from '../../explorers/cells';
import { loadAccessibility, type AccessibilityResult } from './accessibilityData';
import type { AccessibilityRuleAggregate, AccessibilityViolationRow } from './accessibilityModel';
import { accessibilityFamilyLabel } from './accessibilityKeys';
import '../../explorers/explorers.css';

/** Props for the accessibility specialist surface. */
export interface AccessibilitySurfaceProps {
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

/** Stable empty row array: a fresh `[]` each render would re-sign the grid cache forever. */
const EMPTY_ROWS: readonly AccessibilityViolationRow[] = [];

/** Assessment cell: machine-decidable vs human-assessment, plus render notices. */
function AssessmentCell({ row }: { row: AccessibilityViolationRow }) {
  return (
    <span className="cf-cell-badges">
      {row.requiresRendering ? <Badge tone="neutral">needs rendering</Badge> : null}
      {row.machineDetectable ? (
        <Badge tone="success" title={row.ruleLabel}>machine</Badge>
      ) : (
        <Badge tone="warning" title={row.humanAssessment ?? undefined}>human review</Badge>
      )}
    </span>
  );
}

/** Columns over the aggregated violation row. */
function accessibilityColumns() {
  return [
    makeColumn<AccessibilityViolationRow, string>('severity', 'Severity', (row) => row.severity, {
      size: 110,
      cell: (value) => <Badge tone={severityTone(value)}>{value}</Badge>
    }),
    makeColumn<AccessibilityViolationRow, string>('ruleLabel', 'Rule', (row) => row.ruleLabel, {
      size: 190,
      cell: (value, row) => (
        <span className="cf-cell-text" title={row.ruleKey} data-rule-key={row.ruleKey}>
          {value}
        </span>
      )
    }),
    makeColumn<AccessibilityViolationRow, string>('familyLabel', 'Family', (row) => row.familyLabel, {
      size: 110,
      cell: (value) => <Badge tone="neutral">{value}</Badge>
    }),
    makeColumn<AccessibilityViolationRow, string>('url', 'URL', (row) => row.url, {
      size: 300,
      cell: (value, row) => (
        <span data-testid={`accessibility-url-${row.id}`}>
          <UrlCell url={value} />
        </span>
      )
    }),
    makeColumn<AccessibilityViolationRow, string>('locator', 'Locator', (row) => row.locator ?? '', {
      size: 260,
      cell: (value, row) => (
        <span className="cf-cell-text cf-mono" title={row.xPath ?? undefined} data-testid={`accessibility-locator-${row.id}`}>
          {value || '—'}
        </span>
      )
    }),
    makeColumn<AccessibilityViolationRow, string>('message', 'Observation', (row) => row.message, {
      size: 320,
      cell: (value) => <span className="cf-cell-text" data-testid="accessibility-message">{value}</span>
    }),
    makeColumn<AccessibilityViolationRow, string>('remediation', 'Remediation', (row) => row.remediation ?? '', {
      size: 320,
      cell: (value, row) => (
        <span className="cf-cell-text" data-testid={`accessibility-remediation-${row.id}`}>
          {value || '—'}
        </span>
      )
    }),
    makeColumn<AccessibilityViolationRow, string>('assessment', 'Assessment', (row) => (row.machineDetectable ? 'machine' : 'human'), {
      size: 150,
      cell: (_value, row) => <AssessmentCell row={row} />
    }),
    makeColumn<AccessibilityViolationRow, number>('deduction', 'Score impact', (row) => row.deduction, {
      size: 100,
      meta: { numeric: true },
      cell: (value) => <NumberCell value={value} />
    })
  ];
}

/** One aggregated rule chip in the by-rule strip. */
function RuleAggregateChip({ aggregate }: { aggregate: AccessibilityRuleAggregate }) {
  return (
    <span
      className="cf-cell-badges"
      data-testid={`accessibility-rule-${aggregate.ruleKey}`}
      data-count={aggregate.count}
      title={aggregate.remediation ?? aggregate.label}
    >
      <Badge tone={severityTone(aggregate.severity)}>{aggregate.count}</Badge>
      <span className="cf-cell-text">{aggregate.label}</span>
      <span className="cf-explorer-count">{accessibilityFamilyLabel(aggregate.family)}</span>
    </span>
  );
}

/** The UI-16 accessibility specialist surface. */
export function AccessibilitySurface({ api, auditId, onOpenUrl, height = 480 }: AccessibilitySurfaceProps) {
  const [result, setResult] = useState<AccessibilityResult | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    (async () => {
      const loaded = await loadAccessibility(api, auditId, controller.signal);
      if (controller.signal.aborted) return;
      setResult(loaded);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, auditId]);

  const rows = result?.rows ?? EMPTY_ROWS;
  const summary = result?.summary ?? null;
  const error = result?.error ?? null;
  const columns = useMemo(() => accessibilityColumns(), []);

  // Stable ref-backed source: the grid page cache is constructed ONCE against
  // this object; rows are read through the ref so the cache never rebinds.
  const rowsRef = useRef<readonly AccessibilityViolationRow[]>([]);
  rowsRef.current = rows;
  const source = useMemo<GridDataSource<AccessibilityViolationRow>>(
    () => ({
      sourceKey: 'accessibility',
      async fetchPage(query): Promise<GridFetchResult<AccessibilityViolationRow>> {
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
  const engine = useGridEngine<AccessibilityViolationRow>({
    source,
    columns,
    rowKey: (row) => row.id,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'accessibility',
    initialSort: [{ field: 'severity', order: 'asc' }],
    onActivateRow: (row) => row.urlId && onOpenUrl?.(row.urlId)
  });

  // Rows arrive asynchronously after mount; invalidate the cache so the loaded
  // rows are fetched through the stable source.
  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="accessibility-offline">
        Backend disconnected — accessibility is unavailable offline.
      </div>
    );
  }

  return (
    <div className="cf-explorer" data-testid="accessibility">
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count" data-testid="accessibility-total">
          {summary?.total ?? 0} violation{(summary?.total ?? 0) === 1 ? '' : 's'}
        </span>
        <span className="cf-explorer-count" data-testid="accessibility-errors">{summary?.errorCount ?? 0} errors</span>
        <span className="cf-explorer-count" data-testid="accessibility-warnings">{summary?.warningCount ?? 0} warnings</span>
        <span className="cf-explorer-count" data-testid="accessibility-notices">{summary?.noticeCount ?? 0} notices</span>
        <span className="cf-explorer-count" data-testid="accessibility-machine">
          {summary?.machineDetectableCount ?? 0} machine-decidable
        </span>
        <span className="cf-explorer-count" data-testid="accessibility-human">
          {summary?.humanAssessmentCount ?? 0} need human assessment
        </span>
        <span className="cf-explorer-count" data-testid="accessibility-render-dependent">
          {summary?.renderDependentCount ?? 0} need rendering
        </span>
        <span className="cf-explorer-count" data-testid="accessibility-score-impact">
          score impact {summary?.deductionPoints ?? 0}
        </span>
        {summary?.ruleSetVersion ? (
          <span className="cf-explorer-count" data-testid="accessibility-ruleset-version">
            rule set {summary.ruleSetVersion}
          </span>
        ) : null}
        {loading ? <span className="cf-explorer-count" data-testid="accessibility-loading">Loading…</span> : null}
        {error ? (
          <span className="cf-explorer-error" data-testid="accessibility-error">{error}</span>
        ) : null}
      </div>

      {summary && summary.byRule.length > 0 ? (
        <div className="cf-explorer-filters" data-testid="accessibility-by-rule">
          {summary.byRule.map((aggregate) => (
            <RuleAggregateChip key={aggregate.ruleKey} aggregate={aggregate} />
          ))}
        </div>
      ) : null}

      {!loading && !error && rows.length === 0 ? (
        <div className="cf-explorer-empty" data-testid="accessibility-empty">
          No accessibility violations in this audit — every bundled WCAG 2.2 AA automatable check passed on the analysed pages.
        </div>
      ) : null}

      <DataGrid
        engine={engine}
        label="Accessibility violations"
        onActivateRow={(row) => row.urlId && onOpenUrl?.(row.urlId)}
        height={height}
      />
    </div>
  );
}
