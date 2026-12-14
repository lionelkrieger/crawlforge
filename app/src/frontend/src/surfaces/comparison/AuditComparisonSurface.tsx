/**
 * Audit comparison surface (WP-12-09, UI-15; FS-CRAWL-001 §8.2 "Audit
 * comparison"). Select two audits of a project (or align staging↔production
 * through the project's host mapping) and see the issue trend
 * newly-introduced / resolved / remaining, structural URL changes, disappearing
 * content, deteriorating health, and a per-URL offline content comparison.
 *
 * All data comes from the locked loopback routes through `comparisonData`;
 * nothing is fetched beyond those reads, so the whole surface is offline.
 * Presentational only: plain markup + the shared explorer cells/badges (no
 * Mantine dependency), matching the specialist-surface convention.
 *
 * @module surfaces/comparison/AuditComparisonSurface
 */

import { useEffect, useMemo, useRef, useState, type CSSProperties } from 'react';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { AuditSummary } from '../../contracts/api/audits';
import type { ContentCompareResponse } from '../../contracts/api/content';
import type { HostMapping } from '../../contracts/api/projects';
import {
  loadAuditComparison,
  loadAuditOptions,
  loadContentComparison,
  type AuditComparisonState
} from './comparisonData';
import { Badge, severityTone } from '../explorers/cells';

/** Props for the audit comparison surface. */
export interface AuditComparisonSurfaceProps {
  readonly api: LoopbackApiClient | null;
  readonly projectId?: string | null;
  readonly baseAuditId?: string | null;
  readonly targetAuditId?: string | null;
  /** Initial shared URL for the offline content comparison. */
  readonly initialContentUrl?: string | null;
  /** Project host mappings (staging↔production) applied to URL alignment. */
  readonly hostMappings?: readonly HostMapping[] | null;
  readonly height?: number;
}

/** One audit option label. */
function auditLabel(audit: AuditSummary): string {
  const started = audit.startedAt ? audit.startedAt.slice(0, 16).replace('T', ' ') : 'unknown';
  return `#${audit.id} · ${audit.state} · ${started}`;
}

/** Card container style (inline: the surface ships no stylesheet). */
const cardStyle: CSSProperties = {
  border: '1px solid var(--cf-border, #2a3346)',
  borderRadius: 6,
  padding: '8px 10px',
  minWidth: 150
};

