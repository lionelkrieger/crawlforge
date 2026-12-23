// @vitest-environment jsdom
/**
 * UI-24 recovery screen artifact tests.
 *
 * The local shell recovery report is authoritative (local precedence) and
 * carries a real filesystem path. The REST fallback carries contract
 * metadata only (id, kind, fileName, createdAt, sizeBytes) — no path. These
 * tests pin the typed display mapping: the REST id is the row identity,
 * fileName is the name, minidump renders as crash-dump, and no path is ever
 * derived from REST data.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { MantineProvider } from '@mantine/core';
import { RecoveryView } from '../../../src/frontend/src/shell/RecoveryView';
import { ShellProvider, type ShellServices } from '../../../src/frontend/src/shell/ShellContext';
import { crawlForgeTheme } from '../../../src/frontend/src/theme/theme';
import type { DiagnosticArtifact } from '../../../src/frontend/src/contracts/api/system';
import {
  byTestId,
  click,
  err,
  fakeServices,
  flush,
  installDomStubs,
  offlineServices,
  ok,
  render
} from './helpers';

installDomStubs();

type LocalKind = 'log' | 'crash-dump' | 'descriptor' | 'other';

interface LocalArtifact {
  readonly name: string;
  readonly path: string;
  readonly kind: LocalKind;
  readonly sizeBytes: number | null;
}

interface LocalReport {
  readonly backendState: string;
  readonly lastError: string | null;
  readonly consecutiveFailures: number;
  readonly artifacts: readonly LocalArtifact[];
}

interface Bridge {
  getRecoveryReport?: () => Promise<LocalReport | null>;
  openDiagnosticsDirectory?: () => Promise<void> | void;
}

function installBridge(bridge: Bridge | undefined): void {
  (window as unknown as { crawlForgeShell?: Bridge }).crawlForgeShell = bridge;
}

function restArtifact(overrides: Partial<DiagnosticArtifact> = {}): DiagnosticArtifact {
  return {
    id: 'artifact-1',
    kind: 'log',
    fileName: 'backend.log',
    createdAt: '2026-12-23T10:00:00Z',
    sizeBytes: 2048,
    ...overrides
  };
}

function localReport(
  artifacts: readonly LocalArtifact[],
  overrides: Partial<LocalReport> = {}
): LocalReport {
  return {
    backendState: 'stopped',
    lastError: 'backend exited',
    consecutiveFailures: 3,
    artifacts,
    ...overrides
  };
}

async function renderRecovery(services: ShellServices) {
  return render(
    <MantineProvider theme={crawlForgeTheme} defaultColorScheme="dark" forceColorScheme="dark">
      <ShellProvider services={services}>
        <RecoveryView />
      </ShellProvider>
    </MantineProvider>
  );
}

function tableRows(container: HTMLElement): HTMLElement[] {
  return Array.from(container.querySelectorAll('[data-testid="recovery-artifacts"] tbody tr'));
}

function loadNotice(container: HTMLElement): string | null {
  return byTestId(container, 'recovery-load-notice')?.textContent ?? null;
}

/** A genuine empty list (real `[]`, error envelope or offline) shows no load notice. */
function expectGenuineEmpty(container: HTMLElement): void {
  expect(loadNotice(container)).toBeNull();
  expect(byTestId(container, 'recovery-artifacts')!.textContent).toContain(
    'No local diagnostic artifacts'
  );
}

/** A malformed successful payload is flagged, never presented as a genuine empty list. */
function expectInvalidPayload(container: HTMLElement): void {
  expect(loadNotice(container)).toContain('unreadable');
  expect(byTestId(container, 'recovery-artifacts')!.textContent).not.toContain(
    'No local diagnostic artifacts'
  );
  expect(tableRows(container)).toHaveLength(1); // the notice row only — no fabricated rows
}

function keyWarnings(spy: ReturnType<typeof vi.spyOn>): string[] {
  return (spy.mock.calls as readonly (readonly unknown[])[])
    .map((call) => call.map((arg) => String(arg)).join(' '))
    .filter((message) => message.includes('unique') && message.toLowerCase().includes('key'));
}

