// @vitest-environment jsdom
/**
 * UserDictionarySection proofs (WP-12-10, CAP-F-X02; UI-21 user dictionary).
 *
 * The section is exercised through the REAL typed client
 * (`store/apiClient.createLoopbackApiClient`) over a controlled stub fetch
 * transport, so the assertions check the exact wire surface the component
 * emits: `GET /api/dictionary?language=…&offset=…&limit=…`,
 * `DELETE /api/dictionary?word=…&language=…` (no body) and the uniform
 * envelope. Responses may be deferred and released in any order to prove the
 * stale-response guard without timers or sleeps.
 */
import { act } from 'react';
import { expect, it } from 'vitest';
import { UserDictionarySection } from '../../../src/frontend/src/surfaces/settings/UserDictionarySection';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import type { FetchLike, LoopbackApiClient } from '../../../src/frontend/src/contracts/api/client';
import type { DictionaryEntry } from '../../../src/frontend/src/contracts/api/dictionary';
import { click, err, fakeServices, fire, flush, ok, render, type } from '../shell/helpers';

const PAGE_SIZE = 25;

/** One recorded transport call (subset of the shared FetchCall shape). */
interface TransportCall {
  readonly url: string;
  readonly method: string;
  readonly headers: Record<string, string>;
  readonly body: string | null;
}

/** A response the test releases manually, in any order. */
interface TransportGate {
  readonly call: TransportCall;
  readonly release: (payload?: unknown) => void;
}

interface ControlledTransport {
  readonly api: LoopbackApiClient;
  readonly calls: TransportCall[];
  readonly gates: TransportGate[];
}

function jsonResponse(payload: unknown): Response {
  return new Response(JSON.stringify(payload), { status: 200, headers: { 'Content-Type': 'application/json' } });
}

/**
 * Real typed client over a stub fetch transport. Immediate calls are answered
 * with `payload`; `defer: true` registers a gate the test releases later.
 */
function controlledTransport(responder: (call: TransportCall) => { readonly payload: unknown; readonly defer?: boolean }): ControlledTransport {
  const calls: TransportCall[] = [];
  const gates: TransportGate[] = [];
  const fetchLike: FetchLike = (input, init) => {
    const headers: Record<string, string> = {};
    const raw = init?.headers as Record<string, string> | undefined;
    if (raw) Object.assign(headers, raw);
    const call: TransportCall = {
      url: input,
      method: init?.method ?? 'GET',
      headers,
      body: typeof init?.body === 'string' ? init.body : null
    };
    calls.push(call);
    const { payload, defer } = responder(call);
    if (!defer) return Promise.resolve(jsonResponse(payload));
    return new Promise<Response>(resolve => {
      gates.push({ call, release: (override?: unknown) => resolve(jsonResponse(override === undefined ? payload : override)) });
    });
  };
  const api = createLoopbackApiClient({
    baseUrl: 'http://127.0.0.1:5000',
    fetch: fetchLike,
    getSessionToken: () => 'test-session-token'
  });
  return { api, calls, gates };
}

/** In-memory dictionary backend implementing the locked list/remove routes. */
function dictionaryServer(initial: readonly DictionaryEntry[]) {
  let entries = [...initial];
  const handle = (call: TransportCall): { readonly payload: unknown; readonly defer?: boolean } => {
    const query = Object.fromEntries(new URL(call.url).searchParams);
    if (call.method === 'GET') {
      const language = query.language;
      const offset = Number(query.offset ?? 0);
      const limit = Number(query.limit ?? PAGE_SIZE);
      const filtered = entries.filter(row => !language || row.language === language);
      return { payload: ok(filtered.slice(offset, offset + limit), { offset, limit, total: filtered.length }) };
    }
    if (call.method === 'DELETE') {
      const word = String(query.word ?? '');
      const language = query.language;
      entries = entries.filter(row => !(row.word === word && row.language === language));
      return { payload: ok({ word, language, removed: true }) };
    }
    return { payload: { data: null, error: { code: 'not-found', message: `No route for ${call.method} ${call.url}` } } };
  };
  return { handle };
}

const rowWords = (container: HTMLElement): string[] =>
  [...container.querySelectorAll('tbody tr')].map(row => row.querySelector('td')!.textContent ?? '');

