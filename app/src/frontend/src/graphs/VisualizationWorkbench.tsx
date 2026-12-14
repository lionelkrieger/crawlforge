/**
 * Visualization window workbench (WP-12-15, UI-14; FS-CRAWL-001 §8.2/§8.5).
 *
 * Composes the visualization views over one bounded payload:
 *  - internal link graph (force-directed, zone coloring, orphan highlighting);
 *  - site relationship graph (pages, links, entities, templates);
 *  - URL taxonomy tree and primary content sections (ECharts treemaps);
 *  - crawl-health trend chart (ECharts canvas);
 * plus whole-graph aggregates in the header. Presentational: the parent loads
 * aggregates and passes renderer/chart ports (jsdom suites inject mocks).
 *
 * @module graphs/VisualizationWorkbench
 */

import { useMemo, useState, type CSSProperties } from 'react';
import type { ChartPoint, GraphData, UrlRecordSummary } from '../contracts/api/audits';
import type { LinkOpportunity, SemanticCluster } from '../contracts/api/semantics';
import type { ChartRendererFactory } from '../charts/chartPorts';
import { EChart } from '../charts/EChart';
import { healthTrendOption, treemapOption } from '../charts/chartTransforms';
import type { GraphRendererFactory } from './graphPorts';
import type { LayoutWorkerFactory } from './layoutClient';
import { buildLinkGraph, graphAggregates } from './graphModel';
import { LinkGraphSurface } from './LinkGraphSurface';
import { RelationshipGraphSurface } from './RelationshipGraphSurface';
import {
  buildContentSections,
  buildUrlTaxonomy,
  flattenTaxonomy,
  sectionsTreemapData,
  taxonomyTreemapData
} from './taxonomyModel';

/** Visualization view identifiers. */
export type VisualizationView = 'link' | 'relationship' | 'taxonomy' | 'sections' | 'health';

/** Workbench props. */
export interface VisualizationWorkbenchProps {
  readonly data: GraphData | null;
  readonly clusters?: readonly SemanticCluster[];
  readonly opportunities?: readonly LinkOpportunity[];
  readonly urls?: readonly UrlRecordSummary[];
  readonly healthTrend?: readonly ChartPoint[];
  readonly weighted?: boolean;
  readonly colorMode?: 'status' | 'depth' | 'zone';
  readonly rendererFactory?: GraphRendererFactory;
  readonly workerFactory?: LayoutWorkerFactory | null;
  readonly chartFactory?: ChartRendererFactory;
  readonly onNodeSelect?: (nodeId: string, url: string) => void;
  readonly height?: number;
  readonly initialView?: VisualizationView;
}

const VIEWS: readonly { id: VisualizationView; label: string }[] = [
  { id: 'link', label: 'Link graph' },
  { id: 'relationship', label: 'Relationship graph' },
  { id: 'taxonomy', label: 'URL taxonomy' },
  { id: 'sections', label: 'Content sections' },
  { id: 'health', label: 'Health trend' }
];

const tabStyle: CSSProperties = {
  background: '#1d2436',
  color: '#aab4c8',
  border: '1px solid #2b3348',
  borderRadius: 4,
  fontSize: 12,
  padding: '4px 10px',
  cursor: 'pointer'
};

const activeTabStyle: CSSProperties = {
  ...tabStyle,
  background: '#2b3348',
  color: '#e9edf5',
  borderColor: '#ff8a3d'
};

/** Bounded taxonomy row rendering (virtualization-friendly cap). */
const TAXONOMY_ROW_CAP = 200;

