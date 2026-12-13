/**
 * List-mode ingestion model for UI-04 Scope (FS-CRAWL-001 §5.10, §10.2).
 *
 * The audit start route accepts an explicit URL list (`urlList`), list-mode
 * semantics (`listMode`) and the additive discovery selector (`listBounded`,
 * WP-12-A1/D-041): `true` = list-bounded (discovery runs, off-list URLs are
 * skipped), `false`/absent = list-only (the frozen baseline). This module is
 * the REAL producer between the List Mode panel and that wire:
 *
 *  - `parseUrlList` ingests pasted or uploaded .txt/.csv text: header
 *    detection, configurable URL column, absolute http(s) validation with
 *    per-line diagnostics (bounded), and exact-duplicate suppression.
 *  - `buildAuditStartRequest` maps the panel selection onto the locked
 *    `AuditStartRequest` contract (`urlList`/`listMode`/`listBounded`).
 *
 * The engine does the authoritative parse → validation → canonicalization →
 * seen-set dedup → enqueue pipeline (backend ListModeIngestor); this preview
 * mirrors it closely enough to surface malformed lines before start and never
 * sends an entry the backend would reject. State is session-only: list mode is
 * chosen at audit start, never persisted into a configuration.
 *
 * @module surfaces/project/listMode
 */

import type { AuditStartRequest } from '../../contracts/api/audits';

/** Maximum stored per-line diagnostics (the rest are counted, not kept). */
export const MAX_LIST_DIAGNOSTICS = 200;

/** Maximum rows the preview table renders. */
export const LIST_PREVIEW_LIMIT = 25;

/** Source file format of the pasted/uploaded list. */
export type ListFileFormat = 'txt' | 'csv';

/** Header handling for .csv input. */
export type ListHeaderMode = 'auto' | 'present' | 'absent';

/** List-mode discovery selector (§10.2). */
export type ListDiscoveryMode = 'list-only' | 'list-bounded';

/**
 * List Mode panel state. Lives in the configuration form value for wiring,
 * but is NEVER serialized into a configuration payload.
 */
export interface ListModeFormValue {
  readonly format: ListFileFormat;
  /** Pasted or file-loaded list body (raw text). */
  readonly text: string;
  /** .csv header handling; .txt has no header row. */
  readonly header: ListHeaderMode;
  /** .csv URL column: header name, 0-based index, or null = auto-detect. */
  readonly urlColumn: string | number | null;
  readonly mode: ListDiscoveryMode;
}

/** Fresh panel state (empty list, list-only baseline). */
export const DEFAULT_LIST_MODE: ListModeFormValue = {
  format: 'txt',
  text: '',
  header: 'auto',
  urlColumn: null,
  mode: 'list-only'
};

/** One selectable column of the ingested table. */
export interface ListColumn {
  /** Stable key (header name when present, otherwise the index string). */
  readonly key: string;
  /** Display label (header name or "Column N"). */
  readonly label: string;
  readonly index: number;
}

/** One accepted URL line. */
export interface ListEntry {
  /** 1-based source line number (header included in the count). */
  readonly line: number;
  /** Trimmed raw source line. */
  readonly raw: string;
  /** Validated absolute http(s) URL. */
  readonly url: string;
}

/** One rejected line with its reason. */
export interface ListDiagnostic {
  readonly line: number;
  readonly raw: string;
  readonly message: string;
}

/** Full parse result of one list body. */
export interface ParsedUrlList {
  /** Accepted, de-duplicated entries in file order. */
  readonly entries: readonly ListEntry[];
  /** First {@link MAX_LIST_DIAGNOSTICS} rejected lines. */
  readonly diagnostics: readonly ListDiagnostic[];
  /** Total rejected lines (malformed + duplicates), before bounding. */
  readonly diagnosticCount: number;
  /** True when {@link diagnosticCount} exceeds the stored diagnostics. */
  readonly diagnosticsTruncated: boolean;
  /** Columns of the ingested table (one "URL" column for .txt). */
  readonly columns: readonly ListColumn[];
  /** True when the first row was treated as a header. */
  readonly headerDetected: boolean;
  /** Column index the URL is read from (null only when the table is empty). */
  readonly urlColumnIndex: number | null;
}

