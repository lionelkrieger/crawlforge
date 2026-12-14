/**
 * VisualizationPayloadConformanceTests (WP-12-15 contract test): the graph
 * payload handed to Sigma.js/Graphology and the layout worker, plus the
 * ECharts series options, conform to the locked frontend contracts and are
 * deterministic across builds. Runs against real fixtures, not hand shapes.
 */

import { describe, expect, it } from 'vitest';
import type { CrawlGraph } from '../../../src/frontend/src/graphs/graphModel';
import {
  applyPositions,
  buildLinkGraph,
  buildRelationshipGraph,
  buildSemanticGraph
} from '../../../src/frontend/src/graphs/graphModel';
import { runLayoutSync } from '../../../src/frontend/src/graphs/layoutClient';
import { healthTrendOption, treemapOption } from '../../../src/frontend/src/charts/chartTransforms';
import { buildContentSections, buildUrlTaxonomy, sectionsTreemapData, taxonomyTreemapData } from '../../../src/frontend/src/graphs/taxonomyModel';
import { clustersFixture, graphDataFixture, opportunitiesFixture, urlFixtures } from './helpers';

/** Wire shape a renderer/worker consumes: bounded node/edge attribute maps. */
function payload(graph: CrawlGraph) {
  return {
    nodes: graph.mapNodes((id, attributes) => ({ id, ...attributes })),
    // The generated edge id is process-local (graphology counter); the
    // renderer/worker identity is source+target+kind.
    edges: graph.mapEdges((_edge, attributes, source, target) => ({ source, target, ...attributes }))
  };
}

const KNOWN_NODE_KINDS = new Set(['page', 'entity', 'template']);
const KNOWN_EDGE_KINDS = new Set(['link', 'similarity', 'opportunity', 'member', 'template']);

function assertGraphConforms(graph: CrawlGraph): void {
  graph.forEachNode((nodeId, attributes) => {
    expect(typeof nodeId).toBe('string');
    expect(typeof attributes.x).toBe('number');
    expect(typeof attributes.y).toBe('number');
    expect(Number.isFinite(attributes.x)).toBe(true);
    expect(Number.isFinite(attributes.y)).toBe(true);
    expect(typeof attributes.size).toBe('number');
    expect(attributes.size).toBeGreaterThan(0);
    expect(typeof attributes.color).toBe('string');
    expect(attributes.color).toMatch(/^#[0-9a-f]{6}$/i);
    expect(typeof attributes.label).toBe('string');
    expect(typeof attributes.url).toBe('string');
    expect(typeof attributes.depth).toBe('number');
    expect(KNOWN_NODE_KINDS.has(attributes.kind)).toBe(true);
    expect(typeof attributes.orphan).toBe('boolean');
    expect(attributes.zone === null || typeof attributes.zone === 'string').toBe(true);
  });

  graph.forEachEdge((edgeId, attributes, source, target) => {
    expect(graph.hasNode(source)).toBe(true);
    expect(graph.hasNode(target)).toBe(true);
    expect(source).not.toBe(target);
    expect(typeof edgeId).toBe('string');
    expect(typeof attributes.weight).toBe('number');
    expect(Number.isFinite(attributes.weight)).toBe(true);
    expect(typeof attributes.size).toBe('number');
    expect(attributes.color).toMatch(/^#[0-9a-f]{6}$/i);
    expect(KNOWN_EDGE_KINDS.has(attributes.kind)).toBe(true);
  });
}

describe('graph payload conformance', () => {
  it('the locked GraphData fixture carries the contract members', () => {
    expect(graphDataFixture.totalNodeCount).toBeGreaterThanOrEqual(graphDataFixture.nodes.length);
    expect(graphDataFixture.totalEdgeCount).toBeGreaterThanOrEqual(graphDataFixture.edges.length);
    expect(typeof graphDataFixture.truncated).toBe('boolean');
    for (const node of graphDataFixture.nodes) {
      expect(typeof node.id).toBe('string');
      expect(typeof node.url).toBe('string');
      expect(typeof node.depth).toBe('number');
      expect(node.statusClass === null || typeof node.statusClass === 'string').toBe(true);
      expect(node.linkEquityPercentile === null || typeof node.linkEquityPercentile === 'number').toBe(true);
    }
    for (const edge of graphDataFixture.edges) {
      expect(typeof edge.source).toBe('string');
      expect(typeof edge.target).toBe('string');
      expect(edge.weight === null || typeof edge.weight === 'number').toBe(true);
    }
  });

  it.each([
    ['link', (): CrawlGraph => buildLinkGraph(graphDataFixture, { weighted: true, colorMode: 'zone' })],
    ['semantic', (): CrawlGraph => buildSemanticGraph(clustersFixture, opportunitiesFixture, { showOpportunities: true })],
    ['relationship', (): CrawlGraph => buildRelationshipGraph({ nodes: graphDataFixture.nodes, edges: graphDataFixture.edges, clusters: clustersFixture }).graph]
  ])('the %s graph conforms to the renderer payload contract', (_name, build) => {
    assertGraphConforms(build());
  });

  it('graph payloads are deterministic across builds', () => {
    const build = () => buildRelationshipGraph({ nodes: graphDataFixture.nodes, edges: graphDataFixture.edges, clusters: clustersFixture }).graph;
    expect(JSON.stringify(payload(build()))).toBe(JSON.stringify(payload(build())));
  });

  it('layout positions are finite and applicable to the payload', () => {
    const graph = buildLinkGraph(graphDataFixture, { weighted: true, colorMode: 'status' });
    const result = runLayoutSync(graph, { weighted: true, iterations: 40 });
    applyPositions(graph, result.positions);
    assertGraphConforms(graph);
  });
});

describe('chart option conformance', () => {
  it('taxonomy treemap conforms to the ECharts treemap series contract', () => {
    const option = treemapOption(taxonomyTreemapData(buildUrlTaxonomy(urlFixtures)), 'URL taxonomy', 'path tree') as {
      series?: { type?: string; data?: unknown[] }[];
    };
    expect(option.series?.[0]?.type).toBe('treemap');
    expect(Array.isArray(option.series?.[0]?.data)).toBe(true);
  });

  it('sections treemap and health trend series conform', () => {
    const sections = treemapOption(sectionsTreemapData(buildContentSections(urlFixtures)), 'Sections', 'first segment') as {
      series?: { type?: string }[];
    };
    expect(sections.series?.[0]?.type).toBe('treemap');

    const trend = healthTrendOption([
      { label: 'audit-1', value: 61 },
      { label: 'audit-2', value: 70 }
    ]) as { series?: { type?: string; data?: unknown[] }[] };
    expect(trend.series?.[0]?.type).toBe('line');
    expect(trend.series?.[0]?.data).toEqual([61, 70]);
  });
});
