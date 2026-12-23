// @vitest-environment jsdom
/**
 * ArchiveSection proofs (WP-12-10 O3, CAP-L-X02; CR-033 archive REST rows).
 *
 * The component is driven through the REAL typed client
 * (`store/apiClient.createLoopbackApiClient`) over a stub fetch transport, so
 * the assertions check the exact wire surface: the non-enveloped
 * `GET /api/projects/{id}/archive` ZIP download and the enveloped
 * `POST /api/projects/archive/import` with `Content-Type: application/zip` and
 * the `{projectId, auditsImported, urlsImported}` result.
 */

import { afterEach, expect, it } from 'vitest';
import { ArchiveSection } from '../../../src/frontend/src/surfaces/settings/ArchiveSection';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import { MantineProvider } from '@mantine/core';
import { ShellProvider } from '../../../src/frontend/src/shell/ShellContext';
import { crawlForgeTheme } from '../../../src/frontend/src/theme/theme';
import { click, fire, flush, offlineServices, ok, type FetchCall } from '../shell/helpers';
import { renderTool } from '../tools/helpers';
import type { ShellServices } from '../../../src/frontend/src/shell/ShellContext';

/** Re-render wrapper mirroring renderTool (Mantine + shell providers). */
function withProviders(node: React.ReactNode, services: ShellServices): React.ReactElement {
  return (
    <MantineProvider theme={crawlForgeTheme} forceColorScheme="dark">
      <ShellProvider services={services}>{node}</ShellProvider>
    </MantineProvider>
  );
}

/** A recorded call including the raw Blob body (the shared helper drops it). */
interface ArchiveCall extends FetchCall {
  blobBody: Blob | null;
}

/** Stub transport that records Blob bodies and routes by URL substring. */
function stubTransport(routes: Record<string, (call: ArchiveCall) => unknown>) {
  const calls: ArchiveCall[] = [];
  const fetchLike = async (input: string, init?: RequestInit): Promise<Response> => {
    const headers: Record<string, string> = {};
    const rawHeaders = init?.headers as Record<string, string> | undefined;
    if (rawHeaders) Object.assign(headers, rawHeaders);
    const call: ArchiveCall = {
      url: input,
      method: init?.method ?? 'GET',
      headers,
      body: typeof init?.body === 'string' ? init.body : null,
      blobBody: init?.body instanceof Blob ? init.body : null
    };
    calls.push(call);
    for (const [fragment, responder] of Object.entries(routes)) {
      if (input.includes(fragment)) {
        const payload = await responder(call);
        if (payload instanceof Response) return payload;
        return new Response(JSON.stringify(payload), {
          status: 200,
          headers: { 'Content-Type': 'application/json' }
        });
      }
    }
    return new Response(JSON.stringify({ data: null, error: { code: 'not-found', message: `No stub route for ${input}` } }), {
      status: 404,
      headers: { 'Content-Type': 'application/json' }
    });
  };
  const api = createLoopbackApiClient({
    baseUrl: 'http://127.0.0.1:5000',
    fetch: fetchLike,
    getSessionToken: () => 'test-session-token'
  });
  return { api, calls };
}

/** Installs browser stubs; returns the recorded download/confirm effects. */
function installBrowserStubs() {
  const created: string[] = [];
  const originalCreate = URL.createObjectURL;
  const originalRevoke = URL.revokeObjectURL;
  const originalClick = HTMLAnchorElement.prototype.click;
  const originalConfirm = window.confirm;
  const downloads: { href: string; name: string }[] = [];
  URL.createObjectURL = () => {
    const url = `blob:fake-${created.length}`;
    created.push(url);
    return url;
  };
  URL.revokeObjectURL = () => undefined;
  HTMLAnchorElement.prototype.click = function () {
    downloads.push({ href: this.href, name: this.download });
  };
  window.confirm = () => true;
  return {
    created,
    downloads,
    restore: () => {
      URL.createObjectURL = originalCreate;
      URL.revokeObjectURL = originalRevoke;
      HTMLAnchorElement.prototype.click = originalClick;
      window.confirm = originalConfirm;
    }
  };
}

/** Attaches a File to a file input and fires a real change event. */
function chooseFile(input: HTMLInputElement, file: File): void {
  Object.defineProperty(input, 'files', { value: [file], configurable: true });
  fire(input, 'change');
}

/**
 * Simulates a native file input that already holds a selection: the browser
 * keeps a non-empty `value`, and jsdom's own value is read-only. Replacing the
 * accessor makes the reset observable (and the test non-vacuous).
 */
function seedNativeFileValue(input: HTMLInputElement, value: string): void {
  Object.defineProperty(input, 'value', { value, writable: true, configurable: true });
}

