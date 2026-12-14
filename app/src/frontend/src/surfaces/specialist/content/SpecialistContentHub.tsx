/**
 * Content & SEO specialist hub (WP-12-08, UI-16; FS-CRAWL-001 §8.2).
 *
 * One mount point for the nine content specialist surfaces with a shared
 * URL-segment picker. The picker is a client-side scope derived from the
 * audit's URL tree (the segment read route does not exist yet); each view
 * applies it where rows are URL-bound and says so when it does not apply.
 * Surfaces with no audit selected show the honest selection prompt.
 *
 * @module surfaces/specialist/content/SpecialistContentHub
 */

import { useCallback, useEffect, useState } from 'react';
import type { LoopbackApiClient } from '../../../contracts/api/client';
import { loadSegmentOptions } from './contentData';
import {
  EquityContentSurface,
  MatrixContentSurface,
  NgramContentSurface,
  ScoresContentSurface,
  SemanticContentSurface,
  StructuredDataContentSurface,
  SuppressedFindingsContentSurface,
  TechnologyContentSurface,
  WafContentSurface,
  type ContentViewProps
} from './contentViews';

/** Surface identifiers in navigation order. */
export type ContentSurfaceId =
  | 'ngrams'
  | 'semantic'
  | 'structured-data'
  | 'technology'
  | 'scores'
  | 'suppressed'
  | 'equity'
  | 'matrix'
  | 'waf';

/** Navigation entries (label + whether the segment picker applies). */
export const CONTENT_SURFACES: readonly { id: ContentSurfaceId; label: string; segment: boolean }[] = [
  { id: 'ngrams', label: 'N-grams', segment: true },
  { id: 'semantic', label: 'Semantic linking', segment: true },
  { id: 'structured-data', label: 'Structured data', segment: true },
  { id: 'technology', label: 'Technology', segment: true },
  { id: 'scores', label: 'Scores', segment: false },
  { id: 'suppressed', label: 'Suppressed findings', segment: false },
  { id: 'equity', label: 'Link equity', segment: true },
  { id: 'matrix', label: 'List mode & redirect matrix', segment: true },
  { id: 'waf', label: 'WAF', segment: true }
];

/** Hub props. */
export interface SpecialistContentHubProps {
  readonly api: LoopbackApiClient | null;
  readonly auditId: string | null;
  /** Optional project reference for suppression management. */
  readonly projectId?: string | null;
  readonly onOpenUrl?: (urlId: string) => void;
  readonly initialSurface?: ContentSurfaceId;
}

/** The UI-16 content specialist hub. */
export function SpecialistContentHub({ api, auditId, projectId, onOpenUrl, initialSurface = 'ngrams' }: SpecialistContentHubProps) {
  const [surface, setSurface] = useState<ContentSurfaceId>(initialSurface);
  const [segment, setSegment] = useState<string | null>(null);
  const [segments, setSegments] = useState<readonly { segment: string; count: number }[]>([]);
  const [segmentError, setSegmentError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    void (async () => {
      const loaded = await loadSegmentOptions(api, auditId, controller.signal);
      if (controller.signal.aborted) return;
      setSegments(loaded.segments);
      setSegmentError(loaded.error);
    })();
    return () => controller.abort();
  }, [api, auditId]);

  const active = CONTENT_SURFACES.find((candidate) => candidate.id === surface) ?? CONTENT_SURFACES[0];
  const viewProps: ContentViewProps = { api, auditId, segment, projectId, onOpenUrl };

  const renderSurface = useCallback(() => {
    switch (surface) {
      case 'ngrams':
        return <NgramContentSurface {...viewProps} />;
      case 'semantic':
        return <SemanticContentSurface {...viewProps} />;
      case 'structured-data':
        return <StructuredDataContentSurface {...viewProps} />;
      case 'technology':
        return <TechnologyContentSurface {...viewProps} />;
      case 'scores':
        return <ScoresContentSurface {...viewProps} />;
      case 'suppressed':
        return <SuppressedFindingsContentSurface {...viewProps} />;
      case 'equity':
        return <EquityContentSurface {...viewProps} />;
      case 'matrix':
        return <MatrixContentSurface {...viewProps} />;
      case 'waf':
        return <WafContentSurface {...viewProps} />;
      default:
        return null;
    }
  }, [surface, viewProps]);

  return (
    <div className="cf-explorer" data-testid="specialist-content-hub">
      <header className="cf-explorer-header">
        <span className="cf-explorer-glyph" aria-hidden="true">🧩</span>
        <div className="cf-explorer-heading">
          <h2 className="cf-explorer-title">Content &amp; SEO specialists</h2>
          <p className="cf-explorer-tagline">
            N-grams, semantic linking, structured data, technology, scores, suppressions, link equity, migration matrix and WAF.
          </p>
        </div>
        <label style={{ display: 'grid', gap: 2, fontSize: 12, color: '#8892a8' }}>
          Segment
          <select
            data-testid="content-segment-picker"
            value={segment ?? ''}
            onChange={(event) => setSegment(event.currentTarget.value || null)}
            style={{ background: '#1d2436', color: '#c9d1e0', border: '1px solid #2b3348', borderRadius: 4, padding: '4px 8px' }}
          >
            <option value="">All segments</option>
            {segments.map((option) => (
              <option key={option.segment} value={option.segment}>
                {option.segment} ({option.count})
              </option>
            ))}
          </select>
        </label>
      </header>

      {segmentError ? <div className="cf-explorer-error" data-testid="content-segment-error">{segmentError}</div> : null}
      {!active.segment && segment ? (
        <div className="cf-explorer-hint" data-testid="content-segment-not-applicable">
          The {active.label} surface is audit-wide; the segment picker does not apply.
        </div>
      ) : null}

      <div className="cf-explorer-views" role="tablist" aria-label="Content specialist surfaces" data-testid="content-surface-tabs">
        {CONTENT_SURFACES.map((candidate) => (
          <button
            key={candidate.id}
            type="button"
            role="tab"
            aria-selected={candidate.id === surface}
            className={`cf-explorer-view${candidate.id === surface ? ' cf-explorer-view-active' : ''}`}
            onClick={() => setSurface(candidate.id)}
            data-testid={`content-tab-${candidate.id}`}
          >
            {candidate.label}
          </button>
        ))}
      </div>

      {!auditId ? (
        <div className="cf-explorer cf-explorer-empty" data-testid="content-no-audit">
          <span className="cf-explorer-empty-glyph">🧩</span>
          <h3>Content specialists</h3>
          <p>Select an audit to explore its content and SEO specialist data.</p>
        </div>
      ) : (
        <div data-testid={`content-view-${surface}`}>{renderSurface()}</div>
      )}
    </div>
  );
}
