/**
 * View models for the UI-16 custom extraction / search / snippet surfaces
 * (WP-12-07; FS-CRAWL-001 §8.2 "Custom extraction explorer", "Custom search",
 * "Snippet results"). Pure projections over the LOCKED content wire
 * (`contracts/api/content`), so the surfaces never widen the contract.
 *
 * @module surfaces/specialist/extraction/extractionModel
 */

import type {
  ExtractionRuleSummary,
  ExtractionValue,
  ExtractedContentResponse,
  SearchResultsResponse,
  SnippetResultsResponse
} from '../../../contracts/api/content';
import { EXTRACTION_COLUMN_PREFIX, SNIPPET_COLUMN_PREFIX, type ExtractionValueType } from './extractionKeys';
import type { ExtractionRuleFormValue } from './extractionPayload';

/** One dynamic column of a custom dataset (mirror of DynamicColumnDescriptor). */
export interface DynamicColumnView {
  readonly key: string;
  readonly label: string;
  readonly valueType: string;
  readonly source: string;
  readonly ordinal: number;
}

/** One row of the extraction explorer: one URL, every rule column. */
export interface ExtractionExplorerRow {
  readonly id: string;
  readonly urlId: string;
  readonly url: string;
  readonly values: Readonly<Record<string, ExtractionValue>>;
}

/** Aggregated extraction counts for the surface header. */
export interface ExtractionTotals {
  readonly pagesMatched: number;
  readonly valuesCaptured: number;
  readonly discards: number;
  readonly truncations: number;
  readonly ruleCount: number;
}

/** The loaded extraction explorer dataset. */
export interface ExtractionDataset {
  readonly columns: readonly DynamicColumnView[];
  readonly rows: readonly ExtractionExplorerRow[];
  readonly summary: readonly ExtractionRuleSummary[];
  readonly totals: ExtractionTotals;
}

/** One row of the custom search explorer. */
export interface SearchExplorerRow {
  readonly id: string;
  readonly urlId: string;
  readonly url: string;
  readonly item: string;
  readonly occurrences: number;
  readonly snippet: string | null;
}

/** The loaded custom search dataset. */
export interface SearchDataset {
  readonly overview: SearchResultsResponse['overview'];
  readonly rows: readonly SearchExplorerRow[];
  readonly totals: { readonly matches: number; readonly urlCount: number; readonly itemCount: number };
}

/** One row of the snippet results explorer: one URL, every snippet column. */
export interface SnippetExplorerRow {
  readonly id: string;
  readonly urlId: string;
  readonly url: string;
  readonly values: Readonly<Record<string, ExtractionValue>>;
}

/** The loaded snippet dataset. */
export interface SnippetDataset {
  readonly columns: readonly DynamicColumnView[];
  readonly rows: readonly SnippetExplorerRow[];
}

const EMPTY_TOTALS: ExtractionTotals = {
  pagesMatched: 0,
  valuesCaptured: 0,
  discards: 0,
  truncations: 0,
  ruleCount: 0
};

/** Infers a column type from the captured JSON values (fallback when unconfigured). */
function inferValueType(values: readonly ExtractionValue[]): string {
  for (const value of values) {
    if (typeof value === 'number') return 'number';
    if (typeof value === 'boolean') return 'boolean';
    if (typeof value === 'string') return 'text';
  }
  return 'text';
}

/** Builds the dynamic extraction columns (multi-valued rules expand to the busiest page). */
export function buildExtractionColumns(
  response: ExtractedContentResponse,
  configuredRules: readonly ExtractionRuleFormValue[] = []
): DynamicColumnView[] {
  const configured = new Map(configuredRules.map((rule) => [rule.name, rule]));
  const expansion = new Map<string, number>();
  const inferred = new Map<string, string>();
  const order: string[] = [];

  for (const row of response.rows) {
    if (!order.includes(row.ruleKey)) order.push(row.ruleKey);
    const values = Object.values(row.values);
    expansion.set(row.ruleKey, Math.max(expansion.get(row.ruleKey) ?? 0, values.length));
    const inferredType = inferValueType(values);
    if (inferredType !== 'text') inferred.set(row.ruleKey, inferredType);
    else if (!inferred.has(row.ruleKey)) inferred.set(row.ruleKey, 'text');
  }

  const columns: DynamicColumnView[] = [];
  for (const ruleKey of order) {
    const count = Math.max(1, expansion.get(ruleKey) ?? 1);
    const valueType = configured.get(ruleKey)?.valueType ?? inferred.get(ruleKey) ?? 'text';
    for (let ordinal = 0; ordinal < count; ordinal += 1) {
      const key = count === 1
        ? `${EXTRACTION_COLUMN_PREFIX}${ruleKey}`
        : `${EXTRACTION_COLUMN_PREFIX}${ruleKey}.${ordinal}`;
      columns.push({ key, label: ruleKey, valueType, source: ruleKey, ordinal });
    }
  }
  return columns;
}