afterEach(() => {
  document.body.innerHTML = '';
});

it('exports the selected project as a real ZIP download over the non-enveloped route', async () => {
  const stubs = installBrowserStubs();
  const zipBytes = new Uint8Array([0x50, 0x4b, 0x03, 0x04, 0x01, 0x02]);
  const { api, calls } = stubTransport({
    '/api/projects/7/archive': () =>
      new Response(new Blob([zipBytes], { type: 'application/zip' }), {
        status: 200,
        headers: { 'Content-Type': 'application/zip', 'Content-Disposition': 'attachment; filename="crawlforge-project-7.zip"' }
      })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    const exportButton = container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!;
    expect(exportButton.disabled).toBe(false);
    click(exportButton);
    await flush();
    expect(container.querySelector('[data-testid="archive-status"]')).toBeNull();
    expect(container.textContent).toContain('Download started for crawlforge-project-7.zip.');

    const call = calls.find(entry => entry.method === 'GET' && entry.url.includes('/api/projects/7/archive'));
    expect(call).toBeDefined();
    expect(call!.headers['X-CrawlForge-Session']).toBe('test-session-token');
    expect(stubs.created).toHaveLength(1);
    expect(stubs.downloads).toEqual([{ href: 'blob:fake-0', name: 'crawlforge-project-7.zip' }]);
  } finally {
    unmount();
    stubs.restore();
  }
});

it('shows a clear failure when the archive export is rejected', async () => {
  const stubs = installBrowserStubs();
  const { api, calls } = stubTransport({
    '/api/projects/7/archive': () => new Response('not found', { status: 404, statusText: 'Not Found' })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!);
    await flush();
    const error = container.querySelector('[data-testid="archive-error"]');
    expect(error?.textContent).toContain('HTTP 404');
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
    expect(stubs.downloads).toHaveLength(0);
    expect(calls.some(entry => entry.method === 'GET')).toBe(true);
  } finally {
    unmount();
    stubs.restore();
  }
});

it('imports a user-selected ZIP with application/zip and reports the real counts', async () => {
  const { api, calls } = stubTransport({
    '/api/projects/archive/import': () =>
      ok({ projectId: '42', auditsImported: 3, urlsImported: 128 })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    const input = container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!;
    seedNativeFileValue(input, 'C:\\fixture-project.zip');
    expect(input.value).toBe('C:\\fixture-project.zip');
    chooseFile(input, new File([new Uint8Array([0x50, 0x4b])], 'fixture-project.zip', { type: 'application/zip' }));
    await flush();
    expect(container.querySelector('[data-testid="archive-selected"]')?.textContent).toContain('fixture-project.zip');

    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!);
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import-confirm"]')!);
    await flush();

    const post = calls.find(entry => entry.method === 'POST' && entry.url.includes('/api/projects/archive/import'));
    expect(post).toBeDefined();
    expect(post!.headers['Content-Type']).toBe('application/zip');
    expect(post!.blobBody).toBeInstanceOf(Blob);
    expect(post!.blobBody?.type).toBe('application/zip');
    expect(container.textContent).toContain('Imported 3 audits and 128 URLs into the new project 42.');
    // A finished import clears the selection so the same file can be picked again.
    expect(container.querySelector('[data-testid="archive-selected"]')).toBeNull();
    // The picker control itself is reset, not just the label.
    expect(input.value).toBe('');
  } finally {
    unmount();
  }
});

it('clears prior import success (and its project id) when a bad selection follows', async () => {
  const { api, calls } = stubTransport({
    '/api/projects/archive/import': () =>
      ok({ projectId: '42', auditsImported: 3, urlsImported: 128 })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    const input = container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!;
    chooseFile(input, new File([new Uint8Array([0x50, 0x4b])], 'fixture-project.zip', { type: 'application/zip' }));
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!);
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import-confirm"]')!);
    await flush();
    const success = container.querySelector('[data-testid="archive-success"]');
    expect(success?.textContent).toContain('Imported 3 audits and 128 URLs into the new project 42.');

    chooseFile(input, new File([new Uint8Array([0x00])], 'notes.txt', { type: 'text/plain' }));
    await flush();
    // Prior feedback is gone; no lingering project id remains in the section.
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
    expect(container.querySelector<HTMLElement>('[data-testid="archive-section"]')!.textContent).not.toContain('42');
    expect(container.querySelector('[data-testid="archive-error"]')?.textContent).toContain('Choose a project archive');
    expect(calls.filter(entry => entry.method === 'POST')).toHaveLength(1);
  } finally {
    unmount();
  }
});

it('does not POST until the import is confirmed, and Cancel aborts without a request', async () => {
  const { api, calls } = stubTransport({
    '/api/projects/archive/import': () =>
      ok({ projectId: '42', auditsImported: 1, urlsImported: 2 })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    chooseFile(
      container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!,
      new File([new Uint8Array([0x50, 0x4b])], 'fixture-project.zip', { type: 'application/zip' })
    );
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!);
    await flush();
    expect(container.querySelector('[data-testid="archive-import-confirm"]')).not.toBeNull();
    expect(calls.some(entry => entry.method === 'POST')).toBe(false);

    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import-cancel"]')!);
    await flush();
    expect(container.querySelector('[data-testid="archive-import-confirm"]')).toBeNull();
    expect(calls.some(entry => entry.method === 'POST')).toBe(false);
  } finally {
    unmount();
  }
});

it('clears prior feedback when the picker is emptied without a new file', async () => {
  const { api } = stubTransport({
    '/api/projects/archive/import': () =>
      ok({ projectId: '42', auditsImported: 1, urlsImported: 2 })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    const input = container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!;
    chooseFile(input, new File([new Uint8Array([0x50, 0x4b])], 'fixture-project.zip', { type: 'application/zip' }));
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!);
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import-confirm"]')!);
    await flush();
    expect(container.querySelector('[data-testid="archive-success"]')).not.toBeNull();

    Object.defineProperty(input, 'files', { value: [], configurable: true });
    fire(input, 'change');
    await flush();
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
    expect(container.querySelector('[data-testid="archive-selected"]')).toBeNull();
  } finally {
    unmount();
  }
});

it('surfaces an import failure envelope without claiming success', async () => {
  const { api } = stubTransport({
    '/api/projects/archive/import': () => ({
      data: null,
      error: { code: 'validation', message: 'The project archive is invalid or contains inconsistent records.' }
    })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    chooseFile(
      container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!,
      new File([new Uint8Array([0x00])], 'broken.zip', { type: 'application/zip' })
    );
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!);
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import-confirm"]')!);
    await flush();
    expect(container.querySelector('[data-testid="archive-error"]')?.textContent).toContain(
      'The project archive is invalid or contains inconsistent records.'
    );
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
  } finally {
    unmount();
  }
});

it('treats an import envelope with a null payload as a failure', async () => {
  const { api } = stubTransport({
    '/api/projects/archive/import': () => ({ data: null, error: null })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    chooseFile(
      container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!,
      new File([new Uint8Array([0x00])], 'empty.zip', { type: 'application/zip' })
    );
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!);
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-import-confirm"]')!);
    await flush();
    expect(container.querySelector('[data-testid="archive-error"]')?.textContent).toContain('The archive was not imported.');
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
  } finally {
    unmount();
  }
});

it('rejects a non-ZIP selection before any request is made', async () => {
  const { api, calls } = stubTransport({
    '/api/projects/archive/import': () => ok({ projectId: '42', auditsImported: 0, urlsImported: 0 })
  });
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    chooseFile(
      container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!,
      new File([new Uint8Array([0x00])], 'notes.txt', { type: 'text/plain' })
    );
    await flush();
    expect(container.querySelector('[data-testid="archive-error"]')?.textContent).toContain('Choose a project archive');
    expect(container.querySelector<HTMLButtonElement>('[data-testid="archive-import"]')!.disabled).toBe(true);
    expect(calls.some(entry => entry.method === 'POST')).toBe(false);
  } finally {
    unmount();
  }
});

