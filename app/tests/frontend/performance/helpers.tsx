/**
 * Shared fixtures + harness for the performance specialist suites (WP-12-02).
 *
 * Real-producer → real-consumer: the metric points are the ACTUAL
 * `audits.chartSeries` wire shape the metric_summaries read surface returns
 * (`ChartPointWire(label, value, dimensions)` — `dimensions.urlId` carries the
 * owning URL), and the budget finding is the ACTUAL engine `PerformanceEvidence`
 * document projected the way the Api layer does (`AuditWireMapper
 * .ProjectEvidence`). The chart responder honours the metric path segment.
 */

import type { ChartPoint, Finding, UrlRecordSummary } from '../../../src/frontend/src/contracts/api/audits';
import type { JsonValue } from '../../../src/frontend/src/contracts/common/primitives';
import { fakeApiClient, render, flush, type FetchCall } from '../shell/helpers';
import { installGridStubs, primeGrid, setScrollGeometry } from '../grid/helpers';

export { fakeApiClient, render, flush, byTestId, click, type FetchCall } from '../shell/helpers';
export { installGridStubs, primeGrid, setScrollGeometry } from '../grid/helpers';

export const AUDIT_ID = 'audit-12';

/** Fixture URL records. */
export function performanceUrls(): UrlRecordSummary[] {
  return [
    {
      id: '7',
      canonicalUrl: 'http://127.0.0.1:47311/pages/home.html',
      statusCode: 200,
      statusClass: '2xx',
      contentType: 'text/html',
      depth: 0,
      indexable: true,
      title: 'Home'
    },
    {
      id: '8',
      canonicalUrl: 'http://127.0.0.1:47311/live/odds.html',
      statusCode: 200,
      statusClass: '2xx',
      contentType: 'text/html',
      depth: 1,
      indexable: true,
      title: 'Live odds'
    }
  ];
}

/** Point helper (metric_summaries dimensions carry the owning urlId). */
function point(urlId: string, value: number, label?: string): ChartPoint {
  return { label: label ?? urlId, value, dimensions: { urlId } };
}

/** The metric series for the fixture pages (LCP/CLS/INP/TTFB + coverage/composition). */
export function performanceSeries(): Record<string, readonly ChartPoint[]> {
  return {
    'performance.lcp': [point('7', 1200), point('8', 2600)],
    'performance.cls': [point('7', 0.02), point('8', 0.12)],
    'performance.inp-proxy': [point('7', 80), point('8', 240)],
    'performance.ttfb': [point('7', 64), point('8', 420)],
    'performance.fcp': [point('7', 600), point('8', 1400)],
    'performance.tbt': [point('7', 40), point('8', 180)],
    'performance.code-coverage-unused-percent': [point('7', 22.5), point('8', 61.25)],
    'performance.dom-nodes': [point('7', 120), point('8', 840)],
    'performance.dom-max-depth': [point('7', 14), point('8', 22)],
    'performance.dom-max-width': [point('7', 9), point('8', 18)],
    'performance.image-count': [point('7', 4), point('8', 22)],
    'performance.image-bytes': [point('7', 180_000), point('8', 1_400_000)],
    'performance.min-font-size-px': [point('7', 16), point('8', 11.5)],
    'performance.total-bytes': [point('7', 2048), point('8', 8420)],
    'performance.request-count': [point('7', 1), point('8', 14)],
    'performance.resource-count': [point('7', 6), point('8', 23)],
    'performance.page-weight-bytes': [point('7', 4200), point('8', 210_000)],
    'performance.render-blocking-count': [point('7', 0), point('8', 3)]
  };
}

/** Deterministic large vitals dataset for the virtualization proof. */
export function seedSeries(count: number): Record<string, readonly ChartPoint[]> {
  const series: Record<string, ChartPoint[]> = {
    'performance.lcp': [],
    'performance.cls': [],
    'performance.inp-proxy': [],
    'performance.ttfb': []
  };
  for (let index = 0; index < count; index += 1) {
    const urlId = String(index);
    series['performance.lcp'].push(point(urlId, 900 + (index % 5) * 900));
    series['performance.cls'].push(point(urlId, 0.01 + (index % 4) * 0.09));
    series['performance.inp-proxy'].push(point(urlId, 60 + (index % 6) * 90));
    series['performance.ttfb'].push(point(urlId, 50 + (index % 7) * 120));
  }
  return series;
}

/** Canonical engine evidence for a budget exceedance (PerformanceEvidence). */
export const BUDGET_EVIDENCE = {
  ruleKey: 'performance.budget-exceeded',
  metric: 'performance.lcp',
  value: 2600,
  threshold: 2500,
  band: null,
  message: 'Budget exceeded for performance.lcp: 2600 > 2500 milliseconds.',
  details: { unit: 'milliseconds' }
} as const;

