/**
 * SpecialistSurfaceConformanceTests (WP-12-08 contract test): every content
 * specialist loader reads its locked route template(s) through the typed
 * loopback client and projects the contract DTO fields; offline loaders
 * degrade to a diagnostic instead of throwing.
 */

import { describe, expect, it } from 'vitest';
import {
  loadEquitySurface,
  loadMatrixSurface,
  loadNgramSurface,
  loadScoresSurface,
  loadSegmentOptions,
  loadSemanticSurface,
  loadStructuredDataSurface,
  loadTechnologySurface,
  loadWafSurface
} from '../../../src/frontend/src/surfaces/specialist/content/contentData';
import { fakeApiClient } from './helpers';
import { specialistRoutes } from './helpers';

const AUDIT_ID = '2';

describe('content specialist loaders conform to the locked routes', () => {
  it('n-gram loader reads frequencies, cannibalization and gaps', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadNgramSurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(4);
    expect(data.cannibalization).toHaveLength(1);
    expect(data.gaps).toHaveLength(1);
    expect(calls.some((call) => call.url.includes(`/api/audits/${AUDIT_ID}/ngrams?`))).toBe(true);
    expect(calls.some((call) => call.url.includes('/ngrams/cannibalization'))).toBe(true);
    expect(calls.some((call) => call.url.includes('/ngrams/gaps'))).toBe(true);
  });

  it('semantic loader reads opportunities and clusters', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadSemanticSurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(3);
    expect(data.clusters).toHaveLength(1);
    expect(calls.some((call) => call.url.includes('/semantics/link-opportunities'))).toBe(true);
    expect(calls.some((call) => call.url.includes('/semantics/clusters'))).toBe(true);
  });

  it('structured-data loader filters findings by category and joins URLs', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadStructuredDataSurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(2);
    expect(data.urls).toHaveLength(4);
    const findingsCall = calls.find((call) => call.url.includes('/findings'));
    expect(findingsCall?.url).toContain('category=structured-data');
  });

  it('technology loader reads the technologies route', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadTechnologySurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(3);
    expect(calls.some((call) => call.url.includes(`/api/audits/${AUDIT_ID}/technologies`))).toBe(true);
  });

  it('scores loader reads the scores route', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadScoresSurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.scores?.overall).toBe(78.4);
    expect(calls.some((call) => call.url.includes(`/api/audits/${AUDIT_ID}/scores`))).toBe(true);
  });

  it('equity loader reads links and URLs with a bounded drain', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadEquitySurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(3);
    expect(data.urls).toHaveLength(4);
    expect(data.truncated).toBe(false);
    expect(calls.some((call) => call.url.includes(`/api/audits/${AUDIT_ID}/links`))).toBe(true);
  });

  it('matrix loader reads the redirect-matrix results route', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadMatrixSurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(6);
    expect(calls.some((call) => call.url.includes('/redirect-matrix/results'))).toBe(true);
  });

  it('WAF loader reads blocks and summary', async () => {
    const { api, calls } = fakeApiClient(specialistRoutes());
    const data = await loadWafSurface(api, AUDIT_ID);

    expect(data.error).toBeNull();
    expect(data.rows).toHaveLength(2);
    expect(data.summary?.blockRate).toBe(0.125);
    expect(calls.some((call) => call.url.includes('/waf-blocks/summary'))).toBe(true);
    expect(calls.some((call) => call.url.includes(`/api/audits/${AUDIT_ID}/waf-blocks?`))).toBe(true);
  });

  it('segment options come from the audit URL tree', async () => {
    const { api } = fakeApiClient(specialistRoutes());
    const { segments, error } = await loadSegmentOptions(api, AUDIT_ID);

    expect(error).toBeNull();
    expect(segments[0]).toEqual({ segment: 'pages', count: 2 });
    expect(segments.map((option) => option.segment)).toEqual(['pages', '(root)', 'blog']);
  });
});

describe('offline content specialist loaders', () => {
  it('every loader degrades to a diagnostic with no rows', async () => {
    const loaders = [
      loadNgramSurface(null, null),
      loadSemanticSurface(null, null),
      loadStructuredDataSurface(null, null),
      loadTechnologySurface(null, null),
      loadEquitySurface(null, null),
      loadMatrixSurface(null, null),
      loadWafSurface(null, null)
    ];
    const results = await Promise.all(loaders);
    for (const result of results) {
      expect(result.rows).toEqual([]);
      expect(result.error).toContain('Backend disconnected');
    }

    const scores = await loadScoresSurface(null, null);
    expect(scores.scores).toBeNull();
    expect(scores.error).toContain('Backend disconnected');
  });
});
