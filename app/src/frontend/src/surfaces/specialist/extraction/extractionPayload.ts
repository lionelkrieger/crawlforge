/**
 * Typed form model + wire codec for the custom extraction / search / snippet
 * configuration document (WP-12-07, UI-04; FS-CRAWL-001 §7.9/§7.16/§7.17).
 *
 * The stored document is ONE opaque JSON column
 * (`crawl_configurations.custom_extraction_rules_json`). The backend
 * `CustomDefinitionPayload` is the single authority for parsing/serializing;
 * this module mirrors its wire shape and selector grammar so the UI can offer
 * typed controls (source, capture target, value type, bounds) and so the
 * surface tests can prove the two codecs agree. A rules-only payload
 * serializes to the baseline bare array, preserving every pre-existing
 * consumer (engine parser, export dataset reader).
 *
 * @module surfaces/specialist/extraction/extractionPayload
 */

import {
  EXTRACTION_SOURCES,
  EXTRACTION_TARGETS,
  EXTRACTION_VALUE_TYPES,
  type ExtractionSource,
  type ExtractionTarget,
  type ExtractionValueType
} from './extractionKeys';

// ── Form model ──────────────────────────────────────────────────────────────

/** URL-path include/exclude scoping (PathScope). */
export interface PathScopeFormValue {
  readonly includePrefixes: readonly string[];
  readonly excludePrefixes: readonly string[];
}

/** One extraction rule as edited in the UI (selector body without source token). */
export interface ExtractionRuleFormValue {
  readonly name: string;
  readonly selector: string;
  readonly valueType: ExtractionValueType;
  readonly allowMultiple: boolean;
  readonly maxLength: number | null;
  readonly required: boolean;
  readonly source: ExtractionSource;
  readonly target: ExtractionTarget;
  readonly attributeName: string | null;
  readonly pathInclude: readonly string[];
  readonly pathExclude: readonly string[];
}

/** One custom search item as edited in the UI. */
export interface SearchItemFormValue {
  readonly key: string;
  readonly pattern: string;
  readonly isRegex: boolean;
  readonly negativeTerms: readonly string[];
  readonly rawMarkup: boolean;
  readonly pathInclude: readonly string[];
  readonly pathExclude: readonly string[];
}

/** One JavaScript snippet as edited in the UI. */
export interface SnippetFormValue {
  readonly key: string;
  readonly name: string;
  readonly javascript: string;
  readonly maxRows: number;
  readonly timeoutMs: number | null;
  readonly pathInclude: readonly string[];
  readonly pathExclude: readonly string[];
  readonly isolated: boolean;
}

/** The whole custom-definition form value. */
export interface CustomDefinitionFormValue {
  readonly rules: readonly ExtractionRuleFormValue[];
  readonly searchItems: readonly SearchItemFormValue[];
  readonly snippets: readonly SnippetFormValue[];
}

/** An empty definition set (the off-by-default baseline). */
export const EMPTY_DEFINITION: CustomDefinitionFormValue = {
  rules: [],
  searchItems: [],
  snippets: []
};

/** A blank rule row for the "add rule" action. */
export function newRule(): ExtractionRuleFormValue {
  return {
    name: '',
    selector: '',
    valueType: 'text',
    allowMultiple: false,
    maxLength: null,
    required: false,
    source: 'auto',
    target: 'text',
    attributeName: null,
    pathInclude: [],
    pathExclude: []
  };
}

/** A blank search item row for the "add item" action. */
export function newSearchItem(): SearchItemFormValue {
  return {
    key: '',
    pattern: '',
    isRegex: false,
    negativeTerms: [],
    rawMarkup: false,
    pathInclude: [],
    pathExclude: []
  };
}

/** A blank snippet row for the "add snippet" action. */
export function newSnippet(): SnippetFormValue {
  return {
    key: '',
    name: '',
    javascript: '',
    maxRows: 100,
    timeoutMs: null,
    pathInclude: [],
    pathExclude: [],
    isolated: true
  };
}

// ── Selector codec (mirror of CustomSelectorEncoding) ────────────────────────

/** Decoded selector parts. */
export interface DecodedSelector {
  readonly source: ExtractionSource;
  readonly target: ExtractionTarget;
  readonly attributeName: string | null;
  /** Selector body: method prefix preserved, source token + target suffix removed. */
  readonly body: string;
}

