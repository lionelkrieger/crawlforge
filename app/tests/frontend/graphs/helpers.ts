/**
 * Shared helpers for the visualization-window suites (WP-12-15): locked graph
 * fixtures, URL summary rows for taxonomy/sections, and the mock renderer,
 * worker and chart ports (jsdom never touches WebGL or canvas).
 */

import type { UrlRecordSummary } from '../../../src/frontend/src/contracts/api/audits';

export {
  createFakeWorkerFactory,
  createMockChartFactory,
  createMockGraphFactory,
  clustersFixture,
  graphDataFixture,
  opportunitiesFixture
} from '../charts/helpers';

export { byTestId, click, flush, render } from '../charts/helpers';

/** Believably shaped URL summary rows spanning two top-level sections. */
export const urlFixtures: readonly UrlRecordSummary[] = [
  {
    id: 'u1',
    canonicalUrl: 'https://example.com/',
    statusCode: 200,
    statusClass: '2xx',
    contentType: 'text/html',
    depth: 0,
    indexable: true,
    title: 'Home'
  },
  {
    id: 'u2',
    canonicalUrl: 'https://example.com/pages/orphan.html',
    statusCode: 200,
    statusClass: '2xx',
    contentType: 'text/html',
    depth: 2,
    indexable: true,
    title: 'Orphan'
  },
  {
    id: 'u3',
    canonicalUrl: 'https://example.com/pages/broken.html',
    statusCode: 404,
    statusClass: '4xx',
    contentType: 'text/html',
    depth: 2,
    indexable: false,
    title: 'Broken'
  },
  {
    id: 'u4',
    canonicalUrl: 'https://example.com/products/123',
    statusCode: 200,
    statusClass: '2xx',
    contentType: 'text/html',
    depth: 1,
    indexable: true,
    title: 'Product'
  }
];
