// @vitest-environment jsdom
/**
 * Performance specialist wire conformance (WP-12-02, UI-16; FS-CRAWL-001 §7.11 /
 * §8.2 "Performance / Core Web Vitals"). The backend half of this payload is
 * the WP-12-01 `PerformanceMetricConformanceTests`; this is the frontend
 * consumer half — the REAL chart-series points (metric_summaries read surface)
 * and the REAL budget finding projected by `AuditWireMapper.ProjectEvidence`.
 */

import { describe, expect, it } from 'vitest';
import {
  PERFORMANCE_METRIC_KEYS,
  PERFORMANCE_RULE_KEYS,
  buildBudgetRows,
  buildPerformanceSummary,
  buildVitalRows,
  loadPerformance,
  performanceMetricLabel,
  performanceMetricUnit,
  vitalBand
} from '../../../src/frontend/src/surfaces/specialist/performance';
import {
  budgetFinding,
  lcpBandFinding,
  performanceClient,
  performanceSeries,
  performanceUrls,
  seedSeries
} from './helpers';

describe('performance metric wire conformance (WP-12-02)', () => {
  it('bands the real chart-series vitals with the public CWV thresholds', () => {
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.Lcp, 1200)).toBe('good');
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.Lcp, 2600)).toBe('needs-improvement');
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.Lcp, 4200)).toBe('poor');
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.Cls, 0.02)).toBe('good');
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.Cls, 0.12)).toBe('needs-improvement');
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.InpProxy, 240)).toBe('needs-improvement');
    expect(vitalBand(PERFORMANCE_METRIC_KEYS.Ttfb, 420)).toBe('good');
  });

  it('builds per-URL vitals rows from the metric_summaries series with bands', () => {
    const findings = [budgetFinding(), lcpBandFinding()];
    const rows = buildVitalRows(performanceSeries(), performanceUrls(), findings);

    expect(rows).toHaveLength(2);
    const home = rows.find((row) => row.urlId === '7')!;
    expect(home.url).toBe('http://127.0.0.1:47311/pages/home.html');
    expect(home.lcp).toBe(1200);
    expect(home.lcpBand).toBe('good');
    expect(home.cls).toBe(0.02);
    expect(home.ttfb).toBe(64);
    expect(home.worstBand).toBe('good');
    expect(home.budgetExceeded).toBe(0);

    const odds = rows.find((row) => row.urlId === '8')!;
    expect(odds.lcp).toBe(2600);
    expect(odds.lcpBand).toBe('needs-improvement');
    expect(odds.clsBand).toBe('needs-improvement');
    expect(odds.inpBand).toBe('needs-improvement');
    expect(odds.ttfbBand).toBe('good');
    expect(odds.worstBand).toBe('needs-improvement');
    expect(odds.budgetExceeded).toBe(1);
  });

  it('maps the real budget-exceedance finding onto the budget row', () => {
    const budgets = buildBudgetRows([budgetFinding()], performanceUrls());
    expect(budgets).toHaveLength(1);
    expect(budgets[0].metric).toBe(PERFORMANCE_METRIC_KEYS.Lcp);
    expect(budgets[0].metricLabel).toBe('LCP');
    expect(budgets[0].value).toBe(2600);
    expect(budgets[0].threshold).toBe(2500);
    expect(budgets[0].unit).toBe('ms');
    expect(budgets[0].url).toBe('http://127.0.0.1:47311/live/odds.html');
  });

  it('aggregates the coverage/composition rollup and budget pass-rate', () => {
    const rows = buildVitalRows(performanceSeries(), performanceUrls(), [budgetFinding()]);
    const summary = buildPerformanceSummary(rows, performanceSeries(), [budgetFinding(), lcpBandFinding()]);

    expect(summary.pagesMeasured).toBe(2);
    expect(summary.averageLcp).toBe(1900);
    expect(summary.averageCls).toBeCloseTo(0.07, 5);
    expect(summary.averageInp).toBe(160);
    expect(summary.averageTtfb).toBe(242);
    expect(summary.worstLcp).toBe(2600);
    expect(summary.averageUnusedCodePercent).toBeCloseTo(41.875, 5);
    expect(summary.maxDomNodes).toBe(840);
    expect(summary.maxDomDepth).toBe(22);
    expect(summary.totalImageCount).toBe(26);
    expect(summary.smallestFontPx).toBe(11.5);
    expect(summary.maxPageWeightBytes).toBe(210_000);
    expect(summary.totalRenderBlocking).toBe(3);
    expect(summary.budgetExceedanceCount).toBe(1);
    expect(summary.pagesWithinBudget).toBe(1);
    expect(summary.budgetPassRate).toBe(0.5);
    expect(summary.poorVitalPages).toBe(0);
    expect(summary.needsImprovementVitalPages).toBe(1);
  });

  it('labels metrics and units from the bundled catalogue', () => {
    expect(performanceMetricLabel(PERFORMANCE_METRIC_KEYS.InpProxy)).toBe('INP (lab proxy)');
    expect(performanceMetricUnit(PERFORMANCE_METRIC_KEYS.Cls)).toBe('score');
    expect(performanceMetricUnit(PERFORMANCE_METRIC_KEYS.PageWeightBytes)).toBe('bytes');
    expect(performanceMetricUnit(PERFORMANCE_METRIC_KEYS.CoverageUnusedPercent)).toBe('percent');
    expect(PERFORMANCE_RULE_KEYS.BudgetExceeded).toBe('performance.budget-exceeded');
  });
});

describe('performance loader ↔ locked routes (WP-12-02)', () => {
  it('reads every bundled metric through audits.chartSeries and category=performance findings', async () => {
    const { api, calls } = performanceClient();
    const result = await loadPerformance(api, 'audit-12');

    expect(result.error).toBeNull();
    expect(result.rows).toHaveLength(2);
    expect(result.budgets).toHaveLength(1);

    const chartCalls = calls.filter((call) => call.url.includes('/charts/'));
    expect(chartCalls.length).toBeGreaterThanOrEqual(17);
    expect(chartCalls.some((call) => call.url.includes('/charts/performance.lcp'))).toBe(true);

    const findingsCalls = calls.filter((call) => call.url.includes('/findings'));
    expect(findingsCalls.length).toBeGreaterThan(0);
    expect(findingsCalls[0].url).toContain('category=performance');
    expect(calls.some((call) => call.url.includes('/urls'))).toBe(true);
  });

  it('drains a large vitals dataset through envelope pagination', async () => {
    const series = seedSeries(450);
    const { api } = performanceClient({ series, findings: [], urls: [] });
    const result = await loadPerformance(api, 'audit-12');
    expect(result.error).toBeNull();
    expect(result.rows).toHaveLength(450);
    expect(result.summary.pagesMeasured).toBe(450);
  });

  it('degrades to an honest empty result with the envelope error', async () => {
    const { api } = performanceClient({ findingsError: 'findings unavailable' });
    const result = await loadPerformance(api, 'audit-12');
    expect(result.rows).toHaveLength(0);
    expect(result.error).toContain('findings unavailable');
  });

  it('degrades honestly without a backend client', async () => {
    const result = await loadPerformance(null, 'audit-12');
    expect(result.rows).toHaveLength(0);
    expect(result.error).toContain('offline');
  });
});
