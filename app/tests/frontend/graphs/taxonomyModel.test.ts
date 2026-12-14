/**
 * URL taxonomy + primary content sections suite (WP-12-15, UI-14;
 * FS-CRAWL-001 §8.2 "site-structure tree by path" / "section treemap").
 * Pure transforms over locked URL summary rows.
 */

import { describe, expect, it } from 'vitest';
import {
  buildContentSections,
  buildUrlTaxonomy,
  flattenTaxonomy,
  sectionsTreemapData,
  taxonomyTreemapData
} from '../../../src/frontend/src/graphs/taxonomyModel';
import { urlFixtures } from './helpers';

describe('buildUrlTaxonomy', () => {
  it('counts URLs at every path prefix', () => {
    const root = buildUrlTaxonomy(urlFixtures);

    expect(root.path).toBe('/');
    expect(root.urlCount).toBe(4);
    expect(root.indexableCount).toBe(3);
    expect(root.errorCount).toBe(1);

    const pages = root.children.find((child) => child.segment === 'pages')!;
    expect(pages.path).toBe('/pages');
    expect(pages.urlCount).toBe(2);
    expect(pages.indexableCount).toBe(1);
    expect(pages.errorCount).toBe(1);

    const products = root.children.find((child) => child.segment === 'products')!;
    expect(products.urlCount).toBe(1);
    expect(products.children.map((child) => child.segment)).toEqual(['123']);
  });

  it('sorts children by segment and ignores query strings', () => {
    const root = buildUrlTaxonomy([
      { ...urlFixtures[0], canonicalUrl: 'https://example.com/b?x=1' },
      { ...urlFixtures[0], canonicalUrl: 'https://example.com/a' }
    ]);
    expect(root.children.map((child) => child.segment)).toEqual(['a', 'b']);
  });

  it('handles an empty set and unparseable URLs', () => {
    expect(buildUrlTaxonomy([]).urlCount).toBe(0);
    const root = buildUrlTaxonomy([{ ...urlFixtures[0], canonicalUrl: 'not a url' }]);
    expect(root.urlCount).toBe(1);
    expect(root.children).toEqual([]);
  });
});

describe('flattenTaxonomy', () => {
  it('emits depth-first rows with depth markers', () => {
    const rows = flattenTaxonomy(buildUrlTaxonomy(urlFixtures));
    expect(rows[0]).toMatchObject({ path: '/', depth: 0, urlCount: 4 });
    expect(rows.some((row) => row.path === '/pages' && row.depth === 1)).toBe(true);
    expect(rows.some((row) => row.path === '/products/123' && row.depth === 2)).toBe(true);
  });
});

describe('taxonomyTreemapData', () => {
  it('maps the tree to nested treemap data with URL-count areas', () => {
    const data = taxonomyTreemapData(buildUrlTaxonomy(urlFixtures));
    expect(data.map((datum) => datum.name)).toEqual(['/pages', '/products']);
    const pages = data.find((datum) => datum.name === '/pages')!;
    expect(pages.value).toBe(2);
    expect(pages.children?.map((child) => child.name)).toEqual([
      '/pages/broken.html',
      '/pages/orphan.html'
    ]);
    expect(data.find((datum) => datum.name === '/products')?.children?.[0]?.name).toBe('/products/123');
  });
});

describe('buildContentSections', () => {
  it('groups by first path segment with counts, mean depth and status mix', () => {
    const sections = buildContentSections(urlFixtures);

    expect(sections.map((section) => section.key)).toEqual(['pages', '(root)', 'products']);

    const pages = sections.find((section) => section.key === 'pages')!;
    expect(pages.label).toBe('/pages');
    expect(pages.urlCount).toBe(2);
    expect(pages.indexableCount).toBe(1);
    expect(pages.avgDepth).toBe(2);
    expect(pages.statusCounts).toEqual({ '2xx': 1, '4xx': 1 });

    const root = sections.find((section) => section.key === '(root)')!;
    expect(root.urlCount).toBe(1);
    expect(root.avgDepth).toBe(0);
  });

  it('sorts by URL count descending then key, and handles an empty set', () => {
    const sections = buildContentSections([
      { ...urlFixtures[0], canonicalUrl: 'https://example.com/z' },
      { ...urlFixtures[0], canonicalUrl: 'https://example.com/a' },
      { ...urlFixtures[0], canonicalUrl: 'https://example.com/a/one' }
    ]);
    expect(sections.map((section) => section.key)).toEqual(['a', 'z']);
    expect(buildContentSections([])).toEqual([]);
  });

  it('maps sections to treemap data', () => {
    const data = sectionsTreemapData(buildContentSections(urlFixtures));
    expect(data).toEqual([
      { name: '/pages', value: 2 },
      { name: '(root)', value: 1 },
      { name: '/products', value: 1 }
    ]);
  });
});
