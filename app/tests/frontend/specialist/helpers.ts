/**
 * Shared fixtures + route table for the content-specialist suites (WP-12-08).
 * Shapes copy the locked frontend DTOs (ngrams, semantics, content,
 * audits, redirect-matrix, waf, projects) so views run over real wire JSON.
 */

import type { AuditScores, Finding, LinkEdge, UrlRecordSummary } from '../../../src/frontend/src/contracts/api/audits';
import type { CannibalizationPage, NgramCannibalizationCluster, NgramRow, TopicalGap } from '../../../src/frontend/src/contracts/api/ngrams';
import type { LinkOpportunity, SemanticCluster } from '../../../src/frontend/src/contracts/api/semantics';
import type { TechnologyDetection } from '../../../src/frontend/src/contracts/api/content';
import type { RedirectMatrixResult } from '../../../src/frontend/src/contracts/api/redirect-matrix';
import type { WafBlock, WafBlocksSummary } from '../../../src/frontend/src/contracts/api/waf';

export { byTestId, changeValue, click, fakeApiClient, flush, render } from '../charts/helpers';
export { installGridStubs, primeGrid } from '../grid/helpers';

/** URL summaries for two segments plus a root page. */
export const urlFixtures: readonly UrlRecordSummary[] = [
  { id: 'u1', canonicalUrl: 'https://example.com/', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 0, indexable: true, title: 'Home' },
  { id: 'u2', canonicalUrl: 'https://example.com/pages/structured-data.html', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 1, indexable: true, title: 'Structured' },
  { id: 'u3', canonicalUrl: 'https://example.com/pages/thin.html', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 2, indexable: true, title: 'Thin' },
  { id: 'u4', canonicalUrl: 'https://example.com/blog/post-1', statusCode: 404, statusClass: '4xx', contentType: 'text/html', depth: 3, indexable: false, title: 'Missing' }
];

/** N-gram rows across the 4-zone model. */
export const ngramFixtures: readonly NgramRow[] = [
  { ngram: 'running shoes', n: 2, zone: 'title', count: 40, density: 0.4 },
  { ngram: 'running shoes', n: 2, zone: 'body', count: 120, density: 0.6 },
  { ngram: 'trail running', n: 2, zone: 'headings', count: 25, density: 0.2 },
  { ngram: 'hiking boots', n: 2, zone: 'links', count: 60, density: 0.3 }
];

/** Cannibalization cluster for `running shoes`. */
export const cannibalizationFixtures: readonly NgramCannibalizationCluster[] = [
  {
    ngram: 'running shoes',
    pages: [
      { urlId: 'u2', canonicalUrl: 'https://example.com/pages/structured-data.html', occurrences: 8 },
      { urlId: 'u3', canonicalUrl: 'https://example.com/pages/thin.html', occurrences: 3 }
    ] as readonly CannibalizationPage[]
  }
];

/** Topical gap rows. */
export const gapFixtures: readonly TopicalGap[] = [
  { ngram: 'waterproof jackets', observedCount: 2, expectedCount: 20, gapScore: 0.9 }
];

/** Semantic link opportunities across the three bands. */
export const opportunityFixtures: readonly LinkOpportunity[] = [
  { sourceUrlId: 'u2', sourceCanonicalUrl: 'https://example.com/pages/structured-data.html', targetUrlId: 'u3', targetCanonicalUrl: 'https://example.com/pages/thin.html', similarity: 0.91, anchorSuggestion: 'thin content' },
  { sourceUrlId: 'u3', sourceCanonicalUrl: 'https://example.com/pages/thin.html', targetUrlId: 'u4', targetCanonicalUrl: 'https://example.com/blog/post-1', similarity: 0.66, anchorSuggestion: null },
  { sourceUrlId: 'u4', sourceCanonicalUrl: 'https://example.com/blog/post-1', targetUrlId: 'u1', targetCanonicalUrl: 'https://example.com/', similarity: 0.42, anchorSuggestion: 'home' }
];

