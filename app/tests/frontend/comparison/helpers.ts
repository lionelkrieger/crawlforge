/**
 * Fake-route harness for the comparison/history suites (WP-12-09). Every
 * responder returns the ACTUAL locked wire JSON the backend produces
 * (camelCase, uniform envelope); list routes honour offset/limit so the
 * drain logic is exercised against real server-windowed shapes.
 */

import type {
  AuditCompareResponse,
  AuditScores,
  AuditSummary,
  Finding,
  UrlRecordSummary
} from '../../../src/frontend/src/contracts/api/audits';
import type { ContentCompareResponse } from '../../../src/frontend/src/contracts/api/content';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import { ok, err, type FetchCall } from '../shell/helpers';

export { ok, err, render, flush, byTestId, click, fire, type FetchCall, type Mounted } from '../shell/helpers';

export const PROJECT = 'p1';
export const BASE_AUDIT = '1';
export const TARGET_AUDIT = '2';

export const auditSummaries: readonly AuditSummary[] = [
  {
    id: BASE_AUDIT,
    projectId: PROJECT,
    configurationId: 'c1',
    state: 'completed',
    phase: 'done',
    startedAt: '2026-01-01T00:00:00Z',
    completedAt: '2026-01-01T00:05:00Z',
    counters: { queued: 0, fetched: 10, error: 1, blocked: 0 }
  },
  {
    id: TARGET_AUDIT,
    projectId: PROJECT,
    configurationId: 'c1',
    state: 'completed',
    phase: 'done',
    startedAt: '2026-02-01T00:00:00Z',
    completedAt: '2026-02-01T00:05:00Z',
    counters: { queued: 0, fetched: 11, error: 2, blocked: 0 }
  }
];

export const findingsByAudit: Readonly<Record<string, readonly Finding[]>> = {
  [BASE_AUDIT]: [
    { id: 'f-persist', ruleKey: 'rule.persisting', severity: 'warning', category: 'content', urlId: '1', message: 'Persists' },
    { id: 'f-resolved', ruleKey: 'rule.resolved', severity: 'error', category: 'content', urlId: '1', message: 'Resolved' }
  ],
  [TARGET_AUDIT]: [
    { id: 'f-persist-2', ruleKey: 'rule.persisting', severity: 'warning', category: 'content', urlId: '9', message: 'Persists' },
    { id: 'f-new', ruleKey: 'rule.new', severity: 'notice', category: 'linking', urlId: '9', message: 'New' }
  ]
};

export const urlsByAudit: Readonly<Record<string, readonly UrlRecordSummary[]>> = {
  [BASE_AUDIT]: [
    { id: '1', canonicalUrl: 'https://test/one', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 0, indexable: true, title: 'One' },
    { id: '2', canonicalUrl: 'https://test/two', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 1, indexable: true, title: 'Two' }
  ],
  [TARGET_AUDIT]: [
    { id: '9', canonicalUrl: 'https://test/one', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 0, indexable: true, title: 'One' },
    { id: '10', canonicalUrl: 'https://test/three', statusCode: 200, statusClass: '2xx', contentType: 'text/html', depth: 1, indexable: true, title: 'Three' }
  ]
};

export const scoresByAudit: Readonly<Record<string, AuditScores>> = {
  [BASE_AUDIT]: { overall: 80, categories: [{ category: 'content', score: 60, findingCount: 2 }] },
  [TARGET_AUDIT]: { overall: 70, categories: [{ category: 'content', score: 40, findingCount: 4 }] }
};

export const compareResponse: AuditCompareResponse = {
  newFindings: [{ id: 'f-new', ruleKey: 'rule.new', severity: 'notice', category: 'linking', urlId: '9', message: 'New' }],
  resolvedFindings: [{ id: 'f-resolved', ruleKey: 'rule.resolved', severity: 'error', category: 'content', urlId: '1', message: 'Resolved' }],
  metricDeltas: [{ metric: 'scoring.findings.total', before: 2, after: 2, delta: 0 }]
};

