/**
 * Pure graph-model transforms (FS-CRAWL-001 §8.5, FS-CRAWL-002 §8.5/§12.9):
 * bounded graph payloads → graphology models for sigma. Node size encodes
 * internal link-equity percentile; color encodes status class or crawl
 * depth; weighted mode honors dom_zone equity weights (the server's
 * equityWeight carries the zone weight; unweighted mode counts every link
 * as 1). Semantic cluster + opportunity overlays are additive edge kinds.
 * No DOM, no renderer imports.
 *
 * @module graphs/graphModel
 */

import { DirectedGraph } from 'graphology';
import type { GraphEdge, GraphNode, LinkEdge } from '../contracts/api/audits';
import type { LinkOpportunity, SemanticCluster } from '../contracts/api/semantics';
import { categoryColor, depthColor, statusColors } from '../charts/chartTheme';

/** Node kinds in the visualization window (pages plus relationship layers). */
export type GraphNodeKind = 'page' | 'entity' | 'template';

/** Edge kinds across the link, semantic and relationship graphs. */
export type GraphEdgeKind = 'link' | 'similarity' | 'opportunity' | 'member' | 'template';

/** Node attributes carried into sigma (x/y/size/color/label are sigma's). */
export interface GraphNodeAttributes {
  x: number;
  y: number;
  size: number;
  color: string;
  label: string;
  url: string;
  depth: number;
  statusClass: string | null;
  equityPercentile: number | null;
  clusterId: string | null;
  kind: GraphNodeKind;
  /** Dominant DOM zone of inbound links, when known (zone coloring). */
  zone: string | null;
  /** True when the crawl never linked to the node (orphan highlighting). */
  orphan: boolean;
  [key: string]: unknown;
}

/** Edge attributes carried into sigma. */
export interface GraphEdgeAttributes {
  weight: number;
  size: number;
  color: string;
  kind: GraphEdgeKind;
  type?: string;
  [key: string]: unknown;
}

/** The graph model type used across the graphs area. */
export type CrawlGraph = DirectedGraph<GraphNodeAttributes, GraphEdgeAttributes>;

/** Link-graph rendering options. */
export interface LinkGraphOptions {
  /** Weighted equity (dom_zone weights) vs unweighted link counts. */
  readonly weighted: boolean;
  /** Coloring mode; `zone` uses the dominant DOM zone of inbound links. */
  readonly colorMode: 'status' | 'depth' | 'zone';
  /** Explicit orphan ids (overrides in-degree derivation when supplied). */
  readonly orphanIds?: ReadonlySet<string>;
  /** Per-node DOM zone (explorer link rows supply it through their edges). */
  readonly zoneByNode?: ReadonlyMap<string, string>;
}

/** Deterministic palette for known DOM zones (unknown zones hash into it). */
const ZONE_COLORS: Readonly<Record<string, string>> = {
  header: '#5c7cfa',
  nav: '#22b8cf',
  navigation: '#22b8cf',
  content: '#51cf66',
  main: '#51cf66',
  body: '#fcc419',
  footer: '#868e96',
  aside: '#cc5de8',
  sidebar: '#cc5de8'
};

/** Stable non-negative hash of a zone key. */
function zoneHash(zone: string): number {
  let hash = 0;
  for (let index = 0; index < zone.length; index += 1) {
    hash = (hash * 31 + zone.charCodeAt(index)) | 0;
  }
  return Math.abs(hash);
}

/** Color for a DOM zone (deterministic; neutral when unknown). */
export function zoneColor(zone: string | null | undefined): string {
  if (!zone) return '#8b9ab3';
  return ZONE_COLORS[zone.toLowerCase()] ?? categoryColor(zoneHash(zone) % 10);
}

/** Equity weight for an explorer link edge (zone-weighted vs unweighted). */
export function linkEdgeWeight(edge: LinkEdge, weighted: boolean): number {
  if (!weighted) return 1;
  return edge.equityWeight ?? 1;
}

/** Node size from equity percentile (3..12 px radius). */
export function nodeSizeFromPercentile(percentile: number | null): number {
  const clamped = Math.max(0, Math.min(100, percentile ?? 0));
  return 3 + (9 * clamped) / 100;
}

/** Short display label from a URL (path tail, host for roots). */
export function urlLabel(url: string): string {
  try {
    const parsed = new URL(url);
    const path = parsed.pathname.replace(/\/+$/, '');
    if (path === '') return parsed.host;
    const segments = path.split('/').filter((segment) => segment.length > 0);
    return segments[segments.length - 1] ?? parsed.host;
  } catch {
    return url;
  }
}