beforeEach(() => {
  document.body.replaceChildren();
  installBridge(undefined);
});

afterEach(() => {
  installBridge(undefined);
  vi.restoreAllMocks();
});

describe('UI-24 local recovery report precedence', () => {
  it('renders local artifacts with paths and never calls REST', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services, calls } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([restArtifact()])
    });
    installBridge({
      getRecoveryReport: async () => localReport([
        { name: 'backend.log', path: 'C:/data/logs/backend.log', kind: 'log', sizeBytes: null },
        { name: 'crash.dmp', path: 'C:/data/crash-dumps/crash.dmp', kind: 'crash-dump', sizeBytes: null },
        { name: 'loopback-handshake.json', path: 'C:/data/diagnostics/loopback-handshake.json', kind: 'descriptor', sizeBytes: null }
      ])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    const rendered = tableRows(mounted.container);
    expect(rendered).toHaveLength(3);
    expect(rendered[0].textContent).toContain('backend.log');
    expect(rendered[0].textContent).toContain('C:/data/logs/backend.log');
    expect(rendered[1].textContent).toContain('crash.dmp');
    expect(rendered[2].textContent).toContain('loopback-handshake.json');
    expect(byTestId(mounted.container, 'recovery-artifact-path')).not.toBeNull();
    expect(calls).toHaveLength(0); // local precedence: no extra REST request
    expect(keyWarnings(spy)).toEqual([]); // defined, unique row keys
    expect(byTestId(mounted.container, 'recovery-state')!.textContent).toBe('stopped');
    mounted.unmount();
  });

  it('invokes the local folder action without a REST call', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const openDirectory = vi.fn(async () => undefined);
    installBridge({
      getRecoveryReport: async () => localReport([
        { name: 'backend.log', path: 'C:/data/logs/backend.log', kind: 'log', sizeBytes: null }
      ]),
      openDiagnosticsDirectory: openDirectory
    });
    const { services, calls } = fakeServices({});

    const mounted = await renderRecovery(services);
    await flush(0);
    click(byTestId(mounted.container, 'recovery-open-directory')!);

    expect(openDirectory).toHaveBeenCalledTimes(1);
    expect(calls).toHaveLength(0);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });
});