export const contentCompare: ContentCompareResponse = {
  canonicalUrl: 'https://test/one',
  title: { before: 'Old title', after: 'New title', changed: true },
  headings: [{ before: 'Heading', after: 'Heading changed', changed: true }],
  text: { before: '100', after: '120', changed: true },
  metadataChanges: [{ field: 'metaDescription', before: 'old', after: 'new' }]
};

/** Options for the comparison route table. */
export interface ComparisonRoutesOptions {
  readonly compare?: AuditCompareResponse | null;
  readonly content?: ContentCompareResponse | null;
  readonly audits?: readonly AuditSummary[] | null;
  readonly compareError?: string;
  readonly contentError?: string;
}

function auditId(call: FetchCall): string | null {
  const match = call.url.match(/\/api\/audits\/([^/]+)/);
  return match ? match[1] : null;
}

function page<T>(rows: readonly T[], call: FetchCall): T[] {
  const query = new URL(call.url, 'http://127.0.0.1').searchParams;
  const offset = Number(query.get('offset') ?? '0');
  const limit = Number(query.get('limit') ?? '200');
  return rows.slice(offset, offset + limit) as T[];
}

/** Builds the comparison route table. Order matters: specific fragments first. */
export function comparisonRoutes(options: ComparisonRoutesOptions = {}) {
  const audits = options.audits === undefined ? auditSummaries : options.audits;
  const compare = options.compare === undefined ? compareResponse : options.compare;
  const content = options.content === undefined ? contentCompare : options.content;
  return {
    '/compare/content': () => (content ? ok(content) : err('not-found', options.contentError ?? 'No content')),
    '/compare': () => (compare ? ok(compare) : err('not-found', options.compareError ?? 'No comparison')),
    '/findings': (call: FetchCall) => ok(page(findingsByAudit[auditId(call) ?? ''] ?? [], call)),
    '/urls': (call: FetchCall) => ok(page(urlsByAudit[auditId(call) ?? ''] ?? [], call)),
    '/scores': (call: FetchCall) => {
      const scores = scoresByAudit[auditId(call) ?? ''];
      return scores ? ok(scores) : err('not-found', 'No scores');
    },
    '/audits?': (call: FetchCall) => ok(page(audits ?? [], call))
  };
}

/** Typed fake client over the comparison routes. */
export function comparisonClient(options: ComparisonRoutesOptions = {}) {
  const routes = comparisonRoutes(options);
  const calls: FetchCall[] = [];
  const fetchLike = async (input: string, init?: RequestInit): Promise<Response> => {
    const call: FetchCall = {
      url: input,
      method: init?.method ?? 'GET',
      headers: {},
      body: typeof init?.body === 'string' ? init.body : null
    };
    calls.push(call);
    for (const [fragment, responder] of Object.entries(routes)) {
      if (input.includes(fragment)) {
        const payload = (responder as (call: FetchCall) => unknown)(call);
        if (payload instanceof Response) return payload;
        return new Response(JSON.stringify(payload), { status: 200, headers: { 'Content-Type': 'application/json' } });
      }
    }
    return new Response(JSON.stringify(err('not-found', `No fake route for ${input}`)), {
      status: 404,
      headers: { 'Content-Type': 'application/json' }
    });
  };
  const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:5000', fetch: fetchLike });
  return { api, calls };
}

/** Finds recorded calls whose URL contains a fragment. */
export function callsTo(calls: readonly FetchCall[], fragment: string): FetchCall[] {
  return calls.filter((call) => call.url.includes(fragment));
}

/** Selects an option on a native select under React's value tracker. */
export function selectOption(select: HTMLSelectElement, value: string): void {
  const setter = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')?.set;
  setter?.call(select, value);
  select.dispatchEvent(new Event('change', { bubbles: true }));
}
