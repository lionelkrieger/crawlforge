/**
 * Content & SEO specialist surface views (WP-12-08, UI-16; FS-CRAWL-001 §8.2,
 * FS-CRAWL-002 §8.3). Each view loads its locked read route(s), renders a
 * virtualized grid (≤50 DOM rows through the accepted grid engine), summary
 * chips, and row activation that drills down to URL detail when the row is
 * URL-bound (otherwise an inline detail drawer).
 *
 * Nine surfaces: N-grams, Semantic linking, Structured data, Technology,
 * Scores, Suppressed findings, Link equity, List mode/redirect matrix, WAF.
 * A shared segment picker (hub) filters URL-bound rows by path segment.
 *
 * @module surfaces/specialist/content/contentViews
 */

import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import type { RowData } from '@tanstack/react-table';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import type { GridColumnDef } from '../../../grid/types';
import { GRID_PAGE_SIZE, type GridDataSource, type GridFetchResult } from '../../../grid/types';
import type { QueryFieldDef } from '../../../grid/queryBuilder';
import { useGridEngine } from '../../../grid/useGridEngine';
import { DataGrid } from '../../../grid/DataGrid';
import { makeColumn } from '../../explorers/columnUtils';
import { Badge, NumberCell, PercentCell, TextCell, TimestampCell, UrlCell, severityTone } from '../../explorers/cells';
import type { SuppressionState } from '../../../contracts/api/projects';
import {
  loadEquitySurface,
  loadMatrixSurface,
  loadNgramSurface,
  loadScoresSurface,
  loadSemanticSurface,
  loadStructuredDataSurface,
  loadTechnologySurface,
  loadWafSurface
} from './contentData';
import {
  MATRIX_TIERS,
  cannibalizationRows,
  equityRows,
  formatBlockRate,
  matrixGroups,
  ngramRows,
  ngramZoneCounts,
  scoreRows,
  semanticBandCounts,
  semanticOpportunityRows,
  structuredDataByTemplate,
  structuredDataRows,
  technologyCategoryCounts,
  technologyRows,
  wafChallengeCounts,
  wafProviderCounts
} from './contentModel';

/** Shared props for every specialist content view. */
export interface ContentViewProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Selected URL path segment (client-side scope); null = all. */
  readonly segment: string | null;
  /** Optional project reference for suppression management. */
  readonly projectId?: string | null;
  /** Drill-down handoff to the URL detail view. */
  readonly onOpenUrl?: (urlId: string) => void;
}

/** Stable empty query-field list (grid cache identity). */
const NO_QUERY_FIELDS: readonly QueryFieldDef[] = [];

/** Loader state for one surface. */
interface SurfaceState<T> {
  readonly data: T | null;
  readonly loading: boolean;
  readonly error: string | null;
}

/**
 * Runs an abortable loader on mount/dependency change with a manual reload
 * counter. The loader must return an object carrying an `error` member.
 */
function useSurface<T extends { readonly error: string | null }>(
  load: (signal: AbortSignal) => Promise<T>,
  deps: readonly unknown[]
): SurfaceState<T> & { reload: () => void } {
  const [data, setData] = useState<T | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const loadRef = useRef(load);
  loadRef.current = load;

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void (async () => {
      const loaded = await loadRef.current(controller.signal);
      if (controller.signal.aborted) return;
      setData(loaded);
      setError(loaded.error);
      setLoading(false);
    })();
    return () => controller.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, reloadKey]);

  return { data, loading, error, reload: () => setReloadKey((key) => key + 1) };
}

/** Generic virtualized table over an in-memory bounded row set. */
function VirtualTable<TRow extends RowData>({
  id,
  rows,
  columns,
  rowKey,
  onActivate,
  height = 320
}: {
  readonly id: string;
  readonly rows: readonly TRow[];
  readonly columns: readonly GridColumnDef<TRow>[];
  readonly rowKey: (row: TRow) => string;
  readonly onActivate?: (row: TRow) => void;
  readonly height?: number;
}) {
  const rowsRef = useRef<readonly TRow[]>(rows);
  rowsRef.current = rows;
  const source = useMemo<GridDataSource<TRow>>(
    () => ({
      sourceKey: id,
      async fetchPage(query): Promise<GridFetchResult<TRow>> {
        const all = rowsRef.current;
        const offset = query.offset ?? 0;
        const limit = query.limit ?? GRID_PAGE_SIZE;
        return {
          ok: true,
          page: { offset, limit, total: all.length, rows: all.slice(offset, offset + limit), fetchedAt: Date.now() }
        };
      }
    }),
    [id]
  );
  const engine = useGridEngine<TRow>({
    source,
    columns,
    rowKey,
    queryFields: NO_QUERY_FIELDS,
    explorerId: id,
    ...(onActivate ? { onActivateRow: onActivate } : {})
  });
  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);
  return <DataGrid engine={engine} label={id} height={height} {...(onActivate ? { onActivateRow: onActivate } : {})} />;
}