/** The UI-15 audit comparison surface. */
export function AuditComparisonSurface({
  api,
  projectId,
  baseAuditId,
  targetAuditId,
  initialContentUrl,
  hostMappings,
  height = 480
}: AuditComparisonSurfaceProps) {
  const [audits, setAudits] = useState<readonly AuditSummary[]>([]);
  const [baseId, setBaseId] = useState<string | null>(baseAuditId ?? null);
  const [targetId, setTargetId] = useState<string | null>(targetAuditId ?? null);
  const [model, setModel] = useState<AuditComparisonState | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [contentUrl, setContentUrl] = useState<string | null>(initialContentUrl ?? null);
  const initialContentUrlRef = useRef(initialContentUrl ?? null);
  const contentTouchedRef = useRef(false);
  const [content, setContent] = useState<ContentCompareResponse | null>(null);
  const [contentError, setContentError] = useState<string | null>(null);

  // Populate the selectors from the project's stored audit history.
  useEffect(() => {
    const controller = new AbortController();
    setAudits([]);
    if (!api || !projectId) {
      return;
    }
    (async () => {
      const options = await loadAuditOptions(api, projectId, controller.signal);
      if (controller.signal.aborted) return;
      setAudits(options);
      const first = options.find((audit) => audit.state === 'completed')?.id ?? options[0]?.id ?? null;
      setBaseId((current) => current ?? first);
      setTargetId((current) => current ?? first);
    })();
    return () => controller.abort();
  }, [api, projectId]);

  // Load the change-detection model whenever the selection changes.
  useEffect(() => {
    const controller = new AbortController();
    if (!api || !baseId || !targetId || baseId === targetId) {
      setModel(null);
      setError(null);
      return;
    }
    setLoading(true);
    setError(null);
    (async () => {
      const result = await loadAuditComparison(api, baseId, targetId, hostMappings, controller.signal);
      if (controller.signal.aborted) return;
      setModel(result);
      setError(result.error);
      setLoading(false);
      // Keep a prop-supplied initial URL across the automatic first load;
      // clear a user-picked URL when the audit pair changes. The content
      // effect owns clearing the diff when the URL becomes null.
      setContentUrl(contentTouchedRef.current ? null : initialContentUrlRef.current);
    })();
    return () => controller.abort();
  }, [api, baseId, targetId, hostMappings]);

  // Load the offline content comparison for the selected shared URL.
  useEffect(() => {
    const controller = new AbortController();
    if (!api || !baseId || !targetId || !contentUrl) {
      setContent(null);
      setContentError(null);
      return;
    }
    (async () => {
      const result = await loadContentComparison(api, baseId, targetId, contentUrl, false, controller.signal);
      if (controller.signal.aborted) return;
      setContent(result.data);
      setContentError(result.error);
    })();
    return () => controller.abort();
  }, [api, baseId, targetId, contentUrl]);

  const options = useMemo(
    () => audits.map((audit) => ({ value: audit.id, label: auditLabel(audit) })),
    [audits]
  );

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="audit-comparison-offline">
        Backend disconnected — audit comparison is unavailable offline.
      </div>
    );
  }

  const issues = model?.issues;
  const structural = model?.structural;
  const health = model?.health;

  return (
    <div className="cf-explorer" data-testid="audit-comparison" style={{ minHeight: height }}>
      <div className="cf-explorer-filters">
        <span className="cf-explorer-count">Compare</span>
        <select
          data-testid="audit-comparison-base"
          aria-label="Base audit"
          value={baseId ?? ''}
          onChange={(event) => setBaseId(event.currentTarget.value)}
        >
          {options.map((option) => (
            <option key={option.value} value={option.value}>{option.label}</option>
          ))}
        </select>
        <span className="cf-explorer-count">against</span>
        <select
          data-testid="audit-comparison-target"
          aria-label="Target audit"
          value={targetId ?? ''}
          onChange={(event) => setTargetId(event.currentTarget.value)}
        >
          {options.map((option) => (
            <option key={option.value} value={option.value}>{option.label}</option>
          ))}
        </select>
        {hostMappings && hostMappings.length > 0 ? <Badge tone="info">host-mapped</Badge> : null}
        {loading ? <span className="cf-explorer-count" data-testid="audit-comparison-loading">Loading…</span> : null}
        {error ? (
          <span className="cf-explorer-error" data-testid="audit-comparison-error">
            {error}
          </span>
        ) : null}
      </div>

      {!loading && !error && !model ? (
        <div className="cf-explorer-empty" data-testid="audit-comparison-empty">
          {audits.length < 2
            ? 'At least two stored audits are needed to compare — run another audit of this project.'
            : 'Select two different audits to compare.'}
        </div>
      ) : null}

      {model ? (
        <div style={{ display: 'grid', gap: 12, marginTop: 12 }}>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 12 }}>
            <div data-testid="audit-comparison-new" style={cardStyle}>
              <div style={{ fontSize: 12, color: '#8892a8' }}>Newly introduced</div>
              <div style={{ fontSize: 22, fontWeight: 700, color: '#e5484d' }}>{issues?.newFindings.length ?? 0}</div>
            </div>
            <div data-testid="audit-comparison-resolved" style={cardStyle}>
              <div style={{ fontSize: 12, color: '#8892a8' }}>Resolved</div>
              <div style={{ fontSize: 22, fontWeight: 700, color: '#46a758' }}>{issues?.resolvedFindings.length ?? 0}</div>
            </div>
            <div data-testid="audit-comparison-remaining" style={cardStyle}>
              <div style={{ fontSize: 12, color: '#8892a8' }}>Remaining</div>
              <div style={{ fontSize: 22, fontWeight: 700 }}>{issues?.remainingFindings.length ?? 0}</div>
            </div>
            <div data-testid="audit-comparison-health-delta" style={cardStyle}>
              <div style={{ fontSize: 12, color: '#8892a8' }}>Overall score delta</div>
              <div
                style={{
                  fontSize: 22,
                  fontWeight: 700,
                  color: health?.overallScoreDelta != null && health.overallScoreDelta < 0 ? '#e5484d' : '#46a758'
                }}
              >
                {formatDelta(health?.overallScoreDelta ?? null)}
              </div>
            </div>
          </div>

          <div style={cardStyle}>
            <div style={{ fontWeight: 600, marginBottom: 6 }}>Issue trend</div>
            {issues && issues.newFindings.length + issues.resolvedFindings.length + issues.remainingFindings.length > 0 ? (
              <div style={{ display: 'grid', gap: 4 }}>
                {issues.newFindings.map((finding) => (
                  <FindingRow key={`new-${finding.ruleKey}-${finding.canonicalUrl ?? ''}`} kind="new" finding={finding} />
                ))}
                {issues.resolvedFindings.map((finding) => (
                  <FindingRow key={`resolved-${finding.ruleKey}-${finding.canonicalUrl ?? ''}`} kind="resolved" finding={finding} />
                ))}
                {issues.remainingFindings.slice(0, 20).map((finding) => (
                  <FindingRow key={`remaining-${finding.ruleKey}-${finding.canonicalUrl ?? ''}`} kind="remaining" finding={finding} />
                ))}
              </div>
            ) : (
              <div style={{ fontSize: 13, color: '#8892a8' }} data-testid="audit-comparison-issues-empty">
                No findings in either audit.
              </div>
            )}
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 12 }}>
            <div style={cardStyle} data-testid="audit-comparison-structural-added">
              <div style={{ fontWeight: 600, marginBottom: 6 }}>
                Structural changes — added URLs ({structural?.addedUrls.length ?? 0})
              </div>
              <ChangeList rows={structural?.addedUrls ?? []} emptyLabel="No URLs added." />
            </div>
            <div style={cardStyle} data-testid="audit-comparison-structural-removed">
              <div style={{ fontWeight: 600, marginBottom: 6 }}>
                Structural changes — removed URLs ({structural?.removedUrls.length ?? 0})
              </div>
              <ChangeList rows={structural?.removedUrls ?? []} emptyLabel="No URLs removed." />
            </div>
          </div>

          <div style={cardStyle} data-testid="audit-comparison-disappearing">
            <div style={{ fontWeight: 600, marginBottom: 6 }}>
              Disappearing content ({model.disappearingContent.length})
            </div>
            <ChangeList rows={model.disappearingContent} emptyLabel="No indexable pages disappeared." />
            {health && health.deterioratingCategories.length > 0 ? (
              <div style={{ fontSize: 13, color: '#e5484d', marginTop: 6 }} data-testid="audit-comparison-health-deteriorating">
                Deteriorating categories: {health.deterioratingCategories.join(', ')}
              </div>
            ) : null}
            {health && health.worseningMetrics.length > 0 ? (
              <div style={{ fontSize: 13, color: '#f5a524', marginTop: 6 }} data-testid="audit-comparison-health-worsening">
                Adverse metric movement: {health.worseningMetrics.map((metric) => `${metric.metric} ${formatDelta(metric.delta)}`).join(', ')}
              </div>
            ) : null}
          </div>

          <div style={cardStyle} data-testid="audit-comparison-content">
            <div style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 6 }}>
              <div style={{ fontWeight: 600 }}>Content comparison (offline)</div>
              <select
                data-testid="audit-comparison-content-url"
                aria-label="Shared URL"
                value={contentUrl ?? ''}
                onChange={(event) => {
                  contentTouchedRef.current = true;
                  setContentUrl(event.currentTarget.value);
                }}
              >
                <option value="">Select a shared URL</option>
                {model.contentUrls.map((url) => (
                  <option key={url} value={url}>{url}</option>
                ))}
              </select>
            </div>
            {contentError ? (
              <div className="cf-explorer-error" data-testid="audit-comparison-content-error">{contentError}</div>
            ) : null}
            {!contentUrl ? (
              <div style={{ fontSize: 13, color: '#8892a8' }} data-testid="audit-comparison-content-empty">
                {model.contentUrls.length === 0
                  ? 'No shared URLs between these audits.'
                  : 'Select a shared URL to compare its stored content.'}
              </div>
            ) : null}
            {content ? <ContentDiffView content={content} /> : null}
          </div>
        </div>
      ) : null}
    </div>
  );
}

