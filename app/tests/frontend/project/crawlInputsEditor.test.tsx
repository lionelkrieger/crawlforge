// @vitest-environment jsdom
/**
 * Crawl-inputs editor tests (WP-12-20, UI-04): sitemap-seed rows on the
 * Directives tab, the unreachable-robots policy selector on the Crawl as tab,
 * and the List Mode panel on the Scope tab, all bound to the real form model.
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { useState } from 'react';
import { ConfigurationEditor } from '../../../src/frontend/src/surfaces/project/ConfigurationEditor';
import { defaultConfigurationForm, type ConfigurationFormValue } from '../../../src/frontend/src/surfaces/project/configurationModel';
import { buildAuditStartRequest } from '../../../src/frontend/src/surfaces/project/listMode';
import {
  byTestId,
  click,
  clickTab,
  flush,
  renderProject,
  selectNative,
  typeInto,
  uploadFile,
  waitFor,
  type Mounted
} from './helpers';

const TXT_LIST = ['http://127.0.0.1:47311/', 'not a url', 'http://127.0.0.1:47311/pages/noindex.html'].join('\n');
const CSV_LIST = ['status,url', '200,http://127.0.0.1:47311/', '404,http://127.0.0.1:47311/missing.html'].join('\n');

let mounted: Mounted | null = null;

beforeEach(() => {
  document.body.replaceChildren();
});

afterEach(() => {
  mounted?.unmount();
  mounted = null;
});

function Harness({ initial, latest }: { initial: ConfigurationFormValue; latest: { current: ConfigurationFormValue } }) {
  const [value, setValue] = useState(initial);
  return (
    <ConfigurationEditor
      value={value}
      onChange={(next) => {
        latest.current = next;
        setValue(next);
      }}
    />
  );
}

async function renderEditor() {
  const initial = defaultConfigurationForm('http://127.0.0.1:47311/');
  const latest = { current: initial };
  mounted = await renderProject(<Harness initial={initial} latest={latest} />);
  await flush();
  return { container: mounted.container, latest };
}

describe('sitemap seeds (Directives tab)', () => {
  it('adds, edits and removes seed rows', async () => {
    const { container, latest } = await renderEditor();
    await clickTab(container, 'Directives');

    expect(byTestId(container, 'config-sitemap-seeds-empty')).not.toBeNull();
    click(byTestId(container, 'config-sitemap-seeds-add')!);
    await flush();
    typeInto(byTestId(container, 'config-sitemap-seeds-input-0') as HTMLInputElement, 'http://127.0.0.1:47311/sitemap.xml');
    await flush();
    expect(latest.current.sitemapSeeds).toEqual(['http://127.0.0.1:47311/sitemap.xml']);

    click(byTestId(container, 'config-sitemap-seeds-add')!);
    await flush();
    typeInto(byTestId(container, 'config-sitemap-seeds-input-1') as HTMLInputElement, 'ftp://bad/sitemap.xml');
    await flush();
    expect(container.textContent).toContain('Must be an absolute http or https URL.');

    click(byTestId(container, 'config-sitemap-seeds-remove-0')!);
    await flush();
    expect(latest.current.sitemapSeeds).toEqual(['ftp://bad/sitemap.xml']);
    click(byTestId(container, 'config-sitemap-seeds-remove-0')!);
    await flush();
    expect(latest.current.sitemapSeeds).toEqual([]);
    await waitFor(() => byTestId(container, 'config-sitemap-seeds-empty') !== null);
  });
});

describe('robots policy selector (Crawl as and capture tab)', () => {
  it('defaults to crawl-and-flag and maps both directions onto the form', async () => {
    const { container, latest } = await renderEditor();
    await clickTab(container, 'Crawl as and capture');

    const select = byTestId(container, 'config-robots-policy') as HTMLSelectElement;
    expect(select.value).toBe('crawl-and-flag');
    expect(Array.from(select.options).map((option) => option.value)).toEqual(['crawl-and-flag', 'skip-host']);

    await selectNative(container, 'config-robots-policy', 'skip-host');
    expect(latest.current.robotsPolicy).toBe('skip-host');

    await selectNative(container, 'config-robots-policy', 'crawl-and-flag');
    expect(latest.current.robotsPolicy).toBe('crawl-and-flag');
  });
});

describe('List Mode panel (Scope tab)', () => {
  it('pastes a list, previews diagnostics and selects the discovery mode', async () => {
    const { container, latest } = await renderEditor();
    typeInto(byTestId(container, 'list-mode-paste') as HTMLTextAreaElement, TXT_LIST);
    await flush();
    expect(latest.current.listMode.text).toBe(TXT_LIST);
    expect(byTestId(container, 'list-mode-summary')!.textContent).toContain('2 valid');
    expect(byTestId(container, 'list-mode-summary')!.textContent).toContain('1 rejected');
    expect(byTestId(container, 'list-mode-preview-row-2')).not.toBeNull();

    await selectNative(container, 'list-mode-mode', 'list-bounded');
    expect(latest.current.listMode.mode).toBe('list-bounded');
    expect(buildAuditStartRequest('7', latest.current.listMode).listBounded).toBe(true);
  });

  it('switches to .csv, detects the header and reconfigures the URL column', async () => {
    const { container, latest } = await renderEditor();
    typeInto(byTestId(container, 'list-mode-paste') as HTMLTextAreaElement, CSV_LIST);
    await flush();
    await selectNative(container, 'list-mode-format', 'csv');
    expect(latest.current.listMode.format).toBe('csv');
    expect(byTestId(container, 'list-mode-summary')!.textContent).toContain('header detected');
    expect(byTestId(container, 'list-mode-summary')!.textContent).toContain('2 valid');

    await selectNative(container, 'list-mode-url-column', '0');
    expect(latest.current.listMode.urlColumn).toBe(0);
    expect(byTestId(container, 'list-mode-summary')!.textContent).toContain('0 valid');

    await selectNative(container, 'list-mode-header', 'absent');
    expect(latest.current.listMode.header).toBe('absent');
    expect(latest.current.listMode.urlColumn).toBeNull();
  });

  it('loads a picked .csv file through the file input', async () => {
    const { container, latest } = await renderEditor();
    await uploadFile(container, 'list-mode-file', new File([CSV_LIST], 'urls.csv', { type: 'text/csv' }));
    await waitFor(() => latest.current.listMode.text === CSV_LIST);
    expect(latest.current.listMode.format).toBe('csv');
  });
});
