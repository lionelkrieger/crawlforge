/**
 * URL taxonomy and primary content sections (WP-12-15, UI-14; FS-CRAWL-001
 * §8.2 Visualizations: "site-structure tree by path" and "section treemap by
 * URL count or weight"). Pure transforms over locked URL summary rows: no
 * DOM, no renderer, no fetching.
 *
 * @module graphs/taxonomyModel
 */

import type { UrlRecordSummary } from '../contracts/api/audits';
import type { TreemapDatum } from '../charts/chartTransforms';

/** One path node of the URL taxonomy tree. */
export interface TaxonomyNode {
  /** Path segment (`/` for the root). */
  readonly segment: string;
  /** Absolute path prefix (`/`, `/pages`, …). */
  readonly path: string;
  /** URLs at or below this prefix. */
  readonly urlCount: number;
  /** Indexable URLs at or below this prefix. */
  readonly indexableCount: number;
  /** 4xx/5xx URLs at or below this prefix. */
  readonly errorCount: number;
  /** Child prefixes, sorted by segment. */
  readonly children: readonly TaxonomyNode[];
}

/** One primary content section (first path segment). */
export interface ContentSection {
  readonly key: string;
  readonly label: string;
  readonly urlCount: number;
  readonly indexableCount: number;
  readonly avgDepth: number;
  readonly statusCounts: Readonly<Record<string, number>>;
}

/** True when the status class is an error (4xx/5xx). */
function isErrorStatus(statusClass: string): boolean {
  return statusClass === '4xx' || statusClass === '5xx';
}

/**
 * Groups URLs into a path-prefix taxonomy tree. Every prefix node counts the
 * URLs at or below it; the root covers all rows. Query strings are ignored
 * (path taxonomy); parse failures fall back to the root bucket.
 */
export function buildUrlTaxonomy(urls: readonly UrlRecordSummary[]): TaxonomyNode {
  interface MutableNode {
    segment: string;
    path: string;
    urlCount: number;
    indexableCount: number;
    errorCount: number;
    children: Map<string, MutableNode>;
  }

  const root: MutableNode = {
    segment: '/',
    path: '/',
    urlCount: 0,
    indexableCount: 0,
    errorCount: 0,
    children: new Map()
  };

  for (const url of urls) {
    let pathname: string;
    try {
      pathname = new URL(url.canonicalUrl).pathname;
    } catch {
      pathname = '/';
    }
    const segments = pathname.split('/').filter((segment) => segment.length > 0);
    const error = isErrorStatus(url.statusClass);

    root.urlCount += 1;
    if (url.indexable) root.indexableCount += 1;
    if (error) root.errorCount += 1;

    let current = root;
    let prefix = '';
    for (const segment of segments) {
      prefix += `/${segment}`;
      let child = current.children.get(segment);
      if (!child) {
        child = {
          segment,
          path: prefix,
          urlCount: 0,
          indexableCount: 0,
          errorCount: 0,
          children: new Map()
        };
        current.children.set(segment, child);
      }
      child.urlCount += 1;
      if (url.indexable) child.indexableCount += 1;
      if (error) child.errorCount += 1;
      current = child;
    }
  }

  const freeze = (node: MutableNode): TaxonomyNode => ({
    segment: node.segment,
    path: node.path,
    urlCount: node.urlCount,
    indexableCount: node.indexableCount,
    errorCount: node.errorCount,
    children: [...node.children.values()]
      .sort((a, b) => (a.segment < b.segment ? -1 : a.segment > b.segment ? 1 : 0))
      .map(freeze)
  });

  return freeze(root);
}

/** Flattens the taxonomy tree into indented path rows (depth-first). */
export function flattenTaxonomy(root: TaxonomyNode): readonly { path: string; depth: number; urlCount: number; indexableCount: number; errorCount: number }[] {
  const rows: { path: string; depth: number; urlCount: number; indexableCount: number; errorCount: number }[] = [];
  const visit = (node: TaxonomyNode, depth: number): void => {
    rows.push({ path: node.path, depth, urlCount: node.urlCount, indexableCount: node.indexableCount, errorCount: node.errorCount });
    for (const child of node.children) visit(child, depth + 1);
  };
  visit(root, 0);
  return rows;
}

/** Treemap datum for the taxonomy tree (area = URL count). */
export function taxonomyTreemapData(root: TaxonomyNode): readonly TreemapDatum[] {
  return root.children.map(function toDatum(node): TreemapDatum {
    return {
      name: node.path,
      value: node.urlCount,
      ...(node.children.length > 0 ? { children: node.children.map(toDatum) } : {})
    };
  });
}

/**
 * Primary content sections: the first path segment of each URL (`(root)` for
 * `/`), with URL/indexable counts, mean crawl depth, and status distribution.
 * Sorted by URL count descending, then key.
 */
export function buildContentSections(urls: readonly UrlRecordSummary[]): readonly ContentSection[] {
  const sections = new Map<string, { depths: number[]; indexable: number; statuses: Record<string, number> }>();
  for (const url of urls) {
    let key = '(root)';
    try {
      const segments = new URL(url.canonicalUrl).pathname.split('/').filter((segment) => segment.length > 0);
      if (segments.length > 0) key = segments[0];
    } catch {
      // Unparseable URLs fold into the root section.
    }
    const entry = sections.get(key) ?? { depths: [], indexable: 0, statuses: {} };
    entry.depths.push(url.depth);
    if (url.indexable) entry.indexable += 1;
    entry.statuses[url.statusClass] = (entry.statuses[url.statusClass] ?? 0) + 1;
    sections.set(key, entry);
  }

  return [...sections.entries()]
    .map(([key, entry]): ContentSection => ({
      key,
      label: key === '(root)' ? '(root)' : `/${key}`,
      urlCount: entry.depths.length,
      indexableCount: entry.indexable,
      avgDepth: Math.round((entry.depths.reduce((sum, depth) => sum + depth, 0) / entry.depths.length) * 100) / 100,
      statusCounts: entry.statuses
    }))
    .sort((a, b) => b.urlCount - a.urlCount || (a.key < b.key ? -1 : 1));
}

/** Treemap datum for content sections (area = URL count). */
export function sectionsTreemapData(sections: readonly ContentSection[]): readonly TreemapDatum[] {
  return sections.map((section) => ({ name: section.label, value: section.urlCount }));
}