const button = (container: HTMLElement, label: string): HTMLButtonElement =>
  [...container.querySelectorAll('button')].find(node => node.textContent === label)!;

const queryOf = (call: TransportCall): Record<string, string> => Object.fromEntries(new URL(call.url).searchParams);

/** Releases one deferred response inside act and settles the React update. */
async function release(gate: TransportGate, payload?: unknown): Promise<void> {
  await act(async () => {
    gate.release(payload);
  });
  await flush();
}

const frenchPage = (count: number): string[] =>
  Array.from({ length: count }, (_, index) => `mot-${String(index + 1).padStart(2, '0')}`);

it('adds and removes a word only for the chosen language', async () => {
  let entries = [{ word: 'CrawlForge', language: 'en' }];
  const { services, calls } = fakeServices({
    '/api/dictionary': call => {
      if (call.method === 'POST') {
        const entry = JSON.parse(call.body!);
        entries = [...entries, entry];
        return ok({ ...entry, added: true });
      }
      const query = new URL(call.url).searchParams;
      const language = query.get('language');
      if (call.method === 'DELETE') {
        const word = query.get('word');
        entries = entries.filter(row => row.word !== word || row.language !== language);
        return ok({ word, language, removed: true });
      }
      return ok(entries.filter(row => !language || row.language === language));
    },
  });
  const { container, unmount } = await render(<UserDictionarySection api={services.api!} />);
  const input = (name: string) => container.querySelector<HTMLInputElement>(`input[name=${name}]`)!;
  try {
    type(input('filter'), 'fr');
    fire(container.querySelectorAll('form')[0], 'submit');
    await flush();
    expect(container.textContent).toContain('No words found');
    type(input('word'), 'CrawlForge');
    type(input('language'), 'fr');
    fire(container.querySelectorAll('form')[1], 'submit');
    await flush();
    expect(container.textContent).toContain('Word added.');
    expect(JSON.parse(calls.find(call => call.method === 'POST')!.body!)).toEqual({ word: 'CrawlForge', language: 'fr' });
    const remove = [...container.querySelectorAll('button')].find(node => node.textContent === 'Remove CrawlForge (fr)')!;
    click(remove);
    await flush();
    const request = calls.find(call => call.method === 'DELETE')!;
    expect(request.body).toBeNull();
    expect(Object.fromEntries(new URL(request.url).searchParams)).toEqual({ word: 'CrawlForge', language: 'fr' });
    expect(container.textContent).toContain('Word removed.');
    expect(entries).toEqual([{ word: 'CrawlForge', language: 'en' }]);
  } finally {
    unmount();
  }
});

it('returns to a valid page with the language retained after deleting the sole last row', async () => {
  const entries: DictionaryEntry[] = Array.from({ length: 26 }, (_, index) => ({
    word: `mot-${String(index + 1).padStart(2, '0')}`,
    language: 'fr',
    addedAt: '2026-12-23T00:00:00Z'
  }));
  const server = dictionaryServer(entries);
  const { api, calls } = controlledTransport(call => server.handle(call));
  const { container, unmount } = await render(<UserDictionarySection api={api} />);
  try {
    await flush();
    const filter = container.querySelector<HTMLInputElement>('input[name=filter]')!;
    type(filter, 'fr');
    fire(container.querySelectorAll('form')[0], 'submit');
    await flush();

    expect(rowWords(container)).toEqual(frenchPage(25));
    expect(button(container, 'Previous words').disabled).toBe(true);
    expect(button(container, 'Next words').disabled).toBe(false);

    click(button(container, 'Next words'));
    await flush();
    expect(rowWords(container)).toEqual(['mot-26']);
    expect(button(container, 'Next words').disabled).toBe(true);

    click(button(container, 'Remove mot-26 (fr)'));
    await flush();

    const remove = calls.find(call => call.method === 'DELETE');
    expect(remove).toBeDefined();
    expect(remove!.body).toBeNull();
    expect(queryOf(remove!)).toEqual({ word: 'mot-26', language: 'fr' });
    expect(calls.filter(call => call.method === 'DELETE')).toHaveLength(1);
    expect(calls.filter(call => call.method === 'POST')).toHaveLength(0);

    expect(container.textContent).toContain('Word removed.');
    expect(filter.value).toBe('fr');
    expect(rowWords(container)).toEqual(frenchPage(25));
    expect(button(container, 'Previous words').disabled).toBe(true);
    expect(button(container, 'Next words').disabled).toBe(true);

    expect(calls.filter(call => call.method === 'GET').map(queryOf)).toEqual([
      { offset: '0', limit: '25' },
      { language: 'fr', offset: '0', limit: '25' },
      { language: 'fr', offset: '25', limit: '25' },
      { language: 'fr', offset: '25', limit: '25' },
      { language: 'fr', offset: '0', limit: '25' }
    ]);
  } finally {
    unmount();
  }
});