/** Semantic clusters. */
export const clusterFixtures: readonly SemanticCluster[] = [
  { clusterId: 'c1', label: 'Pages', centroidUrlId: 'u2', members: [
    { urlId: 'u2', canonicalUrl: 'https://example.com/pages/structured-data.html', similarity: 1 },
    { urlId: 'u3', canonicalUrl: 'https://example.com/pages/thin.html', similarity: 0.88 }
  ] }
];

/** Structured-data findings (one error, one warning, one unrelated finding). */
export const findingFixtures: readonly Finding[] = [
  { id: 'f1', ruleKey: 'structured-data.invalid-property', severity: 'error', category: 'structured-data', urlId: 'u2', message: 'Unknown property "rating" on Article.', evidence: null },
  { id: 'f2', ruleKey: 'structured-data.missing-required', severity: 'warning', category: 'structured-data', urlId: 'u3', message: 'Missing required property "headline".', evidence: null },
  { id: 'f3', ruleKey: 'content.thin', severity: 'notice', category: 'content', urlId: 'u3', message: 'Thin content.', evidence: null }
];

/** Technology detections. */
export const technologyFixtures: readonly TechnologyDetection[] = [
  { name: 'React', category: 'JavaScript frameworks', confidence: 0.92, version: '19.3.1', urlId: null, evidence: 'react root' },
  { name: 'Vite', category: 'Build tools', confidence: 0.71, version: null, urlId: null, evidence: 'module preload' },
  { name: 'Mantine', category: 'UI frameworks', confidence: 0.64, version: '8.3.18', urlId: 'u1', evidence: 'data-mantine' }
];

/** Scores payload. */
export const scoresFixture: AuditScores = {
  overall: 78.4,
  categories: [
    { category: 'content', score: 82.5, findingCount: 10 },
    { category: 'crawl', score: 71, findingCount: 8 }
  ]
};

/** Link edges with DOM zones and weighted equity. */
export const linkFixtures: readonly LinkEdge[] = [
  { sourceUrlId: 'u1', targetUrlId: 'u2', sourceUrl: 'https://example.com/', targetUrl: 'https://example.com/pages/structured-data.html', internal: true, anchorText: 'a', domZone: 'nav', equityWeight: 0.7, weightedEquity: 1.4 },
  { sourceUrlId: 'u3', targetUrlId: 'u2', sourceUrl: 'https://example.com/pages/thin.html', targetUrl: 'https://example.com/pages/structured-data.html', internal: true, anchorText: 'b', domZone: 'content', equityWeight: 0.9, weightedEquity: 0.9 },
  { sourceUrlId: 'u1', targetUrlId: 'u3', sourceUrl: 'https://example.com/', targetUrl: 'https://example.com/pages/thin.html', internal: true, anchorText: 'c', domZone: 'footer', equityWeight: 0.1, weightedEquity: 0.2 }
];

/** Redirect matrix results across the five tiers plus unverifiable. */
export const matrixFixtures: readonly RedirectMatrixResult[] = [
  { urlId: 'm1', sourceUrl: 'https://example.com/old-1', expectedTargetUrl: 'https://example.com/new-1', verdict: 'redirect-matrix.pass', hopChain: [], canonicalUrl: 'https://example.com/new-1', evidence: null },
  { urlId: 'm2', sourceUrl: 'https://example.com/old-2', expectedTargetUrl: 'https://example.com/new-2', verdict: 'redirect-matrix.target-mismatch', hopChain: [], canonicalUrl: null, evidence: 'landed elsewhere' },
  { urlId: 'm3', sourceUrl: 'https://example.com/old-3', expectedTargetUrl: 'https://example.com/new-3', verdict: 'redirect-matrix.final-non-200', hopChain: [], canonicalUrl: null, evidence: 'final 404' },
  { urlId: 'm4', sourceUrl: 'https://example.com/old-4', expectedTargetUrl: 'https://example.com/new-4', verdict: 'redirect-matrix.chain-exceeded', hopChain: [], canonicalUrl: null, evidence: 'loop' },
  { urlId: 'm5', sourceUrl: 'https://example.com/old-5', expectedTargetUrl: 'https://example.com/new-5', verdict: 'redirect-matrix.canonical-mismatch', hopChain: [], canonicalUrl: 'https://example.com/other', evidence: 'canonical differs' },
  { urlId: 'm6', sourceUrl: 'https://example.com/old-6', expectedTargetUrl: 'https://example.com/new-6', verdict: 'unverifiable', hopChain: [], canonicalUrl: null, evidence: 'waf-challenge' }
];

