/**
 * Site relationship graph surface (WP-12-15, UI-14; FS-CRAWL-001 §8.2/§8.5):
 * pages joined by internal links, semantic-cluster entity nodes, and inferred
 * URL-template nodes, rendered force-directed through the injected renderer
 * port with worker layout. Node kinds are visually distinct; selecting a page
 * drills to URL detail, selecting an entity/template shows its scope.
 *
 * @module graphs/RelationshipGraphSurface
 */

import { useMemo, useState } from 'react';
import type { GraphData } from '../contracts/api/audits';
import type { SemanticCluster } from '../contracts/api/semantics';
import type { GraphRendererFactory } from './graphPorts';
import type { LayoutWorkerFactory } from './layoutClient';
import {
  buildRelationshipGraph,
  DEFAULT_RELATIONSHIP_MAX_NODES,
  graphAggregates,
  urlLabel
} from './graphModel';
import { useGraphRenderer } from './useGraphRenderer';

/** Relationship-graph surface props. */
export interface RelationshipGraphSurfaceProps {
  readonly data: GraphData | null;
  readonly clusters?: readonly SemanticCluster[];
  readonly maxNodes?: number;
  /** Live label-density control (sigma labelRenderedSizeThreshold). */
  readonly labelThreshold?: number;
  /** Live ForceAtlas2 iteration budget. */
  readonly iterations?: number;
  readonly rendererFactory?: GraphRendererFactory;
  readonly workerFactory?: LayoutWorkerFactory | null;
  /** Page-node selection (drill-down to URL detail in the shell). */
  readonly onNodeSelect?: (nodeId: string, url: string) => void;
  readonly height?: number;
}

const KIND_LABELS: Readonly<Record<string, string>> = {
  page: 'pages',
  entity: 'entities',
  template: 'templates'
};

/** The site relationship graph (pages · links · entities · templates). */
export function RelationshipGraphSurface({
  data,
  clusters = [],
  maxNodes = DEFAULT_RELATIONSHIP_MAX_NODES,
  labelThreshold = 8,
  iterations,
  rendererFactory,
  workerFactory,
  onNodeSelect,
  height = 480
}: RelationshipGraphSurfaceProps) {
  const [hoverId, setHoverId] = useState<string | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);

  const { graph, truncated } = useMemo(
    () =>
      data
        ? buildRelationshipGraph(
            { nodes: data.nodes, edges: data.edges, clusters },
            { maxNodes }
          )
        : buildRelationshipGraph({ nodes: [], edges: [], clusters: [] }, { maxNodes: 0 }),
    [data, clusters, maxNodes]
  );
  const aggregates = useMemo(() => graphAggregates(graph), [graph]);
  const settings = useMemo(() => ({ labelRenderedSizeThreshold: labelThreshold }), [labelThreshold]);

  const { containerRef, layoutState } = useGraphRenderer(graph, {
    rendererFactory,
    workerFactory,
    weighted: true,
    iterations,
    settings,
    onNodeClick: (nodeId) => {
      setSelectedId(nodeId);
      if (!graph.hasNode(nodeId)) return;
      const node = graph.getNodeAttributes(nodeId);
      if (node.kind === 'page' && node.url) onNodeSelect?.(nodeId, node.url);
    },
    onNodeHover: setHoverId
  });

  const hoverAttributes = hoverId && graph.hasNode(hoverId) ? graph.getNodeAttributes(hoverId) : null;
  const selectedAttributes = selectedId && graph.hasNode(selectedId) ? graph.getNodeAttributes(selectedId) : null;

  if (!data) {
    return (
      <div data-testid="cf-relgraph-empty" style={{ padding: 16, color: '#8892a8', fontSize: 13 }}>
        No relationship graph loaded — start an audit or open a completed one.
      </div>
    );
  }

  return (
    <div data-testid="cf-relgraph" style={{ position: 'relative', width: '100%', height }}>
      <div
        data-testid="cf-relgraph-legend"
        style={{
          position: 'absolute',
          top: 8,
          left: 8,
          zIndex: 2,
          background: '#1d2436',
          border: '1px solid #2b3348',
          borderRadius: 4,
          color: '#aab4c8',
          fontSize: 11,
          padding: '4px 8px'
        }}
      >
        {Object.entries(KIND_LABELS)
          .map(([kind, label]) => `${aggregates.nodeKinds[kind] ?? 0} ${label}`)
          .join(' · ')}
        {` · ${aggregates.edgeCount} edges`}
        {truncated ? ' · truncated to budget' : ''}
      </div>

      {layoutState === 'running' ? (
        <div data-testid="cf-relgraph-layout" style={{ position: 'absolute', bottom: 8, left: 8, zIndex: 2, color: '#66d9e8', fontSize: 11 }}>
          Computing layout in worker…
        </div>
      ) : null}

      {hoverAttributes ? (
        <div
          data-testid="cf-relgraph-tooltip"
          style={{
            position: 'absolute',
            bottom: 8,
            right: 8,
            zIndex: 2,
            maxWidth: 360,
            background: '#1d2436',
            border: '1px solid #2b3348',
            borderRadius: 4,
            color: '#c9d1e0',
            fontSize: 11,
            padding: '4px 8px',
            overflow: 'hidden',
            textOverflow: 'ellipsis',
            whiteSpace: 'nowrap'
          }}
        >
          {hoverAttributes.kind}
          {' · '}
          {hoverAttributes.kind === 'page' ? urlLabel(hoverAttributes.url) : hoverAttributes.label}
          {hoverAttributes.orphan ? ' · orphan' : ''}
        </div>
      ) : null}

      {selectedAttributes ? (
        <div
          data-testid="cf-relgraph-selected"
          style={{ position: 'absolute', bottom: 8, left: '50%', transform: 'translateX(-50%)', zIndex: 2, color: '#8892a8', fontSize: 11 }}
        >
          Selected {selectedAttributes.kind}: {selectedAttributes.kind === 'page' ? selectedAttributes.url : selectedAttributes.label}
        </div>
      ) : null}

      <div ref={containerRef} data-testid="cf-relgraph-canvas" style={{ width: '100%', height: '100%' }} />
    </div>
  );
}
