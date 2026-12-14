/**
 * Shared fixtures + harness for the custom extraction / search / snippet
 * suites (WP-12-07, UI-04/UI-16/UI-19).
 *
 * Real-producer → real-consumer: the wire fixtures are the ACTUAL locked
 * content-route shapes (`contracts/api/content`) produced by
 * ContentExplorerController, fed through the real typed loopback client. The
 * fixture rows mirror the fixture site's /pages/js-content.html (rendered-DOM
 * injected content) and the js-only link.
 */

import type { ReactNode } from 'react';
import { MantineProvider } from '@mantine/core';
import { crawlForgeTheme } from '../../../src/frontend/src/theme/theme';
import type {
  ExtractionRuleSummary,
  ExtractionValue,
  ExtractedContentResponse,
  SearchResultsResponse,
  SnippetResultsResponse
} from '../../../src/frontend/src/contracts/api/content';
import { fakeApiClient, render, flush, type FetchCall, type Mounted } from '../shell/helpers';
import { installGridStubs, primeGrid } from '../grid/helpers';
import {
  CustomExtractionExplorer,
  CustomSearchExplorer,
  SnippetResultsSurface
} from '../../../src/frontend/src/surfaces/specialist/extraction';

export { fakeApiClient, render, flush, byTestId, click, type FetchCall, type Mounted } from '../shell/helpers';
export { installGridStubs, primeGrid, setScrollGeometry } from '../grid/helpers';

/** Renders a component inside the dark-first Mantine provider (no shell). */
export function renderWithMantine(node: ReactNode): Promise<Mounted> {
  return render(
    <MantineProvider theme={crawlForgeTheme} forceColorScheme="dark">
      {node}
    </MantineProvider>
  );
}

export const AUDIT_ID = 'audit-12';

/** Fixture page: /pages/js-content.html carries script-injected text. */
export const JS_CONTENT_URL = 'http://127.0.0.1:47311/pages/js-content.html';

/** The rendered-DOM injection the fixture's script performs. */
export const INJECTED_TEXT = 'Injected by script after render';

/** Builds one extraction wire row (per URL + rule). */
export function extractionRow(
  urlId: string,
  url: string,
  ruleKey: string,
  values: Readonly<Record<string, string | number | boolean | null>>
): ExtractedContentResponse['rows'][number] {
  return { urlId, canonicalUrl: url, ruleKey, values };
}

/** The fixture extraction dataset: two rules over two pages. */
export function extractionFixture(): ExtractedContentResponse {
  return {
    columns: ['0', '1'],
    rows: [
      extractionRow('7', JS_CONTENT_URL, 'injected', { '0': INJECTED_TEXT }),
      extractionRow('7', JS_CONTENT_URL, 'price', { '0': 19.99 }),
      extractionRow('8', 'http://127.0.0.1:47311/pages/report.html', 'price', { '0': 21.5, '1': 22.75 })
    ]
  };
}

/** The fixture extraction summary. */
export function extractionSummary(): readonly ExtractionRuleSummary[] {
  return [
    { ruleKey: 'injected', pagesMatched: 1, valuesCaptured: 1, discards: 0, truncations: 0 },
    { ruleKey: 'price', pagesMatched: 2, valuesCaptured: 3, discards: 1, truncations: 1 }
  ];
}

/** The fixture custom-search dataset (injected text found). */
export function searchFixture(): SearchResultsResponse {
  return {
    overview: [
      { item: 'injected', matchCount: 2, urlCount: 1 },
      { item: 'missing', matchCount: 0, urlCount: 0 }
    ],
    matches: [
      {
        urlId: '7',
        canonicalUrl: JS_CONTENT_URL,
        item: 'injected',
        snippet: `...${INJECTED_TEXT}...`,
        occurrences: 2
      }
    ]
  };
}

/** The fixture snippet dataset: one snippet, one typed column. */
export function snippetFixture(): SnippetResultsResponse {
  return {
    columns: ['snippet.render_check.present'],
    rows: [
      {
        urlId: '7',
        canonicalUrl: JS_CONTENT_URL,
        snippetKey: 'render_check',
        values: { 'snippet.render_check.present': true }
      }
    ]
  };
}