describe('UI-24 REST fallback mapping', () => {
  it('maps contract metadata when the bridge is absent and derives no path', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services, calls } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([
        restArtifact({ id: 'a1', kind: 'log', fileName: 'backend.log', sizeBytes: 2048 }),
        restArtifact({ id: 'a2', kind: 'minidump', fileName: 'crash_2026.dmp', sizeBytes: 1_048_576 })
      ])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    const rendered = tableRows(mounted.container);
    expect(rendered).toHaveLength(2);
    expect(rendered[0].textContent).toContain('log');
    expect(rendered[0].textContent).toContain('backend.log');
    expect(rendered[1].textContent).toContain('crash-dump'); // minidump → crash-dump
    expect(rendered[1].textContent).toContain('crash_2026.dmp');
    expect(byTestId(mounted.container, 'recovery-artifact-path')).toBeNull(); // no fabricated path
    expect(calls).toHaveLength(1);
    expect(calls[0].url).toContain('/api/diagnostics/artifacts');
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('uses the REST id as identity when two artifacts share a fileName', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([
        restArtifact({ id: 'a1', kind: 'log', fileName: 'backend.log' }),
        restArtifact({ id: 'a2', kind: 'log', fileName: 'backend.log' })
      ])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expect(tableRows(mounted.container)).toHaveLength(2);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('falls back to REST when the local report is null', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    installBridge({ getRecoveryReport: async () => null });
    const { services, calls } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([restArtifact({ id: 'a1', kind: 'log', fileName: 'backend.log' })])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expect(tableRows(mounted.container)).toHaveLength(1);
    expect(tableRows(mounted.container)[0].textContent).toContain('backend.log');
    expect(calls).toHaveLength(1);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('falls back to REST when the local report rejects', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    installBridge({
      getRecoveryReport: async () => {
        throw new Error('ipc unavailable');
      }
    });
    const { services, calls } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([restArtifact({ id: 'a1', kind: 'minidump', fileName: 'crash.dmp' })])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expect(tableRows(mounted.container)).toHaveLength(1);
    expect(tableRows(mounted.container)[0].textContent).toContain('crash-dump');
    expect(calls).toHaveLength(1);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('renders the empty state when REST returns no artifacts', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services, calls } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expect(calls).toHaveLength(1);
    expectGenuineEmpty(mounted.container);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('renders the empty state when REST returns an error envelope', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services } = fakeServices({
      '/api/diagnostics/artifacts': () => err('internal', 'diagnostics unavailable')
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expectGenuineEmpty(mounted.container);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('renders the empty state offline without a backend client', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const services = offlineServices();

    const mounted = await renderRecovery(services);
    await flush(0);

    expectGenuineEmpty(mounted.container);
    expect(byTestId(mounted.container, 'recovery-retry')).not.toBeNull();
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });
});

describe('UI-24 malformed REST success is not presented as empty', () => {
  const invalidPayloads: ReadonlyArray<{ readonly name: string; readonly payload: unknown }> = [
    { name: 'non-array object', payload: {} },
    { name: 'null data', payload: null },
    { name: 'null row', payload: [null] },
    { name: 'missing id', payload: [{ kind: 'log', fileName: 'backend.log', sizeBytes: 1 }] },
    { name: 'missing kind', payload: [{ id: 'a1', fileName: 'backend.log', sizeBytes: 1 }] },
    { name: 'unknown kind', payload: [{ id: 'a1', kind: 'trace', fileName: 'backend.log', sizeBytes: 1 }] },
    { name: 'primitive row', payload: ['backend.log'] },
    {
      name: 'duplicate ids',
      payload: [
        { id: 'a1', kind: 'log', fileName: 'one.log', sizeBytes: 1 },
        { id: 'a1', kind: 'log', fileName: 'two.log', sizeBytes: 2 }
      ]
    },
    {
      name: 'missing sizeBytes',
      payload: [{ id: 'a1', kind: 'log', fileName: 'backend.log' }]
    }
  ];

  for (const { name, payload } of invalidPayloads) {
    it(`flags ${name} instead of showing an empty list`, async () => {
      const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
      const { services, calls } = fakeServices({
        '/api/diagnostics/artifacts': () => ok(payload)
      });

      const mounted = await renderRecovery(services);
      await flush(0);

      expect(calls).toHaveLength(1);
      expectInvalidPayload(mounted.container);
      expect(keyWarnings(spy)).toEqual([]);
      mounted.unmount();
    });
  }

  it('flags the whole payload when one row is invalid and renders no partial rows', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([
        restArtifact({ id: 'a1', kind: 'log', fileName: 'backend.log', sizeBytes: 2048 }),
        { id: 'a2', kind: 'log', fileName: 'broken.log' }
      ])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expectInvalidPayload(mounted.container);
    expect(byTestId(mounted.container, 'recovery-artifacts')!.textContent).not.toContain('backend.log');
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('still shows a genuine empty list for a valid empty array', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { services, calls } = fakeServices({
      '/api/diagnostics/artifacts': () => ok([])
    });

    const mounted = await renderRecovery(services);
    await flush(0);

    expect(calls).toHaveLength(1);
    expectGenuineEmpty(mounted.container);
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });

  it('still maps a valid list after a malformed payload is replaced', async () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    let payload: unknown = { unexpected: true };
    const { services } = fakeServices({
      '/api/diagnostics/artifacts': () => ok(payload)
    });

    const mounted = await renderRecovery(services);
    await flush(0);
    expectInvalidPayload(mounted.container);

    payload = [restArtifact({ id: 'a1', kind: 'log', fileName: 'backend.log', sizeBytes: 2048 })];
    click(byTestId(mounted.container, 'recovery-retry')!);
    await flush(0);

    expect(loadNotice(mounted.container)).toBeNull();
    expect(tableRows(mounted.container)).toHaveLength(1);
    expect(tableRows(mounted.container)[0].textContent).toContain('backend.log');
    expect(keyWarnings(spy)).toEqual([]);
    mounted.unmount();
  });
});
