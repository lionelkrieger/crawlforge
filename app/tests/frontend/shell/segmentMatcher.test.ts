/**
 * Client-side segment matcher (WP-12-18, UI-06/UI-11…UI-16 picker).
 *
 * Mirrors the engine SegmentEvaluator semantics: include OR, exclude wins,
 * negate inverts, invalid clauses never match. T2 (WP-12-A4): path-pattern
 * clauses match the LITERAL absolute path, never the collapsed template.
 */

import { describe, expect, it } from 'vitest';
import type { SegmentRule, SegmentRuleTree } from '../../../src/frontend/src/contracts/api/segments';
import {
  compileWildcard,
  filterBySegmentTree,
  matchesSegmentRule,
  matchesSegmentTree
} from '../../../src/frontend/src/shell/segmentMatcher';

const rule = (kind: SegmentRule['kind'], value: string, extra: Partial<SegmentRule> = {}): SegmentRule => ({
  kind,
  value,
  ...extra
});

const tree = (include: SegmentRule[], exclude: SegmentRule[] = []): SegmentRuleTree => ({ include, exclude });

const URL = 'https://example.com/pages/one.html?utm_source=news&lang=en';

describe('rule kinds (all 7)', () => {
  it('pathpattern matches the LITERAL path, not the template (T2)', () => {
    expect(matchesSegmentRule(rule('pathpattern', '/pages/*.html'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('pathpattern', '/pages/*'), { url: URL })).toBe(true);
    // The collapsed template pattern would be /pages/* and never ends in .html.
    expect(matchesSegmentRule(rule('pathpattern', '/pages/*.htm'), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('pathpattern', '/pages/one.html'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('pathpattern', '/PAGES/*.HTML', { caseSensitive: true }), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('pathpattern', '/PAGES/*.HTML'), { url: URL })).toBe(true);
  });

  it('regex matches the canonical URL', () => {
    expect(matchesSegmentRule(rule('regex', '/pages/\\d'), { url: 'https://example.com/pages/2' })).toBe(true);
    expect(matchesSegmentRule(rule('regex', '^https://example\\.com/'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('regex', 'nomatch'), { url: URL })).toBe(false);
  });

  it('regex is bounded: an invalid pattern never matches and never throws', () => {
    expect(matchesSegmentRule(rule('regex', '(['), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('regex', ''), { url: URL })).toBe(false);
  });

  it('host matches the URL host (case-insensitive by default)', () => {
    expect(matchesSegmentRule(rule('host', 'example.com'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('host', 'EXAMPLE.COM'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('host', 'EXAMPLE.COM', { caseSensitive: true }), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('host', 'other.com'), { url: URL })).toBe(false);
  });

  it('queryparameter matches presence and name=value', () => {
    expect(matchesSegmentRule(rule('queryparameter', 'utm_source'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('queryparameter', 'utm_source=news'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('queryparameter', 'utm_source=ads'), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('queryparameter', 'missing'), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('queryparameter', 'LANG=en'), { url: URL })).toBe(true);
  });

  it('pathdepth compares the non-empty path segment count', () => {
    expect(matchesSegmentRule(rule('pathdepth', '2'), { url: URL })).toBe(true);
    expect(matchesSegmentRule(rule('pathdepth', '1'), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('pathdepth', 'two'), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('pathdepth', '2x'), { url: URL })).toBe(false);
  });

  it('statusclass compares the crawl outcome class', () => {
    expect(matchesSegmentRule(rule('statusclass', '2xx'), { url: URL, statusClass: '2xx' })).toBe(true);
    expect(matchesSegmentRule(rule('statusclass', '2XX'), { url: URL, statusClass: '2xx' })).toBe(true);
    expect(matchesSegmentRule(rule('statusclass', '4xx'), { url: URL, statusClass: '2xx' })).toBe(false);
  });

  it('indexable compares the verdict', () => {
    expect(matchesSegmentRule(rule('indexable', 'true'), { url: URL, indexable: true })).toBe(true);
    expect(matchesSegmentRule(rule('indexable', 'false'), { url: URL, indexable: true })).toBe(false);
    expect(matchesSegmentRule(rule('indexable', 'maybe'), { url: URL, indexable: true })).toBe(false);
  });

  it('negate inverts every kind', () => {
    expect(matchesSegmentRule(rule('host', 'example.com', { negate: true }), { url: URL })).toBe(false);
    expect(matchesSegmentRule(rule('host', 'other.com', { negate: true }), { url: URL })).toBe(true);
  });
});

describe('rule tree (include OR, exclude wins)', () => {
  it('an empty include list matches every URL', () => {
    expect(matchesSegmentTree(tree([]), { url: URL })).toBe(true);
    expect(matchesSegmentTree(tree([], [rule('host', 'other.com')]), { url: URL })).toBe(true);
  });

  it('include clauses combine with OR', () => {
    expect(matchesSegmentTree(tree([rule('host', 'nope'), rule('pathpattern', '/pages/*')]), { url: URL })).toBe(true);
    expect(matchesSegmentTree(tree([rule('host', 'nope'), rule('pathdepth', '9')]), { url: URL })).toBe(false);
  });

  it('exclude always wins over include', () => {
    expect(matchesSegmentTree(tree([rule('pathpattern', '/pages/*')], [rule('queryparameter', 'utm_source')]), { url: URL })).toBe(false);
    // A non-matching exclude leaves the include verdict intact.
    expect(matchesSegmentTree(tree([rule('pathpattern', '/pages/*')], [rule('host', 'other.com')]), { url: URL })).toBe(true);
  });

  it('a null tree keeps every row', () => {
    expect(matchesSegmentTree(null, { url: URL })).toBe(true);
    expect(matchesSegmentTree(undefined, { url: URL })).toBe(true);
  });
});

describe('helpers', () => {
  it('compileWildcard anchors the pattern', () => {
    expect(compileWildcard('/pages/*.html', false).test('/pages/one.html')).toBe(true);
    expect(compileWildcard('/pages/*.html', false).test('/pages/one.html/extra')).toBe(false);
  });

  it('filterBySegmentTree keeps members only and preserves order', () => {
    const rows = [
      { url: 'https://example.com/pages/a.html' },
      { url: 'https://example.com/blog/b.html' },
      { url: 'https://example.com/pages/c.html' }
    ];
    const filtered = filterBySegmentTree(rows, tree([rule('pathpattern', '/pages/*.html')]), (row) => ({ url: row.url }));
    expect(filtered.map((row) => row.url)).toEqual([
      'https://example.com/pages/a.html',
      'https://example.com/pages/c.html'
    ]);
    expect(filterBySegmentTree(rows, null, (row) => ({ url: row.url }))).toHaveLength(3);
  });
});
