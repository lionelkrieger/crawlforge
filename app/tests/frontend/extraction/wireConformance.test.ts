/**
 * Custom content wire conformance (WP-12-07, UI-16/UI-19; FS-CRAWL-001
 * §7.9/§7.16/§7.17, §8.2/§8.4/§8.7). Real-producer → real-consumer: the
 * fixtures are the ACTUAL locked content-route shapes, fed through the real
 * loaders, model builders and dynamic-column projections. The locked wire is
 * never widened.
 */

import { describe, expect, it } from 'vitest';
import {
  buildExtractionDataset,
  buildExtractionRows,
  buildSearchDataset,
  buildSnippetDataset,
  buildSnippetRows
} from '../../../src/frontend/src/surfaces/specialist/extraction';
import {
  dynamicColumnFields,
  exportColumns,
  parseDynamicField
} from '../../../src/frontend/src/surfaces/specialist/extraction/dynamicColumns';
import { extractionField, snippetField } from '../../../src/frontend/src/grid/queryBuilder';
import {
  extractionClient,
  extractionFixture,
  extractionSummary,
  searchFixture,
  snippetFixture
} from './helpers';

describe('extraction wire → explorer dataset', () => {
  it('maps the real wire rows onto per-URL rows with dynamic columns', () => {
    const response = extractionFixture();
    const dataset = buildExtractionDataset(response, extractionSummary());

    expect(dataset.columns.map((column) => column.key)).toEqual(['custom.injected', 'custom.price.0', 'custom.price.1']);
    expect(dataset.columns[0]).toMatchObject({ label: 'injected', valueType: 'text', source: 'injected', ordinal: 0 });
    expect(dataset.columns[1]).toMatchObject({ valueType: 'number', source: 'price', ordinal: 0 });

    expect(dataset.rows).toHaveLength(2);
    const jsPage = dataset.rows.find((row) => row.urlId === '7')!;
    expect(jsPage.values['custom.injected']).toBe('Injected by script after render');
    expect(jsPage.values['custom.price.0']).toBe(19.99);

    const reportPage = dataset.rows.find((row) => row.urlId === '8')!;
    expect(reportPage.values['custom.price.0']).toBe(21.5);
    expect(reportPage.values['custom.price.1']).toBe(22.75);
  });

  it('aggregates the per-rule summary into header totals', () => {
    const dataset = buildExtractionDataset(extractionFixture(), extractionSummary());
    expect(dataset.totals).toEqual({ pagesMatched: 3, valuesCaptured: 4, discards: 1, truncations: 1, ruleCount: 2 });
  });

  it('expands a multi-valued rule to the busiest page', () => {
    const response = extractionFixture();
    const columns = buildExtractionDataset(response, []).columns;
    const price = columns.filter((column) => column.source === 'price');
    expect(price).toHaveLength(2);
    expect(price.map((column) => column.ordinal)).toEqual([0, 1]);
  });

  it('uses the configured rule type when present', () => {
    const dataset = buildExtractionDataset(extractionFixture(), [], [
      { name: 'price', selector: '.price', valueType: 'number', allowMultiple: true, maxLength: null, required: false, source: 'auto', target: 'text', attributeName: null, pathInclude: [], pathExclude: [] }
    ]);
    expect(dataset.columns.find((column) => column.source === 'price')!.valueType).toBe('number');
  });
});

describe('search wire → explorer dataset', () => {
  it('maps matches and rebuilds the per-item overview', () => {
    const dataset = buildSearchDataset(searchFixture());
    expect(dataset.rows).toHaveLength(1);
    expect(dataset.rows[0]).toMatchObject({ urlId: '7', item: 'injected', occurrences: 2 });
    expect(dataset.totals).toEqual({ matches: 2, urlCount: 1, itemCount: 2 });
  });
});

describe('snippet wire → explorer dataset', () => {
  it('maps snippet columns and per-URL values', () => {
    const dataset = buildSnippetDataset(snippetFixture());
    expect(dataset.columns.map((column) => column.key)).toEqual(['snippet.render_check.present']);
    expect(dataset.columns[0]).toMatchObject({ source: 'render_check', valueType: 'boolean' });
    expect(dataset.rows).toHaveLength(1);
    expect(dataset.rows[0].values['snippet.render_check.present']).toBe(true);
  });
});

