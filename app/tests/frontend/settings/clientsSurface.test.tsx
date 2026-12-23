// @vitest-environment jsdom
import { expect, it } from 'vitest';
import { ClientsSurface, ProjectClientContextSurface } from '../../../src/frontend/src/surfaces/clients/ClientsSurface';
import { click, err, fakeServices, fire, flush, ok, render, type } from '../shell/helpers';
import type { ApiCallArgs, ApiCallResult, LoopbackApiClient } from '../../../src/frontend/src/contracts/api/client';
import type { ApiRouteKey } from '../../../src/frontend/src/contracts/api/routes';
import type { ApiEnvelope } from '../../../src/frontend/src/contracts/common/envelope';
import type { ClientContext, ClientContextValues, ProjectClientContext } from '../../../src/frontend/src/contracts/api/client-contexts';

// ── deferred typed-client double ──────────────────────────────────────────
//
// The fetch-based `fakeServices` answers every route immediately, so it cannot
// hold one project's response until a later project has already rendered.
// These helpers expose a `LoopbackApiClient` whose calls return promises the
// test resolves by hand, in a chosen order, while recording the exact route,
// path id and body of every call.

const PAGE_SIZE = 25;

interface DeferredResponse {
  readonly promise: Promise<ApiEnvelope<unknown>>;
  readonly resolve: (value: ApiEnvelope<unknown>) => void;
  readonly reject: (error: unknown) => void;
}

function deferredResponse(): DeferredResponse {
  let resolve!: (value: ApiEnvelope<unknown>) => void;
  let reject!: (error: unknown) => void;
  const promise = new Promise<ApiEnvelope<unknown>>((res, rej) => { resolve = res; reject = rej; });
  return { promise, resolve, reject };
}

interface RecordedRequest {
  readonly route: string;
  readonly id?: string;
  readonly body?: Readonly<Record<string, unknown>>;
  readonly response: DeferredResponse;
}

function deferredClient() {
  const requests: RecordedRequest[] = [];
  const api: LoopbackApiClient = {
    baseUrl: 'http://127.0.0.1:5000',
    request<K extends ApiRouteKey>(route: K, ...args: ApiCallArgs<K>): Promise<ApiCallResult<K>> {
      const init = (args[0] ?? {}) as { readonly params?: { readonly id?: string }; readonly body?: Readonly<Record<string, unknown>> };
      const response = deferredResponse();
      requests.push({ route, id: init.params?.id, body: init.body, response });
      return response.promise as Promise<ApiCallResult<K>>;
    }
  };
  return { api, requests };
}

/** Full client-context value set with every field present (null = inherit), as the REST wire does. */
function values(partial: Partial<ClientContextValues> = {}): ClientContextValues {
  return {
    ga4MeasurementIds: partial.ga4MeasurementIds ?? null,
    gtmContainerIds: partial.gtmContainerIds ?? null,
    consentPlatform: partial.consentPlatform ?? null,
    brandNameVariants: partial.brandNameVariants ?? null,
    targetLocale: partial.targetLocale ?? null,
    targetLanguage: partial.targetLanguage ?? null,
    reportClientName: partial.reportClientName ?? null,
    reportLogoFile: partial.reportLogoFile ?? null,
  };
}

/** Mirrors the locked C# `ClientContextValues.ApplyOverrides`: an override wins, null inherits. */
function applyOverrides(defaults: ClientContextValues, overrides: ClientContextValues): ClientContextValues {
  return values({
    ga4MeasurementIds: overrides.ga4MeasurementIds ?? defaults.ga4MeasurementIds ?? null,
    gtmContainerIds: overrides.gtmContainerIds ?? defaults.gtmContainerIds ?? null,
    consentPlatform: overrides.consentPlatform ?? defaults.consentPlatform ?? null,
    brandNameVariants: overrides.brandNameVariants ?? defaults.brandNameVariants ?? null,
    targetLocale: overrides.targetLocale ?? defaults.targetLocale ?? null,
    targetLanguage: overrides.targetLanguage ?? defaults.targetLanguage ?? null,
    reportClientName: overrides.reportClientName ?? defaults.reportClientName ?? null,
    reportLogoFile: overrides.reportLogoFile ?? defaults.reportLogoFile ?? null,
  });
}