/** WAF blocks. */
export const wafBlockFixtures: readonly WafBlock[] = [
  { urlId: 'u2', canonicalUrl: 'https://example.com/pages/structured-data.html', provider: 'cloudflare', challengeClass: 'js', confidence: 0.9, signatureKey: 'cf-js', evidence: null, detectedAt: '2026-11-14T10:00:00Z' },
  { urlId: 'u3', canonicalUrl: 'https://example.com/pages/thin.html', provider: 'akamai', challengeClass: 'captcha', confidence: 0.8, signatureKey: null, evidence: null, detectedAt: '2026-11-14T10:01:00Z' }
];

/** WAF summary. */
export const wafSummaryFixture: WafBlocksSummary = {
  totalBlocked: 2,
  blockRate: 0.125,
  byProvider: { cloudflare: 1, akamai: 1 },
  byChallengeClass: { js: 1, captcha: 1 }
};

/** Route table covering every content-specialist read route. */
export function specialistRoutes(overrides: Record<string, (call: { url: string; method: string; body: string | null }) => unknown> = {}) {
  const page = <T,>(rows: readonly T[], call: { url: string }) => {
    const query = new URL(call.url, 'http://127.0.0.1').searchParams;
    const offset = Number(query.get('offset') ?? '0');
    const limit = Number(query.get('limit') ?? '200');
    return { data: rows.slice(offset, offset + limit), pagination: { offset, limit, total: rows.length } };
  };
  return {
    '/ngrams/cannibalization': (call: { url: string }) => page(cannibalizationFixtures, call),
    '/ngrams/gaps': (call: { url: string }) => page(gapFixtures, call),
    '/ngrams': (call: { url: string }) => page(ngramFixtures, call),
    '/semantics/link-opportunities': (call: { url: string }) => page(opportunityFixtures, call),
    '/semantics/clusters': (call: { url: string }) => page(clusterFixtures, call),
    '/technologies': (call: { url: string }) => page(technologyFixtures, call),
    '/scores': () => ({ data: scoresFixture }),
    '/findings': (call: { url: string }) => {
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      const category = query.get('category');
      const matched = findingFixtures.filter((finding) => !category || finding.category === category);
      return page(matched, call);
    },
    '/urls': (call: { url: string }) => page(urlFixtures, call),
    '/links': (call: { url: string }) => page(linkFixtures, call),
    '/redirect-matrix/results': (call: { url: string }) => page(matrixFixtures, call),
    '/waf-blocks/summary': () => ({ data: wafSummaryFixture }),
    '/waf-blocks': (call: { url: string }) => page(wafBlockFixtures, call),
    '/suppressions/accessibility.image-alt': () => ({
      data: { key: 'accessibility.image-alt', projectId: '1', ruleKey: 'accessibility.image-alt', scope: null, suppressed: false, createdAt: '2026-11-14T10:00:00Z' }
    }),
    '/suppressions': () => ({
      data: { key: 'seo.meta-description', projectId: '1', ruleKey: 'seo.meta-description', scope: { urlPattern: '/pages/*' }, suppressed: true, createdAt: '2026-11-14T10:00:00Z' }
    }),
    ...overrides
  };
}