/** Summary strip of label/value chips. */
function Chips({ id, chips }: { readonly id: string; readonly chips: readonly { label: string; value: ReactNode }[] }) {
  if (chips.length === 0) return null;
  return (
    <div className="cf-explorer-summary" data-testid={`${id}-summary`}>
      {chips.map((chip, index) => (
        <span key={`${chip.label}-${index}`} className="cf-summary-chip cf-summary-neutral">
          <span className="cf-summary-label">{chip.label}</span>
          <span className="cf-summary-value">{chip.value}</span>
        </span>
      ))}
    </div>
  );
}

/** Compact bounded list (evidence rails that are not primary grids). */
function MiniList({ id, items }: { readonly id: string; readonly items: readonly { key: string; text: string }[] }) {
  if (items.length === 0) return null;
  return (
    <ul data-testid={id} style={{ listStyle: 'none', margin: 0, padding: 0, fontSize: 12, color: '#c9d1e0' }}>
      {items.map((item) => (
        <li key={item.key} style={{ padding: '2px 0' }}>{item.text}</li>
      ))}
    </ul>
  );
}

/** Error / loading / empty status line shared by the views. */
function SurfaceStatus({ id, loading, error, empty }: { readonly id: string; readonly loading: boolean; readonly error: string | null; readonly empty: boolean }) {
  return (
    <>
      {loading ? <span className="cf-explorer-count" data-testid={`${id}-loading`}>Loading…</span> : null}
      {error ? <span className="cf-explorer-error" data-testid={`${id}-error`}>{error}</span> : null}
      {!loading && !error && empty ? <span className="cf-explorer-hint" data-testid={`${id}-empty`}>No rows for this view.</span> : null}
    </>
  );
}

// ── N-grams ───────────────────────────────────────────────────────────────

/** N-gram frequencies (4-zone), cannibalization clusters and topical gaps. */
export function NgramContentSurface({ api, auditId, onOpenUrl }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadNgramSurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const rows = useMemo(() => (data ? ngramRows(data.rows) : []), [data]);
  const zones = useMemo(() => (data ? ngramZoneCounts(data.rows) : {}), [data]);
  const cannibalization = useMemo(() => (data ? cannibalizationRows(data.cannibalization) : []), [data]);
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string>('ngram', 'N-gram', (row) => row.ngram, { size: 220, cell: (value) => <TextCell value={value} /> }),
      makeColumn<typeof rows[number], string>('zone', 'Zone', (row) => row.zone, { size: 110 }),
      makeColumn<typeof rows[number], number>('count', 'Count', (row) => row.count, { size: 90, meta: { numeric: true }, cell: (value) => <NumberCell value={value} /> }),
      makeColumn<typeof rows[number], number | null>('density', 'Density', (row) => row.density, {
        size: 110,
        cell: (value) => (value === null ? <TextCell value={null} /> : <PercentCell value={value} />)
      })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-ngrams">
      <Chips id="content-ngrams" chips={Object.entries(zones).sort().map(([zone, count]) => ({ label: zone, value: count }))} />
      <SurfaceStatus id="content-ngrams" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable
        id="ngram-frequencies"
        rows={rows}
        columns={columns}
        rowKey={(row) => row.key}
        onActivate={(row) => row.urlId && onOpenUrl?.(row.urlId)}
      />
      <MiniList
        id="content-ngrams-cannibalization"
        items={cannibalization.slice(0, 20).map((row) => ({
          key: row.key,
          text: `${row.ngram} · ${row.canonicalUrl} · ${row.occurrences} occurrences`
        }))}
      />
      <MiniList
        id="content-ngrams-gaps"
        items={(data?.gaps ?? []).slice(0, 20).map((gap) => ({
          key: gap.ngram,
          text: `${gap.ngram} · observed ${gap.observedCount} / expected ${gap.expectedCount} · gap ${gap.gapScore.toFixed(2)}`
        }))}
      />
    </div>
  );
}

