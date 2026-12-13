/**
 * ListModeStartWireConformanceTests (WP-12-20 contract test).
 *
 * Real producer → real consumer: the UI-04 List Mode panel state (file picker
 * / clipboard paste body, header detection, configurable URL column) is
 * parsed by the real ingestion model and mapped by the real start-request
 * builder onto the locked `AuditStartRequest` contract, then serialized by the
 * real typed loopback client onto POST /api/audits. `listBounded` is the
 * additive discovery selector persisted by the backend into the existing
 * configuration_snapshot_json (WP-12-A1): true = list-bounded, absent = the
 * frozen list-only baseline. Only the network transport is faked.
 */

import { describe, expect, it } from 'vitest';
import {
  DEFAULT_LIST_MODE,
  MAX_LIST_DIAGNOSTICS,
  buildAuditStartRequest,
  isAbsoluteHttpUrl,
  listModeStartErrors,
  parseDelimitedLine,
  parseUrlList,
  type ListModeFormValue
} from '../../../src/frontend/src/surfaces/project/listMode';
import type { AuditStartRequest } from '../../../src/frontend/src/contracts/api/audits';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import { fakeFetch } from './helpers';

const TXT_LIST = ['http://127.0.0.1:47311/', 'not a url', 'http://127.0.0.1:47311/pages/noindex.html', ''].join('\n');

const CSV_LIST = ['status,url', '200,http://127.0.0.1:47311/', '404,http://127.0.0.1:47311/missing.html'].join('\n');

function listValue(patch: Partial<ListModeFormValue>): ListModeFormValue {
  return { ...DEFAULT_LIST_MODE, ...patch };
}

describe('ListModeStartWireConformanceTests', () => {
  describe('ingestion (clipboard paste / file body)', () => {
    it('parses a .txt list with per-line diagnostics for malformed entries', () => {
      const parsed = parseUrlList(TXT_LIST, listValue({ format: 'txt' }));
      expect(parsed.headerDetected).toBe(false);
      expect(parsed.entries.map((entry) => entry.line)).toEqual([1, 3]);
      expect(parsed.entries.map((entry) => entry.url)).toEqual([
        'http://127.0.0.1:47311/',
        'http://127.0.0.1:47311/pages/noindex.html'
      ]);
      expect(parsed.diagnostics).toEqual([
        { line: 2, raw: 'not a url', message: 'Not an absolute http(s) URL.' }
      ]);
      expect(parsed.diagnosticsTruncated).toBe(false);
    });

    it('parses .csv with automatic header detection and the URL column', () => {
      const parsed = parseUrlList(CSV_LIST, listValue({ format: 'csv' }));
      expect(parsed.headerDetected).toBe(true);
      expect(parsed.columns.map((column) => column.label)).toEqual(['status', 'url']);
      expect(parsed.urlColumnIndex).toBe(1); // auto-detected from the header token
      expect(parsed.entries).toHaveLength(2);

      const statusColumn = parseUrlList(CSV_LIST, listValue({ format: 'csv', urlColumn: 'status' }));
      expect(statusColumn.urlColumnIndex).toBe(0);
      expect(statusColumn.entries).toHaveLength(0);
      expect(statusColumn.diagnostics.map((diagnostic) => diagnostic.line)).toEqual([2, 3]);

      const noHeader = parseUrlList(CSV_LIST, listValue({ format: 'csv', header: 'absent' }));
      expect(noHeader.headerDetected).toBe(false);
      expect(noHeader.entries).toHaveLength(2);
      expect(noHeader.diagnostics[0]).toMatchObject({ line: 1, message: 'Not an absolute http(s) URL.' });
    });

    it('suppresses exact duplicates and keeps the first occurrence', () => {
      const parsed = parseUrlList('https://example.com/\nhttps://example.com/\n', listValue({}));
      expect(parsed.entries).toEqual([{ line: 1, raw: 'https://example.com/', url: 'https://example.com/' }]);
      expect(parsed.diagnostics[0].message).toBe('Duplicate of line 1.');
    });

    it('bounds stored diagnostics but counts every rejection', () => {
      const text = Array.from({ length: MAX_LIST_DIAGNOSTICS + 50 }, (_, index) => `bad-${index}`).join('\n');
      const parsed = parseUrlList(text, listValue({}));
      expect(parsed.diagnostics).toHaveLength(MAX_LIST_DIAGNOSTICS);
      expect(parsed.diagnosticCount).toBe(MAX_LIST_DIAGNOSTICS + 50);
      expect(parsed.diagnosticsTruncated).toBe(true);
    });

    it('parses quoted CSV cells and validates absolute http(s) only', () => {
      expect(parseDelimitedLine('1,"https://example.com/a,b",ok')).toEqual(['1', 'https://example.com/a,b', 'ok']);
      expect(isAbsoluteHttpUrl('https://example.com/')).toBe(true);
      expect(isAbsoluteHttpUrl('http://example.com/')).toBe(true);
      expect(isAbsoluteHttpUrl('ftp://example.com/')).toBe(false);
      expect(isAbsoluteHttpUrl('example.com')).toBe(false);
    });
  });

  describe('start-wire mapping', () => {
    it('maps list-bounded to listBounded: true', () => {
      const request = buildAuditStartRequest('7', listValue({ text: TXT_LIST, mode: 'list-bounded' }));
      expect(request).toEqual({
        configurationId: '7',
        urlList: ['http://127.0.0.1:47311/', 'http://127.0.0.1:47311/pages/noindex.html'],
        listMode: true,
        listBounded: true
      });
      // The builder output IS the locked contract shape.
      const contract: AuditStartRequest = request;
      expect(contract.listBounded).toBe(true);
    });

    it('keeps list-only on the frozen baseline (listBounded absent)', () => {
      const request = buildAuditStartRequest('7', listValue({ text: TXT_LIST, mode: 'list-only' }));
      expect(request.listMode).toBe(true);
      expect(request.urlList).toHaveLength(2);
      expect('listBounded' in request).toBe(false);
      expect(request.listBounded).toBeUndefined();
    });

    it('falls back to a plain configuration start when the list has no valid URL', () => {
      expect(buildAuditStartRequest('7', listValue({ text: '' }))).toEqual({ configurationId: '7' });
      expect(buildAuditStartRequest('7', listValue({ text: 'nope', mode: 'list-bounded' }))).toEqual({ configurationId: '7' });
    });

    it('mirrors the backend start validation', () => {
      expect(listModeStartErrors(listValue({ text: 'nope' }))).toHaveProperty('urlList');
      expect(listModeStartErrors(listValue({ mode: 'list-bounded' }))).toHaveProperty('listBounded');
      expect(listModeStartErrors(listValue({ text: TXT_LIST, mode: 'list-bounded' }))).toEqual({});
    });

    it('serializes the selector onto POST /api/audits through the real client', async () => {
      const { fetchLike, calls } = fakeFetch({ '/api/audits': () => ({ data: { auditId: '11', state: 'queued' } }) });
      const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:5000', fetch: fetchLike });
      const request = buildAuditStartRequest('7', listValue({ text: TXT_LIST, mode: 'list-bounded' }));
      await api.request('audits.start', { body: request });

      expect(calls).toHaveLength(1);
      expect(calls[0].method).toBe('POST');
      expect(calls[0].url).toBe('http://127.0.0.1:5000/api/audits');
      const sent = JSON.parse(calls[0].body ?? '{}') as Record<string, unknown>;
      expect(sent.listBounded).toBe(true);
      expect(sent.listMode).toBe(true);
      expect(sent.urlList).toEqual(request.urlList);
      expect(sent.configurationId).toBe('7');
    });
  });
});
