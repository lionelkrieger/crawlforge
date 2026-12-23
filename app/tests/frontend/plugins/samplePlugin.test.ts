// @vitest-environment jsdom
/**
 * Bundled sample plugin activation (WP-12-13, FS-CRAWL-002 §6.2/§6.5/§6.6):
 * the checked-in sample manifest is spec-valid, its in-memory sources resolve
 * only for its own directory, and once loaded through the manager it receives
 * onCrawlComplete from the Zustand plugin bus with zero network granted.
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import {
  SAMPLE_PLUGIN_DIRECTORY,
  SAMPLE_PLUGIN_ENTRY_CODE,
  SAMPLE_PLUGIN_ID,
  SAMPLE_PLUGIN_MANIFEST,
  createSamplePluginSources
} from '../../../src/frontend/src/plugins/samplePlugin';
import { validatePluginManifest } from '../../../src/frontend/src/plugins/manifestValidator';
import { PluginManager } from '../../../src/frontend/src/plugins/pluginManager';
import { PluginRegistry } from '../../../src/frontend/src/plugins/pluginRegistry';
import { SANDBOX_PROTOCOL, type HostToFrameMessage } from '../../../src/frontend/src/plugins/sandboxProtocol';
import { createCrawlForgeStore } from '../../../src/frontend/src/store/crawlForgeStore';
import { createPluginHookBus, type CrawlForgePluginBus } from '../../../src/frontend/src/store/pluginBus';
import { candidate, fakeApiClient, pluginRoutes } from './helpers';

let manager: PluginManager | null = null;
let bus: CrawlForgePluginBus | null = null;

beforeEach(() => {
  document.body.replaceChildren();
});

afterEach(() => {
  manager?.dispose();
  manager = null;
  bus?.dispose();
  bus = null;
  document.body.replaceChildren();
});

const flush = () => new Promise((resolve) => setTimeout(resolve, 10));

describe('sample plugin manifest', () => {
  it('validates against the §6.3 contract', () => {
    const result = validatePluginManifest(SAMPLE_PLUGIN_MANIFEST);
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.manifest.id).toBe(SAMPLE_PLUGIN_ID);
      expect(result.manifest.contributes?.tabs?.[0].id).toBe('sample-report-tab');
      expect(result.manifest.permissions?.network).toBeUndefined();
    }
  });

  it('declares a local entry module that registers a tab and handles crawl completion', () => {
    expect(SAMPLE_PLUGIN_ENTRY_CODE).toContain("window.cf.registerTab('sample-report-tab')");
    expect(SAMPLE_PLUGIN_ENTRY_CODE).toContain("hook === 'onCrawlComplete'");
    expect(SAMPLE_PLUGIN_ENTRY_CODE).not.toMatch(/fetch\(|XMLHttpRequest|WebSocket/);
  });
});

describe('sample plugin sources', () => {
  it('resolve only for the sample directory', async () => {
    const sources = createSamplePluginSources();
    expect(sources.directory).toBe(SAMPLE_PLUGIN_DIRECTORY);
    expect(await sources.manifestSource(SAMPLE_PLUGIN_DIRECTORY)).toBe(SAMPLE_PLUGIN_MANIFEST);
    expect(await sources.entrySource(SAMPLE_PLUGIN_DIRECTORY, 'index.js')).toBe(SAMPLE_PLUGIN_ENTRY_CODE);
    expect(await sources.manifestSource('/plugins/other')).toBeNull();
    expect(await sources.entrySource(SAMPLE_PLUGIN_DIRECTORY, 'other.js')).toBeNull();
    expect(await sources.stylesSource(SAMPLE_PLUGIN_DIRECTORY, 'style.css')).toBeNull();
  });

  it('tolerates trailing separators and backslashes', async () => {
    const sources = createSamplePluginSources('plugins\\sample/');
    expect(await sources.manifestSource('plugins\\sample')).not.toBeNull();
  });
});

describe('sample plugin activation', () => {
  it('loads through the manager and receives onCrawlComplete from the store bus', async () => {
    const sources = createSamplePluginSources();
    const { api } = fakeApiClient(pluginRoutes({ entries: [], rescanAdded: 0, rescanRemoved: 0 }));
    const registry = new PluginRegistry({
      client: api,
      appVersion: '1.0.0',
      manifestSource: sources.manifestSource,
      entrySource: sources.entrySource
    });
    const store = createCrawlForgeStore();
    bus = createPluginHookBus(store);
    const container = document.createElement('div');
    document.body.appendChild(container);
    manager = new PluginManager({
      registry,
      bus,
      doc: document,
      container,
      entrySource: sources.entrySource
    });

    await registry.register(
      candidate(SAMPLE_PLUGIN_ID, 'user', {
        directory: SAMPLE_PLUGIN_DIRECTORY,
        manifestPath: `${SAMPLE_PLUGIN_DIRECTORY}/plugin.json`
      })
    );
    await manager.loadPlugin(SAMPLE_PLUGIN_ID);
    expect(manager.getLoadedIds()).toEqual([SAMPLE_PLUGIN_ID]);

    const frame = manager.getFrame(SAMPLE_PLUGIN_ID)!;
    const received: HostToFrameMessage[] = [];
    frame.contentWindow?.addEventListener('message', (event: MessageEvent) => {
      if (event.data && event.data.protocol === SANDBOX_PROTOCOL) received.push(event.data as HostToFrameMessage);
    });

    bus.notifyCrawlComplete('audit-7', { queued: 0, fetched: 12, error: 0, blocked: 1 }, true);
    bus.notifyCrawlComplete('audit-7', { queued: 0, fetched: 12, error: 0, blocked: 1 }, true);
    await flush();

    const hooks = received.filter((message) => message.type === 'hook');
    expect(hooks.map((message) => message.hook)).toContain('onLoad');
    expect(hooks.filter((message) => message.hook === 'onCrawlComplete')).toHaveLength(1);
    const completion = hooks.find((message) => message.hook === 'onCrawlComplete')!;
    expect(completion.context).toMatchObject({ pluginId: SAMPLE_PLUGIN_ID, auditId: 'audit-7', reportReady: true });

    // Zero network by default: the frame CSP keeps connect-src 'none'.
    const srcdoc = frame.getAttribute('srcdoc') ?? '';
    expect(srcdoc).toContain("connect-src 'none'");
  });
});
