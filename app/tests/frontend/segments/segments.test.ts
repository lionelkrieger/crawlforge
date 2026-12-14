/**
 * Saved-segment wire conformance — the real frontend consumer.
 *
 * WP-12-A4 (D-060): the fixtures below are the ACTUAL REST JSON shapes the
 * segments route produces (SegmentsController + SavedViewSegmentStore over
 * saved_views). They are fed through the frozen contracts/api/segments guard
 * and the real typed loopback client, proving the frontend consumer binds the
 * producer payload without loss. The backend half lives in
 * CrawlForge.ContractConformance.Tests/SegmentWireConformanceTests.cs.
 */

import { describe, expect, it } from 'vitest';
import {
  SEGMENT_RULE_KIND_WIRE_VALUES,
  SEGMENT_SOURCE_KIND_WIRE_VALUES,
  isSegment,
  isSegmentArray,
  type Segment,
  type SegmentCreateRequest
} from '../../../src/frontend/src/contracts/api/segments';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';

/** The exact GET /api/segments `data` element the backend serializes. */
const PRODUCER_SEGMENT_JSON = `{
  "id": "12",
  "name": "HTML pages",
  "sourceKind": "rules",
  "ruleTree": {
    "include": [
      { "kind": "pathpattern", "value": "/pages/*.html", "negate": false, "caseSensitive": false }
    ],
    "exclude": []
  },
  "savedQueryId": null,
  "count": 2,
  "createdAt": "2026-12-14T12:00:00Z",
  "updatedAt": "2026-12-14T12:05:00Z"
}`;

/** The exact saved-query-backed variant (sourceKind savedquery). */
const PRODUCER_SAVED_QUERY_SEGMENT_JSON = `{
  "id": "13",
  "name": "Pages",
  "sourceKind": "savedquery",
  "ruleTree": {
    "include": [
      { "kind": "pathpattern", "value": "/pages/*", "negate": false, "caseSensitive": false }
    ],
    "exclude": [
      { "kind": "indexable", "value": "false", "negate": false, "caseSensitive": false }
    ]
  },
  "savedQueryId": "7",
  "count": 0,
  "createdAt": "2026-12-14T12:00:00Z",
  "updatedAt": "2026-12-14T12:00:00Z"
}`;

const ENVELOPE = (data: unknown): { data: unknown } => ({ data });

describe('saved segment wire consumer (WP-12-A4, §8.7)', () => {
  it('accepts the real producer payload and exposes every locked member', () => {
    const segment = JSON.parse(PRODUCER_SEGMENT_JSON) as Segment;
    expect(isSegment(segment)).toBe(true);

    expect(segment.id).toBe('12');
    expect(segment.name).toBe('HTML pages');
    expect(segment.sourceKind).toBe('rules');
    expect(segment.ruleTree.include).toHaveLength(1);
    expect(segment.ruleTree.include[0]).toEqual({
      kind: 'pathpattern',
      value: '/pages/*.html',
      negate: false,
      caseSensitive: false
    });
    expect(segment.ruleTree.exclude).toEqual([]);
    expect(segment.savedQueryId).toBeNull();
    expect(segment.count).toBe(2);
    expect(segment.createdAt).toBe('2026-12-14T12:00:00Z');
    expect(segment.updatedAt).toBe('2026-12-14T12:05:00Z');
  });

  it('accepts the saved-query-backed variant and binds the exclude clause', () => {
    const segment = JSON.parse(PRODUCER_SAVED_QUERY_SEGMENT_JSON) as Segment;
    expect(isSegment(segment)).toBe(true);
    expect(segment.sourceKind).toBe('savedquery');
    expect(segment.savedQueryId).toBe('7');
    expect(segment.ruleTree.exclude[0].kind).toBe('indexable');
    expect(segment.ruleTree.exclude[0].value).toBe('false');
  });

  it('rejects malformed payloads the picker must never bind', () => {
    const valid = JSON.parse(PRODUCER_SEGMENT_JSON) as Record<string, unknown>;
    expect(isSegment({ ...valid, id: 12 })).toBe(false);
    expect(isSegment({ ...valid, sourceKind: 'bogus' })).toBe(false);
    expect(isSegment({ ...valid, count: '2' })).toBe(false);
    expect(isSegment({ ...valid, ruleTree: { include: [] } })).toBe(false);
    expect(isSegment(null)).toBe(false);
    expect(isSegment({ ...valid, extra: 'additive' })).toBe(true);
  });

  it('guards a list payload', () => {
    const segments = JSON.parse(`[${PRODUCER_SEGMENT_JSON}, ${PRODUCER_SAVED_QUERY_SEGMENT_JSON}]`) as readonly Segment[];
    expect(isSegmentArray(segments)).toBe(true);
    expect(isSegmentArray([{ ...segments[0], count: '2' }])).toBe(false);
    expect(isSegmentArray([])).toBe(true);
  });

  it('mirrors the locked source-kind and rule-kind vocabulary', () => {
    expect([...SEGMENT_SOURCE_KIND_WIRE_VALUES]).toEqual(['rules', 'savedquery']);
    expect([...SEGMENT_RULE_KIND_WIRE_VALUES]).toEqual([
      'pathpattern',
      'regex',
      'host',
      'queryparameter',
      'pathdepth',
      'statusclass',
      'indexable'
    ]);
  });
});

describe('typed client ↔ segment route round-trip', () => {
  it('GET /api/segments returns the typed segment array the guard accepts', async () => {
    const produced = JSON.parse(PRODUCER_SEGMENT_JSON) as Segment;
    const calls: { url: string; init?: RequestInit }[] = [];
    const fetchStub = (async (input: string, init?: RequestInit) => {
      calls.push({ url: input, init });
      return new Response(JSON.stringify(ENVELOPE([produced])), {
        status: 200,
        headers: { 'Content-Type': 'application/json' }
      });
    });

    const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:47999', fetch: fetchStub });
    const envelope = await api.request('segments.list', { query: { auditId: '42', limit: 50 } });
    const segments = envelope.data;
    if (!isSegmentArray(segments)) {
      throw new Error('expected the segments route to return a segment array');
    }

    expect(calls).toHaveLength(1);
    expect(calls[0].url).toBe('http://127.0.0.1:47999/api/segments?auditId=42&limit=50');
    expect(segments[0].count).toBe(2);
  });

  it('POST /api/segments round-trips a create request into the producer wire', async () => {
    const produced = JSON.parse(PRODUCER_SAVED_QUERY_SEGMENT_JSON) as Segment;
    const calls: { url: string; init?: RequestInit }[] = [];
    const fetchStub = (async (input: string, init?: RequestInit) => {
      calls.push({ url: input, init });
      return new Response(JSON.stringify(ENVELOPE(produced)), {
        status: 201,
        headers: { 'Content-Type': 'application/json' }
      });
    });

    const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:47999', fetch: fetchStub });
    const request: SegmentCreateRequest = {
      name: 'Pages',
      ruleTree: { include: [{ kind: 'pathpattern', value: '/pages/*' }], exclude: [] },
      savedQueryId: '7'
    };
    const envelope = await api.request('segments.create', { body: request });
    const created = envelope.data;
    if (!isSegment(created)) {
      throw new Error('expected the segments route to return a segment');
    }

    expect(calls).toHaveLength(1);
    expect(calls[0].url).toBe('http://127.0.0.1:47999/api/segments');
    expect((calls[0].init?.method as string | undefined) ?? 'POST').toBe('POST');
    expect(JSON.parse(String(calls[0].init?.body))).toEqual(request);
    expect(created.sourceKind).toBe('savedquery');
  });
});