/** Canonical engine evidence for an LCP band finding. */
export const LCP_BAND_EVIDENCE = {
  ruleKey: 'performance.lcp',
  metric: 'performance.lcp',
  value: 2600,
  threshold: 2500,
  band: 'needs-improvement',
  message: 'LCP 2600 ms is needs-improvement (good ≤ 2500 ms).',
  details: {}
} as const;

/** Projects an engine evidence document onto the Api finding wire. */
export function projectEvidenceToFinding(
  id: string,
  severity: string,
  urlId: string | null,
  evidence: Readonly<Record<string, unknown>>,
  category = 'performance'
): Finding {
  const { message, snippet, selector, ...rest } = evidence as Record<string, unknown>;
  const details: Record<string, JsonValue> = {};
  for (const [key, value] of Object.entries(rest)) {
    if (value === null || value === undefined) continue;
    details[key] = JSON.parse(JSON.stringify(value)) as JsonValue;
  }
  return {
    id,
    ruleKey: typeof evidence.ruleKey === 'string' ? evidence.ruleKey : 'performance.unknown',
    severity,
    category,
    urlId,
    message: typeof message === 'string' ? message : 'performance finding',
    evidence: {
      snippet: typeof snippet === 'string' ? snippet : null,
      selector: typeof selector === 'string' ? selector : null,
      details
    }
  };
}

/** The real producer budget-exceedance finding. */
export function budgetFinding(): Finding {
  return projectEvidenceToFinding('f-perf-1', 'warning', '8', BUDGET_EVIDENCE);
}

/** The real producer LCP band finding. */
export function lcpBandFinding(): Finding {
  return projectEvidenceToFinding('f-perf-2', 'notice', '8', LCP_BAND_EVIDENCE);
}

/** Options for the performance route table. */
export interface PerformanceRoutesOptions {
  readonly series?: Readonly<Record<string, readonly ChartPoint[]>>;
  readonly findings?: readonly Finding[];
  readonly urls?: readonly UrlRecordSummary[];
  /** Fail the findings route with an envelope error. */
  readonly findingsError?: string;
}

/** The performance route table (chartSeries + findings + urls). */
export function performanceRoutes(options: PerformanceRoutesOptions = {}) {
  const series = options.series ?? performanceSeries();
  const findings = options.findings ?? [budgetFinding()];
  const urls = options.urls ?? performanceUrls();
  return {
    '/charts/': (call: FetchCall) => {
      const url = new URL(call.url, 'http://127.0.0.1');
      const metric = decodeURIComponent(url.pathname.split('/charts/')[1] ?? '');
      const points = series[metric] ?? [];
      return { data: { metric, points } };
    },
    '/findings': (call: FetchCall) => {
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      if (options.findingsError) {
        return { data: null, error: { code: 'internal', message: options.findingsError } };
      }
      const category = query.get('category');
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      const matched = findings.filter((finding) => !category || finding.category === category);
      return {
        data: matched.slice(offset, offset + limit),
        pagination: { offset, limit, total: matched.length }
      };
    },
    '/urls': (call: FetchCall) => {
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      return {
        data: urls.slice(offset, offset + limit),
        pagination: { offset, limit, total: urls.length }
      };
    }
  };
}

/** Typed fake client over the performance routes. */
export function performanceClient(options: PerformanceRoutesOptions = {}) {
  return fakeApiClient(performanceRoutes(options));
}

/** Mounts the surface over the fake wire and primes the grid viewport. */
export async function mountPerformance(options: PerformanceRoutesOptions = {}, props: Record<string, unknown> = {}) {
  installGridStubs();
  const { api, calls } = performanceClient(options);
  const { PerformanceSurface } = await import('../../../src/frontend/src/surfaces/specialist/performance');
  const view = await render(<PerformanceSurface api={api} auditId={AUDIT_ID} {...props} />);
  await flush(40);
  await primeGrid(view.container);
  // Prime every mounted grid viewport (the surface renders a vitals grid and a
  // budget grid); jsdom performs no layout, so each needs explicit geometry.
  for (const body of Array.from(view.container.querySelectorAll<HTMLElement>('[data-testid="cf-grid-body"]'))) {
    setScrollGeometry(body, { clientHeight: 600, clientWidth: 1200, scrollTop: 0 });
  }
  await flush(50);
  return { view, calls, api };
}

/** Counts mounted grid row DOM nodes. */
export function domRowCount(container: HTMLElement): number {
  return container.querySelectorAll('[data-testid^="cf-grid-row-"]').length;
}
