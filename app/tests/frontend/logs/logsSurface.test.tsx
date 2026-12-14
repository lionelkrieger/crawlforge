// @vitest-environment jsdom
/**
 * LogsSurface component proofs (WP-12-11, UI-17; FS-CRAWL-002 §11.9):
 *  - import manager lists imports with state/counters and posts a local file
 *    path through the locked `logs.import` route;
 *  - the three correlation tabs re-query the read model with the right view
 *    and render rows through the virtualized grid;
 *  - DNS verification is gated on explicit per-import consent (E8) and the
 *    consent dialog states exactly what will be queried;
 *  - purge deletes the import and reloads the list;
 *  - offline state without a backend client.
 * All data flows through the typed loopback client over real wire JSON.
 */

import { afterEach, describe, expect, it } from 'vitest';
import { act, type ReactNode } from 'react';
import { MantineProvider } from '@mantine/core';
import type { LogCorrelationRow, LogImport } from '../../../src/frontend/src/contracts/api/logs';
import { crawlForgeTheme } from '../../../src/frontend/src/theme/theme';
import {
  byTestId,
  changeValue,
  click,
  createMockChartFactory,
  fakeApiClient,
  flush,
  render
} from '../charts/helpers';
import { installGridStubs, primeGrid } from '../grid/helpers';

import { LogsSurface } from '../../../src/frontend/src/surfaces/logs';

const PROJECT_ID = '1';
const AUDIT_ID = '2';

afterEach(() => {
  document.body.innerHTML = '';
});

const importFixture: LogImport = {
  id: '7',
  projectId: PROJECT_ID,
  fileName: 'access.log',
  format: 'combined',
  state: 'completed',
  startedAt: '2026-11-14T10:00:00Z',
  completedAt: '2026-11-14T10:01:00Z',
  counters: { linesParsed: 6, linesAccepted: 5, linesRejected: 1 },
  correlation: null,
  dnsVerificationConsented: false
};

function correlationRow(index: number): LogCorrelationRow {
  return {
    url: `https://example.com/orphan-${index}`,
    canonicalUrl: `https://example.com/orphan-${index}`,
    urlId: null,
    hits: index + 1,
    botHits: index + 1,
    lastSeen: '2026-11-14T10:00:00Z'
  };
}

/** Route table for the five locked log routes. */
function logRoutes(options: { imports?: readonly LogImport[]; correlation?: readonly LogCorrelationRow[] } = {}) {
  const imports = options.imports ?? [importFixture];
  const correlation = options.correlation ?? [correlationRow(0), correlationRow(1)];
  return {
    '/logs/import': (call: { method: string }) =>
      call.method === 'POST' ? { data: { importId: '99', state: 'queued' } } : { data: [] },
    '/logs/correlation': (call: { url: string }) => {
      const view = new URL(call.url, 'http://127.0.0.1').searchParams.get('view') ?? 'orphans';
      return {
        data: {
          summary: { orphanCount: 4, budgetWasteCount: 11, uncrawledIndexableCount: 6 },
          rows: correlation.map((row) => ({ ...row, url: `${row.url}?view=${view}` }))
        },
        pagination: { offset: 0, limit: 200, total: correlation.length }
      };
    },
    '/verify-dns': () => ({ data: { importId: '7', started: true, message: 'Verified 3 bot IP sample(s).' } }),
    '/logs/7': (call: { method: string }) =>
      call.method === 'DELETE' ? { data: { id: '7', deleted: true } } : { data: null },
    '/logs': () => ({ data: imports, pagination: { offset: 0, limit: 200, total: imports.length } })
  };
}

/** Renders a logs surface inside the dark-first Mantine provider. */
function renderLogs(ui: ReactNode) {
  return render(
    <MantineProvider theme={crawlForgeTheme} forceColorScheme="dark">
      {ui}
    </MantineProvider>
  );
}

async function mountLogs(options: Parameters<typeof logRoutes>[0] = {}, props: Record<string, unknown> = {}) {
  installGridStubs();
  const charts = createMockChartFactory();
  const { api, calls } = fakeApiClient(logRoutes(options));
  const view = await renderLogs(
    <LogsSurface api={api} projectId={PROJECT_ID} auditId={AUDIT_ID} chartFactory={charts.factory} {...props} />
  );
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls, charts };
}