describe('dynamic columns → query builder + exports', () => {
  it('names query fields with the locked extract:/snippet: convention', () => {
    const dataset = buildExtractionDataset(extractionFixture(), []);
    const fields = dynamicColumnFields(dataset.columns);
    expect(fields.map((field) => field.field)).toEqual([
      extractionField('injected', '0'),
      extractionField('price', '0'),
      extractionField('price', '1')
    ]);
    expect(fields[0]).toMatchObject({ label: 'injected', valueKind: 'text', dynamicOrigin: 'injected' });
    expect(fields[2].label).toBe('price [1]');
  });

  it('names export columns with the locked custom. convention and [n] labels', () => {
    const dataset = buildExtractionDataset(extractionFixture(), []);
    expect(exportColumns(dataset.columns)).toEqual([
      { key: 'custom.injected', label: 'injected', valueType: 'text' },
      { key: 'custom.price.0', label: 'price [0]', valueType: 'number' },
      { key: 'custom.price.1', label: 'price [1]', valueType: 'number' }
    ]);
  });

  it('projects snippet columns onto snippet: query fields', () => {
    const dataset = buildSnippetDataset(snippetFixture());
    const fields = dynamicColumnFields(dataset.columns);
    expect(fields[0].field).toBe(snippetField('render_check', 'present'));
  });

  it('parses dynamic field names back to their origin', () => {
    expect(parseDynamicField('extract:price:1')).toEqual({ kind: 'extract', source: 'price', column: '1' });
    expect(parseDynamicField('snippet:render_check:present')).toEqual({ kind: 'snippet', source: 'render_check', column: 'present' });
    expect(parseDynamicField('url')).toBeNull();
  });
});

describe('loaders ↔ locked routes', () => {
  it('reads extraction + summary through the locked routes', async () => {
    const { api, calls } = extractionClient();
    const { loadExtraction } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const result = await loadExtraction(api, 'audit-12');

    expect(result.error).toBeNull();
    expect(result.rows).toHaveLength(2);
    expect(result.columns).toHaveLength(3);
    expect(calls.some((call) => call.url.includes('/extracted-content/summary'))).toBe(true);
    expect(calls.some((call) => call.url.includes('/extracted-content?') || call.url.includes('/extracted-content'))).toBe(true);
  });

  it('drains pagination and rebuilds the search overview', async () => {
    const { api } = extractionClient();
    const { loadSearch } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const result = await loadSearch(api, 'audit-12');
    expect(result.error).toBeNull();
    expect(result.totals.matches).toBe(2);
    expect(result.overview).toHaveLength(2);
  });

  it('loads snippet rows with their effective columns', async () => {
    const { api } = extractionClient();
    const { loadSnippets } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const result = await loadSnippets(api, 'audit-12');
    expect(result.error).toBeNull();
    expect(result.columns.map((column) => column.key)).toEqual(['snippet.render_check.present']);
    expect(result.rows[0].values['snippet.render_check.present']).toBe(true);
  });

  it('degrades honestly offline and on envelope errors', async () => {
    const { loadExtraction, loadSearch, loadSnippets } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const offline = await loadExtraction(null, 'audit-12');
    expect(offline.error).toContain('offline');

    const failing = extractionClient({ extractionError: 'boom' });
    const errored = await loadExtraction(failing.api, 'audit-12');
    expect(errored.error).toContain('boom');

    const searchError = await loadSearch(extractionClient({ searchError: 'no' }).api, 'audit-12');
    expect(searchError.error).toContain('no');
    const snippetError = await loadSnippets(extractionClient({ snippetError: 'no' }).api, 'audit-12');
    expect(snippetError.error).toContain('no');
  });
});

describe('row builders are pure and total-safe', () => {
  it('buildExtractionRows and buildSnippetRows never throw on empty responses', () => {
    expect(buildExtractionRows({ columns: [], rows: [] }, [])).toEqual([]);
    expect(buildSnippetRows({ columns: [], rows: [] }, [])).toEqual([]);
  });
});