/** One issue-trend row. */
function FindingRow({ kind, finding }: { readonly kind: 'new' | 'resolved' | 'remaining'; readonly finding: { ruleKey: string; severity: string; canonicalUrl: string | null } }) {
  return (
    <div style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
      <Badge tone={kind === 'new' ? 'danger' : kind === 'resolved' ? 'success' : 'neutral'}>{kind}</Badge>
      <Badge tone={severityTone(finding.severity)}>{finding.severity}</Badge>
      <span className="cf-mono" style={{ fontSize: 13 }}>{finding.ruleKey}</span>
      <span className="cf-url-cell" style={{ fontSize: 13, color: '#8892a8' }} title={finding.canonicalUrl ?? ''}>
        {finding.canonicalUrl ?? 'site-wide'}
      </span>
    </div>
  );
}

/** Renders added/removed URL lists. */
function ChangeList({ rows, emptyLabel }: { readonly rows: readonly { canonicalUrl: string; statusCode: number | null }[]; readonly emptyLabel: string }) {
  if (rows.length === 0) {
    return <div style={{ fontSize: 13, color: '#8892a8' }}>{emptyLabel}</div>;
  }
  return (
    <div style={{ display: 'grid', gap: 2 }}>
      {rows.slice(0, 50).map((row) => (
        <div key={row.canonicalUrl} style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
          <Badge tone="neutral">{row.statusCode ?? '—'}</Badge>
          <span className="cf-url-cell" style={{ fontSize: 13 }} title={row.canonicalUrl}>{row.canonicalUrl}</span>
        </div>
      ))}
      {rows.length > 50 ? <div style={{ fontSize: 12, color: '#8892a8' }}>… {rows.length - 50} more</div> : null}
    </div>
  );
}