/** The UI-14 visualization window. */
export function VisualizationWorkbench({
  data,
  clusters = [],
  opportunities = [],
  urls = [],
  healthTrend = [],
  weighted = true,
  colorMode = 'status',
  rendererFactory,
  workerFactory,
  chartFactory,
  onNodeSelect,
  height = 480,
  initialView = 'link'
}: VisualizationWorkbenchProps) {
  const [view, setView] = useState<VisualizationView>(initialView);

  const aggregates = useMemo(
    () => graphAggregates(buildLinkGraph(data ?? { nodes: [], edges: [] }, { weighted, colorMode })),
    [data, weighted, colorMode]
  );
  const taxonomy = useMemo(() => buildUrlTaxonomy(urls), [urls]);
  const taxonomyRows = useMemo(() => flattenTaxonomy(taxonomy), [taxonomy]);
  const sections = useMemo(() => buildContentSections(urls), [urls]);

  return (
    <div data-testid="cf-viz-workbench" style={{ display: 'grid', gap: 12 }}>
      <div
        data-testid="cf-viz-aggregates"
        style={{
          display: 'flex',
          flexWrap: 'wrap',
          gap: 12,
          background: '#171d2c',
          border: '1px solid #2b3348',
          borderRadius: 6,
          padding: '8px 12px',
          color: '#aab4c8',
          fontSize: 12
        }}
      >
        <span data-testid="cf-viz-agg-nodes">{aggregates.nodeCount} nodes</span>
        <span data-testid="cf-viz-agg-edges">{aggregates.edgeCount} edges</span>
        <span data-testid="cf-viz-agg-orphans">{aggregates.orphanCount} orphans</span>
        <span data-testid="cf-viz-agg-components">{aggregates.weaklyConnectedComponents} components</span>
        <span data-testid="cf-viz-agg-density">density {aggregates.density}</span>
        {Object.entries(aggregates.zoneCounts)
          .sort(([left], [right]) => (left < right ? -1 : 1))
          .map(([zone, count]) => (
            <span key={zone} data-testid={`cf-viz-zone-${zone}`}>{zone}: {count}</span>
          ))}
      </div>

      <div role="tablist" style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }} data-testid="cf-viz-tabs">
        {VIEWS.map((candidate) => (
          <button
            key={candidate.id}
            type="button"
            role="tab"
            aria-selected={view === candidate.id}
            data-testid={`cf-viz-tab-${candidate.id}`}
            style={view === candidate.id ? activeTabStyle : tabStyle}
            onClick={() => setView(candidate.id)}
          >
            {candidate.label}
          </button>
        ))}
      </div>

      {view === 'link' ? (
        <div data-testid="cf-viz-view-link">
          <LinkGraphSurface
            data={data}
            weighted={weighted}
            colorMode={colorMode}
            rendererFactory={rendererFactory}
            workerFactory={workerFactory}
            onNodeSelect={onNodeSelect}
            height={height}
          />
        </div>
      ) : null}

      {view === 'relationship' ? (
        <div data-testid="cf-viz-view-relationship">
          <RelationshipGraphSurface
            data={data}
            clusters={clusters}
            rendererFactory={rendererFactory}
            workerFactory={workerFactory}
            onNodeSelect={onNodeSelect}
            height={height}
          />
        </div>
      ) : null}

      {view === 'taxonomy' ? (
        <div data-testid="cf-viz-view-taxonomy">
          {urls.length === 0 ? (
            <div data-testid="cf-viz-taxonomy-empty" style={{ padding: 16, color: '#8892a8', fontSize: 13 }}>
              No URLs loaded for the taxonomy tree.
            </div>
          ) : (
            <>
              <EChart
                factory={chartFactory}
                option={treemapOption(taxonomyTreemapData(taxonomy), 'URL taxonomy', 'path-prefix tree by URL count')}
                ariaLabel="URL taxonomy treemap"
                exportName="url-taxonomy"
                height={320}
              />
              <ul data-testid="cf-viz-taxonomy-rows" style={{ listStyle: 'none', margin: 0, padding: 0 }}>
                {taxonomyRows.slice(0, TAXONOMY_ROW_CAP).map((row) => (
                  <li
                    key={row.path}
                    data-testid={`cf-viz-taxonomy-${row.path}`}
                    style={{ color: '#c9d1e0', fontSize: 12, paddingLeft: row.depth * 14 }}
                  >
                    <span style={{ color: '#8892a8' }}>{row.path}</span>
                    {' · '}
                    {row.urlCount} URLs · {row.indexableCount} indexable · {row.errorCount} errors
                  </li>
                ))}
              </ul>
              {taxonomyRows.length > TAXONOMY_ROW_CAP ? (
                <div style={{ color: '#8892a8', fontSize: 11 }} data-testid="cf-viz-taxonomy-cap">
                  Showing first {TAXONOMY_ROW_CAP} of {taxonomyRows.length} taxonomy rows.
                </div>
              ) : null}
            </>
          )}
        </div>
      ) : null}

      {view === 'sections' ? (
        <div data-testid="cf-viz-view-sections">
          {sections.length === 0 ? (
            <div data-testid="cf-viz-sections-empty" style={{ padding: 16, color: '#8892a8', fontSize: 13 }}>
              No URLs loaded for content sections.
            </div>
          ) : (
            <>
              <EChart
                factory={chartFactory}
                option={treemapOption(sectionsTreemapData(sections), 'Primary content sections', 'first path segment by URL count')}
                ariaLabel="Content sections treemap"
                exportName="content-sections"
                height={320}
              />
              <table data-testid="cf-viz-sections-table" style={{ width: '100%', borderCollapse: 'collapse', fontSize: 12, color: '#c9d1e0' }}>
                <thead>
                  <tr style={{ textAlign: 'left', color: '#8892a8' }}>
                    <th>Section</th>
                    <th>URLs</th>
                    <th>Indexable</th>
                    <th>Avg depth</th>
                    <th>Status mix</th>
                  </tr>
                </thead>
                <tbody>
                  {sections.map((section) => (
                    <tr key={section.key} data-testid={`cf-viz-section-${section.key}`}>
                      <td>{section.label}</td>
                      <td>{section.urlCount}</td>
                      <td>{section.indexableCount}</td>
                      <td>{section.avgDepth}</td>
                      <td>
                        {Object.entries(section.statusCounts)
                          .sort(([left], [right]) => (left < right ? -1 : 1))
                          .map(([status, count]) => `${status}:${count}`)
                          .join(' · ')}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          )}
        </div>
      ) : null}

      {view === 'health' ? (
        <div data-testid="cf-viz-view-health">
          {healthTrend.length === 0 ? (
            <div data-testid="cf-viz-health-empty" style={{ padding: 16, color: '#8892a8', fontSize: 13 }}>
              No health history yet — the trend chart fills as audits complete.
            </div>
          ) : (
            <EChart
              factory={chartFactory}
              option={healthTrendOption(healthTrend)}
              ariaLabel="Crawl health trend"
              exportName="health-trend"
              height={320}
            />
          )}
        </div>
      ) : null}

      {opportunities.length > 0 && view === 'relationship' ? (
        <div style={{ color: '#8892a8', fontSize: 11 }} data-testid="cf-viz-opportunity-note">
          {opportunities.length} link opportunities are available in the semantic network overlay.
        </div>
      ) : null}
    </div>
  );
}