// ── Semantic linking ─────────────────────────────────────────────────────

/** Semantic link opportunities with similarity bands plus clusters. */
export function SemanticContentSurface({ api, auditId, segment, onOpenUrl }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadSemanticSurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const rows = useMemo(() => {
    const mapped = data ? semanticOpportunityRows(data.rows) : [];
    if (!segment) return mapped;
    return mapped.filter((row) => row.sourceCanonicalUrl.includes(`/${segment}/`) || row.sourceCanonicalUrl.includes(`/${segment}`));
  }, [data, segment]);
  const bands = useMemo(() => semanticBandCounts(rows), [rows]);
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string>('sourceCanonicalUrl', 'Source', (row) => row.sourceCanonicalUrl, { size: 300, cell: (value) => <UrlCell url={value} /> }),
      makeColumn<typeof rows[number], string>('targetCanonicalUrl', 'Target', (row) => row.targetCanonicalUrl, { size: 300, cell: (value) => <UrlCell url={value} /> }),
      makeColumn<typeof rows[number], number>('similarity', 'Similarity', (row) => row.similarity, { size: 110, meta: { numeric: true }, cell: (value) => <PercentCell value={value} tone="info" /> }),
      makeColumn<typeof rows[number], string>('band', 'Band', (row) => row.band, { size: 90, cell: (value) => <Badge tone={value === 'high' ? 'success' : value === 'medium' ? 'info' : 'neutral'}>{value}</Badge> }),
      makeColumn<typeof rows[number], string | null | undefined>('anchorSuggestion', 'Anchor', (row) => row.anchorSuggestion, { size: 220, cell: (value) => <TextCell value={value} /> })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-semantic">
      <Chips id="content-semantic" chips={[
        { label: 'high ≥ 0.8', value: bands.high },
        { label: 'medium ≥ 0.6', value: bands.medium },
        { label: 'low', value: bands.low },
        { label: 'clusters', value: data?.clusters.length ?? 0 }
      ]} />
      <SurfaceStatus id="content-semantic" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable
        id="semantic-opportunities"
        rows={rows}
        columns={columns}
        rowKey={(row) => row.key}
        onActivate={(row) => onOpenUrl?.(row.sourceUrlId)}
      />
      <MiniList
        id="content-semantic-clusters"
        items={(data?.clusters ?? []).slice(0, 20).map((cluster) => ({
          key: cluster.clusterId,
          text: `${cluster.label ?? cluster.clusterId} · ${cluster.members.length} members`
        }))}
      />
    </div>
  );
}

// ── Structured data ─────────────────────────────────────────────────────

/** Structured-data findings joined to URLs, aggregated by template. */
export function StructuredDataContentSurface({ api, auditId, segment, onOpenUrl }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadStructuredDataSurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const all = useMemo(() => (data ? structuredDataRows(data.rows, data.urls) : []), [data]);
  const rows = useMemo(
    () => (segment ? all.filter((row) => (row.url ?? '').includes(`/${segment}`)) : all),
    [all, segment]
  );
  const templates = useMemo(() => structuredDataByTemplate(rows), [rows]);
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string | null>('url', 'URL', (row) => row.url, { size: 300, cell: (value) => <UrlCell url={value} /> }),
      makeColumn<typeof rows[number], string>('template', 'Template', (row) => row.template, { size: 200 }),
      makeColumn<typeof rows[number], string>('severity', 'Severity', (row) => row.severity, { size: 100, cell: (value) => <Badge tone={severityTone(value)}>{value}</Badge> }),
      makeColumn<typeof rows[number], string>('ruleKey', 'Rule', (row) => row.ruleKey, { size: 220 }),
      makeColumn<typeof rows[number], string>('message', 'Message', (row) => row.message, { size: 320, cell: (value) => <TextCell value={value} /> })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-structured-data">
      <Chips id="content-structured" chips={templates.slice(0, 8).map((template) => ({
        label: template.template,
        value: `${template.count} (${template.errors} err / ${template.warnings} warn)`
      }))} />
      <SurfaceStatus id="content-structured" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable
        id="structured-data-findings"
        rows={rows}
        columns={columns}
        rowKey={(row) => row.key}
        onActivate={(row) => row.urlId && onOpenUrl?.(row.urlId)}
      />
    </div>
  );
}

// ── Technology ──────────────────────────────────────────────────────────

