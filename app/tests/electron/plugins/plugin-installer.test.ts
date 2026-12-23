/**
 * Local plugin installer (WP-12-13, FS-CRAWL-002 §6.2/§6.7): validates the
 * manifest before writing, copies local text artifacts deterministically,
 * refuses to overwrite an installed plugin id, and stays fully offline.
 */

import { describe, expect, it } from 'vitest';
import { PluginInstaller } from '../../../src/electron/src/plugins/plugin-installer';
import { FakeFileSystem, FakeLogger } from '../../../src/electron/tests/fakes';

const USER_PLUGINS = 'C:/data/plugins';
const SOURCE = 'C:/downloads/sample-report';

function manifest(overrides: Record<string, unknown> = {}): string {
  return JSON.stringify({
    id: 'sample-report',
    name: 'Sample Report',
    version: '1.0.0',
    entry: 'index.js',
    ...overrides
  });
}

function setup() {
  const fs = new FakeFileSystem();
  const logger = new FakeLogger();
  const installer = new PluginInstaller(fs, logger);
  return { fs, logger, installer };
}

describe('PluginInstaller.install', () => {
  it('copies a local plugin folder into the user plugins directory', async () => {
    const { fs, installer, logger } = setup();
    fs.seed(`${SOURCE}/plugin.json`, manifest());
    fs.seed(`${SOURCE}/index.js`, 'window.cf.onHook(function () {});');
    fs.seed(`${SOURCE}/styles/theme.css`, '.report { color: #fff; }');

    const result = await installer.install(SOURCE, USER_PLUGINS);
    expect(result.ok).toBe(true);
    if (!result.ok) return;
    expect(result.pluginId).toBe('sample-report');
    expect(result.directory).toBe('C:/data/plugins/sample-report');
    expect(fs.files.get('C:/data/plugins/sample-report/plugin.json')).toBe(manifest());
    expect(fs.files.get('C:/data/plugins/sample-report/index.js')).toBe('window.cf.onHook(function () {});');
    expect(fs.files.get('C:/data/plugins/sample-report/styles/theme.css')).toBe('.report { color: #fff; }');
    expect(result.copy?.files).toEqual(['index.js', 'plugin.json', 'styles/theme.css']);
    expect(logger.infos.join(' ')).toContain('Installed local plugin "sample-report"');
  });

  it('never overwrites an installed plugin', async () => {
    const { fs, installer } = setup();
    fs.seed(`${SOURCE}/plugin.json`, manifest());
    fs.seed(`${SOURCE}/index.js`, 'first');
    expect((await installer.install(SOURCE, USER_PLUGINS)).ok).toBe(true);

    fs.seed(`${SOURCE}/index.js`, 'second');
    const second = await installer.install(SOURCE, USER_PLUGINS);
    expect(second.ok).toBe(false);
    if (second.ok) return;
    expect(second.reason).toContain('already installed');
    expect(fs.files.get('C:/data/plugins/sample-report/index.js')).toBe('first');
  });

  it('rejects a folder without a manifest', async () => {
    const { fs, installer } = setup();
    fs.seed(`${SOURCE}/index.js`, 'code');
    const result = await installer.install(SOURCE, USER_PLUGINS);
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.reason).toContain('no plugin.json');
  });

  it('rejects invalid JSON before writing anything', async () => {
    const { fs, installer } = setup();
    fs.seed(`${SOURCE}/plugin.json`, '{oops');
    const result = await installer.install(SOURCE, USER_PLUGINS);
    expect(result.ok).toBe(false);
    expect(fs.directories.has(`${USER_PLUGINS}/`)).toBe(false);
  });

  it('rejects a manifest escaping the plugin directory', async () => {
    const { fs, installer } = setup();
    fs.seed(`${SOURCE}/plugin.json`, manifest({ entry: '../escape.js' }));
    const result = await installer.install(SOURCE, USER_PLUGINS);
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.reason).toContain('invalid manifest');
    expect(result.reason).toContain('relative');
  });

  it('accepts a spec-valid manifest without the legacy apiVersion field', async () => {
    const { fs, installer } = setup();
    fs.seed(`${SOURCE}/plugin.json`, manifest({ engine: { minAppVersion: '0.1.0' } }));
    fs.seed(`${SOURCE}/index.js`, 'code');
    const result = await installer.install(SOURCE, USER_PLUGINS);
    expect(result.ok).toBe(true);
  });
});

describe('PluginInstaller.directoryFor', () => {
  it('resolves the open-folder target for one plugin id', () => {
    const { installer } = setup();
    expect(installer.directoryFor(USER_PLUGINS, 'sample-report')).toBe('C:/data/plugins/sample-report');
  });
});