describe('LogsSurface — import manager (UI-17)', () => {
  it('lists imports with state and counters', async () => {
    const { view } = await mountLogs();

    expect(byTestId(view.container, 'logs-imports-count')?.textContent).toContain('1 import');
    expect(byTestId(view.container, 'logs-import-state-7')?.textContent).toContain('completed');
    expect(byTestId(view.container, 'logs-import-row-7')?.textContent).toContain('access.log');
    expect(byTestId(view.container, 'logs-import-row-7')?.textContent).toContain('5 accepted');
    expect(byTestId(view.container, 'logs-import-dns-7')?.textContent).toContain('off');
    view.unmount();
  });

  it('posts the local file path through logs.import and refreshes the list', async () => {
    const { view, calls } = await mountLogs();
    const input = byTestId(view.container, 'logs-file-path') as HTMLInputElement;
    changeValue(input, 'C:\\logs\\access.log');

    click(byTestId(view.container, 'logs-import')!);
    await flush(100);

    const posted = calls.find((call) => call.url.includes('/logs/import') && call.method === 'POST');
    expect(posted).toBeDefined();
    expect(JSON.parse(posted!.body ?? '{}')).toEqual({ filePath: 'C:\\logs\\access.log' });
    expect(byTestId(view.container, 'logs-notice')?.textContent).toContain('99');
    // The import list route was fetched again after the import.
    expect(calls.filter((call) => call.url.includes('/projects/1/logs') && call.method === 'GET').length).toBeGreaterThanOrEqual(2);
    view.unmount();
  });

  it('refuses to import without a local file path', async () => {
    const { view } = await mountLogs();
    click(byTestId(view.container, 'logs-import')!);
    await flush(50);
    expect(byTestId(view.container, 'logs-action-error')?.textContent).toContain('local log file');
    view.unmount();
  });
});

describe('LogsSurface — correlation tabs (§11.5)', () => {
  it('queries the selected view and renders its rows', async () => {
    const { view, calls } = await mountLogs();

    const orphanCall = calls.find((call) => call.url.includes('/logs/correlation'));
    expect(orphanCall?.url).toContain('view=orphans');
    expect(byTestId(view.container, 'logs-summary-orphans')?.textContent).toContain('Orphans: 4');

    click(byTestId(view.container, 'logs-tab-budget-waste')!);
    await flush(150);
    await primeGrid(view.container);
    await flush(50);

    const wasteCalls = calls.filter((call) => call.url.includes('/logs/correlation') && call.url.includes('view=budget-waste'));
    expect(wasteCalls.length).toBeGreaterThanOrEqual(1);
    expect(byTestId(view.container, 'cf-grid-total')).not.toBeNull();
    view.unmount();
  });
});

describe('LogsSurface — consented DNS verification (E8)', () => {
  it('requires explicit consent before sending any DNS query', async () => {
    const { view, calls } = await mountLogs();

    click(byTestId(view.container, 'logs-verify-dns-7')!);
    await flush(50);

    const modal = document.querySelector('[data-testid="logs-dns-modal"]');
    expect(modal).not.toBeNull();
    expect(modal!.textContent).toContain('reverse-resolved');

    const submit = document.querySelector('[data-testid="logs-dns-submit"]') as HTMLButtonElement;
    expect(submit.disabled).toBe(true);
    expect(calls.some((call) => call.url.includes('/verify-dns'))).toBe(false);

    const consent = document.querySelector('[data-testid="logs-dns-consent"]') as HTMLInputElement;
    act(() => consent.click());
    await flush(50);
    expect(consent.checked).toBe(true);
    const enabledSubmit = document.querySelector('[data-testid="logs-dns-submit"]') as HTMLButtonElement;
    expect(enabledSubmit.disabled).toBe(false);
    click(enabledSubmit);
    await flush(100);

    const verify = calls.find((call) => call.url.includes('/verify-dns'));
    expect(verify).toBeDefined();
    expect(JSON.parse(verify!.body ?? '{}')).toEqual({ consent: true });
    expect(document.querySelector('[data-testid="logs-dns-result"]')?.textContent).toContain('Verified 3 bot IP sample(s).');
    view.unmount();
  });
});

describe('LogsSurface — purge', () => {
  it('deletes the import after confirmation and reloads the list', async () => {
    const { view, calls } = await mountLogs();

    click(byTestId(view.container, 'logs-purge-7')!);
    await flush(50);
    click(document.querySelector('[data-testid="logs-purge-confirm"]')!);
    await flush(100);

    const deletion = calls.find((call) => call.url.includes('/logs/7') && call.method === 'DELETE');
    expect(deletion).toBeDefined();
    expect(calls.filter((call) => call.url.includes('/projects/1/logs') && call.method === 'GET').length).toBeGreaterThanOrEqual(2);
    view.unmount();
  });
});

describe('LogsSurface — offline state', () => {
  it('shows the offline diagnostic without a backend client', async () => {
    const view = await renderLogs(<LogsSurface api={null} projectId={PROJECT_ID} auditId={AUDIT_ID} />);
    await flush();
    expect(byTestId(view.container, 'logs-offline')).not.toBeNull();
    view.unmount();
  });
});