/** Deterministic circular seed positions (layout worker refines them). */
function seedPosition(index: number, total: number): { x: number; y: number } {
  const angle = (2 * Math.PI * index) / Math.max(1, total);
  const radius = 10 + Math.sqrt(Math.max(1, total));
  return { x: Math.cos(angle) * radius, y: Math.sin(angle) * radius };
}

function nodeColor(node: GraphNode, colorMode: 'status' | 'depth'): string {
  if (colorMode === 'depth') return depthColor(node.depth);
  return (node.statusClass ? statusColors[node.statusClass] : undefined) ?? '#8b9ab3';
}

/** Builds the internal link-network graph from a sampled payload. */
export function buildLinkGraph(
  data: { readonly nodes: readonly GraphNode[]; readonly edges: readonly GraphEdge[] },
  options: LinkGraphOptions
): CrawlGraph {
  const graph: CrawlGraph = new DirectedGraph();
  data.nodes.forEach((node, index) => {
    const seed = seedPosition(index, data.nodes.length);
    const zone = options.zoneByNode?.get(node.id) ?? null;
    graph.addNode(node.id, {
      x: seed.x,
      y: seed.y,
      size: nodeSizeFromPercentile(node.linkEquityPercentile),
      color: options.colorMode === 'zone' ? zoneColor(zone) : nodeColor(node, options.colorMode === 'depth' ? 'depth' : 'status'),
      label: urlLabel(node.url),
      url: node.url,
      depth: node.depth,
      statusClass: node.statusClass,
      equityPercentile: node.linkEquityPercentile,
      clusterId: null,
      kind: 'page',
      zone,
      orphan: options.orphanIds?.has(node.id) ?? false
    });
  });

  const inDegree = new Map<string, number>();
  for (const edge of data.edges) {
    if (!graph.hasNode(edge.source) || !graph.hasNode(edge.target)) continue;
    if (graph.hasEdge(edge.source, edge.target)) continue;
    const weight = options.weighted ? edge.weight ?? 1 : 1;
    graph.addEdge(edge.source, edge.target, {
      weight,
      size: options.weighted ? Math.min(4, 0.5 + weight) : 0.6,
      color: '#3d4a63',
      kind: 'link'
    });
    inDegree.set(edge.target, (inDegree.get(edge.target) ?? 0) + 1);
  }

  // Orphan highlighting: an explicitly supplied set wins; otherwise a
  // non-root page with zero inbound links in this graph is a true orphan.
  graph.forEachNode((nodeId, attributes) => {
    const orphan = options.orphanIds
      ? options.orphanIds.has(nodeId)
      : attributes.depth > 0 && (inDegree.get(nodeId) ?? 0) === 0;
    if (orphan !== attributes.orphan || (orphan && attributes.color === '#8b9ab3')) {
      graph.mergeNodeAttributes(nodeId, {
        orphan,
        ...(orphan ? { color: ORPHAN_COLOR } : {})
      });
    }
  });
  return graph;
}

/** Reserved orphan highlight color (ring/label accent in the renderer). */
export const ORPHAN_COLOR = '#ff6b6b';

/** Builds the link graph from explorer link edges (zone-weighted equity). */
export function buildLinkGraphFromExplorer(
  nodes: readonly GraphNode[],
  edges: readonly LinkEdge[],
  options: LinkGraphOptions
): CrawlGraph {
  const mapped: GraphEdge[] = edges.map((edge) => ({
    source: edge.sourceUrlId,
    target: edge.targetUrlId,
    weight: linkEdgeWeight(edge, options.weighted)
  }));
  // The first observed DOM zone per target is the node's dominant zone.
  const zoneByNode = new Map<string, string>();
  for (const edge of edges) {
    if (edge.domZone && !zoneByNode.has(edge.targetUrlId)) {
      zoneByNode.set(edge.targetUrlId, edge.domZone);
    }
  }
  return buildLinkGraph({ nodes, edges: mapped }, { ...options, zoneByNode });
}

/** Semantic-graph options. */
export interface SemanticGraphOptions {
  /** Overlay recommended links (violet dashed edges). */
  readonly showOpportunities: boolean;
  /** Node budget (deterministic cap). */
  readonly maxNodes?: number;
}

