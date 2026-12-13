/**
 * List Mode panel (UI-04 Scope; FS-CRAWL-001 §5.10/§10.2, WP-12-20).
 *
 * Ingests an explicit URL list from a .txt/.csv file picker or clipboard
 * paste, previews it with bounded per-line diagnostics, and selects the
 * discovery mode (list-only baseline / list-bounded). The selection maps onto
 * the REAL audit-start wire through `buildAuditStartRequest` in `listMode.ts`;
 * the panel itself never starts an audit (WP-12-17 owns the wiring).
 *
 * @module surfaces/project/ListModePanel
 */

import { useMemo, useRef, useState } from 'react';
import { Button, Group, NativeSelect, Table, Text, Textarea } from '@mantine/core';
import {
  LIST_PREVIEW_LIMIT,
  MAX_LIST_DIAGNOSTICS,
  formatFromFileName,
  listModeStartErrors,
  listPreview,
  parseUrlList,
  type ListDiscoveryMode,
  type ListFileFormat,
  type ListHeaderMode,
  type ListModeFormValue
} from './listMode';
import { FieldSection } from './editorFields';

/** Reads a picked file as text (Blob.text with a FileReader fallback). */
async function readFileText(file: File): Promise<string> {
  if (typeof file.text === 'function') return file.text();
  return new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result ?? ''));
    reader.onerror = () => reject(reader.error ?? new Error('Failed to read the file.'));
    reader.readAsText(file);
  });
}

/** List Mode panel props: the session-only list state carried by the form value. */
export interface ListModePanelProps {
  readonly value: ListModeFormValue;
  readonly onChange: (next: ListModeFormValue) => void;
}

/** URL-list ingestion, preview and discovery-mode selector. */
export function ListModePanel({ value, onChange }: ListModePanelProps) {
  const fileInput = useRef<HTMLInputElement>(null);
  const [fileError, setFileError] = useState<string | null>(null);
  const parsed = useMemo(() => parseUrlList(value.text, value), [value]);
  const preview = useMemo(() => listPreview(parsed), [parsed]);
  const startErrors = listModeStartErrors(value);

  const pickFile = async (file: File | undefined) => {
    if (!file) return;
    setFileError(null);
    try {
      const text = await readFileText(file);
      onChange({ ...value, format: formatFromFileName(file.name), text, header: 'auto', urlColumn: null });
    } catch (cause) {
      setFileError(cause instanceof Error ? cause.message : 'Failed to read the file.');
    }
  };

  return (
    <FieldSection
      title="List mode (§10.2)"
      note="An explicit URL list for this audit. List-only crawls exactly the list; list-bounded also runs discovery but enqueues only listed URLs. Malformed lines are rejected with a diagnostic and never sent. Headers are used for table semantics (status, URL column, …) and are not enqueued (§10.2 row 3)."
      testid="config-list-mode-section"
    >
      <NativeSelect
        label="File format"
        value={value.format}
        data={[
          { value: 'txt', label: 'Text (.txt) — one URL per line' },
          { value: 'csv', label: 'CSV (.csv) — URL column selected below' }
        ]}
        onChange={(event) => onChange({ ...value, format: event.currentTarget.value as ListFileFormat, urlColumn: null })}
        data-testid="list-mode-format"
      />
      <Group gap="xs">
        <Button variant="light" size="compact-sm" onClick={() => fileInput.current?.click()} data-testid="list-mode-choose-file">
          Choose .txt/.csv file
        </Button>
        <input
          ref={fileInput}
          type="file"
          accept=".txt,.csv,text/plain,text/csv"
          onChange={(event) => void pickFile(event.currentTarget.files?.[0])}
          data-testid="list-mode-file"
          style={{ display: 'none' }}
        />
      </Group>
      {fileError ? (
        <Text size="xs" c="red" data-testid="list-mode-file-error">
          {fileError}
        </Text>
      ) : null}
      <Textarea
        label="Paste URL list"
        description="Paste from the clipboard. The textarea and the file picker feed the same ingestion."
        value={value.text}
        autosize
        minRows={3}
        placeholder={'https://example.com/\nhttps://example.com/page'}
        onChange={(event) => onChange({ ...value, text: event.currentTarget.value })}
        data-testid="list-mode-paste"
      />
      {value.format === 'csv' ? (
        <Group grow align="flex-start">
          <NativeSelect
            label="Header row"
            value={value.header}
            data={[
              { value: 'auto', label: 'Auto-detect' },
              { value: 'present', label: 'First row is a header' },
              { value: 'absent', label: 'No header row' }
            ]}
            onChange={(event) => onChange({ ...value, header: event.currentTarget.value as ListHeaderMode, urlColumn: null })}
            data-testid="list-mode-header"
          />
          <NativeSelect
            label="URL column"
            value={value.urlColumn === null ? 'auto' : String(value.urlColumn)}
            data={[
              { value: 'auto', label: 'Auto-detect' },
              ...parsed.columns.map((column) => ({ value: String(column.index), label: column.label }))
            ]}
            onChange={(event) => {
              const next = event.currentTarget.value;
              onChange({ ...value, urlColumn: next === 'auto' ? null : Number(next) });
            }}
            data-testid="list-mode-url-column"
          />
        </Group>
      ) : null}
      <NativeSelect
        label="Discovery mode"
        description="Maps to the start wire: list-only leaves listBounded absent (frozen baseline); list-bounded sends listBounded: true."
        value={value.mode}
        data={[
          { value: 'list-only', label: 'List only (no discovery)' },
          { value: 'list-bounded', label: 'List bounded (discovery, off-list URLs skipped)' }
        ]}
        onChange={(event) => onChange({ ...value, mode: event.currentTarget.value as ListDiscoveryMode })}
        data-testid="list-mode-mode"
      />
      {startErrors.urlList ? (
        <Text size="xs" c="red" data-testid="list-mode-error-urlList">
          {startErrors.urlList}
        </Text>
      ) : null}
      {startErrors.listBounded ? (
        <Text size="xs" c="red" data-testid="list-mode-error-listBounded">
          {startErrors.listBounded}
        </Text>
      ) : null}
      <Text size="xs" data-testid="list-mode-summary">
        {`${parsed.entries.length} valid · ${parsed.diagnosticCount} rejected${
          parsed.diagnosticsTruncated ? ` (diagnostics capped at ${MAX_LIST_DIAGNOSTICS})` : ''
        }${parsed.headerDetected ? ' · header detected' : ''}`}
      </Text>
      {preview.length > 0 ? (
        <Table withTableBorder withColumnBorders data-testid="list-mode-preview">
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Line</Table.Th>
              <Table.Th>Value</Table.Th>
              <Table.Th>Verdict</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {preview.map((row) => (
              <Table.Tr key={`${row.line}-${row.status}`} data-testid={`list-mode-preview-row-${row.line}`}>
                <Table.Td>{row.line}</Table.Td>
                <Table.Td>
                  <Text size="xs" lineClamp={1}>
                    {row.value}
                  </Text>
                </Table.Td>
                <Table.Td>
                  <Text size="xs" c={row.status === 'valid' ? 'teal' : 'red'}>
                    {row.status === 'valid' ? 'valid' : row.message}
                  </Text>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      ) : null}
      {parsed.diagnosticCount + parsed.entries.length > preview.length ? (
        <Text size="xs" c="dimmed" data-testid="list-mode-preview-truncated">
          {`Preview shows the first ${LIST_PREVIEW_LIMIT} rows.`}
        </Text>
      ) : null}
    </FieldSection>
  );
}