/** Merges the per-(URL, rule) wire rows into one row per URL keyed by column. */
export function buildExtractionRows(
  response: ExtractedContentResponse,
  columns: readonly DynamicColumnView[]
): ExtractionExplorerRow[] {
  const byUrl = new Map<string, { urlId: string; url: string; values: Record<string, ExtractionValue> }>();
  const columnByRule = new Map<string, DynamicColumnView[]>();
  for (const column of columns) {
    const list = columnByRule.get(column.source) ?? [];
    list.push(column);
    columnByRule.set(column.source, list);
  }

  for (const row of response.rows) {
    const entry = byUrl.get(row.urlId) ?? { urlId: row.urlId, url: row.canonicalUrl, values: {} };
    const targets = columnByRule.get(row.ruleKey) ?? [];
    const ordinalKeys = Object.keys(row.values).sort((a, b) => Number(a) - Number(b));
    ordinalKeys.forEach((ordinalKey, index) => {
      const target = targets[index];
      if (target) entry.values[target.key] = row.values[ordinalKey];
    });
    byUrl.set(row.urlId, entry);
  }

  return [...byUrl.values()].map((entry) => ({
    id: entry.urlId,
    urlId: entry.urlId,
    url: entry.url,
    values: entry.values
  }));
}

/** Sums the per-rule summary into the surface header totals. */
export function buildExtractionTotals(summary: readonly ExtractionRuleSummary[]): ExtractionTotals {
  return summary.reduce(
    (acc, rule) => ({
      pagesMatched: acc.pagesMatched + rule.pagesMatched,
      valuesCaptured: acc.valuesCaptured + rule.valuesCaptured,
      discards: acc.discards + rule.discards,
      truncations: acc.truncations + rule.truncations,
      ruleCount: acc.ruleCount + 1
    }),
    { ...EMPTY_TOTALS }
  );
}

/** Assembles the extraction explorer dataset from the locked wire responses. */
export function buildExtractionDataset(
  response: ExtractedContentResponse,
  summary: readonly ExtractionRuleSummary[],
  configuredRules: readonly ExtractionRuleFormValue[] = []
): ExtractionDataset {
  const columns = buildExtractionColumns(response, configuredRules);
  const rows = buildExtractionRows(response, columns);
  return { columns, rows, summary, totals: buildExtractionTotals(summary) };
}

/** Assembles the custom search dataset from the locked wire response. */
export function buildSearchDataset(response: SearchResultsResponse): SearchDataset {
  const rows: SearchExplorerRow[] = response.matches.map((match) => ({
    id: `${match.urlId}:${match.item}`,
    urlId: match.urlId,
    url: match.canonicalUrl,
    item: match.item,
    occurrences: match.occurrences,
    snippet: match.snippet
  }));
  const urlIds = new Set(rows.map((row) => row.urlId));
  return {
    overview: response.overview,
    rows,
    totals: {
      matches: rows.reduce((sum, row) => sum + row.occurrences, 0),
      urlCount: urlIds.size,
      itemCount: response.overview.length
    }
  };
}

/** Builds the dynamic snippet columns from the response's effective column order. */
export function buildSnippetColumns(response: SnippetResultsResponse): DynamicColumnView[] {
  return response.columns.map((key, index) => {
    const [, source, ...rest] = key.split('.');
    const columnKey = rest.join('.');
    const valueType = inferSnippetValueType(response.rows, key);
    return {
      key,
      label: columnKey || key,
      valueType,
      source: source ?? key,
      ordinal: index,
    };
  });
}

function inferSnippetValueType(rows: readonly SnippetResultsResponse['rows'][number][], columnKey: string): string {
  for (const row of rows) {
    const value = row.values[columnKey];
    if (typeof value === 'number') return 'number';
    if (typeof value === 'boolean') return 'boolean';
    if (typeof value === 'string') return 'text';
  }
  return 'text';
}

/** Merges the per-(URL, snippet) wire rows into one row per URL. */
export function buildSnippetRows(
  response: SnippetResultsResponse,
  columns: readonly DynamicColumnView[]
): SnippetExplorerRow[] {
  const byUrl = new Map<string, { urlId: string; url: string; values: Record<string, ExtractionValue> }>();
  for (const row of response.rows) {
    const entry = byUrl.get(row.urlId) ?? { urlId: row.urlId, url: row.canonicalUrl, values: {} };
    for (const column of columns) {
      const value = row.values[column.key];
      if (value !== undefined) entry.values[column.key] = value;
    }
    byUrl.set(row.urlId, entry);
  }
  return [...byUrl.values()].map((entry) => ({ id: entry.urlId, urlId: entry.urlId, url: entry.url, values: entry.values }));
}

/** Assembles the snippet dataset from the locked wire response. */
export function buildSnippetDataset(response: SnippetResultsResponse): SnippetDataset {
  const columns = buildSnippetColumns(response);
  return { columns, rows: buildSnippetRows(response, columns) };
}

/** True when a column key belongs to the extraction namespace. */
export function isExtractionColumn(key: string): boolean {
  return key.startsWith(EXTRACTION_COLUMN_PREFIX);
}

/** True when a column key belongs to the snippet namespace. */
export function isSnippetColumn(key: string): boolean {
  return key.startsWith(SNIPPET_COLUMN_PREFIX);
}

/** Maps a configured extraction value type onto a column type name. */
export function columnTypeOf(valueType: ExtractionValueType): string {
  return valueType === 'number' || valueType === 'boolean' || valueType === 'datetime' ? valueType : 'text';
}