/** Default semantic node budget. */
export const DEFAULT_SEMANTIC_MAX_NODES = 5_000;

/**
 * Builds the semantic similarity network: cluster members colored by
 * cluster, similarity edges to the centroid, and optional opportunity
 * overlay edges. Deterministic ordering (clusterId, urlId).
 */
export function buildSemanticGraph(
  clusters: readonly SemanticCluster[],
  opportunities: readonly LinkOpportunity[],
  options: SemanticGraphOptions
): CrawlGraph {
  const graph: CrawlGraph = new DirectedGraph();
  const maxNodes = options.maxNodes ?? DEFAULT_SEMANTIC_MAX_NODES;
  const clusterColor = new Map<string, string>();
  const sortedClusters = [...clusters].sort((a, b) => (a.clusterId < b.clusterId ? -1 : 1));
  sortedClusters.forEach((cluster, index) => {
    clusterColor.set(cluster.clusterId, categoryColor(index));
  });

  const members: { clusterId: string; urlId: string; url: string; similarity: number }[] = [];
  for (const cluster of sortedClusters) {
    for (const member of cluster.members) {
      members.push({
        clusterId: cluster.clusterId,
        urlId: member.urlId,
        url: member.canonicalUrl,
        similarity: member.similarity
      });
    }
  }
  members.sort((a, b) => (a.clusterId < b.clusterId ? -1 : a.clusterId > b.clusterId ? 1 : a.urlId < b.urlId ? -1 : 1));

  const kept = members.slice(0, Math.max(0, maxNodes));
  kept.forEach((member, index) => {
    if (graph.hasNode(member.urlId)) return;
    const seed = seedPosition(index, kept.length);
    graph.addNode(member.urlId, {
      x: seed.x,
      y: seed.y,
      size: 3 + 8 * Math.max(0, Math.min(1, member.similarity)),
      color: clusterColor.get(member.clusterId) ?? '#8b9ab3',
      label: urlLabel(member.url),
      url: member.url,
      depth: 0,
      statusClass: null,
      equityPercentile: null,
      clusterId: member.clusterId,
      kind: 'page',
      zone: null,
      orphan: false
    });
  });

  for (const cluster of sortedClusters) {
    const centroid = cluster.centroidUrlId ?? cluster.members[0]?.urlId;
    if (!centroid || !graph.hasNode(centroid)) continue;
    for (const member of cluster.members) {
      if (member.urlId === centroid || !graph.hasNode(member.urlId)) continue;
      if (graph.hasEdge(member.urlId, centroid)) continue;
      graph.addEdge(member.urlId, centroid, {
        weight: member.similarity,
        size: 0.5 + member.similarity,
        color: clusterColor.get(cluster.clusterId) ?? '#3d4a63',
        kind: 'similarity'
      });
    }
  }

  if (options.showOpportunities) {
    for (const opportunity of opportunities) {
      if (!graph.hasNode(opportunity.sourceUrlId) || !graph.hasNode(opportunity.targetUrlId)) continue;
      if (graph.hasEdge(opportunity.sourceUrlId, opportunity.targetUrlId)) continue;
      graph.addEdge(opportunity.sourceUrlId, opportunity.targetUrlId, {
        weight: opportunity.similarity,
        size: 1,
        color: '#ae3ec9',
        kind: 'opportunity',
        type: 'dashed'
      });
    }
  }
  return graph;
}

/** Applies worker layout positions onto the graph (immutable attribute merge). */
export function applyPositions(
  graph: CrawlGraph,
  positions: Readonly<Record<string, { x: number; y: number }>>
): void {
  for (const [nodeId, position] of Object.entries(positions)) {
    if (graph.hasNode(nodeId)) {
      graph.mergeNodeAttributes(nodeId, { x: position.x, y: position.y });
    }
  }
}

// ── Relationship graph (pages, links, entities, templates) ──────────────────

/** Input of the site relationship graph. */
export interface RelationshipGraphInput {
  readonly nodes: readonly GraphNode[];
  readonly edges: readonly GraphEdge[];
  /** Semantic clusters become entity nodes (membership edges). */
  readonly clusters?: readonly SemanticCluster[];
  /** Template key override; defaults to {@link templateKeyForUrl}. */
  readonly templateKey?: (url: string) => string;
}

/** Relationship graph bounds. */
export interface RelationshipGraphOptions {
  readonly maxNodes?: number;
  readonly maxEdges?: number;
}

