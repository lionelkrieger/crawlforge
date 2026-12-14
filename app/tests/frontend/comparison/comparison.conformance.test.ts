/**
 * ComparisonConformanceTests (WP-12-09 contract_tests payload 1: "audit
 * comparison payload (resolved/remaining/new issues, structural changes,
 * content deltas, health trend)").
 *
 * Feeds the REAL locked wire JSON (`audits.compare` → AuditCompareResponse,
 * plus `audits.listFindings` / `audits.listUrls` / `audits.scores`) into the
 * real consumer (`loadAuditComparison` + `comparisonModel`) and asserts the
 * exact wire field names and the derived payload the UI-15 surface renders.
 * The canonical producer is the Api controller; this locks the consumer side
 * of the same contract so the layers cannot drift.
 */

import { describe, expect, it } from 'vitest';
import { loadAuditComparison } from '../../../src/frontend/src/surfaces/comparison/comparisonData';
import { compareResponse } from './helpers';
import { BASE_AUDIT, TARGET_AUDIT, comparisonClient } from './helpers';

describe('ComparisonConformanceTests', () => {
  it('locks the audit-compare wire field names', () => {
    expect(Object.keys(compareResponse).sort()).toEqual(['metricDeltas', 'newFindings', 'resolvedFindings']);
    const delta = compareResponse.metricDeltas[0];
    expect(Object.keys(delta).sort()).toEqual(['after', 'before', 'delta', 'metric']);
    const finding = compareResponse.newFindings[0];
    expect(Object.keys(finding).sort()).toEqual(['category', 'id', 'message', 'ruleKey', 'severity', 'urlId']);
  });

  it('derives remaining/structural/disappearing/health from the locked wire payload', async () => {
    const { api, calls } = comparisonClient();
    const state = await loadAuditComparison(api, BASE_AUDIT, TARGET_AUDIT);

    expect(state.error).toBeNull();
    expect(state.baseAuditId).toBe(BASE_AUDIT);
    expect(state.targetAuditId).toBe(TARGET_AUDIT);
    expect(state.issues.newFindings.map((f) => f.ruleKey)).toEqual(['rule.new']);
    expect(state.issues.resolvedFindings.map((f) => f.ruleKey)).toEqual(['rule.resolved']);
    expect(state.issues.remainingFindings.map((f) => f.ruleKey)).toEqual(['rule.persisting']);
    expect(state.structural.addedUrls.map((u) => u.canonicalUrl)).toEqual(['https://test/three']);
    expect(state.structural.removedUrls.map((u) => u.canonicalUrl)).toEqual(['https://test/two']);
    expect(state.disappearingContent.map((u) => u.canonicalUrl)).toEqual(['https://test/two']);
    expect(state.health.overallScoreDelta).toBe(-10);
    expect(state.health.deterioratingCategories).toEqual(['content']);
    expect(state.contentUrls).toEqual(['https://test/one']);

    // The consumer read the locked routes, not a bespoke endpoint.
    expect(calls.some((call) => call.url.includes('/compare?'))).toBe(true);
    expect(calls.filter((call) => call.url.includes('/findings')).length).toBe(2);
    expect(calls.filter((call) => call.url.includes('/urls')).length).toBe(2);
    expect(calls.filter((call) => call.url.includes('/scores')).length).toBe(2);
  });

  it('degrades a missing comparison payload to an honest error state', async () => {
    const { api } = comparisonClient({ compare: null, compareError: 'One or both audits do not exist.' });
    const state = await loadAuditComparison(api, BASE_AUDIT, TARGET_AUDIT);

    expect(state.error).toContain('do not exist');
    expect(state.issues.newFindings).toEqual([]);
    expect(state.structural.addedUrls).toEqual([]);
  });
});
