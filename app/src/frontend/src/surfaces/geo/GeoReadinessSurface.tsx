/**
 * GEO Readiness specialist surface (WP-12-11, UI-16 "AI search readiness";
 * FS-CRAWL-002 §13.2/§13.6; CAP-J-X01/X02).
 *
 * Two real projections over the locked read routes:
 *  - llms.txt / llms-full.txt status cards per host with structural evidence
 *    and issue drill-down;
 *  - the advisory AI-bot governance matrix (agent × scope verdicts) with
 *    explicit conflict badges and first-class `unreachable` evidence.
 * Coverage charts come from the pure chart transforms. The matrix is
 * virtualized through the accepted grid (≤50 DOM rows). Advisory only: the
 * surface never writes robots.txt and never triggers a crawl change.
 *
 * @module surfaces/geo/GeoReadinessSurface
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import { Badge, Group, Paper, Stack, Text, TextInput, Title } from '@mantine/core';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { ChartRendererFactory } from '../../charts/chartPorts';
import { GRID_PAGE_SIZE, type GridDataSource, type GridFetchResult } from '../../grid/types';
import type { QueryFieldDef } from '../../grid/queryBuilder';
import { useGridEngine } from '../../grid/useGridEngine';
import { DataGrid } from '../../grid/DataGrid';
import { makeColumn } from '../explorers/columnUtils';
import { Badge as StatusBadge, BoolCell, TextCell, TimestampCell, TriStateCell } from '../explorers/cells';
import { GeoCoveragePanel } from '../dashboards/IntelligenceDashboards';
import { loadGeoReadiness } from './geoData';
import {
  geoSummary,
  governanceMatrix,
  llmsHostCards,
  unreachableEvidence,
  verdictLabel,
  type GovernanceMatrixView,
  type LlmsHostCard
} from './geoModel';
import '../explorers/explorers.css';

/** Props for the GEO readiness surface. */
export interface GeoReadinessSurfaceProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Renderer port for charts (tests inject a mock; default = real canvas). */
  readonly chartFactory?: ChartRendererFactory;
  readonly height?: number;
}

/** Stable empty query-field list (grid cache identity). */
const NO_QUERY_FIELDS: readonly QueryFieldDef[] = [];

/** Tone of the llms.txt status badge. */
function llmsTone(card: LlmsHostCard): 'success' | 'warning' | 'danger' {
  if (card.status === 'valid') return 'success';
  return card.status === 'missing' ? 'warning' : 'danger';
}

/** One host card with its issue drill-down. */
function HostCard({ card }: { card: LlmsHostCard }) {
  return (
    <Paper withBorder p="sm" data-testid={`geo-host-${card.host}`} data-status={card.status}>
      <Group justify="space-between" gap="xs" wrap="nowrap">
        <Stack gap={0} style={{ minWidth: 0 }}>
          <Text size="sm" fw={600} ff="monospace" truncate>{card.host}</Text>
          <Text size="xs" c="dimmed" ff="monospace" truncate>{card.url}</Text>
        </Stack>
        <StatusBadge tone={llmsTone(card)}>{card.status}</StatusBadge>
      </Group>
      {card.issues.length > 0 ? (
        <details data-testid={`geo-host-issues-${card.host}`}>
          <summary style={{ fontSize: 12, color: 'var(--cf-text-muted, #8892a8)', cursor: 'pointer' }}>
            {card.issues.length} issue{card.issues.length === 1 ? '' : 's'}
          </summary>
          <ul style={{ margin: '6px 0 0', paddingLeft: 18 }}>
            {card.issues.map((issue) => (
              <li key={issue}><Text size="xs" ff="monospace">{issue}</Text></li>
            ))}
          </ul>
        </details>
      ) : (
        <Text size="xs" c="dimmed">No structural issues.</Text>
      )}
      <Text size="xs" c="dimmed">checked {card.checkedAt}</Text>
    </Paper>
  );
}