/** Renders a title/heading/text/metadata content diff from stored bodies. */
function ContentDiffView({ content }: { readonly content: ContentCompareResponse }) {
  return (
    <div style={{ display: 'grid', gap: 4 }} data-testid="audit-comparison-content-diff">
      <DiffRow label="Title" diff={content.title} />
      {content.headings.map((heading, index) => (
        <DiffRow key={`heading-${index}`} label={`Heading ${index + 1}`} diff={heading} />
      ))}
      <DiffRow label="Visible text" diff={content.text} />
      {content.metadataChanges.length > 0 ? (
        <div style={{ display: 'grid', gap: 2, marginTop: 6 }}>
          <div style={{ fontSize: 12, color: '#8892a8' }}>Metadata changes</div>
          {content.metadataChanges.map((change) => (
            <div key={change.field} style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
              <Badge tone="neutral">{change.field}</Badge>
              <span className="cf-mono" style={{ fontSize: 13 }}>{change.before ?? '—'} → {change.after ?? '—'}</span>
            </div>
          ))}
        </div>
      ) : null}
    </div>
  );
}

/** Renders one content diff row. */
function DiffRow({ label, diff }: { readonly label: string; readonly diff: { before: string | null; after: string | null; changed: boolean } }) {
  return (
    <div style={{ display: 'flex', gap: 6, alignItems: 'flex-start' }}>
      <span style={{ fontSize: 12, color: '#8892a8', minWidth: 90 }}>{label}</span>
      {diff.changed ? <Badge tone="warning">changed</Badge> : <Badge tone="success">same</Badge>}
      <span className="cf-text-cell" style={{ fontSize: 13 }} title={`${diff.before ?? ''} → ${diff.after ?? ''}`}>
        {diff.before ?? '—'} → {diff.after ?? '—'}
      </span>
    </div>
  );
}

/** Formats a signed delta with an explicit sign. */
function formatDelta(value: number | null): string {
  if (value === null) return '—';
  const rounded = Math.round(value * 100) / 100;
  return rounded > 0 ? `+${rounded}` : `${rounded}`;
}
