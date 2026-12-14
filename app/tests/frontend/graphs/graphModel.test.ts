/**
 * Visualization graph-model suite (WP-12-15, UI-14): zone coloring, orphan
 * highlighting, template keys, the relationship graph (pages/links/entities/
 * templates), and whole-graph aggregates. Pure graphology, no DOM.
 */

import { describe, expect, it } from 'vitest';
import type { GraphEdge, GraphNode, LinkEdge } from '../../../src/frontend/src/contracts/api/audits';
import {
  buildLinkGraph,
  buildLinkGraphFromExplorer,
  buildRelationshipGraph,
  graphAggregates,
  ORPHAN_COLOR,
  templateKeyForUrl,
  zoneColor
} from '../../../src/frontend/src/graphs/graphModel';
import { clustersFixture, graphDataFixture } from './helpers';

/** Three-node payload: root → a, with b never linked. */
function orphanPayload(): { nodes: GraphNode[]; edges: GraphEdge[] } {
  return {
    nodes: [
      { id: 'root', url: 'https://example.com/', label: null, statusClass: '2xx', depth: 0, linkEquityPercentile: 90 },
      { id: 'a', url: 'https://example.com/a', label: null, statusClass: '2xx', depth: 1, linkEquityPercentile: 50 },
      { id: 'b', url: 'https://example.com/b', label: null, statusClass: '2xx', depth: 1, linkEquityPercentile: 10 }
    ],
    edges: [{ source: 'root', target: 'a', weight: 1 }]
  };
}

describe('zone coloring and orphan highlighting', () => {
  it('colors nodes by the dominant DOM zone of their inbound links', () => {
    const edges: LinkEdge[] = [
      { sourceUrlId: 'u1', targetUrlId: 'u2', sourceUrl: 'https://example.com/', targetUrl: 'https://example.com/shoes', internal: true, anchorText: null, domZone: 'nav', equityWeight: 0.4 },
      { sourceUrlId: 'u1', targetUrlId: 'u3', sourceUrl: 'https://example.com/', targetUrl: 'https://example.com/boots', internal: true, anchorText: null, domZone: 'footer', equityWeight: 0.1 }
    ];
    const graph = buildLinkGraphFromExplorer(graphDataFixture.nodes, edges, { weighted: true, colorMode: 'zone' });

    expect(graph.getNodeAttributes('u2').zone).toBe('nav');
    expect(graph.getNodeAttributes('u2').color).toBe(zoneColor('nav'));
    expect(graph.getNodeAttributes('u3').zone).toBe('footer');
    expect(graph.getNodeAttributes('u3').color).toBe(zoneColor('footer'));
    // Unlinked nodes stay neutral, never undefined.
    expect(graph.getNodeAttributes('u1').color).toBe(zoneColor(null));
  });

  it('derives orphans from zero inbound links and highlights them', () => {
    const graph = buildLinkGraph(orphanPayload(), { weighted: true, colorMode: 'status' });

    expect(graph.getNodeAttributes('a').orphan).toBe(false);
    expect(graph.getNodeAttributes('b').orphan).toBe(true);
    expect(graph.getNodeAttributes('b').color).toBe(ORPHAN_COLOR);
    // The root is never an orphan (crawl entry point).
    expect(graph.getNodeAttributes('root').orphan).toBe(false);
  });

  it('lets an explicit orphan set override derivation', () => {
    const graph = buildLinkGraph(orphanPayload(), {
      weighted: true,
      colorMode: 'status',
      orphanIds: new Set(['a'])
    });

    expect(graph.getNodeAttributes('a').orphan).toBe(true);
    expect(graph.getNodeAttributes('b').orphan).toBe(false);
  });

  it('has a deterministic zone palette', () => {
    expect(zoneColor('nav')).toBe(zoneColor('NAV'));
    expect(zoneColor('custom-zone')).toBe(zoneColor('custom-zone'));
    expect(zoneColor(undefined)).toBe('#8b9ab3');
  });
});

describe('templateKeyForUrl', () => {
  it.each([
    ['https://example.com/pages/orphan.html', '/pages/:page'],
    ['https://example.com/products/123', '/products/:id'],
    ['https://example.com/products/abc', '/products/abc'],
    ['https://example.com/', '/'],
    ['https://example.com/a/b/c/d', '/a/b/c'],
    ['not a url', '/']
  ])('maps %s to %s', (url, expected) => {
    expect(templateKeyForUrl(url)).toBe(expected);
  });
});