it('disables export and shows an honest empty state when no project is selected', async () => {
  const stubs = installBrowserStubs();
  const { api } = stubTransport({});
  const { container, unmount } = await renderTool(<ArchiveSection api={api} projectId={null} />, { api } as unknown as ShellServices);
  try {
    expect(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!.disabled).toBe(true);
    expect(container.querySelector('[data-testid="archive-no-project"]')?.textContent).toContain('Select a project');
    expect(container.querySelector('[data-testid="archive-status"]')).toBeNull();
    expect(stubs.downloads).toHaveLength(0);
  } finally {
    unmount();
    stubs.restore();
  }
});

it('shows the offline state with no backend client', async () => {
  const { container, unmount } = await renderTool(<ArchiveSection api={null} projectId="7" />, { api: null } as unknown as ShellServices);
  try {
    expect(container.querySelector('[data-testid="archive-offline"]')).not.toBeNull();
    expect(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!.disabled).toBe(true);
    expect(container.querySelector<HTMLInputElement>('[data-testid="archive-file"]')!.disabled).toBe(true);
  } finally {
    unmount();
  }
});

it('drops in-flight export state and re-targets the export path when the project changes', async () => {
  const stubs = installBrowserStubs();
  let releaseFirst: (value: Response) => void = () => undefined;
  const firstGate = new Promise<Response>(resolve => {
    releaseFirst = resolve;
  });
  let call = 0;
  const { api, calls } = stubTransport({
    '/api/projects/7/archive': async () => {
      call += 1;
      if (call === 1) return firstGate;
      return new Response(new Blob([new Uint8Array([0x50])], { type: 'application/zip' }), {
        status: 200,
        headers: { 'Content-Type': 'application/zip' }
      });
    },
    '/api/projects/8/archive': () =>
      new Response(new Blob([new Uint8Array([0x50])], { type: 'application/zip' }), {
        status: 200,
        headers: { 'Content-Type': 'application/zip' }
      })
  });
  const { container, unmount, rerender } = await renderTool(<ArchiveSection api={api} projectId="7" />, { api } as unknown as ShellServices);
  try {
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!);
    await flush(20);
    const status = container.querySelector<HTMLElement>('[data-testid="archive-status"]');
    expect(status?.textContent ?? '').toContain('Preparing');
    expect(calls.some(entry => entry.url.includes('/api/projects/7/archive'))).toBe(true);

    rerender(withProviders(<ArchiveSection api={api} projectId="8" />, { api } as unknown as ShellServices));
    await flush();
    // The stale in-flight state is cleared; no download is claimed for project 7.
    expect(container.querySelector('[data-testid="archive-status"]')).toBeNull();
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
    expect(stubs.downloads).toHaveLength(0);

    releaseFirst(
      new Response(new Blob([new Uint8Array([0x50])], { type: 'application/zip' }), {
        status: 200,
        headers: { 'Content-Type': 'application/zip' }
      })
    );
    await flush();
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
    expect(stubs.downloads).toHaveLength(0);

    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!);
    await flush();
    const urls = calls.filter(entry => entry.method === 'GET').map(entry => entry.url);
    expect(urls).toContain('http://127.0.0.1:5000/api/projects/7/archive');
    expect(urls).toContain('http://127.0.0.1:5000/api/projects/8/archive');
    expect(container.textContent).toContain('crawlforge-project-8.zip');
  } finally {
    unmount();
    stubs.restore();
  }
});

