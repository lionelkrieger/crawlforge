/**
 * Shell diagnostics conformance (WP-12-14; G15/G20/G21/G29):
 *  - window catalog routes and the `?route=` deep-link query (G20),
 *  - recovery report/purge over local diagnostics (G15),
 *  - renderer Content-Security-Policy construction (G21),
 *  - bounded window-state persistence (G29).
 */

import { afterEach, describe, expect, it } from 'vitest';
import {
  WINDOW_CATALOG,
  WINDOW_STATE_FILE,
  mayOpenBeforeReady,
  resolveOpen,
  routeQueryFor,
  sanitizeWindowState,
  windowKey
} from '../../../src/electron/src/windows/window-catalog';
import { WindowManager } from '../../../src/electron/src/windows/window-manager';
import { RENDERER_CSP_HEADER, buildRendererCsp } from '../../../src/electron/src/windows/renderer-security';
import { RecoveryService, classifyArtifact, DIAGNOSTIC_SUBDIRECTORIES } from '../../../src/electron/src/recovery/recovery-service';
import { BackendSupervisor } from '../../../src/electron/src/supervisor/backend-supervisor';
import type { WindowKind, WindowState } from '../../../src/electron/src/types';
import { FakeClock, FakeFileSystem, FakeHttp, FakeLogger, FakeSpawner } from '../../../src/electron/tests/fakes';

const DATA_DIR = 'C:/data';

const active: BackendSupervisor[] = [];
afterEach(async () => {
  for (const supervisor of active.splice(0)) {
    await supervisor.stop();
  }
});