/** Options for the route table. */
export interface ExtractionRoutesOptions {
  readonly extraction?: ExtractedContentResponse;
  readonly summary?: readonly ExtractionRuleSummary[];
  readonly search?: SearchResultsResponse;
  readonly snippets?: SnippetResultsResponse;
  readonly extractionError?: string;
  readonly searchError?: string;
  readonly snippetError?: string;
}

/** The locked content routes the surfaces read, with envelope pagination. */
export function extractionRoutes(options: ExtractionRoutesOptions = {}) {
  const extraction = options.extraction ?? extractionFixture();
  const summary = options.summary ?? extractionSummary();
  const search = options.search ?? searchFixture();
  const snippets = options.snippets ?? snippetFixture();

  return {
    '/extracted-content/summary': () => ({ data: { rules: summary } }),
    '/extracted-content': (call: FetchCall) => {
      if (options.extractionError) {
        return { data: null, error: { code: 'internal', message: options.extractionError } };
      }
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      const page = extraction.rows.slice(offset, offset + limit);
      return { data: { columns: extraction.columns, rows: page }, pagination: { offset, limit, total: extraction.rows.length } };
    },
    '/search-results': (call: FetchCall) => {
      if (options.searchError) {
        return { data: null, error: { code: 'internal', message: options.searchError } };
      }
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      const page = search.matches.slice(offset, offset + limit);
      return { data: { overview: search.overview, matches: page }, pagination: { offset, limit, total: search.matches.length } };
    },
    '/snippet-results': (call: FetchCall) => {
      if (options.snippetError) {
        return { data: null, error: { code: 'internal', message: options.snippetError } };
      }
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      const page = snippets.rows.slice(offset, offset + limit);
      return { data: { columns: snippets.columns, rows: page }, pagination: { offset, limit, total: snippets.rows.length } };
    }
  };
}

/** Typed fake client over the content routes. */
export function extractionClient(options: ExtractionRoutesOptions = {}) {
  return fakeApiClient(extractionRoutes(options));
}

/** Mounts the extraction explorer over the fake wire and primes the grid. */
export async function mountExtractionExplorer(options: ExtractionRoutesOptions = {}, props: Record<string, unknown> = {}) {
  installGridStubs();
  const { api, calls } = extractionClient(options);
  const view = await renderWithMantine(<CustomExtractionExplorer api={api} auditId={AUDIT_ID} {...props} />);
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls, api };
}

/** Mounts the custom search explorer. */
export async function mountSearchExplorer(options: ExtractionRoutesOptions = {}, props: Record<string, unknown> = {}) {
  installGridStubs();
  const { api, calls } = extractionClient(options);
  const view = await renderWithMantine(<CustomSearchExplorer api={api} auditId={AUDIT_ID} {...props} />);
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls, api };
}

/** Mounts the snippet results surface. */
export async function mountSnippetSurface(options: ExtractionRoutesOptions = {}, props: Record<string, unknown> = {}) {
  installGridStubs();
  const { api, calls } = extractionClient(options);
  const view = await renderWithMantine(<SnippetResultsSurface api={api} auditId={AUDIT_ID} {...props} />);
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls, api };
}

/** Deterministic large extraction dataset for the virtualization proof. */
export function seedExtractionRows(count: number): ExtractedContentResponse {
  const rows: {
    urlId: string;
    canonicalUrl: string;
    ruleKey: string;
    values: Readonly<Record<string, ExtractionValue>>;
  }[] = [];
  for (let index = 0; index < count; index += 1) {
    rows.push(extractionRow(
      String(index),
      `http://127.0.0.1:47311/pages/page-${index}.html`,
      index % 2 === 0 ? 'injected' : 'price',
      { '0': index % 2 === 0 ? INJECTED_TEXT : index }
    ));
  }
  return { columns: ['0'], rows };
}

/** Counts mounted grid row DOM nodes. */
export function domRowCount(container: HTMLElement): number {
  return container.querySelectorAll('[data-testid^="cf-grid-row-"]').length;
}
