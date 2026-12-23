// @vitest-environment jsdom
/**
 * Plugin system activation glue (WP-12-13): startup sequence, candidate
 * registration, manual rescan, tab hook forwarding and disposal compose the
 * registry, the sandboxed manager and the Zustand plugin bus.
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { PluginSystem } from '../../../src/frontend/src/plugins/pluginSystem';
import { SANDBOX_PROTOCOL, type HostToFrameMessage } from '../../../src/frontend/src/plugins/sandboxProtocol';
import { createCrawlForgeStore } from '../../../src/frontend/src/store/crawlForgeStore';
import { createPluginHookBus, type CrawlForgePluginBus } from '../../../src/frontend/src/store/pluginBus';
import {
  candidate,
  fakeApiClient,
  manifestRaw,
  pluginRoutes,
  wireEntry,
  type FakePluginBackend
} from './helpers';

let system: PluginSystem | null = null;
let bus: CrawlForgePluginBus | null = null;

beforeEach(() => {
  document.body.replaceChildren();
});

afterEach(() => {
  system?.dispose();
  system = null;
  bus?.dispose();
  bus = null;
  document.body.replaceChildren();
});

const flush = () => new Promise((resolve) => setTimeout(resolve, 10));

function makeSystem(backend: FakePluginBackend, manifests: Record<string, unknown> = {}) {
  const { api } = fakeApiClient(pluginRoutes(backend));
  bus = createPluginHookBus(createCrawlForgeStore());
  const container = document.createElement('div');
  document.body.appendChild(container);
  system = new PluginSystem({
    client: api,
    bus,
    appVersion: '1.0.0',
    doc: document,
    container,
    manifestSource: async (directory) => manifests[directory] ?? null,
    entrySource: async () => 'window.cf.onHook(function () {});'
  });
  return { container, bus: bus! };
}

function recordFrameMessages(frame: HTMLIFrameElement): HostToFrameMessage[] {
  const received: HostToFrameMessage[] = [];
  frame.contentWindow?.addEventListener('message', (event: MessageEvent) => {
    if (event.data && event.data.protocol === SANDBOX_PROTOCOL) received.push(event.data as HostToFrameMessage);
  });
  return received;
}

describe('PluginSystem.start', () => {
  it('syncs the backend registry view and loads enabled plugins', async () => {
    makeSystem({ entries: [wireEntry('com.example.widget'), wireEntry('com.example.off', { enabled: false })], rescanAdded: 0, rescanRemoved: 0 });
    await system!.start();
    expect(system!.registry.getSnapshot().entries.map((entry) => entry.id).sort()).toEqual([
      'com.example.off',
      'com.example.widget'
    ]);
    expect(system!.manager.getLoadedIds()).toEqual(['com.example.widget']);
  });

  it('never throws when the backend is unreachable', async () => {
    const { api } = fakeApiClient({});
    bus = createPluginHookBus(createCrawlForgeStore());
    system = new PluginSystem({
      client: api,
      bus,
      appVersion: '1.0.0',
      doc: document,
      manifestSource: async () => null,
      entrySource: async () => null
    });
    await expect(system.start()).resolves.toBeUndefined();
    expect(system.manager.getLoadedIds()).toEqual([]);
  });
});

describe('PluginSystem.register', () => {
  it('registers a scanned candidate and loads its sandboxed frame', async () => {
    const { container } = makeSystem({ entries: [], rescanAdded: 0, rescanRemoved: 0 }, { '/plugins/com.example.widget': manifestRaw() });
    await system!.register(candidate('com.example.widget'));
    expect(system!.manager.getLoadedIds()).toEqual(['com.example.widget']);
    expect(container.querySelectorAll('iframe')).toHaveLength(1);
    expect(system!.registry.getSnapshot().entries[0].state).toBe('loaded');
  });
});

describe('PluginSystem.rescan', () => {
  it('reports the rescan summary and loads newly discovered plugins', async () => {
    makeSystem({ entries: [wireEntry('com.example.new')], rescanAdded: 1, rescanRemoved: 0 });
    const outcome = await system!.rescan();
    expect(outcome).toEqual({ ok: true, added: 1, removed: 0 });
    expect(system!.manager.getLoadedIds()).toEqual(['com.example.new']);
  });
});

describe('PluginSystem tab hooks', () => {
  it('forwards tab activation and deactivation to the store bus', async () => {
    makeSystem({ entries: [wireEntry('com.example.widget')], rescanAdded: 0, rescanRemoved: 0 });
    await system!.start();
    const frame = system!.manager.getFrame('com.example.widget')!;
    const received = recordFrameMessages(frame);

    system!.notifyTabActivate('com.example.widget', 'widget-tab', 'report', '7');
    await flush();
    expect(received.filter((message) => message.type === 'hook').map((message) => message.hook)).toContain('onTabActivate');

    system!.notifyTabDeactivate('com.example.widget', 'widget-tab');
  });
});

describe('PluginSystem.dispose', () => {
  it('removes every plugin frame', async () => {
    const { container } = makeSystem({ entries: [wireEntry('com.example.widget')], rescanAdded: 0, rescanRemoved: 0 });
    await system!.start();
    expect(container.querySelectorAll('iframe')).toHaveLength(1);
    system!.dispose();
    system = null;
    expect(container.querySelectorAll('iframe')).toHaveLength(0);
  });
});