/** Technology detections with confidence, grouped by category in the chips. */
export function TechnologyContentSurface({ api, auditId, onOpenUrl }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadTechnologySurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const rows = useMemo(() => (data ? technologyRows(data.rows) : []), [data]);
  const categories = useMemo(() => technologyCategoryCounts(rows), [rows]);
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string>('name', 'Technology', (row) => row.name, { size: 220 }),
      makeColumn<typeof rows[number], string>('category', 'Category', (row) => row.category, { size: 160 }),
      makeColumn<typeof rows[number], number>('confidence', 'Confidence', (row) => row.confidence, { size: 120, meta: { numeric: true }, cell: (value) => <PercentCell value={value} tone="info" /> }),
      makeColumn<typeof rows[number], string | null>('version', 'Version', (row) => row.version, { size: 100, cell: (value) => <TextCell value={value} mono /> }),
      makeColumn<typeof rows[number], string | null>('evidence', 'Evidence', (row) => row.evidence, { size: 320, cell: (value) => <TextCell value={value} /> })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-technology">
      <Chips id="content-technology" chips={Object.entries(categories).sort().map(([category, count]) => ({ label: category, value: count }))} />
      <SurfaceStatus id="content-technology" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable
        id="technology-detections"
        rows={rows}
        columns={columns}
        rowKey={(row) => `${row.category}:${row.name}:${row.urlId ?? 'site'}`}
        onActivate={(row) => row.urlId && onOpenUrl?.(row.urlId)}
      />
    </div>
  );
}

// ── Scores ──────────────────────────────────────────────────────────────

/** Category/overall scores with a real reload ("recompute") action. */
export function ScoresContentSurface({ api, auditId }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadScoresSurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error, reload } = useSurface(load, [load]);
  const rows = useMemo(() => scoreRows(data?.scores ?? null), [data]);

  return (
    <div data-testid="content-surface-scores">
      <button type="button" className="cf-explorer-view" onClick={reload} data-testid="content-scores-recompute">
        Recompute
      </button>
      {loading ? <span className="cf-explorer-count" data-testid="content-scores-loading">Loading…</span> : null}
      {error ? <span className="cf-explorer-error" data-testid="content-scores-error">{error}</span> : null}
      <div data-testid="content-scores-cards" style={{ display: 'flex', flexWrap: 'wrap', gap: 8, padding: '8px 0' }}>
        {rows.map((row) => (
          <div
            key={row.key}
            data-testid={`content-score-${row.key}`}
            className="cf-summary-chip cf-summary-neutral"
            style={{ display: 'grid', gap: 2, minWidth: 120 }}
          >
            <span className="cf-summary-label">{row.label}</span>
            <span className="cf-summary-value">{row.score.toFixed(1)}</span>
            {row.findingCount !== null ? <span className="cf-summary-label">{row.findingCount} findings</span> : null}
          </div>
        ))}
      </div>
    </div>
  );
}

// ── Suppressed findings ─────────────────────────────────────────────────