/** One preview row (valid entry or rejected line), in file order. */
export interface ListPreviewRow {
  readonly line: number;
  readonly value: string;
  readonly status: 'valid' | 'invalid';
  readonly message: string | null;
}

const HEADER_TOKENS = new Set(['url', 'urls', 'uri', 'link', 'links', 'address', 'loc', 'page', 'website', 'href']);

/** True when the value parses as an absolute http(s) URL (backend rule mirror). */
export function isAbsoluteHttpUrl(value: string): boolean {
  const text = value.trim();
  if (text.length === 0) return false;
  try {
    const url = new URL(text);
    return url.protocol === 'http:' || url.protocol === 'https:';
  } catch {
    return false;
  }
}

/** Infers the list format from a picked file name (.csv → csv, else txt). */
export function formatFromFileName(name: string): ListFileFormat {
  return name.trim().toLowerCase().endsWith('.csv') ? 'csv' : 'txt';
}

/**
 * Splits one CSV line into trimmed cells (RFC 4180 subset: double-quoted
 * cells, doubled quotes for a literal quote, commas outside quotes).
 */
export function parseDelimitedLine(line: string, delimiter = ','): string[] {
  const cells: string[] = [];
  let cell = '';
  let quoted = false;
  for (let index = 0; index < line.length; index += 1) {
    const char = line[index];
    if (quoted) {
      if (char === '"') {
        if (line[index + 1] === '"') {
          cell += '"';
          index += 1;
        } else {
          quoted = false;
        }
      } else {
        cell += char;
      }
    } else if (char === '"') {
      quoted = true;
    } else if (char === delimiter) {
      cells.push(cell.trim());
      cell = '';
    } else {
      cell += char;
    }
  }
  cells.push(cell.trim());
  return cells;
}

/**
 * Header heuristic for .csv rows: a known header token in row 1 wins;
 * otherwise row 1 is a header when it holds no URL but a later row does.
 */
export function detectHeaderRow(rows: readonly (readonly string[])[]): boolean {
  const first = rows[0];
  if (!first) return false;
  const tokens = first.map((cell) => cell.trim().toLowerCase());
  if (tokens.some((token) => HEADER_TOKENS.has(token))) return true;
  if (first.some((cell) => isAbsoluteHttpUrl(cell))) return false;
  return rows.slice(1).some((row) => row.some((cell) => isAbsoluteHttpUrl(cell)));
}

/**
 * Resolves the URL column: explicit index wins; an explicit header name
 * matches case-insensitively; otherwise auto-detect (header token first, then
 * the first column that ever carries a URL, then column 0).
 */
export function resolveUrlColumn(
  columns: readonly ListColumn[],
  dataRows: readonly (readonly string[])[],
  selection: string | number | null
): number {
  if (typeof selection === 'number') {
    return Math.max(0, Math.min(selection, Math.max(0, columns.length - 1)));
  }
  if (typeof selection === 'string') {
    const match = columns.find((column) => column.label.trim().toLowerCase() === selection.trim().toLowerCase());
    if (match) return match.index;
  }
  const headerMatch = columns.find((column) => HEADER_TOKENS.has(column.label.trim().toLowerCase()));
  if (headerMatch) return headerMatch.index;
  const width = dataRows.reduce((max, row) => Math.max(max, row.length), 0);
  for (let index = 0; index < width; index += 1) {
    if (dataRows.some((row) => isAbsoluteHttpUrl((row[index] ?? '').trim()))) return index;
  }
  return 0;
}

/**
 * Parses a pasted/uploaded list body. Blank lines are ignored; the first
 * occurrence of an exact URL wins; every other non-empty line is a diagnostic
 * (malformed or duplicate), stored up to {@link MAX_LIST_DIAGNOSTICS}.
 */