/** Columns over the normalized governance matrix row. */
function governanceColumns() {
  return [
    makeColumn<GovernanceMatrixView, string>('agent', 'AI agent', (row) => row.agent, {
      size: 180,
      cell: (value) => <StatusBadge tone="ember">{value}</StatusBadge>
    }),
    makeColumn<GovernanceMatrixView, string | null>('host', 'Host', (row) => row.host, {
      size: 220,
      cell: (value) => <TextCell value={value} mono />
    }),
    makeColumn<GovernanceMatrixView, string>('effective', 'Effective access', (row) => row.effective, {
      size: 140,
      cell: (value) => <BoolCell value={value === 'allowed'} trueLabel="allowed" falseLabel="blocked" />
    }),
    makeColumn<GovernanceMatrixView, boolean | null>('robots', 'robots.txt', (row) => row.robots, {
      size: 110,
      cell: (value) => <TriStateCell value={value} />
    }),
    makeColumn<GovernanceMatrixView, boolean | null>('llms', 'llms.txt', (row) => row.llms, {
      size: 110,
      cell: (value) => <TriStateCell value={value} />
    }),
    makeColumn<GovernanceMatrixView, string>('verdict', 'Verdict', (row) => row.verdict, {
      size: 130,
      cell: (value, row) => (
        <span className="cf-cell-badges" data-testid={`geo-verdict-${row.key}`}>
          <StatusBadge tone={value === 'allow' ? 'success' : value === 'deny' ? 'danger' : value === 'unreachable' ? 'warning' : 'neutral'}>
            {verdictLabel(row.verdict)}
          </StatusBadge>
          {row.unreachable ? (
            <Text size="xs" c="dimmed" ff="monospace" data-testid={`geo-unreachable-${row.key}`}>{unreachableEvidence(row)}</Text>
          ) : null}
        </span>
      )
    }),
    makeColumn<GovernanceMatrixView, string | null>('conflict', 'Conflict', (row) => row.conflict, {
      size: 220,
      cell: (value, row) => (
        value ? (
          <Badge color="yellow" variant="light" data-testid={`geo-conflict-${row.key}`} title={value}>conflict</Badge>
        ) : (
          <Text size="xs" c="dimmed">—</Text>
        )
      )
    }),
    makeColumn<GovernanceMatrixView, string | null>('observedAt', 'Observed', (row) => row.observedAt, {
      size: 150,
      cell: (value) => <TimestampCell value={value} />
    }),
    makeColumn<GovernanceMatrixView, string | null>('notes', 'Notes', (row) => row.notes, {
      size: 280,
      cell: (value) => <TextCell value={value} />
    })
  ];
}