const clientA: ClientContext = { id: '7', name: 'Client A', defaults: values({ gtmContainerIds: ['GTM-A'], targetLocale: 'en-A' }) };
const clientB: ClientContext = { id: '8', name: 'Client B', defaults: values({ gtmContainerIds: ['GTM-B'], targetLocale: 'en-B' }) };
const allClients: readonly ClientContext[] = [clientA, clientB];
const contextA: ProjectClientContext = {
  projectId: 'A', clientContextId: '7', overrides: values({ targetLanguage: 'stored-A' }),
  effective: applyOverrides(clientA.defaults, values({ targetLanguage: 'stored-A' })),
};
const contextB: ProjectClientContext = {
  projectId: 'B', clientContextId: '8', overrides: values({}),
  effective: applyOverrides(clientB.defaults, values({})),
};

function effectiveText(container: HTMLElement, label: string): string {
  const term = [...container.querySelectorAll('dt')].find(node => node.textContent === label);
  if (!term) throw new Error(`No effective field labelled ${label}`);
  return term.parentElement!.querySelector('dd')!.textContent!;
}

function chooseClient(container: HTMLElement, value: string): void {
  const node = container.querySelector('select')!;
  Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')!.set!.call(node, value);
  fire(node, 'change');
}

it('creates and edits shared defaults and displays a linked-client deletion error', async () => {
  let clients = [{ id: '7', name: 'Acme', defaults: { targetLocale: 'en-US' } }];
  const { services, calls } = fakeServices({
    '/api/clients/7': call => {
      if (call.method === 'DELETE') return err('conflict', 'Client is linked to a project.');
      const updated = { id: '7', ...JSON.parse(call.body!) };
      clients = [updated, ...clients.slice(1)];
      return ok(updated);
    },
    '/api/clients': call => {
      if (call.method === 'POST') {
        const created = { id: '8', ...JSON.parse(call.body!) };
        clients = [...clients, created];
        return ok(created);
      }
      return ok(clients);
    },
  });
  const { container, unmount } = await render(<ClientsSurface api={services.api!} />);
  const button = (label: string) => [...container.querySelectorAll('button')].find(node => node.textContent === label)!;
  const input = (name: string) => container.querySelector<HTMLInputElement>(`[name=${name}]`)!;
  const confirm = window.confirm;
  try {
    type(input('name'), 'Other client');
    type(input('targetLocale'), 'fr-FR');
    fire(container.querySelector('form')!, 'submit');
    await flush();
    expect(container.textContent).toContain('Edit Other client');
    expect(JSON.parse(calls.find(call => call.method === 'POST')!.body!)).toMatchObject({ name: 'Other client', defaults: { targetLocale: 'fr-FR' } });
    click(button('Edit Acme'));
    expect(input('targetLocale').value).toBe('en-US');
    type(input('targetLocale'), 'en-GB');
    fire(container.querySelector('form')!, 'submit');
    await flush();
    expect(JSON.parse(calls.find(call => call.method === 'PUT')!.body!)).toMatchObject({ name: 'Acme', defaults: { targetLocale: 'en-GB' } });
    window.confirm = () => true;
    click(button('Delete Acme'));
    await flush();
    expect(container.querySelector('[role=alert]')?.textContent).toContain('linked to a project');
    expect(container.textContent).toContain('Edit Acme');
  } finally {
    window.confirm = confirm;
    unmount();
  }
});

it('saves explicit empty list overrides separately from inherited fields', async () => {
  const stored = { projectId: '9', clientContextId: '7', overrides: {}, effective: { gtmContainerIds: ['GTM-DEFAULT'], targetLocale: 'en-US' } };
  const { services, calls } = fakeServices({
    '/api/projects/9/client-context': call => ok(call.method === 'PUT'
      ? { ...stored, overrides: JSON.parse(call.body!).overrides, effective: { gtmContainerIds: [], targetLocale: 'en-US' } }
      : stored),
    '/api/clients/7': () => ok({ id: '7', name: 'Acme', defaults: stored.effective }),
    '/api/clients': () => ok([{ id: '7', name: 'Acme', defaults: stored.effective }]),
  });
  const { container, unmount } = await render(<ProjectClientContextSurface api={services.api!} projectId="9" />);
  try {
    expect(container.querySelector('select')?.value).toBe('7');
    expect(container.textContent).toContain('GTM-DEFAULT');
    click(container.querySelector<HTMLInputElement>('input[name=gtmContainerIds-empty]')!);
    fire(container.querySelector('form')!, 'submit');
    await flush();
    const request = JSON.parse(calls.find(call => call.method === 'PUT')!.body!);
    expect(request).toMatchObject({ clientContextId: '7', overrides: { gtmContainerIds: [], targetLocale: null } });
    expect(container.textContent).toContain('Project client context saved.');
    expect(container.textContent).not.toContain('GTM-DEFAULT');
    expect(container.textContent).toContain('en-US');
  } finally {
    unmount();
  }
});