it.each([
  { name: 'stale response resolves before the current one', order: [0, 1] },
  { name: 'stale response resolves after the current one', order: [1, 0] }
])('ignores a stale filter response ($name)', async ({ order }) => {
  const entries: DictionaryEntry[] = [
    { word: 'en-stale', language: 'en', addedAt: '2026-12-23T00:00:00Z' },
    { word: 'fr-uno', language: 'fr', addedAt: '2026-12-23T00:00:00Z' },
    { word: 'fr-dos', language: 'fr', addedAt: '2026-12-23T00:00:00Z' }
  ];
  const server = dictionaryServer(entries);
  const { api, calls, gates } = controlledTransport(call =>
    call.method === 'GET' ? { payload: server.handle(call).payload, defer: true } : server.handle(call));
  const { container, unmount } = await render(<UserDictionarySection api={api} />);
  try {
    await flush();
    expect(gates).toHaveLength(1);

    type(container.querySelector<HTMLInputElement>('input[name=filter]')!, 'fr');
    fire(container.querySelectorAll('form')[0], 'submit');
    await flush();
    expect(gates).toHaveLength(2);
    expect(calls.filter(call => call.method === 'GET').map(queryOf)).toEqual([
      { offset: '0', limit: '25' },
      { language: 'fr', offset: '0', limit: '25' }
    ]);

    // Both pending responses are in flight; whichever lands first must not be
    // overwritten by the other. gates[0] is the mount (all-languages) request,
    // gates[1] the current fr request.
    await release(gates[order[0]]);
    if (order[0] === 0) {
      // Stale first: the effect guard discards it, so the section stays in its
      // pending state instead of flashing the all-language rows.
      expect(container.textContent).not.toContain('en-stale');
      expect(container.textContent).toContain('Loading dictionary…');
    } else {
      // Current first: the fr rows render immediately.
      expect(rowWords(container)).toEqual(['fr-uno', 'fr-dos']);
      expect(container.textContent).not.toContain('en-stale');
    }

    await release(gates[order[1]]);
    expect(rowWords(container)).toEqual(['fr-uno', 'fr-dos']);
    expect(container.textContent).not.toContain('en-stale');
  } finally {
    unmount();
  }
});

it('preserves the row and surfaces the server error when a delete fails', async () => {
  const entries: DictionaryEntry[] = [
    { word: 'keep-me', language: 'fr', addedAt: '2026-12-23T00:00:00Z' }
  ];
  const server = dictionaryServer(entries);
  const { api, calls } = controlledTransport(call => {
    if (call.method === 'DELETE') {
      return { payload: err('conflict', 'The word is referenced by a saved finding.') };
    }
    return server.handle(call);
  });
  const { container, unmount } = await render(<UserDictionarySection api={api} />);
  try {
    await flush();
    expect(rowWords(container)).toEqual(['keep-me']);
    const readsBefore = calls.filter(call => call.method === 'GET').length;

    click(button(container, 'Remove keep-me (fr)'));
    await flush();

    expect(calls.filter(call => call.method === 'DELETE')).toHaveLength(1);
    expect(container.querySelector('[role=alert]')?.textContent).toBe('The word is referenced by a saved finding.');
    expect(container.textContent).not.toContain('Word removed.');
    expect(rowWords(container)).toEqual(['keep-me']);
    expect(calls.filter(call => call.method === 'GET')).toHaveLength(readsBefore);
    expect(button(container, 'Remove keep-me (fr)').disabled).toBe(false);
  } finally {
    unmount();
  }
});
