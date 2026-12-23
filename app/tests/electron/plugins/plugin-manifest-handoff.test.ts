/**
 * Scanner manifest handoff (WP-12-13): the insertion-point validator accepts a
 * §6.3 spec manifest (which has no apiVersion field), still rejects an
 * unsupported legacy apiVersion, and the post-hydration scan registers it.
 */

import { describe, expect, it } from 'vitest';
import {
  PluginScanner,
  SUPPORTED_PLUGIN_API_VERSION,
  validateManifest
} from '../../../src/electron/src/plugins/plugin-scanner';
import { FakeFileSystem, FakeLogger } from '../../../src/electron/tests/fakes';

const DATA_DIR = 'C:/data';

function specManifest(overrides: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    id: 'com.example.widget',
    name: 'Widget Report',
    version: '1.2.0',
    description: 'Adds a widget report tab.',
    engine: { minAppVersion: '0.1.0' },
    entry: 'index.js',
    contributes: { tabs: [{ id: 'widget-tab', label: 'Widgets' }] },
    ...overrides
  };
}

describe('validateManifest §6.3 handoff', () => {
  it('accepts a spec manifest without apiVersion', () => {
    const result = validateManifest(specManifest());
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.manifest.id).toBe('com.example.widget');
      expect(result.manifest.apiVersion).toBe(SUPPORTED_PLUGIN_API_VERSION);
    }
  });

  it('accepts the legacy apiVersion handshake when it matches', () => {
    expect(validateManifest(specManifest({ apiVersion: SUPPORTED_PLUGIN_API_VERSION })).ok).toBe(true);
  });

  it('still rejects an unsupported apiVersion', () => {
    const result = validateManifest(specManifest({ apiVersion: SUPPORTED_PLUGIN_API_VERSION + 1 }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.reason).toContain('apiVersion');
  });

  it('still rejects an entry escaping the plugin directory', () => {
    expect(validateManifest(specManifest({ entry: '../escape.js' })).ok).toBe(false);
  });
});

describe('post-hydration scan of a spec manifest', () => {
  it('registers a plugin whose manifest has no apiVersion', async () => {
    const fs = new FakeFileSystem();
    fs.seed(`${DATA_DIR}/plugins/com.example.widget/plugin.json`, JSON.stringify(specManifest()));
    const registered: string[] = [];
    const scanner = new PluginScanner(
      fs,
      new FakeLogger(),
      async () => true,
      { async register(candidate) { registered.push(candidate.manifest.id); } }
    );

    const result = await scanner.scanAfterHydration(DATA_DIR, null, true);
    expect(result.errors).toHaveLength(0);
    expect(result.registered.map((candidate) => candidate.manifest.id)).toEqual(['com.example.widget']);
    expect(registered).toEqual(['com.example.widget']);
  });
});