it('keeps project B isolated when the surface switches projects while A has unsaved values and a pending save', async () => {
  const { api, requests } = deferredClient();
  const { container, unmount, rerender } = await render(<ProjectClientContextSurface api={api} projectId="A" />);
  const input = (name: string) => container.querySelector<HTMLInputElement>(`[name=${name}]`)!;
  const select = () => container.querySelector('select')!;
  try {
    // The shared-client list is available; project A's context load is held back.
    await flush();
    requests.find(call => call.route === 'clients.list')!
      .response.resolve(ok(allClients, { offset: 0, limit: PAGE_SIZE, total: allClients.length }));
    await flush();
    requests.find(call => call.route === 'projects.getClientContext' && call.id === 'A')!
      .response.resolve(ok(contextA));
    await flush();

    expect(select().value).toBe('7');
    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-A');
    expect(effectiveText(container, 'Target locale')).toBe('en-A');
    expect(effectiveText(container, 'Target language')).toBe('stored-A');

    // Unsaved edits in A's overrides, then a save that stays pending.
    type(input('targetLanguage'), 'unsaved-A');
    fire(container.querySelector('form')!, 'submit');
    await flush();
    const putA = requests.find(call => call.route === 'projects.setClientContext')!;
    expect(putA.id).toBe('A');
    expect(putA.body).toMatchObject({ clientContextId: '7', overrides: { targetLanguage: 'unsaved-A' } });

    // Switch the still-mounted outer surface from project A to project B.
    rerender(<ProjectClientContextSurface api={api} projectId="B" />);
    await flush();
    requests.filter(call => call.route === 'clients.list').at(-1)!
      .response.resolve(ok(allClients, { offset: 0, limit: PAGE_SIZE, total: allClients.length }));
    await flush();
    requests.find(call => call.route === 'projects.getClientContext' && call.id === 'B')!
      .response.resolve(ok(contextB));
    await flush();

    // B's effective data, fields and messages are its own.
    expect(select().value).toBe('8');
    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-B');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');
    expect(effectiveText(container, 'Target language')).toBe('—');
    expect(input('targetLanguage').value).toBe('');
    expect(container.textContent).not.toContain('stored-A');
    expect(container.textContent).not.toContain('unsaved-A');
    expect(container.textContent).not.toContain('Project client context saved.');
    expect(container.querySelector('[role=alert]')).toBeNull();

    // Release A's stale save only after B has loaded: it must not leak into B.
    putA.response.resolve(err('conflict', 'Client is linked to a project.'));
    await flush();

    expect(select().value).toBe('8');
    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-B');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');
    expect(container.textContent).not.toContain('stored-A');
    expect(container.textContent).not.toContain('unsaved-A');
    expect(container.querySelector('[role=alert]')).toBeNull();
    expect(container.textContent).not.toContain('Project client context saved.');
  } finally {
    unmount();
  }
});

