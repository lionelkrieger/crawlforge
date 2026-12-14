/**
 * Comparison / change-detection engine proofs (WP-12-09, UI-15/UI-07;
 * FS-CRAWL-001 §8.1/§8.2/§9.5). Pure-model tests over the locked wire DTOs.
 */

import { describe, expect, it } from 'vitest';
import type { AuditSummary, AuditScores, Finding, UrlRecordSummary } from '../../../src/frontend/src/contracts/api/audits';
import {
  buildAuditHistory,
  buildDisappearingContent,
  buildHealthTrend,
  buildIssueTrend,
  buildRetentionSummary,
  buildScoreDeltas,
  buildScoreTrend,
  buildStructuralChanges,
  DEFAULT_AUDIT_RETENTION,
  isWorseningMetric,
  normalizeComparisonUrl,
  sharedContentUrls,
  toComparisonFinding,
  type ComparisonFinding
} from '../../../src/frontend/src/surfaces/comparison/comparisonModel';

function finding(ruleKey: string, urlId: string | null, severity = 'warning'): Finding {
  return {
    id: `${ruleKey}-${urlId ?? 'site'}`,
    ruleKey,
    severity,
    category: 'content',
    urlId,
    message: ruleKey
  };
}

function url(id: string, canonicalUrl: string, overrides: Partial<UrlRecordSummary> = {}): UrlRecordSummary {
  return {
    id,
    canonicalUrl,
    statusCode: 200,
    statusClass: '2xx',
    contentType: 'text/html',
    depth: 0,
    indexable: true,
    title: canonicalUrl,
    ...overrides
  };
}

function comparison(ruleKey: string, canonicalUrl: string | null): ComparisonFinding {
  return { ruleKey, severity: 'warning', category: 'content', canonicalUrl, urlId: null, message: ruleKey };
}

describe('buildIssueTrend', () => {
  it('splits new, resolved and remaining by (rule key, canonical URL)', () => {
    const base = [comparison('rule.persisting', '/one'), comparison('rule.resolved', '/one')];
    const target = [comparison('rule.persisting', '/one'), comparison('rule.new', '/one')];

    const trend = buildIssueTrend(base, target);

    expect(trend.newFindings.map((f) => f.ruleKey)).toEqual(['rule.new']);
    expect(trend.resolvedFindings.map((f) => f.ruleKey)).toEqual(['rule.resolved']);
    expect(trend.remainingFindings.map((f) => f.ruleKey)).toEqual(['rule.persisting']);
  });

  it('treats site-wide findings (null URL) as a distinct identity', () => {
    const trend = buildIssueTrend([comparison('site.rule', null)], [comparison('site.rule', null)]);

    expect(trend.remainingFindings).toHaveLength(1);
    expect(trend.newFindings).toHaveLength(0);
    expect(trend.resolvedFindings).toHaveLength(0);
  });

  it('deduplicates repeated identities', () => {
    const trend = buildIssueTrend([], [comparison('rule.dup', '/one'), comparison('rule.dup', '/one')]);

    expect(trend.newFindings).toHaveLength(1);
  });
});

describe('buildStructuralChanges / disappearing content', () => {
  const baseUrls = [url('1', 'https://staging.test/one'), url('2', 'https://staging.test/two')];
  const targetUrls = [url('9', 'https://staging.test/one'), url('10', 'https://staging.test/three')];

  it('reports added and removed URLs by canonical identity', () => {
    const changes = buildStructuralChanges(baseUrls, targetUrls);

    expect(changes.addedUrls.map((u) => u.canonicalUrl)).toEqual(['https://staging.test/three']);
    expect(changes.removedUrls.map((u) => u.canonicalUrl)).toEqual(['https://staging.test/two']);
  });

  it('aligns staging↔production by path through the host mapping', () => {
    const mappings = [{ fromHost: 'staging.test', toHost: 'www.test' }];
    const mappedBase = [url('1', 'https://staging.test/one')];
    const mappedTarget = [url('9', 'https://www.test/one'), url('10', 'https://www.test/new')];

    const changes = buildStructuralChanges(mappedBase, mappedTarget, mappings);

    expect(changes.removedUrls).toHaveLength(0);
    expect(changes.addedUrls.map((u) => u.canonicalUrl)).toEqual(['https://www.test/new']);
    expect(normalizeComparisonUrl('https://staging.test/one?x=1', mappings)).toBe('www.test/one?x=1');
  });

  it('flags only indexable removed pages as disappearing content', () => {
    const disappearing = buildDisappearingContent(
      [url('1', 'https://test/gone'), url('2', 'https://test/blocked', { indexable: false })],
      [url('9', 'https://test/kept')]
    );

    expect(disappearing.map((u) => u.canonicalUrl)).toEqual(['https://test/gone']);
  });

  it('lists shared URLs for the offline content comparison', () => {
    expect(sharedContentUrls(baseUrls, targetUrls)).toEqual(['https://staging.test/one']);
  });
});

