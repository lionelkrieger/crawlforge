// @vitest-environment jsdom
/**
 * UI-06 Project › Segments CRUD flow (WP-12-18 binding of WP-12-A4's route).
 *
 * Drives the real SegmentsView against the typed loopback client over a
 * stateful fake /api/segments route: list + name search, create, edit and
 * delete. Asserts the wire discipline the route group requires: PUT carries
 * the id in the body, DELETE in the query string (no {id} path segment).
 */

import { beforeEach, describe, expect, it } from 'vitest';
import { MantineProvider } from '@mantine/core';
import type { ReactNode } from 'react';
import { SegmentsView } from '../../../src/frontend/src/shell/SegmentsView';
import { ShellProvider } from '../../../src/frontend/src/shell/ShellContext';
import { crawlForgeTheme } from '../../../src/frontend/src/theme/theme';
import type { Segment } from '../../../src/frontend/src/contracts/api/segments';
import {
  byTestId,
  click,
  fakeServices,
  flush,
  installDomStubs,
  ok,
  render,
  type,
  type FetchCall
} from './helpers';

installDomStubs();

const segment = (id: string, name: string, count = 0): Segment => ({
  id,
  name,
  sourceKind: 'rules',
  ruleTree: { include: [{ kind: 'pathpattern', value: '/pages/*.html', negate: false, caseSensitive: false }], exclude: [] },
  savedQueryId: null,
  count,
  createdAt: '2026-12-14T12:00:00Z',
  updatedAt: '2026-12-14T12:00:00Z'
});

/** Stateful fake route: one URL for all four methods (no {id} segment). */
function segmentsRoute(initial: Segment[]) {
  let rows = [...initial];
  let nextId = 100;
  const calls: FetchCall[] = [];
  const responder = (call: FetchCall): unknown => {
    calls.push(call);
    if (call.method === 'GET') {
      const search = new URL(call.url).searchParams.get('search');
      const filtered = search ? rows.filter((row) => row.name.toLowerCase().includes(search.toLowerCase())) : rows;
      return ok(filtered, { offset: 0, limit: 200, total: filtered.length });
    }
    if (call.method === 'POST') {
      const body = JSON.parse(call.body ?? '{}') as { name: string; ruleTree?: Segment['ruleTree'] };
      const created = segment(String(nextId++), body.name, 3);
      const withTree: Segment = body.ruleTree ? { ...created, ruleTree: body.ruleTree } : created;
      rows = [...rows, withTree];
      return ok(withTree);
    }
    if (call.method === 'PUT') {
      const body = JSON.parse(call.body ?? '{}') as { id: string; name?: string; ruleTree?: Segment['ruleTree'] };
      const current = rows.find((row) => row.id === body.id);
      const updated: Segment = {
        ...(current ?? segment(body.id, 'unknown')),
        name: body.name ?? current?.name ?? '',
        ruleTree: body.ruleTree ?? current?.ruleTree ?? { include: [], exclude: [] }
      };
      rows = rows.map((row) => (row.id === body.id ? updated : row));
      return ok(updated);
    }
    if (call.method === 'DELETE') {
      const id = new URL(call.url).searchParams.get('id') ?? '';
      rows = rows.filter((row) => row.id !== id);
      return ok({ id, deleted: true });
    }
    return ok(null);
  };
  return { responder, calls, rows: () => rows };
}

function wrap(ui: ReactNode, services: ReturnType<typeof fakeServices>['services']) {
  return (
    <MantineProvider theme={crawlForgeTheme} forceColorScheme="dark">
      <ShellProvider services={services}>{ui}</ShellProvider>
    </MantineProvider>
  );
}

beforeEach(() => {
  localStorage.clear();
  document.body.replaceChildren();
});

describe('UI-06 Project › Segments CRUD', () => {
  it('lists, searches, creates, edits and deletes over the segments route', async () => {
    const route = segmentsRoute([segment('5', 'HTML pages', 2), segment('6', 'Blog', 4)]);
    const { services } = fakeServices({ '/api/segments': route.responder });
    const mounted = await render(wrap(<SegmentsView />, services));
    const container = mounted.container;

    // List
    await flush(10);
    expect(byTestId(container, 'segments-row-5')).not.toBeNull();
    expect(byTestId(container, 'segments-row-6')).not.toBeNull();

    // Name search rides the list query
    type(byTestId(container, 'segments-search') as HTMLInputElement, 'blog');
    await flush(10);
    expect(byTestId(container, 'segments-row-5')).toBeNull();
    expect(byTestId(container, 'segments-row-6')).not.toBeNull();
    expect(route.calls.some((call) => call.method === 'GET' && call.url.includes('search=blog'))).toBe(true);

    // Create
    type(byTestId(container, 'segments-search') as HTMLInputElement, '');
    await flush(10);
    click(byTestId(container, 'segments-create')!);
    await flush(5);
    type(byTestId(container, 'segment-editor-name') as HTMLInputElement, 'Docs');
    type(byTestId(container, 'segment-editor-include-value') as HTMLInputElement, '/docs/*');
    click(byTestId(container, 'segment-editor-save')!);
    await flush(10);
    const post = route.calls.find((call) => call.method === 'POST');
    expect(post).toBeDefined();
    expect(JSON.parse(post!.body!)).toMatchObject({
      name: 'Docs',
      ruleTree: { include: [{ kind: 'pathpattern', value: '/docs/*' }], exclude: [] }
    });
    expect(byTestId(container, 'segments-row-100')).not.toBeNull();

    // Edit: id travels in the body
    click(byTestId(container, 'segments-edit-100')!);
    await flush(5);
    type(byTestId(container, 'segment-editor-name') as HTMLInputElement, 'Docs renamed');
    click(byTestId(container, 'segment-editor-save')!);
    await flush(10);
    const put = route.calls.find((call) => call.method === 'PUT');
    expect(put).toBeDefined();
    expect(JSON.parse(put!.body!)).toMatchObject({ id: '100', name: 'Docs renamed' });

    // Delete: id travels in the query string
    click(byTestId(container, 'segments-delete-100')!);
    await flush(10);
    const del = route.calls.find((call) => call.method === 'DELETE');
    expect(del).toBeDefined();
    expect(del!.url).toContain('id=100');
    expect(byTestId(container, 'segments-row-100')).toBeNull();

    mounted.unmount();
  });

  it('renders the offline hint without an API client', async () => {
    const { services } = fakeServices({});
    // Force the offline service graph by rendering with a null base URL.
    const offline = { ...services, api: null };
    const mounted = await render(wrap(<SegmentsView />, offline));
    await flush(5);
    expect(byTestId(mounted.container, 'segments-offline')).not.toBeNull();
    mounted.unmount();
  });
});
