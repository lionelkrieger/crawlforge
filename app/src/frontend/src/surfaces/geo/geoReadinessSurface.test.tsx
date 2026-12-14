// @vitest-environment jsdom
/**
 * GeoReadinessSurface component proofs (WP-12-11, UI-16 AI search readiness;
 * FS-CRAWL-002 §13.2/§13.6):
 *  - llms.txt per-host cards with valid / invalid / missing status and issues;
 *  - governance matrix rows with conflict badges and first-class unreachable
 *    evidence (status + observed time);
 *  - envelope pagination is drained for both read routes;
 *  - offline / empty / envelope-error states.
 * All data flows through the typed loopback client over the real wire JSON;
 * charts mount through an injected mock renderer (jsdom never touches canvas).
 */

import { afterEach, describe, expect, it } from 'vitest';
import type { ReactNode } from 'react';
import { MantineProvider } from '@mantine/core';
import type { BotGovernanceRow, LlmsTxtValidation } from '../../contracts/api/geo';
import { crawlForgeTheme } from '../../theme/theme';
import {
  byTestId,
  changeValue,
  createMockChartFactory,
  fakeApiClient,
  flush,
  governanceFixture,
  llmsFixture,
  render
} from '../../../../../tests/frontend/charts/helpers';
import { installGridStubs, primeGrid } from '../../../../../tests/frontend/grid/helpers';

import { GeoReadinessSurface } from './GeoReadinessSurface';

const AUDIT_ID = 'audit-geo-1';

afterEach(() => {
  document.body.innerHTML = '';
});

/** Extra governance rows: one unreachable host, one conflicting verdict. */
const extraGovernance: readonly BotGovernanceRow[] = [
  {
    botName: 'gptbot',
    host: 'down.example.com',
    allowed: false,
    robotsTxtAllowed: null,
    llmsTxtAllowed: null,
    notes: 'robots.txt could not be fetched',
    verdict: 'unreachable',
    statusCode: 503,
    error: null,
    observedAt: '2026-11-14T11:00:00Z'
  },
  {
    botName: 'claudebot',
    host: 'shop.example.com',
    allowed: true,
    robotsTxtAllowed: true,
    llmsTxtAllowed: false,
    notes: null
  }
];

/** Paged GEO route table honouring offset/limit through the envelope. */
function geoRoutes(options: {
  llms?: readonly LlmsTxtValidation[];
  governance?: readonly BotGovernanceRow[];
  llmsError?: string;
  governanceError?: string;
} = {}) {
  const llms = options.llms ?? llmsFixture;
  const governance = options.governance ?? [...governanceFixture, ...extraGovernance];
  const page = <T,>(rows: readonly T[], call: { url: string }) => {
    const query = new URL(call.url, 'http://127.0.0.1').searchParams;
    const offset = Number(query.get('offset') ?? '0');
    const limit = Number(query.get('limit') ?? '200');
    return { data: rows.slice(offset, offset + limit), pagination: { offset, limit, total: rows.length } };
  };
  return {
    '/geo/llms-txt': (call: { url: string }) =>
      options.llmsError
        ? { data: null, error: { code: 'internal', message: options.llmsError } }
        : page(llms, call),
    '/geo/governance': (call: { url: string }) =>
      options.governanceError
        ? { data: null, error: { code: 'internal', message: options.governanceError } }
        : page(governance, call)
  };
}

/** Renders a GEO surface inside the dark-first Mantine provider. */
function renderGeo(ui: ReactNode) {
  return render(
    <MantineProvider theme={crawlForgeTheme} forceColorScheme="dark">
      {ui}
    </MantineProvider>
  );
}

async function mountGeo(options: Parameters<typeof geoRoutes>[0] = {}) {
  installGridStubs();
  const charts = createMockChartFactory();
  const { api, calls } = fakeApiClient(geoRoutes(options));
  const view = await renderGeo(
    <GeoReadinessSurface api={api} auditId={AUDIT_ID} chartFactory={charts.factory} />
  );
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls, charts };
}

