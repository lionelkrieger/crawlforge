// @vitest-environment jsdom
/**
 * UI-16 custom extraction / search / snippet surface proofs (WP-12-07;
 * FS-CRAWL-001 §7.9/§7.16/§7.17, §8.2; FS-CRAWL-002 §7.1 virtualization):
 *  - ≤50 DOM rows at fixture scale and at 10,000 rows, with server-true totals
 *    and mid-dataset scroll;
 *  - the fixture's rendered-DOM injected text appears as a typed dynamic column;
 *  - custom search lists the matched snippet and the per-item overview;
 *  - snippet results expose their dynamic column;
 *  - offline / empty / envelope-error states.
 */

import { afterEach, describe, expect, it } from 'vitest';
import {
  domRowCount,
  INJECTED_TEXT,
  JS_CONTENT_URL,
  mountExtractionExplorer,
  mountSearchExplorer,
  mountSnippetSurface,
  byTestId,
  flush,
  renderWithMantine,
  seedExtractionRows,
  setScrollGeometry
} from './helpers';

afterEach(() => {
  document.body.innerHTML = '';
});

describe('CustomExtractionExplorer — virtualization (FS-CRAWL-002 §7.1)', () => {
  it('keeps ≤50 DOM rows over a 10,000-row dataset with true totals', async () => {
    const { view } = await mountExtractionExplorer({ extraction: seedExtractionRows(10000), summary: [] });
    expect(byTestId(view.container, 'extraction-explorer')).not.toBeNull();
    expect(domRowCount(view.container)).toBeGreaterThan(0);
    expect(domRowCount(view.container)).toBeLessThanOrEqual(50);
    expect(byTestId(view.container, 'cf-grid-total')!.textContent).toMatch(/10[,.]000 rows|10000 rows/);
    view.unmount();
  });

  it('keeps ≤50 DOM rows after scrolling into the middle of the dataset', async () => {
    const { view } = await mountExtractionExplorer({ extraction: seedExtractionRows(10000), summary: [] });
    const body = byTestId(view.container, 'cf-grid-body')!;
    setScrollGeometry(body, { scrollTop: 5000 * 36 });
    await flush(40);
    expect(domRowCount(view.container)).toBeLessThanOrEqual(50);
    expect(byTestId(view.container, 'cf-grid-row-5000')).not.toBeNull();
    expect(byTestId(view.container, 'cf-grid-row-0')).toBeNull();
    view.unmount();
  });
});

describe('CustomExtractionExplorer — fixture data + counts', () => {
  it('renders the injected-text dynamic column from /pages/js-content.html', async () => {
    const { view } = await mountExtractionExplorer();

    expect(byTestId(view.container, 'extraction-total')!.textContent).toContain('2 pages');
    expect(byTestId(view.container, 'extraction-columns')!.textContent).toContain('3 dynamic columns');
    expect(byTestId(view.container, 'extraction-values')!.textContent).toContain('4 values captured');
    expect(byTestId(view.container, 'extraction-discards')!.textContent).toContain('1 discarded');
    expect(byTestId(view.container, 'extraction-truncations')!.textContent).toContain('1 truncated');

    const gridText = view.container.textContent ?? '';
    expect(gridText).toContain(INJECTED_TEXT);
    expect(gridText).toContain(JS_CONTENT_URL);
    expect(gridText).toContain('19.99');
    expect(gridText).toContain('21.5');

    // Per-rule summary strip.
    expect(byTestId(view.container, 'extraction-rule-injected')).not.toBeNull();
    expect(byTestId(view.container, 'extraction-rule-price')).not.toBeNull();
    view.unmount();
  });

  it('shows the clean empty state for a zero-row audit', async () => {
    const { view } = await mountExtractionExplorer({ extraction: { columns: [], rows: [] }, summary: [] });
    expect(byTestId(view.container, 'extraction-empty')).not.toBeNull();
    view.unmount();
  });

  it('surfaces the envelope error', async () => {
    const { view } = await mountExtractionExplorer({ extractionError: 'extractions unavailable' });
    expect(byTestId(view.container, 'extraction-error')!.textContent).toContain('extractions unavailable');
    view.unmount();
  });

  it('shows the offline state without a backend client', async () => {
    const { CustomExtractionExplorer } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const view = await renderWithMantine(<CustomExtractionExplorer api={null} auditId="audit-12" />);
    await flush();
    expect(byTestId(view.container, 'extraction-offline')).not.toBeNull();
    view.unmount();
  });
});

describe('CustomSearchExplorer — snippets + overview', () => {
  it('lists the matched snippet with its occurrences and overview counts', async () => {
    const { view } = await mountSearchExplorer();

    expect(byTestId(view.container, 'custom-search-items')!.textContent).toContain('2 search items');
    expect(byTestId(view.container, 'custom-search-matches')!.textContent).toContain('2 matches');
    expect(byTestId(view.container, 'custom-search-urls')!.textContent).toContain('1 affected URLs');

    expect(byTestId(view.container, 'custom-search-item-injected')).not.toBeNull();
    expect(byTestId(view.container, 'custom-search-item-injected')!.getAttribute('data-matches')).toBe('2');
    expect(byTestId(view.container, 'search-snippet-7:injected')!.textContent).toContain(INJECTED_TEXT);

    const gridText = view.container.textContent ?? '';
    expect(gridText).toContain(JS_CONTENT_URL);
    view.unmount();
  });

  it('shows the empty and offline states', async () => {
    const empty = await mountSearchExplorer({ search: { overview: [], matches: [] } });
    expect(byTestId(empty.view.container, 'custom-search-empty')).not.toBeNull();
    empty.view.unmount();

    const { CustomSearchExplorer } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const offline = await renderWithMantine(<CustomSearchExplorer api={null} auditId="audit-12" />);
    await flush();
    expect(byTestId(offline.container, 'custom-search-offline')).not.toBeNull();
    offline.unmount();
  });
});

describe('SnippetResultsSurface — dynamic snippet columns', () => {
  it('renders the snippet output column joined to the URL', async () => {
    const { view } = await mountSnippetSurface();

    expect(byTestId(view.container, 'snippet-results-total')!.textContent).toContain('1 page');
    expect(byTestId(view.container, 'snippet-results-columns')!.textContent).toContain('1 dynamic column');
    expect(byTestId(view.container, 'snippet-results')!.textContent).toContain(JS_CONTENT_URL);
    expect(byTestId(view.container, 'snippet-results')!.textContent.toLowerCase()).toContain('true');
    view.unmount();
  });

  it('shows the empty and offline states', async () => {
    const empty = await mountSnippetSurface({ snippets: { columns: [], rows: [] } });
    expect(byTestId(empty.view.container, 'snippet-results-empty')).not.toBeNull();
    empty.view.unmount();

    const { SnippetResultsSurface } = await import('../../../src/frontend/src/surfaces/specialist/extraction');
    const offline = await renderWithMantine(<SnippetResultsSurface api={null} auditId="audit-12" />);
    await flush();
    expect(byTestId(offline.container, 'snippet-results-offline')).not.toBeNull();
    offline.unmount();
  });
});