describe('window catalog routes (G20)', () => {
  it('defines a local route for every catalog kind', () => {
    const kinds = Object.keys(WINDOW_CATALOG) as WindowKind[];
    expect(kinds.sort()).toEqual([
      'analyzer', 'main', 'recovery', 'report', 'settings', 'splash', 'tools', 'visualization'
    ]);
    for (const kind of kinds) {
      const route = WINDOW_CATALOG[kind].route;
      expect(route.length).toBeGreaterThan(0);
      expect(route).not.toMatch(/^[a-z]+:\/\//i); // local route, never a remote URL
    }
  });

  it('maps instance keys onto the renderer deep-link query', () => {
    expect(routeQueryFor({ kind: 'main' })).toBeUndefined();
    expect(routeQueryFor({ kind: 'report', instanceKey: '7' })).toEqual({ auditId: '7' });
    expect(routeQueryFor({ kind: 'visualization', instanceKey: '7' })).toEqual({ auditId: '7' });
    expect(routeQueryFor({ kind: 'tools', instanceKey: 'serp' })).toEqual({ key: 'serp' });
    expect(routeQueryFor({ kind: 'settings', instanceKey: 'ignored' })).toBeUndefined();
  });

  it('focuses an existing instance instead of duplicating it', () => {
    const open = new Set([windowKey({ kind: 'report', instanceKey: '7' })]);
    expect(resolveOpen({ kind: 'report', instanceKey: '7' }, open)).toEqual({ focusKey: 'report:7' });
    expect(resolveOpen({ kind: 'report', instanceKey: '8' }, open)).toEqual({ createKey: 'report:8' });
    expect(resolveOpen({ kind: 'main' }, new Set(['main']))).toEqual({ focusKey: 'main' });
  });

  it('gates backend-dependent windows on readiness', () => {
    expect(mayOpenBeforeReady('splash')).toBe(true);
    expect(mayOpenBeforeReady('settings')).toBe(true);
    expect(mayOpenBeforeReady('recovery')).toBe(true);
    expect(mayOpenBeforeReady('main')).toBe(false);
    expect(mayOpenBeforeReady('report')).toBe(false);
  });
});

describe('WindowManager route handoff', () => {
  it('passes auditId (not the raw key) for report windows', async () => {
    const fs = new FakeFileSystem();
    const calls: { route: string; query?: Record<string, string> }[] = [];
    const manager = new WindowManager(
      {
        create(_kind: WindowKind, _state: WindowState) {
          return {
            id: 'w',
            focus() {},
            close() {},
            isVisible: () => true,
            getState: () => ({ width: 800, height: 600 }),
            onDestroyed() {},
            async loadRoute(route: string, query?: Record<string, string>) {
              calls.push({ route, query });
            }
          };
        }
      },
      fs,
      new FakeLogger(),
      DATA_DIR
    );

    await manager.open({ kind: 'report', instanceKey: '7' }, true);
    await manager.open({ kind: 'tools', instanceKey: 'serp' }, true);
    expect(calls[0]).toEqual({ route: 'report', query: { auditId: '7' } });
    expect(calls[1]).toEqual({ route: 'tools', query: { key: 'serp' } });
  });

  it('round-trips bounded window state through the data directory', async () => {
    const fs = new FakeFileSystem();
    const manager = new WindowManager(
      {
        create: () => ({
          id: 'w',
          focus() {},
          close() {},
          isVisible: () => true,
          getState: () => ({ width: 1234, height: 789 }),
          onDestroyed() {},
          loadRoute: async () => {}
        })
      },
      fs,
      new FakeLogger(),
      DATA_DIR
    );
    await manager.open({ kind: 'main' }, true);
    await manager.persistState();
    expect(JSON.parse(fs.files.get(`${DATA_DIR}/${WINDOW_STATE_FILE}`) ?? '{}')).toEqual({
      main: { width: 1234, height: 789 }
    });
  });

  it('clamps hostile persisted placement', () => {
    expect(sanitizeWindowState({ width: 5, height: -1, x: NaN }, { width: 800, height: 600 })).toEqual({
      width: 800,
      height: 600,
      x: undefined,
      y: undefined,
      maximized: false
    });
  });
});

describe('recovery diagnostics (G15)', () => {
  function setup() {
    const fs = new FakeFileSystem();
    const http = new FakeHttp();
    const logger = new FakeLogger();
    const supervisor = new BackendSupervisor(new FakeSpawner(), fs, new FakeClock(), http, logger, {
      backendCommand: 'dotnet',
      backendArgs: ['Host.dll'],
      dataDirectory: DATA_DIR
    });
    active.push(supervisor);
    return { fs, http, supervisor, recovery: new RecoveryService(fs, http, logger, supervisor, DATA_DIR) };
  }

  it('lists the bounded diagnostics subdirectories only', () => {
    expect([...DIAGNOSTIC_SUBDIRECTORIES]).toEqual(['logs', 'diagnostics', 'crash-dumps']);
  });

  it('builds a report with local artifact kinds and purges them', async () => {
    const { fs, recovery } = setup();
    fs.seed(`${DATA_DIR}/logs/backend.log`, 'log');
    fs.seed(`${DATA_DIR}/crash-dumps/minidump-1.dmp`, 'dump');
    fs.seed(`${DATA_DIR}/diagnostics/loopback-handshake.json`, '{}');

    const report = await recovery.buildReport();
    expect(report.backendState).toBe('stopped');
    expect(report.artifacts.map((artifact) => artifact.kind).sort()).toEqual(['crash-dump', 'descriptor', 'log']);

    expect(await recovery.purgeDiagnostics()).toBe(3);
    expect(fs.files.size).toBe(0);
  });

  it('discovers the real nested diagnostics layout recursively (G15)', async () => {
    const { fs, recovery } = setup();
    fs.seed(`${DATA_DIR}/diagnostics/logs/structured-20261223.jsonl`, '{}');
    fs.seed(`${DATA_DIR}/diagnostics/minidumps/minidump-20261223-120000-000-abc.dmp`, 'dump');

    const report = await recovery.buildReport();
    const paths = report.artifacts.map((artifact) => artifact.path);
    expect(paths).toContain(`${DATA_DIR}/diagnostics/logs/structured-20261223.jsonl`);
    expect(paths).toContain(`${DATA_DIR}/diagnostics/minidumps/minidump-20261223-120000-000-abc.dmp`);
    expect(report.artifacts.map((artifact) => artifact.kind).sort()).toEqual(['crash-dump', 'log']);
  });

  it('classifies minidumps as crash artifacts', () => {
    expect(classifyArtifact('minidump-20261223.dmp')).toBe('crash-dump');
    expect(classifyArtifact('crash.dmp')).toBe('crash-dump');
    expect(classifyArtifact('backend.log')).toBe('log');
    expect(classifyArtifact('mcp-endpoint.json')).toBe('descriptor');
    expect(classifyArtifact('thumb.png')).toBe('other');
  });
});

describe('renderer CSP (G21)', () => {
  it('locks the renderer to the local bundle', () => {
    const policy = buildRendererCsp(null);
    expect(policy).toContain("default-src 'self'");
    expect(policy).toContain("script-src 'self'");
    expect(policy).toContain("object-src 'none'");
    expect(policy).toContain("base-uri 'none'");
    expect(policy).toContain("form-action 'none'");
    expect(policy).toContain("connect-src 'self'");
    expect(RENDERER_CSP_HEADER).toBe('Content-Security-Policy');
  });

  it('allows only the loopback backend origin for REST and the hub socket', () => {
    const policy = buildRendererCsp('http://127.0.0.1:51234');
    expect(policy).toContain('connect-src \'self\' http://127.0.0.1:51234 ws://127.0.0.1:51234');
  });

  it('rejects a non-loopback backend origin', () => {
    expect(() => buildRendererCsp('https://example.com')).toThrow(/non-loopback/);
  });
});