it('ignores a stale project A load released after project B has loaded', async () => {
  const { api, requests } = deferredClient();
  const { container, unmount, rerender } = await render(<ProjectClientContextSurface api={api} projectId="A" />);
  const select = () => container.querySelector('select')!;
  try {
    // Hold A's context load; only the shared-client list resolves.
    await flush();
    requests.find(call => call.route === 'clients.list')!
      .response.resolve(ok(allClients, { offset: 0, limit: PAGE_SIZE, total: allClients.length }));
    await flush();
    expect(container.textContent).toContain('Loading project client context');

    rerender(<ProjectClientContextSurface api={api} projectId="B" />);
    await flush();
    requests.filter(call => call.route === 'clients.list').at(-1)!
      .response.resolve(ok(allClients, { offset: 0, limit: PAGE_SIZE, total: allClients.length }));
    await flush();
    requests.find(call => call.route === 'projects.getClientContext' && call.id === 'B')!
      .response.resolve(ok(contextB));
    await flush();

    expect(select().value).toBe('8');
    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-B');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');

    // A's late context arrives after B is on screen and must not replace B.
    requests.find(call => call.route === 'projects.getClientContext' && call.id === 'A')!
      .response.resolve(ok(contextA));
    await flush();

    expect(select().value).toBe('8');
    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-B');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');
    expect(container.textContent).not.toContain('GTM-A');
    expect(container.textContent).not.toContain('en-A');
    expect(container.querySelector('[role=alert]')).toBeNull();
  } finally {
    unmount();
  }
});

it('detaches project B with an explicit null clientId on B’s path and keeps null versus empty list overrides distinct', async () => {
  const { api, requests } = deferredClient();
  const { container, unmount } = await render(<ProjectClientContextSurface api={api} projectId="B" />);
  const input = (name: string) => container.querySelector<HTMLInputElement>(`[name=${name}]`)!;
  const select = () => container.querySelector('select')!;
  try {
    await flush();
    requests.find(call => call.route === 'clients.list')!
      .response.resolve(ok(allClients, { offset: 0, limit: PAGE_SIZE, total: allClients.length }));
    await flush();
    requests.find(call => call.route === 'projects.getClientContext' && call.id === 'B')!
      .response.resolve(ok(contextB));
    await flush();

    expect(select().value).toBe('8');
    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-B');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');

    // Detach: explicit null clientId, blank list fields -> null overrides.
    chooseClient(container, '');
    fire(container.querySelector('form')!, 'submit');
    await flush();
    const detach = requests.find(call => call.route === 'projects.setClientContext')!;
    expect(detach.id).toBe('B');
    expect(detach.body).toMatchObject({ clientContextId: null, overrides: { gtmContainerIds: null, targetLocale: null } });
    // Server-returned effective values after detaching: no client defaults remain.
    detach.response.resolve(ok({ projectId: 'B', clientContextId: null, overrides: values({}), effective: values({}) }));
    await flush();

    expect(effectiveText(container, 'GTM container IDs')).toBe('—');
    expect(effectiveText(container, 'Target locale')).toBe('—');
    expect(container.textContent).not.toContain('GTM-B');
    expect(container.textContent).not.toContain('en-B');

    // Re-link B and override one list with an explicit empty list: [] wins over the default.
    chooseClient(container, '8');
    click(input('gtmContainerIds-empty'));
    fire(container.querySelector('form')!, 'submit');
    await flush();
    const empty = requests.filter(call => call.route === 'projects.setClientContext').at(-1)!;
    expect(empty.id).toBe('B');
    expect(empty.body).toMatchObject({ clientContextId: '8', overrides: { gtmContainerIds: [] } });
    empty.response.resolve(ok({
      projectId: 'B', clientContextId: '8', overrides: values({ gtmContainerIds: [] }),
      effective: applyOverrides(clientB.defaults, values({ gtmContainerIds: [] })),
    }));
    await flush();

    expect(effectiveText(container, 'GTM container IDs')).toBe('—');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');
    expect(container.textContent).not.toContain('GTM-B');

    // Unchecking the box returns the field to null, which inherits the client default again.
    click(input('gtmContainerIds-empty'));
    fire(container.querySelector('form')!, 'submit');
    await flush();
    const inherit = requests.filter(call => call.route === 'projects.setClientContext').at(-1)!;
    expect(inherit.id).toBe('B');
    expect(inherit.body).toMatchObject({ clientContextId: '8', overrides: { gtmContainerIds: null } });
    inherit.response.resolve(ok(contextB));
    await flush();

    expect(effectiveText(container, 'GTM container IDs')).toBe('GTM-B');
    expect(effectiveText(container, 'Target locale')).toBe('en-B');
    // Every project-context write went to project B; no project A path was used.
    expect(requests.filter(call => call.route === 'projects.setClientContext').every(call => call.id === 'B')).toBe(true);
  } finally {
    unmount();
  }
});