const SOURCE_TOKENS: ReadonlyArray<readonly [string, ExtractionSource]> = [
  ['raw', 'raw'],
  ['rendered', 'rendered'],
  ['both', 'both']
];

/** Encodes a form rule into the canonical selector string. */
export function encodeSelector(rule: ExtractionRuleFormValue): string {
  const prefix =
    rule.source === 'raw' || rule.source === 'rendered' || rule.source === 'both' ? `${rule.source}:` : '';
  let suffix = '';
  if (rule.target === 'inner-markup') suffix = '::markup';
  else if (rule.target === 'outer-markup') suffix = '::outer';
  else if (rule.target === 'attribute' && rule.attributeName?.trim()) suffix = ` @${rule.attributeName.trim()}`;
  return `${prefix}${rule.selector.trim()}${suffix}`;
}

/** Decodes a selector string; unknown/malformed tokens degrade to the baseline. */
export function decodeSelector(selector: string | null | undefined): DecodedSelector {
  let text = selector?.trim() ?? '';
  if (text.length === 0) {
    return { source: 'auto', target: 'text', attributeName: null, body: text };
  }

  let source: ExtractionSource = 'auto';
  for (const [token, value] of SOURCE_TOKENS) {
    if (text.toLowerCase().startsWith(token) && text.length > token.length && text[token.length] === ':') {
      source = value;
      text = text.slice(token.length + 1).trimStart();
      break;
    }
  }

  if (text.toLowerCase().startsWith('regex:')) {
    return { source, target: 'text', attributeName: null, body: text };
  }

  let body = text;
  let target: ExtractionTarget = 'text';
  let attributeName: string | null = null;

  const markupIndex = body.toLowerCase().lastIndexOf('::markup');
  const outerIndex = body.toLowerCase().lastIndexOf('::outer');
  const attributeIndex = body.lastIndexOf(' @');

  let cutoff = -1;
  if (markupIndex >= 0) {
    target = 'inner-markup';
    cutoff = markupIndex;
  }
  if (outerIndex >= 0 && outerIndex > cutoff) {
    target = 'outer-markup';
    cutoff = outerIndex;
  }
  if (attributeIndex >= 0 && attributeIndex > cutoff) {
    target = 'attribute';
    attributeName = body.slice(attributeIndex + 2).trim();
    cutoff = attributeIndex;
  }
  if (cutoff >= 0) {
    body = body.slice(0, cutoff).trim();
  }

  return { source, target, attributeName, body };
}

/** The selector method implied by a selector body. */
export function selectorMethodOf(body: string): 'css' | 'xpath' | 'regex' {
  const text = body.trim().toLowerCase();
  if (text.startsWith('xpath:')) return 'xpath';
  if (text.startsWith('regex:')) return 'regex';
  return 'css';
}

// ── Wire shape ──────────────────────────────────────────────────────────────

/** Wire value type numeric codes (locked ExtractedValueType). */
const VALUE_TYPE_WIRE: Record<ExtractionValueType, number> = {
  text: 0,
  number: 1,
  boolean: 2,
  datetime: 3
};

const WIRE_VALUE_TYPE: Record<number, ExtractionValueType> = {
  0: 'text',
  1: 'number',
  2: 'boolean',
  3: 'datetime'
};

export interface ExtractionRuleWire {
  readonly name: string;
  readonly selector: string;
  readonly valueType: number;
  readonly allowMultiple: boolean;
  readonly maxLength: number | null;
  readonly required: boolean;
}

export interface SearchItemWire {
  readonly key: string;
  readonly pattern: string;
  readonly isRegex: boolean;
  readonly negativeTerms: readonly string[] | null;
  readonly rawMarkup: boolean;
  readonly pathInclude: readonly string[] | null;
  readonly pathExclude: readonly string[] | null;
}

export interface SnippetWire {
  readonly key: string;
  readonly name: string;
  readonly javascript: string;
  readonly maxRows: number;
  readonly timeoutMs: number | null;
  readonly pathInclude: readonly string[] | null;
  readonly pathExclude: readonly string[] | null;
}

export type CustomDefinitionWire =
  | readonly ExtractionRuleWire[]
  | {
      readonly rules: readonly ExtractionRuleWire[];
      readonly searchItems: readonly SearchItemWire[];
      readonly snippets: readonly SnippetWire[];
    };

