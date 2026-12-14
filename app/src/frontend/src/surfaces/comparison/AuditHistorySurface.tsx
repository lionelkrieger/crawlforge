/**
 * Audit-history surface (WP-12-09, UI-07; FS-CRAWL-001 §8.2 "Scores" cross-audit
 * trend and §9.5 retention). Lists every stored audit of a project with its
 * lifecycle state, counters, stored score snapshot and retention slot, plus the
 * cross-audit score trend rendered through the accepted `ScoreTrendSurface`.
 *
 * All data comes from the locked `audits.list` / `audits.scores` routes via
 * `comparisonData`; the trend is exactly the persisted scores, so the surface
 * is fully offline. The per-project retention POLICY editor is owned by the
 * schedules/retention workpiece (WP-12-10); this surface reports the stored
 * state against the §9.5 default (last 10 audits). Presentational only: plain
 * markup + shared cells (no Mantine dependency).
 *
 * @module surfaces/comparison/AuditHistorySurface
 */

import { useEffect, useMemo, useState } from 'react';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { ChartRendererFactory } from '../../charts/chartPorts';
import { ScoreTrendSurface } from '../dashboards/ScoreTrendSurface';
import { Badge } from '../explorers/cells';
import { loadAuditHistory, type AuditHistoryState } from './comparisonData';

/** Props for the audit-history surface. */
export interface AuditHistorySurfaceProps {
  readonly api: LoopbackApiClient | null;
  readonly projectId: string | null;
  /** Drill-down handoff: the shell opens the audit report. */
  readonly onOpenAudit?: (auditId: string) => void;
  readonly factory?: ChartRendererFactory;
}

/** The UI-07 audit-history surface. */
export function AuditHistorySurface({ api, projectId, onOpenAudit, factory }: AuditHistorySurfaceProps) {
  const [state, setState] = useState<AuditHistoryState>({
    entries: [],
    scoreTrend: [],
    retention: { storedCount: 0, defaultKeepLast: 10, oldestStartedAt: null, newestStartedAt: null },
    error: null
  });
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    if (!api || !projectId) {
      setState((current) => ({ ...current, entries: [], scoreTrend: [], error: null }));
      return;
    }
    setLoading(true);
    (async () => {
      const result = await loadAuditHistory(api, projectId, controller.signal);
      if (controller.signal.aborted) return;
      setState(result);
      setLoading(false);
    })();
    return () => controller.abort();
  }, [api, projectId]);

  const latestScores = useMemo(() => {
    const newest = state.entries.find((entry) => entry.overallScore !== null);
    return newest ? { overall: newest.overallScore as number, categories: newest.categories } : null;
  }, [state.entries]);

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="audit-history-offline">
        Backend disconnected — audit history is unavailable offline.
      </div>
    );
  }

  return (
    <div className="cf-explorer" data-testid="audit-history">
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count" data-testid="audit-history-count">
          {state.retention.storedCount} stored audit{state.retention.storedCount === 1 ? '' : 's'}
        </span>
        <span className="cf-explorer-count" data-testid="audit-history-retention">
          Retention: default keeps the last {state.retention.defaultKeepLast} audits with full stored documents
        </span>
        {loading ? <span className="cf-explorer-count" data-testid="audit-history-loading">Loading…</span> : null}
        {state.error ? (
          <span className="cf-explorer-error" data-testid="audit-history-error">
            {state.error}
          </span>
        ) : null}
      </div>

      {state.entries.length === 0 && !loading ? (
        <div className="cf-explorer-empty" data-testid="audit-history-empty">
          No stored audits for this project yet.
        </div>
      ) : null}

      {state.entries.length > 0 ? (
        <div style={{ display: 'grid', gap: 12, marginTop: 12 }}>
          <ScoreTrendSurface trend={state.scoreTrend} scores={latestScores} factory={factory} />

          <div style={{ border: '1px solid var(--cf-border, #2a3346)', borderRadius: 6, padding: '8px 10px' }}>
            <div style={{ fontWeight: 600, marginBottom: 6 }}>Audit history &amp; retention</div>
            <table className="cf-table" style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
              <thead>
                <tr style={{ textAlign: 'left', color: '#8892a8' }}>
                  <th style={{ padding: '4px 6px' }}>Audit</th>
                  <th style={{ padding: '4px 6px' }}>State</th>
                  <th style={{ padding: '4px 6px' }}>Started</th>
                  <th style={{ padding: '4px 6px' }}>Fetched</th>
                  <th style={{ padding: '4px 6px' }}>Errors</th>
                  <th style={{ padding: '4px 6px' }}>Score</th>
                  <th style={{ padding: '4px 6px' }}>Retention slot</th>
                </tr>
              </thead>
              <tbody>
                {state.entries.map((entry) => (
                  <tr
                    key={entry.auditId}
                    data-testid={`audit-history-row-${entry.auditId}`}
                    onClick={() => onOpenAudit?.(entry.auditId)}
                    style={{ cursor: onOpenAudit ? 'pointer' : 'default' }}
                  >
                    <td style={{ padding: '4px 6px' }}>#{entry.auditId}</td>
                    <td style={{ padding: '4px 6px' }}>
                      <Badge tone={entry.state === 'completed' ? 'success' : 'neutral'}>{entry.state}</Badge>
                    </td>
                    <td style={{ padding: '4px 6px' }}>
                      {entry.startedAt ? entry.startedAt.slice(0, 16).replace('T', ' ') : '—'}
                    </td>
                    <td style={{ padding: '4px 6px' }}>{entry.counters.fetched}</td>
                    <td style={{ padding: '4px 6px' }}>{entry.counters.error}</td>
                    <td style={{ padding: '4px 6px' }}>{entry.overallScore === null ? '—' : entry.overallScore}</td>
                    <td style={{ padding: '4px 6px' }}>
                      <span style={{ fontSize: 12, color: '#8892a8' }}>#{entry.retention.position}</span>{' '}
                      <Badge tone={entry.retention.withinDefaultWindow ? 'success' : 'warning'}>
                        {entry.retention.withinDefaultWindow ? 'retained' : 'beyond default'}
                      </Badge>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      ) : null}
    </div>
  );
}