it('invalidates a deferred export across A→B→A and clears busy without stale feedback', async () => {
  const stubs = installBrowserStubs();
  let release: (value: Response) => void = () => undefined;
  const gate = new Promise<Response>(resolve => {
    release = resolve;
  });
  const zip = () =>
    new Response(new Blob([new Uint8Array([0x50])], { type: 'application/zip' }), {
      status: 200,
      headers: { 'Content-Type': 'application/zip' }
    });
  const { api, calls } = stubTransport({
    '/api/projects/7/archive': async () => gate,
    '/api/projects/8/archive': () => zip()
  });
  const services = { api } as unknown as ShellServices;
  const { container, unmount, rerender } = await renderTool(<ArchiveSection api={api} projectId="7" />, services);
  const switchTo = (id: string): void =>
    rerender(withProviders(<ArchiveSection api={api} projectId={id} />, services));
  try {
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!);
    await flush(20);
    expect(container.querySelector('[data-testid="archive-status"]')?.textContent ?? '').toContain('Preparing');

    switchTo('8');
    await flush();
    expect(container.querySelector('[data-testid="archive-status"]')).toBeNull();
    switchTo('7');
    await flush();
    expect(container.querySelector('[data-testid="archive-status"]')).toBeNull();
    expect(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!.disabled).toBe(false);

    release(zip());
    await flush();
    // The A→B→A round trip bumped the generation twice: the deferred export
    // must not download, claim success, or leave busy state behind.
    expect(stubs.downloads).toHaveLength(0);
    expect(container.querySelector('[data-testid="archive-success"]')).toBeNull();
    expect(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!.disabled).toBe(false);

    switchTo('8');
    await flush();
    click(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!);
    await flush();
    expect(calls.some(entry => entry.url.includes('/api/projects/8/archive'))).toBe(true);
    expect(container.textContent).toContain('crawlforge-project-8.zip');
    expect(container.querySelector<HTMLButtonElement>('[data-testid="archive-export"]')!.disabled).toBe(false);
  } finally {
    unmount();
    stubs.restore();
  }
});

it('still mounts offline through the shell service graph (api null) without throwing', async () => {
  const offline = offlineServices();
  expect(offline.api).toBeNull();
  const { container, unmount } = await renderTool(
    <ArchiveSection api={offline.api} projectId="7" />,
    offline as unknown as ShellServices
  );
  try {
    expect(container.querySelector('[data-testid="archive-offline"]')).not.toBeNull();
  } finally {
    unmount();
  }
});