describe('buildScoreDeltas / buildHealthTrend', () => {
  const base: AuditScores = {
    overall: 80,
    categories: [
      { category: 'content', score: 60, findingCount: 2 },
      { category: 'indexability', score: 100, findingCount: 0 }
    ]
  };
  const target: AuditScores = {
    overall: 70,
    categories: [
      { category: 'content', score: 40, findingCount: 4 },
      { category: 'indexability', score: 100, findingCount: 0 }
    ]
  };

  it('computes overall and per-category deltas', () => {
    const deltas = buildScoreDeltas(base, target);

    expect(deltas.find((d) => d.category === null)).toMatchObject({ baseScore: 80, targetScore: 70, delta: -10 });
    expect(deltas.find((d) => d.category === 'content')).toMatchObject({ baseScore: 60, targetScore: 40, delta: -20 });
    expect(deltas.find((d) => d.category === 'indexability')?.delta).toBe(0);
  });

  it('classifies deteriorating categories and adverse metrics', () => {
    const health = buildHealthTrend(buildScoreDeltas(base, target), [
      { metric: 'scoring.findings.total', before: 2, after: 4, delta: 2 },
      { metric: 'scoring.urls.indexable', before: 10, after: 7, delta: -3 },
      { metric: 'unknown.metric', before: 1, after: 9, delta: 8 }
    ]);

    expect(health.overallScoreDelta).toBe(-10);
    expect(health.deterioratingCategories).toEqual(['content']);
    expect(health.worseningMetrics.map((m) => m.metric)).toEqual([
      'scoring.findings.total',
      'scoring.urls.indexable'
    ]);
  });

  it('ignores metrics whose movement is not adverse', () => {
    expect(isWorseningMetric({ metric: 'scoring.findings.total', before: 4, after: 2, delta: -2 })).toBe(false);
    expect(isWorseningMetric({ metric: 'scoring.urls.total', before: 2, after: 5, delta: 3 })).toBe(false);
    expect(isWorseningMetric({ metric: 'other', before: 0, after: 5, delta: 5 })).toBe(false);
  });
});

describe('buildAuditHistory / retention', () => {
  const audit = (id: string, startedAt: string, state: AuditSummary['state'] = 'completed'): AuditSummary => ({
    id,
    projectId: 'p1',
    configurationId: 'c1',
    state,
    phase: 'done',
    startedAt,
    completedAt: startedAt,
    counters: { queued: 0, fetched: 10, error: 1, blocked: 0 }
  });

  it('orders newest-first and assigns retention slots against the default window', () => {
    const audits = [audit('1', '2026-01-01T00:00:00Z'), audit('2', '2026-02-01T00:00:00Z')];
    const scores = new Map<string, AuditScores | null>([
      ['1', { overall: 80, categories: [] }],
      ['2', { overall: 90, categories: [] }]
    ]);

    const entries = buildAuditHistory(audits, scores);

    expect(entries.map((entry) => entry.auditId)).toEqual(['2', '1']);
    expect(entries[0].retention).toEqual({ position: 1, withinDefaultWindow: true });
    expect(entries[0].overallScore).toBe(90);
    expect(DEFAULT_AUDIT_RETENTION).toBe(10);

    const summary = buildRetentionSummary(entries);
    expect(summary.storedCount).toBe(2);
    expect(summary.newestStartedAt).toBe('2026-02-01T00:00:00Z');
    expect(summary.oldestStartedAt).toBe('2026-01-01T00:00:00Z');
  });

  it('builds the chronological score trend for the chart surface', () => {
    const audits = [audit('1', '2026-01-01T00:00:00Z'), audit('2', '2026-02-01T00:00:00Z')];
    const scores = new Map<string, AuditScores | null>([
      ['1', { overall: 80, categories: [] }],
      ['2', { overall: 90, categories: [] }]
    ]);

    expect(buildScoreTrend(buildAuditHistory(audits, scores))).toEqual([
      { label: '2026-01-01', value: 80 },
      { label: '2026-02-01', value: 90 }
    ]);
  });
});

describe('toComparisonFinding', () => {
  it('resolves the canonical URL through the URL record map', () => {
    const records = new Map([['7', url('7', 'https://test/page')]]);
    expect(toComparisonFinding(finding('rule.x', '7'), records).canonicalUrl).toBe('https://test/page');
    expect(toComparisonFinding(finding('site.rule', null), records).canonicalUrl).toBeNull();
  });
});