/** Bounded relationship graph plus truncation metadata. */
export interface RelationshipGraphResult {
  readonly graph: CrawlGraph;
  readonly truncated: boolean;
}

/** Default relationship-graph node budget. */
export const DEFAULT_RELATIONSHIP_MAX_NODES = 20_000;

/**
 * Template key of a URL: the first path segments with volatile segments
 * collapsed (`/products/123` → `/products/:id`, `/pages/orphan.html` →
 * `/pages/:page`). Deterministic; never throws.
 */
export function templateKeyForUrl(url: string): string {
  let path: string;
  try {
    path = new URL(url).pathname;
  } catch {
    return '/';
  }
  const segments = path
    .split('/')
    .filter((segment) => segment.length > 0)
    .slice(0, 3)
    .map((segment) => {
      if (/^\d+$/.test(segment) || /^[0-9a-f]{8,}$/i.test(segment)) return ':id';
      if (/\.[a-z0-9]{2,5}$/i.test(segment)) return ':page';
      return segment;
    });
  return segments.length === 0 ? '/' : `/${segments.join('/')}`;
}

/**
 * Builds the site relationship graph: page nodes joined by internal link
 * edges, entity nodes from semantic clusters (page → entity membership),
 * and template nodes inferred from the URL tree (page → template). Bounded
 * deterministically: pages ranked by equity percentile first, then entity
 * and template layers; edges are kept only when both endpoints survive.
 */
export function buildRelationshipGraph(
  input: RelationshipGraphInput,
  options: RelationshipGraphOptions = {}
): RelationshipGraphResult {
  const maxNodes = Math.max(0, options.maxNodes ?? DEFAULT_RELATIONSHIP_MAX_NODES);
  const maxEdges = Math.max(0, options.maxEdges ?? maxNodes * 3);
  const graph: CrawlGraph = new DirectedGraph();
  const templateKey = input.templateKey ?? templateKeyForUrl;

  const rankedPages = [...input.nodes].sort(
    (a, b) =>
      (b.linkEquityPercentile ?? -1) - (a.linkEquityPercentile ?? -1) ||
      (a.id < b.id ? -1 : a.id > b.id ? 1 : 0)
  );
  const keptPages = rankedPages.slice(0, maxNodes);
  keptPages.forEach((node, index) => {
    const seed = seedPosition(index, Math.max(1, keptPages.length));
    graph.addNode(node.id, {
      x: seed.x,
      y: seed.y,
      size: nodeSizeFromPercentile(node.linkEquityPercentile),
      color: statusColors[node.statusClass ?? ''] ?? '#8b9ab3',
      label: urlLabel(node.url),
      url: node.url,
      depth: node.depth,
      statusClass: node.statusClass,
      equityPercentile: node.linkEquityPercentile,
      clusterId: null,
      kind: 'page',
      zone: null,
      orphan: false
    });
  });
  const keptPageIds = new Set(keptPages.map((node) => node.id));

  let edgeCount = 0;
  for (const edge of input.edges) {
    if (edgeCount >= maxEdges) break;
    if (!keptPageIds.has(edge.source) || !keptPageIds.has(edge.target)) continue;
    if (graph.hasEdge(edge.source, edge.target)) continue;
    graph.addEdge(edge.source, edge.target, {
      weight: edge.weight ?? 1,
      size: 0.6,
      color: '#3d4a63',
      kind: 'link'
    });
    edgeCount += 1;
  }

  // Entity layer: one node per semantic cluster, membership edges to pages.
  const sortedClusters = [...(input.clusters ?? [])].sort((a, b) => (a.clusterId < b.clusterId ? -1 : 1));
  sortedClusters.forEach((cluster, index) => {
    if (graph.order >= maxNodes || edgeCount >= maxEdges) return;
    const members = cluster.members.filter((member) => keptPageIds.has(member.urlId));
    if (members.length === 0) return;
    const entityId = `entity:${cluster.clusterId}`;
    const seed = seedPosition(index, Math.max(1, sortedClusters.length));
    graph.addNode(entityId, {
      x: seed.x,
      y: seed.y,
      size: 8,
      color: categoryColor(index),
      label: cluster.label ?? cluster.clusterId,
      url: '',
      depth: 0,
      statusClass: null,
      equityPercentile: null,
      clusterId: cluster.clusterId,
      kind: 'entity',
      zone: null,
      orphan: false
    });
    for (const member of members) {
      if (edgeCount >= maxEdges) break;
      if (graph.hasEdge(member.urlId, entityId)) continue;
      graph.addEdge(member.urlId, entityId, {
        weight: member.similarity,
        size: 0.5,
        color: categoryColor(index),
        kind: 'member'
      });
      edgeCount += 1;
    }
  });

  // Template layer: one node per inferred URL template, page → template edges.
  const templates = new Map<string, string[]>();
  for (const node of keptPages) {
    const key = templateKey(node.url);
    (templates.get(key) ?? templates.set(key, []).get(key)!).push(node.id);
  }
  const sortedTemplates = [...templates.keys()].sort();
  sortedTemplates.forEach((key, index) => {
    if (graph.order >= maxNodes || edgeCount >= maxEdges) return;
    const templateId = `template:${key}`;
    const seed = seedPosition(index, Math.max(1, sortedTemplates.length));
    graph.addNode(templateId, {
      x: seed.x,
      y: seed.y,
      size: 7,
      color: '#fcc419',
      label: key,
      url: '',
      depth: 0,
      statusClass: null,
      equityPercentile: null,
      clusterId: null,
      kind: 'template',
      zone: null,
      orphan: false
    });
    for (const pageId of templates.get(key) ?? []) {
      if (edgeCount >= maxEdges) break;
      if (graph.hasEdge(pageId, templateId)) continue;
      graph.addEdge(pageId, templateId, {
        weight: 1,
        size: 0.5,
        color: '#fcc419',
        kind: 'template'
      });
      edgeCount += 1;
    }
  });

  const truncated = keptPages.length < input.nodes.length || graph.order >= maxNodes || edgeCount >= maxEdges;
  return { graph, truncated };
}

