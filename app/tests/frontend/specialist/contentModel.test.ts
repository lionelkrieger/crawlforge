/**
 * Content specialist view-model suite (WP-12-08, UI-16): pure projections
 * over the locked read DTOs for all nine surfaces.
 */

import { describe, expect, it } from 'vitest';
import {
  MATRIX_TIERS,
  cannibalizationRows,
  equityRows,
  formatBlockRate,
  matrixGroups,
  matrixTier,
  ngramRows,
  ngramZoneCounts,
  scoreRows,
  semanticBand,
  semanticBandCounts,
  semanticOpportunityRows,
  structuredDataByTemplate,
  structuredDataRows,
  technologyCategoryCounts,
  technologyRows,
  wafChallengeCounts,
  wafProviderCounts
} from '../../../src/frontend/src/surfaces/specialist/content/contentModel';
import {
  cannibalizationFixtures,
  clusterFixtures,
  findingFixtures,
  gapFixtures,
  linkFixtures,
  matrixFixtures,
  ngramFixtures,
  opportunityFixtures,
  scoresFixture,
  technologyFixtures,
  urlFixtures,
  wafBlockFixtures,
  wafSummaryFixture
} from './helpers';

describe('n-grams', () => {
  it('sorts rows by count and aggregates the 4-zone totals', () => {
    const rows = ngramRows(ngramFixtures);
    expect(rows.map((row) => row.count)).toEqual([120, 60, 40, 25]);
    expect(rows[0].ngram).toBe('running shoes');
    expect(ngramZoneCounts(ngramFixtures)).toEqual({ title: 40, body: 120, headings: 25, links: 60 });
  });

  it('flattens cannibalization clusters busiest page first', () => {
    const rows = cannibalizationRows(cannibalizationFixtures);
    expect(rows.map((row) => row.occurrences)).toEqual([8, 3]);
    expect(rows[0].ngram).toBe('running shoes');
  });

  it('keeps gap rows on the wire shape', () => {
    expect(gapFixtures[0].gapScore).toBe(0.9);
  });
});

describe('semantic linking', () => {
  it('bands similarities at the documented cut points', () => {
    expect(semanticBand(0.8)).toBe('high');
    expect(semanticBand(0.79)).toBe('medium');
    expect(semanticBand(0.6)).toBe('medium');
    expect(semanticBand(0.59)).toBe('low');
  });

  it('sorts opportunities and counts bands', () => {
    const rows = semanticOpportunityRows(opportunityFixtures);
    expect(rows.map((row) => row.similarity)).toEqual([0.91, 0.66, 0.42]);
    expect(semanticBandCounts(rows)).toEqual({ high: 1, medium: 1, low: 1 });
    expect(rows[0].anchorSuggestion).toBe('thin content');
  });

  it('carries cluster members', () => {
    expect(clusterFixtures[0].members).toHaveLength(2);
  });
});

describe('structured data', () => {
  it('keeps only structured-data findings and joins URL + template', () => {
    const rows = structuredDataRows(findingFixtures, urlFixtures);
    expect(rows).toHaveLength(2);
    expect(rows.map((row) => row.ruleKey)).not.toContain('content.thin');
    expect(rows.every((row) => row.template === '/pages/:page')).toBe(true);
    expect(rows[0].url).toContain('/pages/');
  });

  it('aggregates errors and warnings per template', () => {
    const summary = structuredDataByTemplate(structuredDataRows(findingFixtures, urlFixtures));
    expect(summary).toHaveLength(1);
    expect(summary[0]).toMatchObject({ template: '/pages/:page', count: 2, errors: 1, warnings: 1 });
  });
});

describe('technology', () => {
  it('sorts detections by confidence and counts categories', () => {
    const rows = technologyRows(technologyFixtures);
    expect(rows.map((row) => row.name)).toEqual(['React', 'Vite', 'Mantine']);
    expect(technologyCategoryCounts(rows)).toEqual({
      'JavaScript frameworks': 1,
      'Build tools': 1,
      'UI frameworks': 1
    });
  });
});

describe('scores', () => {
  it('puts the overall score first and sorts categories', () => {
    const rows = scoreRows(scoresFixture);
    expect(rows[0]).toMatchObject({ key: 'overall', score: 78.4, overall: true });
    expect(rows.slice(1).map((row) => row.key)).toEqual(['content', 'crawl']);
  });

  it('returns no rows without a payload', () => {
    expect(scoreRows(null)).toEqual([]);
  });
});

describe('link equity', () => {
  it('aggregates zone-weighted equity per target', () => {
    const rows = equityRows(linkFixtures, urlFixtures);
    expect(rows[0]).toMatchObject({
      targetUrlId: 'u2',
      weightedEquity: 2.3,
      linkCount: 2,
      url: 'https://example.com/pages/structured-data.html'
    });
    expect(rows[0].zoneMix).toEqual({ nav: 1, content: 1 });
    expect(rows[1]).toMatchObject({ targetUrlId: 'u3', weightedEquity: 0.2, linkCount: 1 });
  });
});

describe('redirect matrix tiers', () => {
  it('maps every verdict to the five-tier precedence (plus unverifiable)', () => {
    expect(matrixTier('redirect-matrix.chain-exceeded')).toBe('chain-exceeded');
    expect(matrixTier('redirect-matrix.final-non-200')).toBe('final-non-200');
    expect(matrixTier('redirect-matrix.target-mismatch')).toBe('target-mismatch');
    expect(matrixTier('redirect-matrix.canonical-mismatch')).toBe('canonical-mismatch');
    expect(matrixTier('redirect-matrix.pass')).toBe('pass');
    expect(matrixTier('unverifiable')).toBe('unverifiable');
    expect(matrixTier('something-new')).toBe('unverifiable');
  });

  it('groups results into every ordered tier', () => {
    const groups = matrixGroups(matrixFixtures);
    expect(groups).toHaveLength(MATRIX_TIERS.length);
    expect(groups.map((group) => group.tier)).toEqual([
      'chain-exceeded',
      'final-non-200',
      'target-mismatch',
      'canonical-mismatch',
      'pass',
      'unverifiable'
    ]);
    expect(groups.every((group) => group.rows.length === 1)).toBe(true);
  });
});

describe('WAF', () => {
  it('reads the live summary and falls back to blocks', () => {
    expect(wafProviderCounts(wafSummaryFixture, wafBlockFixtures)).toEqual({ cloudflare: 1, akamai: 1 });
    expect(wafProviderCounts(null, wafBlockFixtures)).toEqual({ cloudflare: 1, akamai: 1 });
    expect(wafChallengeCounts(wafSummaryFixture, wafBlockFixtures)).toEqual({ js: 1, captcha: 1 });
    expect(wafChallengeCounts(null, wafBlockFixtures)).toEqual({ js: 1, captcha: 1 });
  });

  it('formats the block rate', () => {
    expect(formatBlockRate(wafSummaryFixture)).toBe('12.5%');
    expect(formatBlockRate(null)).toBe('—');
  });
});
