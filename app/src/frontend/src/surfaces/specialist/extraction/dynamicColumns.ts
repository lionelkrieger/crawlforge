/**
 * Dynamic-column plumbing for the query builder and exports
 * (WP-12-07, UI-19/UI-13/UI-20; FS-CRAWL-001 §8.7 / §8.4).
 *
 * One dynamic extraction/snippet column becomes:
 *  - a query-builder field named `extract:<ruleKey>:<ordinal>` /
 *    `snippet:<snippetKey>:<column>` (the LOCKED naming in grid/queryBuilder);
 *  - an export column named `custom.<rule>` / `custom.<rule>.<ordinal>` /
 *    `snippet.<key>.<column>` (the LOCKED DynamicColumnSchema naming the
 *    export dataset reader consumes).
 *
 * @module surfaces/specialist/extraction/dynamicColumns
 */

import { extractionField, snippetField } from '../../../grid/queryBuilder';
import type { QueryFieldDef } from '../../../grid/queryBuilder';
import { columnValueType, EXTRACTION_COLUMN_PREFIX, SNIPPET_COLUMN_PREFIX } from './extractionKeys';
import type { DynamicColumnView } from './extractionModel';

/** One export column (mirror of the export engine's ExportColumn). */
export interface ExportColumnView {
  readonly key: string;
  readonly label: string;
  readonly valueType: string;
}

/** True when the column is a multi-valued expansion (`<rule>.<ordinal>`). */
function isExpanded(column: DynamicColumnView): boolean {
  return column.key !== `${EXTRACTION_COLUMN_PREFIX}${column.source}`
    && column.key !== `${SNIPPET_COLUMN_PREFIX}${column.source}`;
}

/** Builds the query-builder field for one dynamic extraction column. */
export function extractionQueryField(column: DynamicColumnView): QueryFieldDef {
  const label = isExpanded(column) ? `${column.label} [${column.ordinal}]` : column.label;
  return {
    field: extractionField(column.source, String(column.ordinal)),
    label,
    valueKind: columnValueType(column.valueType),
    dynamicOrigin: column.source
  };
}

/** Builds the query-builder field for one dynamic snippet column. */
export function snippetQueryField(column: DynamicColumnView): QueryFieldDef {
  const prefix = `${SNIPPET_COLUMN_PREFIX}${column.source}.`;
  const columnKey = column.key.startsWith(prefix) ? column.key.slice(prefix.length) : column.label;
  return {
    field: snippetField(column.source, columnKey),
    label: column.label,
    valueKind: columnValueType(column.valueType),
    dynamicOrigin: column.source
  };
}

/** Builds query-builder fields for a mixed dynamic-column list. */
export function dynamicColumnFields(columns: readonly DynamicColumnView[]): QueryFieldDef[] {
  return columns.map((column) =>
    column.key.startsWith(SNIPPET_COLUMN_PREFIX) ? snippetQueryField(column) : extractionQueryField(column)
  );
}

/** Builds the export columns for a dynamic-column list (labels match the reader). */
export function exportColumns(columns: readonly DynamicColumnView[]): ExportColumnView[] {
  return columns.map((column) => ({
    key: column.key,
    label: isExpanded(column) ? `${column.label} [${column.ordinal}]` : column.label,
    valueType: column.valueType
  }));
}

/**
 * Splits a dynamic field name back into its origin parts. Returns null for a
 * static field. Mirrors the locked `extract:` / `snippet:` naming.
 */
export function parseDynamicField(field: string): {
  readonly kind: 'extract' | 'snippet';
  readonly source: string;
  readonly column: string;
} | null {
  if (field.startsWith('extract:')) {
    const rest = field.slice('extract:'.length);
    const separator = rest.indexOf(':');
    if (separator < 0) return null;
    return { kind: 'extract', source: rest.slice(0, separator), column: rest.slice(separator + 1) };
  }
  if (field.startsWith('snippet:')) {
    const rest = field.slice('snippet:'.length);
    const separator = rest.indexOf(':');
    if (separator < 0) return null;
    return { kind: 'snippet', source: rest.slice(0, separator), column: rest.slice(separator + 1) };
  }
  return null;
}