describe('GeoReadinessSurface — llms.txt and governance data (§13.2)', () => {
  it('renders per-host llms.txt cards with status and issue drill-down', async () => {
    const { view } = await mountGeo();

    expect(byTestId(view.container, 'geo-host-example.com')?.getAttribute('data-status')).toBe('valid');
    expect(byTestId(view.container, 'geo-host-shop.example.com')?.getAttribute('data-status')).toBe('invalid');
    expect(byTestId(view.container, 'geo-host-blog.example.com')?.getAttribute('data-status')).toBe('missing');

    expect(byTestId(view.container, 'geo-host-issues-shop.example.com')?.textContent).toContain('missing-title');
    expect(byTestId(view.container, 'geo-valid')?.textContent).toContain('1 valid');
    expect(byTestId(view.container, 'geo-invalid')?.textContent).toContain('1 invalid');
    expect(byTestId(view.container, 'geo-missing')?.textContent).toContain('1 missing');
    view.unmount();
  });

  it('flags conflicting sources and renders unreachable evidence with status and time', async () => {
    const { view } = await mountGeo();

    expect(byTestId(view.container, 'geo-conflicts')?.textContent).toContain('1 conflict');
    const conflict = view.container.querySelector('[data-testid^="geo-conflict-"]');
    expect(conflict).not.toBeNull();

    expect(byTestId(view.container, 'geo-unreachable-count')?.textContent).toContain('1 unreachable');
    const unreachable = view.container.querySelector('[data-testid^="geo-unreachable-gptbot"]');
    expect(unreachable?.textContent).toContain('HTTP 503');
    expect(unreachable?.textContent).toContain('2026-11-14T11:00:00Z');
    view.unmount();
  });

  it('drains envelope pagination for both GEO read routes', async () => {
    const manyLlms = Array.from({ length: 250 }, (_, index): LlmsTxtValidation => ({
      host: `host-${index}.example.com`,
      url: `https://host-${index}.example.com/llms.txt`,
      present: true,
      valid: true,
      issues: [],
      checkedAt: '2026-11-14T10:00:00Z'
    }));
    const manyGovernance = Array.from({ length: 250 }, (_, index): BotGovernanceRow => ({
      botName: `agent-${index % 5}`,
      host: `host-${index}.example.com`,
      allowed: index % 2 === 0,
      robotsTxtAllowed: index % 2 === 0,
      llmsTxtAllowed: null,
      notes: null
    }));
    const { view, calls } = await mountGeo({ llms: manyLlms, governance: manyGovernance });

    const llmsCalls = calls.filter((call) => call.url.includes('/geo/llms-txt'));
    const governanceCalls = calls.filter((call) => call.url.includes('/geo/governance'));
    expect(llmsCalls.length).toBeGreaterThanOrEqual(2);
    expect(governanceCalls.length).toBeGreaterThanOrEqual(2);
    expect(byTestId(view.container, 'geo-hosts')?.textContent).toContain('250 hosts');
    view.unmount();
  });

  it('narrows the governance matrix through the filter field', async () => {
    const { view } = await mountGeo();
    const totalBefore = byTestId(view.container, 'cf-grid-total')?.textContent ?? '';
    expect(totalBefore).toMatch(/5 rows|5 row/);

    const filter = byTestId(view.container, 'geo-filter') as HTMLInputElement;
    changeValue(filter, 'down.example.com');
    await flush(100);
    await primeGrid(view.container);
    await flush(50);

    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/1 row/);
    view.unmount();
  });

  it('mounts charts through the injected renderer factory', async () => {
    const { view, charts } = await mountGeo();
    expect(charts.instances.length).toBeGreaterThanOrEqual(2);
    view.unmount();
    expect(charts.instances.every((instance) => instance.disposeCount === 1)).toBe(true);
  });
});

describe('GeoReadinessSurface — empty / offline / error states', () => {
  it('shows the offline state without a backend client', async () => {
    installGridStubs();
    const view = await renderGeo(<GeoReadinessSurface api={null} auditId={AUDIT_ID} />);
    await flush();
    expect(byTestId(view.container, 'geo-offline')).not.toBeNull();
    view.unmount();
  });

  it('shows the empty state for an audit with no GEO data', async () => {
    const { view } = await mountGeo({ llms: [], governance: [] });
    expect(byTestId(view.container, 'geo-empty')).not.toBeNull();
    view.unmount();
  });

  it('surfaces llms.txt envelope errors', async () => {
    const { view } = await mountGeo({ llmsError: 'geo read failed' });
    expect(byTestId(view.container, 'geo-error')?.textContent).toContain('geo read failed');
    view.unmount();
  });
});