// ── Parse (tolerant; mirrors CustomDefinitionPayload.Parse) ─────────────────

function asString(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function asBoolean(value: unknown): boolean {
  return value === true;
}

function asInt(value: unknown): number | null {
  return typeof value === 'number' && Number.isInteger(value) ? value : null;
}

function asStringList(value: unknown): readonly string[] {
  if (!Array.isArray(value)) return [];
  return value.filter((entry): entry is string => typeof entry === 'string' && entry.length > 0);
}

function parsePathScope(item: Record<string, unknown>): { readonly pathInclude: readonly string[]; readonly pathExclude: readonly string[] } {
  return { pathInclude: asStringList(item.pathInclude), pathExclude: asStringList(item.pathExclude) };
}

function parseValueType(item: Record<string, unknown>): ExtractionValueType {
  const value = item.valueType;
  if (typeof value === 'number' && WIRE_VALUE_TYPE[value]) return WIRE_VALUE_TYPE[value];
  if (typeof value === 'string') {
    const match = EXTRACTION_VALUE_TYPES.find((entry) => entry.value === value.toLowerCase());
    if (match) return match.value;
  }
  return 'text';
}

function parseRule(item: Record<string, unknown>): ExtractionRuleFormValue | null {
  const name = asString(item.name);
  if (name.length === 0) return null;
  const decoded = decodeSelector(asString(item.selector));
  return {
    name,
    selector: decoded.body,
    valueType: parseValueType(item),
    allowMultiple: asBoolean(item.allowMultiple),
    maxLength: asInt(item.maxLength),
    required: asBoolean(item.required),
    source: decoded.source,
    target: decoded.target,
    attributeName: decoded.attributeName,
    ...parsePathScope(item)
  };
}

function parseSearchItem(item: Record<string, unknown>): SearchItemFormValue | null {
  const key = asString(item.key);
  if (key.length === 0) return null;
  return {
    key,
    pattern: asString(item.pattern),
    isRegex: asBoolean(item.isRegex),
    negativeTerms: asStringList(item.negativeTerms),
    rawMarkup: asBoolean(item.rawMarkup),
    ...parsePathScope(item)
  };
}

function parseSnippet(item: Record<string, unknown>): SnippetFormValue | null {
  const key = asString(item.key);
  if (key.length === 0) return null;
  return {
    key,
    name: asString(item.name),
    javascript: asString(item.javascript),
    maxRows: asInt(item.maxRows) ?? 100,
    timeoutMs: asInt(item.timeoutMs),
    ...parsePathScope(item),
    isolated: item.isolated === false ? false : true
  };
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/**
 * Tolerantly parses the configuration document. Malformed JSON, a malformed
 * member or an unknown value type yields the definitions that did parse —
 * never throws.
 */
export function parseDefinitionPayload(json: string | null | undefined): CustomDefinitionFormValue {
  if (!json || json.trim().length === 0) return EMPTY_DEFINITION;
  let root: unknown;
  try {
    root = JSON.parse(json);
  } catch {
    return EMPTY_DEFINITION;
  }

  if (Array.isArray(root)) {
    return { ...EMPTY_DEFINITION, rules: parseRules(root) };
  }
  if (isRecord(root)) {
    return {
      rules: parseRules(root.rules),
      searchItems: parseSearchItems(root.searchItems),
      snippets: parseSnippets(root.snippets)
    };
  }
  return EMPTY_DEFINITION;
}

function parseRules(value: unknown): readonly ExtractionRuleFormValue[] {
  if (!Array.isArray(value)) return [];
  return value.filter(isRecord).map(parseRule).filter((rule): rule is ExtractionRuleFormValue => rule !== null);
}

function parseSearchItems(value: unknown): readonly SearchItemFormValue[] {
  if (!Array.isArray(value)) return [];
  return value.filter(isRecord).map(parseSearchItem).filter((item): item is SearchItemFormValue => item !== null);
}

function parseSnippets(value: unknown): readonly SnippetFormValue[] {
  if (!Array.isArray(value)) return [];
  return value.filter(isRecord).map(parseSnippet).filter((item): item is SnippetFormValue => item !== null);
}

// ── Serialize ───────────────────────────────────────────────────────────────

function toRuleWire(rule: ExtractionRuleFormValue): ExtractionRuleWire {
  return {
    name: rule.name,
    selector: encodeSelector(rule),
    valueType: VALUE_TYPE_WIRE[rule.valueType],
    allowMultiple: rule.allowMultiple,
    maxLength: rule.maxLength,
    required: rule.required
  };
}

function toSearchItemWire(item: SearchItemFormValue): SearchItemWire {
  return {
    key: item.key,
    pattern: item.pattern,
    isRegex: item.isRegex,
    negativeTerms: item.negativeTerms,
    rawMarkup: item.rawMarkup,
    pathInclude: item.pathInclude,
    pathExclude: item.pathExclude
  };
}

function toSnippetWire(snippet: SnippetFormValue): SnippetWire {
  return {
    key: snippet.key,
    name: snippet.name,
    javascript: snippet.javascript,
    maxRows: snippet.maxRows,
    timeoutMs: snippet.timeoutMs,
    pathInclude: snippet.pathInclude,
    pathExclude: snippet.pathExclude
  };
}

/**
 * Serializes the form value. Rules-only emits the baseline bare array (the
 * shape the export dataset reader and the engine parser already accept); a
 * payload carrying search items or snippets emits the object document.
 */
export function serializeDefinitionPayload(value: CustomDefinitionFormValue): string {
  const rules = value.rules.map(toRuleWire);
  if (value.searchItems.length === 0 && value.snippets.length === 0) {
    return JSON.stringify(rules);
  }
  return JSON.stringify({
    rules,
    searchItems: value.searchItems.map(toSearchItemWire),
    snippets: value.snippets.map(toSnippetWire)
  });
}

// ── Validation ──────────────────────────────────────────────────────────────

/** Field-level validation errors keyed by a stable row path. */
export type DefinitionErrors = Record<string, string>;

const SOURCE_VALUES = new Set<string>(EXTRACTION_SOURCES.map((entry) => entry.value));
const TARGET_VALUES = new Set<string>(EXTRACTION_TARGETS.map((entry) => entry.value));

function validateRule(rule: ExtractionRuleFormValue, index: number): DefinitionErrors {
  const errors: DefinitionErrors = {};
  const path = `rules[${index}]`;
  if (!rule.name.trim()) errors[`${path}.name`] = 'Rule name is required.';
  if (!rule.selector.trim()) errors[`${path}.selector`] = 'Selector is required.';
  if (!SOURCE_VALUES.has(rule.source)) errors[`${path}.source`] = 'Unknown document source.';
  if (!TARGET_VALUES.has(rule.target)) errors[`${path}.target`] = 'Unknown capture target.';
  if (rule.target === 'attribute' && !rule.attributeName?.trim()) {
    errors[`${path}.attributeName`] = 'Attribute name is required for attribute capture.';
  }
  if (rule.maxLength !== null && (!Number.isInteger(rule.maxLength) || rule.maxLength <= 0)) {
    errors[`${path}.maxLength`] = 'Length cap must be a positive integer.';
  }
  if (rule.allowMultiple && rule.maxLength === null && rule.valueType === 'text') {
    // Legal; documented default length cap applies. No error.
  }
  return errors;
}

function validateSearchItem(item: SearchItemFormValue, index: number): DefinitionErrors {
  const errors: DefinitionErrors = {};
  const path = `searchItems[${index}]`;
  if (!item.key.trim()) errors[`${path}.key`] = 'Item key is required.';
  if (!item.pattern.trim()) errors[`${path}.pattern`] = 'Search pattern is required.';
  return errors;
}

function validateSnippet(snippet: SnippetFormValue, index: number): DefinitionErrors {
  const errors: DefinitionErrors = {};
  const path = `snippets[${index}]`;
  if (!snippet.key.trim()) errors[`${path}.key`] = 'Snippet key is required.';
  if (!snippet.javascript.trim()) errors[`${path}.javascript`] = 'Snippet source is required.';
  if (!Number.isInteger(snippet.maxRows) || snippet.maxRows <= 0) {
    errors[`${path}.maxRows`] = 'Row bound must be a positive integer.';
  }
  if (snippet.timeoutMs !== null && (!Number.isInteger(snippet.timeoutMs) || snippet.timeoutMs <= 0)) {
    errors[`${path}.timeoutMs`] = 'Timeout must be a positive integer.';
  }
  return errors;
}

/** Validates the whole definition set; an empty result means it is saveable. */
export function validateDefinitionPayload(value: CustomDefinitionFormValue): DefinitionErrors {
  const errors: DefinitionErrors = {};
  value.rules.forEach((rule, index) => Object.assign(errors, validateRule(rule, index)));
  value.searchItems.forEach((item, index) => Object.assign(errors, validateSearchItem(item, index)));
  value.snippets.forEach((snippet, index) => Object.assign(errors, validateSnippet(snippet, index)));
  return errors;
}

/** True when the definition set passes validation. */
export function isDefinitionValid(value: CustomDefinitionFormValue): boolean {
  return Object.keys(validateDefinitionPayload(value)).length === 0;
}

// ── Immutable row operations ────────────────────────────────────────────────

export function addRule(current: CustomDefinitionFormValue, rule: ExtractionRuleFormValue = newRule()): CustomDefinitionFormValue {
  return { ...current, rules: [...current.rules, rule] };
}

export function updateRule(current: CustomDefinitionFormValue, index: number, patch: Partial<ExtractionRuleFormValue>): CustomDefinitionFormValue {
  return { ...current, rules: current.rules.map((rule, position) => (position === index ? { ...rule, ...patch } : rule)) };
}

export function removeRule(current: CustomDefinitionFormValue, index: number): CustomDefinitionFormValue {
  return { ...current, rules: current.rules.filter((_rule, position) => position !== index) };
}

export function moveRule(current: CustomDefinitionFormValue, index: number, delta: -1 | 1): CustomDefinitionFormValue {
  const target = index + delta;
  if (target < 0 || target >= current.rules.length) return current;
  const rules = [...current.rules];
  const [entry] = rules.splice(index, 1);
  rules.splice(target, 0, entry);
  return { ...current, rules };
}

export function addSearchItem(current: CustomDefinitionFormValue, item: SearchItemFormValue = newSearchItem()): CustomDefinitionFormValue {
  return { ...current, searchItems: [...current.searchItems, item] };
}

export function updateSearchItem(current: CustomDefinitionFormValue, index: number, patch: Partial<SearchItemFormValue>): CustomDefinitionFormValue {
  return { ...current, searchItems: current.searchItems.map((item, position) => (position === index ? { ...item, ...patch } : item)) };
}

export function removeSearchItem(current: CustomDefinitionFormValue, index: number): CustomDefinitionFormValue {
  return { ...current, searchItems: current.searchItems.filter((_item, position) => position !== index) };
}

export function addSnippet(current: CustomDefinitionFormValue, snippet: SnippetFormValue = newSnippet()): CustomDefinitionFormValue {
  return { ...current, snippets: [...current.snippets, snippet] };
}

export function updateSnippet(current: CustomDefinitionFormValue, index: number, patch: Partial<SnippetFormValue>): CustomDefinitionFormValue {
  return { ...current, snippets: current.snippets.map((snippet, position) => (position === index ? { ...snippet, ...patch } : snippet)) };
}

export function removeSnippet(current: CustomDefinitionFormValue, index: number): CustomDefinitionFormValue {
  return { ...current, snippets: current.snippets.filter((_snippet, position) => position !== index) };
}

// ── Selector → form rule (Finder picker / query-builder send target) ────────

/**
 * Builds a form rule from a captured selector (UI-19 send-to-extraction).
 * The selector is stored as the CSS or XPath body with the baseline source and
 * element-text target; the user refines source/target in the config tab.
 * The XPath alternative is stored with the backend's `xpath:` method prefix.
 */
export function ruleFromCapturedSelector(
  selector: string,
  options: { readonly name?: string; readonly method?: 'css' | 'xpath' } = {}
): ExtractionRuleFormValue {
  const method = options.method ?? selectorMethodOf(selector);
  const body = method === 'xpath' && !selector.trim().toLowerCase().startsWith('xpath:')
    ? `xpath:${selector.trim()}`
    : selector.trim();
  const decoded = decodeSelector(body);
  const fallbackName = decoded.body.length > 0 ? decoded.body.slice(0, 40) : 'selector-rule';
  return {
    ...newRule(),
    name: options.name?.trim() || fallbackName,
    selector: decoded.body,
    source: decoded.source,
    target: decoded.target,
    attributeName: decoded.attributeName
  };
}
