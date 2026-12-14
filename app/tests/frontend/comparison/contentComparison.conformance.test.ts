/**
 * ContentComparisonConformanceTests (WP-12-09 contract_tests payload 2:
 * "content comparison from stored bodies (offline re-audit reuse)").
 *
 * Feeds the REAL locked wire JSON (`audits.compare/content` →
 * ContentCompareResponse) into the real consumer (`loadContentComparison`) and
 * asserts the exact wire field names plus the offline guarantee: the surface
 * reads the comparison from stored bodies through the single locked route and
 * never fetches a page body.
 */

import { describe, expect, it } from 'vitest';
import { loadContentComparison } from '../../../src/frontend/src/surfaces/comparison/comparisonData';
import { contentCompare } from './helpers';
import { BASE_AUDIT, TARGET_AUDIT, comparisonClient } from './helpers';

describe('ContentComparisonConformanceTests', () => {
  it('locks the content-compare wire field names', () => {
    expect(Object.keys(contentCompare).sort()).toEqual([
      'canonicalUrl',
      'headings',
      'metadataChanges',
      'text',
      'title'
    ]);
    expect(Object.keys(contentCompare.title).sort()).toEqual(['after', 'before', 'changed']);
    expect(Object.keys(contentCompare.metadataChanges[0]).sort()).toEqual(['after', 'before', 'field']);
  });

  it('returns the stored-body diff through the locked route', async () => {
    const { api } = comparisonClient();
    const result = await loadContentComparison(api, BASE_AUDIT, TARGET_AUDIT, 'https://test/one');

    expect(result.error).toBeNull();
    expect(result.data?.canonicalUrl).toBe('https://test/one');
    expect(result.data?.title).toEqual({ before: 'Old title', after: 'New title', changed: true });
    expect(result.data?.headings).toHaveLength(1);
    expect(result.data?.text).toEqual({ before: '100', after: '120', changed: true });
    expect(result.data?.metadataChanges).toEqual([{ field: 'metaDescription', before: 'old', after: 'new' }]);
  });

  it('runs offline: the content comparison is a single stored-body route read', async () => {
    const { api, calls } = comparisonClient();
    await loadContentComparison(api, BASE_AUDIT, TARGET_AUDIT, 'https://test/one');

    expect(calls.filter((call) => call.url.includes('/compare/content'))).toHaveLength(1);
    // No page/URL fetch happens — the diff comes from the content store.
    expect(calls.filter((call) => !call.url.includes('/api/audits/compare/content'))).toHaveLength(0);
  });

  it('surfaces an envelope error honestly', async () => {
    const { api } = comparisonClient({ content: null, contentError: 'One or both audits were not found.' });
    const result = await loadContentComparison(api, BASE_AUDIT, TARGET_AUDIT, 'https://test/one');

    expect(result.data).toBeNull();
    expect(result.error).toContain('not found');
  });
});
