/**
 * Saved segment DTOs (FS-CRAWL-001 §8.7 "Segments"; CR-017; CAP-H-171).
 *
 * Routes: GET/POST/PUT/DELETE /api/segments — a named URL subset that filters
 * every report surface, chart and export. Segments persist in the locked
 * saved_views table under the API-owned surface key "segments" (WP-12-A4,
 * D-060); the include/exclude rule tree rides filter_json and display
 * timestamps ride the API-surface metadata sidecar. PUT/DELETE carry the
 * identifier in the body/query (the spec path has no {id} segment for this
 * route group).
 *
 * @module contracts/api/segments
 */

import type { EntityId, IsoTimestamp } from '../common/primitives';
import type { ListQuery } from '../common/pagination';

/** Source kind of a saved segment. */
export const SEGMENT_SOURCE_KIND_WIRE_VALUES = ['rules', 'savedquery'] as const;

/** Source kind of a saved segment. */
export type SegmentSourceKindWire = (typeof SEGMENT_SOURCE_KIND_WIRE_VALUES)[number];

/** Segment rule-kind wire tokens (the engine's lowercase enum wire names). */
export const SEGMENT_RULE_KIND_WIRE_VALUES = [
  'pathpattern',
  'regex',
  'host',
  'queryparameter',
  'pathdepth',
  'statusclass',
  'indexable'
] as const;

/** Segment rule-kind wire token. */
export type SegmentRuleKindWire = (typeof SEGMENT_RULE_KIND_WIRE_VALUES)[number];

/** True when a value is a known segment source-kind token. */
export function isSegmentSourceKindWire(value: unknown): value is SegmentSourceKindWire {
  return typeof value === 'string'
    && (SEGMENT_SOURCE_KIND_WIRE_VALUES as readonly string[]).includes(value);
}

/** True when a value is a known segment rule-kind token. */
export function isSegmentRuleKindWire(value: unknown): value is SegmentRuleKindWire {
  return typeof value === 'string'
    && (SEGMENT_RULE_KIND_WIRE_VALUES as readonly string[]).includes(value);
}

/** One segment clause (a saved-query-style rule). */
export interface SegmentRule {
  /** Rule-kind wire token. */
  readonly kind: SegmentRuleKindWire;
  /** Clause value (path pattern, regex, host, query parameter, depth, status class or boolean). */
  readonly value: string;
  /** Whether the clause is inverted. */
  readonly negate?: boolean;
  /** Whether matching is case-sensitive. */
  readonly caseSensitive?: boolean;
}

/** Segment rule tree: include clauses combine with OR; exclude clauses win. */
export interface SegmentRuleTree {
  /** Include clauses (an empty list matches every URL). */
  readonly include: readonly SegmentRule[];
  /** Exclude clauses (applied after include; exclude wins). */
  readonly exclude: readonly SegmentRule[];
}

/** Saved segment. */
export interface Segment {
  /** Segment identifier (the saved_views row id). */
  readonly id: EntityId;
  /** User-chosen display name. */
  readonly name: string;
  /** Source kind (rules | savedquery). */
  readonly sourceKind: SegmentSourceKindWire;
  /** The persisted include/exclude rule tree. */
  readonly ruleTree: SegmentRuleTree;
  /** Originating saved-query identifier, when authored from one. */
  readonly savedQueryId?: string | null;
  /** Member URL count for the requested audit (0 when no audit was supplied). */
  readonly count: number;
  /** Creation timestamp (API-surface metadata). */
  readonly createdAt: IsoTimestamp;
  /** Last-update timestamp (API-surface metadata). */
  readonly updatedAt: IsoTimestamp;
}

/** GET /api/segments — pagination, name search and audit-scoped counts. */
export interface SegmentListQuery extends ListQuery {
  /** Optional name search. */
  readonly search?: string;
  /** Optional audit identifier; when present, `count` is the member URL count. */
  readonly auditId?: string;
}

/** POST /api/segments — name, rule tree and optional originating saved query. */
export interface SegmentCreateRequest {
  readonly name: string;
  readonly ruleTree?: SegmentRuleTree;
  readonly savedQueryId?: string;
}

/** PUT /api/segments — identifier plus any subset of fields (null preserves). */
export interface SegmentUpdateRequest {
  readonly id: EntityId;
  readonly name?: string;
  readonly ruleTree?: SegmentRuleTree;
  readonly savedQueryId?: string | null;
}

/** DELETE /api/segments — identifier in the query string. */
export interface SegmentDeleteRequest {
  readonly id: EntityId;
}

/**
 * Runtime guard for the real frontend consumer: accepts a decoded REST
 * `data` element and confirms it carries the locked segment wire members.
 * Tolerant of additive members the backend may add later.
 */
export function isSegment(value: unknown): value is Segment {
  if (typeof value !== 'object' || value === null) {
    return false;
  }

  const candidate = value as Record<string, unknown>;
  if (typeof candidate.id !== 'string' || typeof candidate.name !== 'string') {
    return false;
  }

  if (!isSegmentSourceKindWire(candidate.sourceKind)) {
    return false;
  }

  const ruleTree = candidate.ruleTree;
  if (typeof ruleTree !== 'object' || ruleTree === null) {
    return false;
  }

  const tree = ruleTree as Record<string, unknown>;
  if (!Array.isArray(tree.include) || !Array.isArray(tree.exclude)) {
    return false;
  }

  if (typeof candidate.count !== 'number') {
    return false;
  }

  if (typeof candidate.createdAt !== 'string' || typeof candidate.updatedAt !== 'string') {
    return false;
  }

  return true;
}

/**
 * Runtime guard for a list payload: every element is a segment. The real
 * frontend consumer uses this after the typed client unwraps the envelope.
 */
export function isSegmentArray(value: unknown): value is readonly Segment[] {
  return Array.isArray(value) && value.every(isSegment);
}