/** Suppression management: create a suppression and unsuppress session keys. */
export function SuppressedFindingsContentSurface({ api, projectId }: ContentViewProps) {
  const [ruleKey, setRuleKey] = useState('');
  const [urlPattern, setUrlPattern] = useState('');
  const [entries, setEntries] = useState<readonly SuppressionState[]>([]);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const suppress = async () => {
    if (!api || !projectId || !ruleKey.trim()) {
      setError('A project and a rule key are required to suppress a finding.');
      return;
    }
    setBusy('create');
    setError(null);
    try {
      const envelope = await api.request('suppressions.create', {
        params: { id: projectId },
        body: {
          ruleKey: ruleKey.trim(),
          ...(urlPattern.trim() ? { scope: { urlPattern: urlPattern.trim() } } : {})
        }
      });
      if (envelope.error) {
        setError(envelope.error.message);
      } else if (envelope.data) {
        setEntries((current) => [envelope.data!, ...current]);
        setRuleKey('');
        setUrlPattern('');
      }
    } catch {
      setError('Transport failure while creating the suppression.');
    } finally {
      setBusy(null);
    }
  };

  const unsuppress = async (entry: SuppressionState) => {
    if (!api || !projectId) return;
    setBusy(entry.key);
    setError(null);
    try {
      const envelope = await api.request('suppressions.delete', { params: { id: projectId, key: entry.key } });
      if (envelope.error) setError(envelope.error.message);
      else setEntries((current) => current.filter((candidate) => candidate.key !== entry.key));
    } catch {
      setError('Transport failure while removing the suppression.');
    } finally {
      setBusy(null);
    }
  };

  return (
    <div data-testid="content-surface-suppressed">
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'flex-end', padding: '8px 0' }}>
        <label style={{ display: 'grid', gap: 2, fontSize: 12 }}>
          Rule key
          <input
            value={ruleKey}
            onChange={(event) => setRuleKey(event.currentTarget.value)}
            placeholder="e.g. accessibility.image-alt"
            data-testid="content-suppress-rule"
            style={{ minWidth: 260 }}
          />
        </label>
        <label style={{ display: 'grid', gap: 2, fontSize: 12 }}>
          URL pattern (optional)
          <input
            value={urlPattern}
            onChange={(event) => setUrlPattern(event.currentTarget.value)}
            placeholder="/pages/*"
            data-testid="content-suppress-url"
            style={{ minWidth: 180 }}
          />
        </label>
        <button type="button" className="cf-explorer-view" disabled={busy !== null} onClick={() => void suppress()} data-testid="content-suppress-create">
          Suppress
        </button>
        {!projectId ? <span className="cf-explorer-count">Open a project to manage suppressions.</span> : null}
      </div>
      {error ? <span className="cf-explorer-error" data-testid="content-suppress-error">{error}</span> : null}
      {entries.length === 0 ? (
        <span className="cf-explorer-hint" data-testid="content-suppress-empty">
          No suppressions created in this session. Suppressed findings are reversible and excluded from reports.
        </span>
      ) : (
        <ul data-testid="content-suppress-list" style={{ listStyle: 'none', margin: 0, padding: 0, fontSize: 12 }}>
          {entries.map((entry) => (
            <li key={entry.key} style={{ display: 'flex', gap: 8, alignItems: 'center', padding: '2px 0' }}>
              <span style={{ fontFamily: 'monospace' }}>{entry.key}</span>
              <span>{entry.ruleKey ?? '(finding scope)'}</span>
              {entry.scope?.urlPattern ? <span>{entry.scope.urlPattern}</span> : null}
              <button
                type="button"
                className="cf-explorer-view"
                disabled={busy === entry.key}
                onClick={() => void unsuppress(entry)}
                data-testid={`content-unsuppress-${entry.key}`}
              >
                Unsuppress
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

// ── Link equity ────────────────────────────────────────────────────────

/** Zone-weighted link equity aggregated per target URL. */
export function EquityContentSurface({ api, auditId, segment, onOpenUrl }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadEquitySurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const all = useMemo(() => (data ? equityRows(data.rows, data.urls) : []), [data]);
  const rows = useMemo(
    () => (segment ? all.filter((row) => (row.url ?? '').includes(`/${segment}`)) : all),
    [all, segment]
  );
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string | null>('url', 'Target URL', (row) => row.url, { size: 340, cell: (value) => <UrlCell url={value} /> }),
      makeColumn<typeof rows[number], number>('weightedEquity', 'Weighted equity', (row) => row.weightedEquity, { size: 130, meta: { numeric: true }, cell: (value) => <NumberCell value={value} /> }),
      makeColumn<typeof rows[number], number>('linkCount', 'Inlinks', (row) => row.linkCount, { size: 100, meta: { numeric: true }, cell: (value) => <NumberCell value={value} /> }),
      makeColumn<typeof rows[number], string>('zoneMix', 'Zone mix', (row) =>
        Object.entries(row.zoneMix).sort(([a], [b]) => (a < b ? -1 : 1)).map(([zone, count]) => `${zone}:${count}`).join(' · '), { size: 260 })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-equity">
      <Chips id="content-equity" chips={[
        { label: 'targets', value: rows.length },
        { label: 'zone-weighted', value: 'yes' },
        ...(data?.truncated ? [{ label: 'note', value: 'bounded drain (first 10k links)' }] : [])
      ]} />
      <SurfaceStatus id="content-equity" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable
        id="link-equity"
        rows={rows}
        columns={columns}
        rowKey={(row) => row.key}
        onActivate={(row) => onOpenUrl?.(row.targetUrlId)}
      />
    </div>
  );
}

// ── List mode / redirect matrix ─────────────────────────────────────────

/** Redirect migration matrix results grouped by the five precedence tiers. */
export function MatrixContentSurface({ api, auditId, segment }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadMatrixSurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const all = data?.rows ?? [];
  const rows = useMemo(
    () => (segment ? all.filter((row) => row.sourceUrl.includes(`/${segment}`) || row.expectedTargetUrl.includes(`/${segment}`)) : all),
    [all, segment]
  );
  const groups = useMemo(() => matrixGroups(rows), [rows]);
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string>('sourceUrl', 'Source', (row) => row.sourceUrl, { size: 300, cell: (value) => <UrlCell url={value} /> }),
      makeColumn<typeof rows[number], string>('expectedTargetUrl', 'Expected target', (row) => row.expectedTargetUrl, { size: 300, cell: (value) => <UrlCell url={value} muted /> }),
      makeColumn<typeof rows[number], string>('verdict', 'Verdict', (row) => row.verdict, { size: 180, cell: (value) => <Badge tone={value.toLowerCase().includes('pass') ? 'success' : 'warning'}>{value}</Badge> }),
      makeColumn<typeof rows[number], number>('hops', 'Hops', (row) => row.hopChain.length, { size: 80, meta: { numeric: true }, cell: (value) => <NumberCell value={value} /> }),
      makeColumn<typeof rows[number], string | null>('canonicalUrl', 'Canonical', (row) => row.canonicalUrl, { size: 280, cell: (value) => <UrlCell url={value} muted /> })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-matrix">
      <Chips id="content-matrix" chips={groups.map((group) => ({ label: group.label, value: group.rows.length }))} />
      <SurfaceStatus id="content-matrix" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable id="redirect-matrix" rows={rows} columns={columns} rowKey={(row) => `${row.urlId}:${row.sourceUrl}`} height={280} />
      <div style={{ fontSize: 11, color: '#8892a8' }} data-testid="content-matrix-tiers">
        {MATRIX_TIERS.map((tier) => tier.label).join(' → ')}
      </div>
    </div>
  );
}

// ── WAF ────────────────────────────────────────────────────────────────

/** WAF detections with provider/class chips and the live block rate. */
export function WafContentSurface({ api, auditId, segment, onOpenUrl }: ContentViewProps) {
  const load = useCallback((signal: AbortSignal) => loadWafSurface(api, auditId, signal), [api, auditId]);
  const { data, loading, error } = useSurface(load, [load]);
  const all = data?.rows ?? [];
  const rows = useMemo(
    () => (segment ? all.filter((row) => row.canonicalUrl.includes(`/${segment}`)) : all),
    [all, segment]
  );
  const providers = useMemo(() => wafProviderCounts(data?.summary ?? null, rows), [data, rows]);
  const challenges = useMemo(() => wafChallengeCounts(data?.summary ?? null, rows), [data, rows]);
  const columns = useMemo(
    () => [
      makeColumn<typeof rows[number], string>('canonicalUrl', 'URL', (row) => row.canonicalUrl, { size: 320, cell: (value) => <UrlCell url={value} /> }),
      makeColumn<typeof rows[number], string>('provider', 'Provider', (row) => row.provider, { size: 140, cell: (value) => <Badge tone="ember">{value}</Badge> }),
      makeColumn<typeof rows[number], string>('challengeClass', 'Challenge class', (row) => row.challengeClass, { size: 160 }),
      makeColumn<typeof rows[number], number>('confidence', 'Confidence', (row) => row.confidence, { size: 110, meta: { numeric: true }, cell: (value) => <PercentCell value={value} tone="info" /> }),
      makeColumn<typeof rows[number], string>('detectedAt', 'Detected', (row) => row.detectedAt, { size: 160, cell: (value) => <TimestampCell value={value} /> })
    ],
    [rows]
  );

  return (
    <div data-testid="content-surface-waf">
      <Chips id="content-waf" chips={[
        { label: 'block rate', value: formatBlockRate(data?.summary ?? null) },
        { label: 'blocked', value: data?.summary?.totalBlocked ?? rows.length },
        ...Object.entries(providers).sort().map(([provider, count]) => ({ label: provider, value: count })),
        ...Object.entries(challenges).sort().map(([challenge, count]) => ({ label: challenge, value: count }))
      ]} />
      <SurfaceStatus id="content-waf" loading={loading} error={error} empty={rows.length === 0} />
      <VirtualTable
        id="waf-detections"
        rows={rows}
        columns={columns}
        rowKey={(row) => `${row.urlId}:${row.detectedAt}:${row.provider}`}
        onActivate={(row) => onOpenUrl?.(row.urlId)}
      />
    </div>
  );
}
