/**
 * Client-side segment matcher (WP-12-18 binding of WP-12-A4's SegmentWire,
 * FS-CRAWL-001 §8.7). Mirrors the engine's `SegmentEvaluator` semantics so the
 * report surfaces can apply a selected segment's rule tree to rows already
 * loaded in the browser without a second backend round-trip:
 *
 *  - include clauses combine with OR (an empty include list matches every URL);
 *  - exclude clauses are applied after include and always win;
 *  - a clause with `negate` inverts;
 *  - an unparseable clause (bad regex, non-numeric depth) never matches.
 *
 * T2 (WP-12-A4): path-pattern clauses match the LITERAL absolute URL path
 * (`/pages/one.html`), never the collapsed template pattern (`/pages/*`).
 *
 * Pure and offline: no network, no DOM. Deterministic and safe to unit test.
 *
 * @module shell/segmentMatcher
 */

import type { SegmentRule, SegmentRuleTree } from '../contracts/api/segments';

/** The URL facts a segment clause can match against. */
export interface SegmentMatchInput {
  /** Canonical absolute URL (regex clauses match this). */
  readonly url: string;
  /** Host; derived from `url` when omitted. */
  readonly host?: string;
  /** Literal absolute path; derived from `url` when omitted. */
  readonly path?: string;
  /** Non-empty path segment count; derived from `path` when omitted. */
  readonly depth?: number;
  /** Query parameters with values; derived from `url` when omitted. */
  readonly queryParameters?: Readonly<Record<string, string>>;
  /** Crawl outcome class name (e.g. `200`/`2xx`); optional. */
  readonly statusClass?: string;
  /** Indexability verdict; optional. */
  readonly indexable?: boolean;
}

/** Resolved facts used by one evaluation. */
interface ResolvedFacts {
  readonly url: string;
  readonly host: string;
  readonly path: string;
  readonly depth: number;
  readonly queryParameters: Readonly<Record<string, string>>;
  readonly statusClass: string;
  readonly indexable: boolean;
}

/** Splits a URL into the fields the engine's candidate factory would project. */
function resolve(input: SegmentMatchInput): ResolvedFacts {
  let parsed: URL | null = null;
  try {
    parsed = new URL(input.url);
  } catch {
    parsed = null;
  }

  const path = input.path ?? parsed?.pathname ?? '';
  const depth = input.depth ?? countDepth(path);
  const queryParameters = input.queryParameters ?? parseQuery(parsed);

  return {
    url: input.url,
    host: input.host ?? parsed?.host ?? '',
    path,
    depth,
    queryParameters,
    statusClass: input.statusClass ?? '',
    indexable: input.indexable ?? false
  };
}

/** Non-empty path segment count (mirrors UrlPathPattern depth). */
function countDepth(path: string): number {
  return path.split('/').filter((segment) => segment.length > 0).length;
}

/** Query string → ordinal dictionary (mirrors SegmentCandidateFactory.ParseQuery). */
function parseQuery(parsed: URL | null): Readonly<Record<string, string>> {
  const result: Record<string, string> = {};
  if (!parsed) return result;
  parsed.searchParams.forEach((value, key) => {
    result[key] = value;
  });
  return result;
}

/** Regex metacharacters the engine escapes in a path wildcard. */
const WILDCARD_META = new Set(['.', '\\', '+', '(', ')', '[', ']', '{', '}', '^', '$', '|']);

/** Compiles a path wildcard (`*` any run, `?` one char) into an anchored regex. */
export function compileWildcard(pattern: string, caseSensitive: boolean): RegExp {
  let source = '^';
  for (const ch of pattern) {
    if (ch === '*') source += '.*';
    else if (ch === '?') source += '.';
    else if (WILDCARD_META.has(ch)) source += `\\${ch}`;
    else source += ch;
  }
  source += '$';
  return new RegExp(source, caseSensitive ? '' : 'i');
}

/** True when one clause matches the resolved facts (before negate). */
function matchesKind(rule: SegmentRule, facts: ResolvedFacts): boolean {
  switch (rule.kind) {
    case 'pathpattern': {
      if (rule.value.length === 0) return false;
      const comparison = rule.caseSensitive
        ? rule.value === facts.path
        : rule.value.toLowerCase() === facts.path.toLowerCase();
      if (comparison) return true;
      return compileWildcard(rule.value, rule.caseSensitive === true).test(facts.path);
    }
    case 'regex': {
      if (rule.value.length === 0) return false;
      try {
        return new RegExp(rule.value).test(facts.url);
      } catch {
        return false;
      }
    }
    case 'host':
      return rule.caseSensitive
        ? rule.value === facts.host
        : rule.value.toLowerCase() === facts.host.toLowerCase();
    case 'queryparameter':
      return matchesQueryParameter(rule.value, facts.queryParameters);
    case 'pathdepth': {
      const trimmed = rule.value.trim();
      if (!/^\d+$/.test(trimmed)) return false;
      return Number.parseInt(trimmed, 10) === facts.depth;
    }
    case 'statusclass':
      return rule.value.toLowerCase() === facts.statusClass.toLowerCase();
    case 'indexable':
      return rule.value.toLowerCase() === String(facts.indexable);
    default:
      return false;
  }
}

/** Query-parameter clause: presence, or `name=value` exact value. */
function matchesQueryParameter(
  clause: string,
  parameters: Readonly<Record<string, string>>
): boolean {
  const separator = clause.indexOf('=');
  const name = (separator < 0 ? clause : clause.slice(0, separator)).trim();
  if (name.length === 0) return false;

  const exactKey = Object.keys(parameters).find((key) => key === name);
  const caseInsensitiveKey =
    exactKey ?? Object.keys(parameters).find((key) => key.toLowerCase() === name.toLowerCase());
  const actual = caseInsensitiveKey === undefined ? undefined : parameters[caseInsensitiveKey];

  if (separator < 0) return actual !== undefined;
  if (actual === undefined) return false;
  return actual === clause.slice(separator + 1);
}

/** True when one clause matches the resolved facts, honouring `negate`. */
function matchesRule(rule: SegmentRule, facts: ResolvedFacts): boolean {
  const result = matchesKind(rule, facts);
  return rule.negate === true ? !result : result;
}

/** True when one clause matches a URL, honouring `negate`. */
export function matchesSegmentRule(rule: SegmentRule, input: SegmentMatchInput): boolean {
  return matchesRule(rule, resolve(input));
}

/** True when a URL is a member of a segment (include OR, exclude wins). */
export function matchesSegmentTree(
  tree: SegmentRuleTree | null | undefined,
  input: SegmentMatchInput
): boolean {
  if (!tree) return true;
  const facts = resolve(input);

  const included =
    tree.include.length === 0 || tree.include.some((rule) => matchesRule(rule, facts));
  if (!included) return false;

  // Exclude wins over include.
  return !tree.exclude.some((rule) => matchesRule(rule, facts));
}

/** Filters rows by a segment rule tree (null/undefined tree keeps every row). */
export function filterBySegmentTree<T>(
  rows: readonly T[],
  tree: SegmentRuleTree | null | undefined,
  toInput: (row: T) => SegmentMatchInput
): readonly T[] {
  if (!tree) return rows;
  return rows.filter((row) => matchesSegmentTree(tree, toInput(row)));
}
