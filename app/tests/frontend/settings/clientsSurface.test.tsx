// @vitest-environment jsdom
import { expect, it } from 'vitest';
import { ClientsSurface, ProjectClientContextSurface } from '../../../src/frontend/src/surfaces/clients/ClientsSurface';
import { click, err, fakeServices, fire, flush, ok, render, type } from '../shell/helpers';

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