describe('buildRelationshipGraph', () => {
  it('adds entity nodes from clusters and template nodes from URLs', () => {
    const { graph } = buildRelationshipGraph({
      nodes: graphDataFixture.nodes,
      edges: graphDataFixture.edges,
      clusters: clustersFixture
    });

    // Pages + one entity per cluster + one template per distinct URL pattern.
    expect(graph.getNodeAttributes('u2').kind).toBe('page');
    const entity = graph.getNodeAttributes('entity:c1');
    expect(entity.kind).toBe('entity');
    expect(entity.label).toBe('Footwear');
    expect(graph.hasEdge('u2', 'entity:c1')).toBe(true);
    expect(graph.getEdgeAttributes('u2', 'entity:c1').kind).toBe('member');

    const templateId = `template:${templateKeyForUrl('https://example.com/shoes')}`;
    expect(graph.hasNode(templateId)).toBe(true);
    expect(graph.getNodeAttributes(templateId).kind).toBe('template');
    expect(graph.hasEdge('u2', templateId)).toBe(true);
    expect(graph.getEdgeAttributes('u2', templateId).kind).toBe('template');
  });

  it('keeps link edges between retained pages only', () => {
    const { graph } = buildRelationshipGraph({ nodes: graphDataFixture.nodes, edges: graphDataFixture.edges });
    expect(graph.hasEdge('u1', 'u2')).toBe(true);
    expect(graph.getEdgeAttributes('u1', 'u2').kind).toBe('link');
  });

  it('bounds the graph deterministically', () => {
    const first = buildRelationshipGraph(
      { nodes: graphDataFixture.nodes, edges: graphDataFixture.edges, clusters: clustersFixture },
      { maxNodes: 3, maxEdges: 2 }
    );
    const second = buildRelationshipGraph(
      { nodes: graphDataFixture.nodes, edges: graphDataFixture.edges, clusters: clustersFixture },
      { maxNodes: 3, maxEdges: 2 }
    );

    expect(first.graph.order).toBeLessThanOrEqual(3);
    expect(first.graph.size).toBeLessThanOrEqual(2);
    expect(first.truncated).toBe(true);
    expect([...first.graph.nodes()]).toEqual([...second.graph.nodes()]);
  });

  it('handles an empty payload', () => {
    const { graph, truncated } = buildRelationshipGraph({ nodes: [], edges: [] });
    expect(graph.order).toBe(0);
    expect(graph.size).toBe(0);
    expect(truncated).toBe(false);
  });
});

describe('graphAggregates', () => {
  it('counts kinds, orphans, zones, components and density', () => {
    const { graph } = buildRelationshipGraph({
      nodes: graphDataFixture.nodes,
      edges: graphDataFixture.edges,
      clusters: clustersFixture
    });
    const aggregates = graphAggregates(graph);

    expect(aggregates.nodeCount).toBe(graph.order);
    expect(aggregates.edgeCount).toBe(graph.size);
    expect(aggregates.nodeKinds.page).toBe(5);
    expect(aggregates.nodeKinds.entity).toBeGreaterThanOrEqual(1);
    expect(aggregates.nodeKinds.template).toBeGreaterThanOrEqual(1);
    expect(aggregates.orphanCount).toBe(0);
    expect(aggregates.weaklyConnectedComponents).toBeGreaterThanOrEqual(1);
    expect(aggregates.density).toBeGreaterThan(0);
  });

  it('returns zero density for a single node and handles an empty graph', () => {
    const single = buildLinkGraph(
      { nodes: [{ id: 'x', url: 'https://example.com/x', label: null, statusClass: '2xx', depth: 0, linkEquityPercentile: null }], edges: [] },
      { weighted: true, colorMode: 'status' }
    );
    expect(graphAggregates(single).density).toBe(0);

    const empty = buildLinkGraph({ nodes: [], edges: [] }, { weighted: true, colorMode: 'status' });
    const aggregates = graphAggregates(empty);
    expect(aggregates.nodeCount).toBe(0);
    expect(aggregates.weaklyConnectedComponents).toBe(0);
  });
});