// ── Whole-graph aggregates ─────────────────────────────────────────────────

/** Whole-graph aggregates surfaced above the visualization window. */
export interface GraphAggregates {
  readonly nodeCount: number;
  readonly edgeCount: number;
  readonly orphanCount: number;
  readonly density: number;
  readonly weaklyConnectedComponents: number;
  readonly nodeKinds: Readonly<Record<string, number>>;
  readonly edgeKinds: Readonly<Record<string, number>>;
  readonly zoneCounts: Readonly<Record<string, number>>;
  readonly statusCounts: Readonly<Record<string, number>>;
}

/** Computes bounded whole-graph aggregates (pure; no layout). */
export function graphAggregates(graph: CrawlGraph): GraphAggregates {
  const nodeKinds: Record<string, number> = {};
  const edgeKinds: Record<string, number> = {};
  const zoneCounts: Record<string, number> = {};
  const statusCounts: Record<string, number> = {};
  let orphanCount = 0;

  const parent = new Map<string, string>();
  const find = (id: string): string => {
    let root = id;
    while (parent.get(root) !== root) root = parent.get(root)!;
    while (parent.get(id) !== root) {
      const next = parent.get(id)!;
      parent.set(id, root);
      id = next;
    }
    return root;
  };

  graph.forEachNode((nodeId, attributes) => {
    parent.set(nodeId, nodeId);
    nodeKinds[attributes.kind] = (nodeKinds[attributes.kind] ?? 0) + 1;
    if (attributes.orphan) orphanCount += 1;
    if (attributes.zone) zoneCounts[attributes.zone] = (zoneCounts[attributes.zone] ?? 0) + 1;
    if (attributes.statusClass) statusCounts[attributes.statusClass] = (statusCounts[attributes.statusClass] ?? 0) + 1;
  });

  graph.forEachEdge((_edgeId, attributes, source, target) => {
    edgeKinds[attributes.kind] = (edgeKinds[attributes.kind] ?? 0) + 1;
    const sourceRoot = find(source);
    const targetRoot = find(target);
    if (sourceRoot !== targetRoot) parent.set(sourceRoot, targetRoot);
  });

  const roots = new Set<string>();
  for (const nodeId of parent.keys()) roots.add(find(nodeId));

  const nodeCount = graph.order;
  const edgeCount = graph.size;
  const density = nodeCount < 2 ? 0 : Math.round((edgeCount / (nodeCount * (nodeCount - 1))) * 10000) / 10000;

  return {
    nodeCount,
    edgeCount,
    orphanCount,
    density,
    weaklyConnectedComponents: roots.size,
    nodeKinds,
    edgeKinds,
    zoneCounts,
    statusCounts
  };
}
