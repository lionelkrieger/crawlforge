/**
 * Shared constants for the custom extraction / search / snippet family
 * (WP-12-07, UI-04/UI-13/UI-16/UI-19; FS-CRAWL-001 §7.9/§7.16/§7.17).
 *
 * The selector grammar mirrors the backend codec
 * (CrawlForge.Audit.Custom\CustomSelectorEncoding) exactly:
 *   [raw:|rendered:|both:] [xpath:|regex:] body [::markup|::outer| @attribute]
 * The backend remains the single decoder; this module is the UI's typed form
 * model so the configuration tab can offer source/target choices instead of
 * raw token editing.
 *
 * @module surfaces/specialist/extraction/extractionKeys
 */

/** Typed extraction value kinds (locked ExtractedValueType enum order). */
export const EXTRACTION_VALUE_TYPES = [
  { value: 'text', label: 'Text', wire: 0 },
  { value: 'number', label: 'Number', wire: 1 },
  { value: 'boolean', label: 'Boolean', wire: 2 },
  { value: 'datetime', label: 'Date/time', wire: 3 }
] as const;

export type ExtractionValueType = (typeof EXTRACTION_VALUE_TYPES)[number]['value'];

/** Document source selection (CAP-G-157). */
export const EXTRACTION_SOURCES = [
  { value: 'auto', label: 'Auto (rendered when rendered, else raw)' },
  { value: 'raw', label: 'Raw HTML' },
  { value: 'rendered', label: 'Rendered DOM' },
  { value: 'both', label: 'Both (raw then rendered)' }
] as const;

export type ExtractionSource = (typeof EXTRACTION_SOURCES)[number]['value'];

/** Capture target (CAP-G-156). */
export const EXTRACTION_TARGETS = [
  { value: 'text', label: 'Element text' },
  { value: 'inner-markup', label: 'Inner markup' },
  { value: 'outer-markup', label: 'Whole element (outer markup)' },
  { value: 'attribute', label: 'Named attribute' }
] as const;

export type ExtractionTarget = (typeof EXTRACTION_TARGETS)[number]['value'];

/** Selector method prefixes. */
export const SELECTOR_METHODS = [
  { value: 'css', label: 'CSS selector' },
  { value: 'xpath', label: 'XPath expression' },
  { value: 'regex', label: 'Regular expression' }
] as const;

export type SelectorMethod = (typeof SELECTOR_METHODS)[number]['value'];

/** Dynamic-column namespace prefixes (locked DynamicColumnSchema). */
export const EXTRACTION_COLUMN_PREFIX = 'custom.';
export const SNIPPET_COLUMN_PREFIX = 'snippet.';

/** Local diagnostic kinds (CustomDiagnosticKinds). */
export const CUSTOM_DIAGNOSTIC_KINDS = {
  invalid: 'invalid',
  truncated: 'truncated',
  discarded: 'discarded',
  error: 'error',
  timeout: 'timeout',
  outOfScope: 'out-of-scope',
  sourceUnavailable: 'source-unavailable',
  missing: 'missing'
} as const;

/** Bounds offered in the UI (documented engine defaults). */
export const DEFAULT_EXTRACTION_BOUNDS = {
  maxValuesPerPage: 100,
  defaultValueMaxLength: 10000,
  ruleTimeoutMs: 2000,
  regexTimeoutMs: 1000,
  maxMatchesPerPage: 1000,
  maxSnippetsPerPage: 20,
  snippetTimeoutMs: 2000,
  maxRowsCeiling: 1000
} as const;

/** Stable test ids for the extraction surfaces (walker + vitest). */
export const EXTRACTION_TESTIDS = {
  configPanel: 'config-panel-extraction',
  extractionSurface: 'extraction-explorer',
  searchSurface: 'custom-search-explorer',
  snippetSurface: 'snippet-results',
  selectorBuilder: 'selector-rule-builder'
} as const;

/** Human label for a value type. */
export function valueTypeLabel(value: string): string {
  return EXTRACTION_VALUE_TYPES.find((entry) => entry.value === value)?.label ?? value;
}

/** Human label for a source token. */
export function sourceLabel(value: string): string {
  return EXTRACTION_SOURCES.find((entry) => entry.value === value)?.label ?? value;
}

/** Human label for a capture target. */
export function targetLabel(value: string): string {
  return EXTRACTION_TARGETS.find((entry) => entry.value === value)?.label ?? value;
}

/** Maps a column type name to a query-builder value kind. */
export function columnValueType(columnType: string): 'text' | 'number' | 'boolean' | 'enum' {
  if (columnType === 'number') return 'number';
  if (columnType === 'boolean') return 'boolean';
  return 'text';
}