/** The UI-16 AI search readiness surface. */
export function GeoReadinessSurface({ api, auditId, chartFactory, height = 420 }: GeoReadinessSurfaceProps) {
  const [llms, setLlms] = useState<readonly LlmsHostCard[]>([]);
  const [matrix, setMatrix] = useState<readonly GovernanceMatrixView[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [filter, setFilter] = useState('');

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void (async () => {
      const loaded = await loadGeoReadiness(api, auditId, controller.signal);
      if (controller.signal.aborted) return;
      setLlms(llmsHostCards(loaded.llms));
      setMatrix(governanceMatrix(loaded.governance));
      setError(loaded.error);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, auditId]);

  const filtered = useMemo(() => {
    const needle = filter.trim().toLowerCase();
    if (!needle) return matrix;
    return matrix.filter(
      (row) => row.agent.toLowerCase().includes(needle) || (row.host ?? '').toLowerCase().includes(needle)
    );
  }, [matrix, filter]);

  const summary = useMemo(
    () => geoSummary(llms, matrix.map((row) => ({
      botName: row.agent,
      host: row.host,
      allowed: row.effective === 'allowed',
      robotsTxtAllowed: row.robots,
      llmsTxtAllowed: row.llms,
      notes: row.notes,
      verdict: row.verdict,
      statusCode: row.statusCode,
      error: row.error,
      observedAt: row.observedAt
    }))),
    [llms, matrix]
  );

  const columns = useMemo(() => governanceColumns(), []);
  const rowsRef = useRef<readonly GovernanceMatrixView[]>([]);
  rowsRef.current = filtered;
  const source = useMemo<GridDataSource<GovernanceMatrixView>>(
    () => ({
      sourceKey: 'geo-governance',
      async fetchPage(query): Promise<GridFetchResult<GovernanceMatrixView>> {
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
  const engine = useGridEngine<GovernanceMatrixView>({
    source,
    columns,
    rowKey: (row) => row.key,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'geo-governance',
    initialSort: [{ field: 'agent', order: 'asc' }]
  });
  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [filtered, refresh]);

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="geo-offline">
        Backend disconnected — GEO readiness is unavailable offline.
      </div>
    );
  }

  const hasData = llms.length > 0 || matrix.length > 0;

  return (
    <Stack gap="md" data-testid="geo-readiness">
      <div>
        <Title order={4}>AI search readiness (GEO)</Title>
        <Text size="sm" c="dimmed">
          llms.txt discovery/validation and the advisory AI-bot governance matrix. The matrix is a report, never a gate:
          it never alters robots.txt or crawl behavior.
        </Text>
      </div>

      <Group gap="md" wrap="wrap">
        <span className="cf-explorer-count" data-testid="geo-hosts">{summary.hosts} host{summary.hosts === 1 ? '' : 's'}</span>
        <span className="cf-explorer-count" data-testid="geo-valid">{summary.validHosts} valid llms.txt</span>
        <span className="cf-explorer-count" data-testid="geo-invalid">{summary.invalidHosts} invalid</span>
        <span className="cf-explorer-count" data-testid="geo-missing">{summary.missingHosts} missing</span>
        <span className="cf-explorer-count" data-testid="geo-agents">{summary.agents} agents</span>
        <span className="cf-explorer-count" data-testid="geo-allowed">{summary.allowed} allow verdicts</span>
        <span className="cf-explorer-count" data-testid="geo-blocked">{summary.blocked} deny verdicts</span>
        <span className="cf-explorer-count" data-testid="geo-unspecified">{summary.unspecified} unspecified</span>
        <span className="cf-explorer-count" data-testid="geo-unreachable-count">{summary.unreachable} unreachable</span>
        <span className="cf-explorer-count" data-testid="geo-conflicts">{summary.conflicts} conflict{summary.conflicts === 1 ? '' : 's'}</span>
        {loading ? <span className="cf-explorer-count" data-testid="geo-loading">Loading…</span> : null}
        {error ? <span className="cf-explorer-error" data-testid="geo-error">{error}</span> : null}
      </Group>

      {!loading && !error && !hasData ? (
        <div className="cf-explorer-empty" data-testid="geo-empty">
          No GEO data in this audit yet — llms.txt discovery and the governance matrix run during the audit pipeline.
        </div>
      ) : null}

      {hasData ? (
        <GeoCoveragePanel
          llms={llms.map((card) => ({
            host: card.host,
            url: card.url,
            present: card.present,
            valid: card.valid,
            issues: card.issues,
            checkedAt: card.checkedAt
          }))}
          governance={matrix.map((row) => ({
            botName: row.agent,
            host: row.host,
            allowed: row.effective === 'allowed',
            robotsTxtAllowed: row.robots,
            llmsTxtAllowed: row.llms,
            notes: row.notes,
            verdict: row.verdict,
            statusCode: row.statusCode,
            error: row.error,
            observedAt: row.observedAt
          }))}
          factory={chartFactory}
        />
      ) : null}

      {llms.length > 0 ? (
        <Stack gap="xs">
          <Text fw={600} size="sm">llms.txt / llms-full.txt per host</Text>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))', gap: 8 }}>
            {llms.map((card) => <HostCard key={card.host} card={card} />)}
          </div>
        </Stack>
      ) : null}

      {matrix.length > 0 ? (
        <Stack gap="xs">
          <Group justify="space-between" align="flex-end">
            <Text fw={600} size="sm">AI-bot governance matrix (advisory)</Text>
            <TextInput
              size="xs"
              placeholder="Filter agent or host"
              value={filter}
              onChange={(event) => setFilter(event.currentTarget.value)}
              data-testid="geo-filter"
              style={{ minWidth: 220 }}
            />
          </Group>
          <DataGrid engine={engine} label="AI-bot governance matrix" height={height} />
        </Stack>
      ) : null}
    </Stack>
  );
}