export function parseUrlList(
  text: string,
  options: Pick<ListModeFormValue, 'format' | 'header' | 'urlColumn'>
): ParsedUrlList {
  const rows: { line: number; cells: string[]; raw: string }[] = [];
  text.split(/\r?\n/).forEach((raw, index) => {
    const trimmed = raw.trim();
    if (trimmed.length === 0) return;
    rows.push({
      line: index + 1,
      cells: options.format === 'csv' ? parseDelimitedLine(trimmed) : [trimmed],
      raw: trimmed
    });
  });

  const headerDetected =
    options.format === 'csv' &&
    (options.header === 'present' || (options.header === 'auto' && detectHeaderRow(rows.map((row) => row.cells))));
  const dataRows = headerDetected ? rows.slice(1) : rows;
  const width = rows.reduce((max, row) => Math.max(max, row.cells.length), 0);
  const headerCells = headerDetected ? rows[0]?.cells ?? [] : [];
  const columns: ListColumn[] = Array.from({ length: Math.max(width, 1) }, (_, index) => {
    const header = headerCells[index]?.trim() ?? '';
    return {
      key: headerDetected ? header || `column-${index}` : String(index),
      label: headerDetected ? header || `Column ${index + 1}` : `Column ${index + 1}`,
      index
    };
  });
  const urlColumnIndex = resolveUrlColumn(columns, dataRows.map((row) => row.cells), options.urlColumn);

  const entries: ListEntry[] = [];
  const diagnostics: ListDiagnostic[] = [];
  const firstLineByUrl = new Map<string, number>();
  let diagnosticCount = 0;
  const reject = (line: number, raw: string, message: string) => {
    diagnosticCount += 1;
    if (diagnostics.length < MAX_LIST_DIAGNOSTICS) diagnostics.push({ line, raw, message });
  };

  for (const row of dataRows) {
    const value = (row.cells[urlColumnIndex] ?? '').trim();
    if (!isAbsoluteHttpUrl(value)) {
      reject(row.line, row.raw, value.length === 0 ? 'Missing URL in the selected column.' : 'Not an absolute http(s) URL.');
      continue;
    }
    const firstLine = firstLineByUrl.get(value);
    if (firstLine !== undefined) {
      reject(row.line, row.raw, `Duplicate of line ${firstLine}.`);
      continue;
    }
    firstLineByUrl.set(value, row.line);
    entries.push({ line: row.line, raw: row.raw, url: value });
  }

  return {
    entries,
    diagnostics,
    diagnosticCount,
    diagnosticsTruncated: diagnosticCount > diagnostics.length,
    columns,
    headerDetected,
    urlColumnIndex: rows.length === 0 ? null : urlColumnIndex
  };
}

/**
 * Maps the List Mode panel selection onto the REAL audit-start wire. With no
 * valid URL the request is a plain configuration start (the backend rejects
 * list mode without a list); list-only keeps the frozen baseline by omitting
 * `listBounded`, list-bounded sets it to true.
 */
export function buildAuditStartRequest(configurationId: string, listMode: ListModeFormValue): AuditStartRequest {
  const parsed = parseUrlList(listMode.text, listMode);
  const urlList = parsed.entries.map((entry) => entry.url);
  if (urlList.length === 0) return { configurationId };
  return {
    configurationId,
    urlList,
    listMode: true,
    ...(listMode.mode === 'list-bounded' ? { listBounded: true } : {})
  };
}

/**
 * Client-side start validation mirroring the backend's 400 rules: list mode
 * needs at least one valid URL and list-bounded implies list mode.
 */
export function listModeStartErrors(listMode: ListModeFormValue): Record<string, string> {
  const parsed = parseUrlList(listMode.text, listMode);
  const errors: Record<string, string> = {};
  if (listMode.text.trim().length > 0 && parsed.entries.length === 0) {
    errors.urlList = 'The list contains no valid URLs.';
  }
  if (listMode.mode === 'list-bounded' && parsed.entries.length === 0) {
    errors.listBounded = 'List-bounded mode requires at least one valid URL.';
  }
  return errors;
}

/** First {@link LIST_PREVIEW_LIMIT} preview rows (valid entries + diagnostics) in file order. */
export function listPreview(parsed: ParsedUrlList, limit = LIST_PREVIEW_LIMIT): readonly ListPreviewRow[] {
  const rows: ListPreviewRow[] = [
    ...parsed.entries.map((entry) => ({ line: entry.line, value: entry.url, status: 'valid' as const, message: null })),
    ...parsed.diagnostics.map((diagnostic) => ({
      line: diagnostic.line,
      value: diagnostic.raw,
      status: 'invalid' as const,
      message: diagnostic.message
    }))
  ];
  return rows.sort((left, right) => left.line - right.line).slice(0, limit);
}
