// @vitest-environment jsdom
/**
 * SpecialistContentHub component proofs (WP-12-08, UI-16):
 *  - all nine content surfaces mount through the hub and render real route
 *    data in virtualized grids;
 *  - the shared segment picker derives options from the URL tree and scopes
 *    URL-bound rows;
 *  - suppression create/unsuppress round-trips through the locked routes;
 *  - scores recompute re-reads the route;
 *  - no-audit state.
 */

import { afterEach, describe, expect, it } from 'vitest';
import { SpecialistContentHub } from '../../../src/frontend/src/surfaces/specialist/content';
import { byTestId, changeValue, click, fakeApiClient, flush, installGridStubs, primeGrid, render } from './helpers';
import { specialistRoutes } from './helpers';

const AUDIT_ID = '2';
const PROJECT_ID = '1';

afterEach(() => {
  document.body.innerHTML = '';
});

async function mountHub(props: Record<string, unknown> = {}) {
  installGridStubs();
  const { api, calls } = fakeApiClient(specialistRoutes());
  const view = await render(
    <SpecialistContentHub api={api} auditId={AUDIT_ID} projectId={PROJECT_ID} {...props} />
  );
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls };
}

async function switchSurface(view: { container: HTMLElement }, id: string) {
  click(byTestId(view.container, `content-tab-${id}`)!);
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
}

describe('SpecialistContentHub — nine surfaces', () => {
  it('mounts the n-gram surface by default with zone chips and a virtualized grid', async () => {
    const { view } = await mountHub();
    expect(byTestId(view.container, 'content-view-ngrams')).not.toBeNull();
    expect(byTestId(view.container, 'content-surface-ngrams')).not.toBeNull();
    expect(byTestId(view.container, 'content-ngrams-summary')?.textContent).toContain('body');
    expect(byTestId(view.container, 'content-ngrams-cannibalization')?.textContent).toContain('running shoes');
    expect(byTestId(view.container, 'content-ngrams-gaps')?.textContent).toContain('waterproof jackets');
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/4 rows/);
    view.unmount();
  });

  it('renders semantic linking with band chips', async () => {
    const { view } = await mountHub();
    await switchSurface(view, 'semantic');
    expect(byTestId(view.container, 'content-semantic-summary')?.textContent).toContain('high');
    expect(byTestId(view.container, 'content-semantic-clusters')?.textContent).toContain('Pages');
    view.unmount();
  });

  it('renders structured-data errors by template and scopes them by segment', async () => {
    const { view } = await mountHub();
    await switchSurface(view, 'structured-data');
    expect(byTestId(view.container, 'content-structured-summary')?.textContent).toContain('/pages/:page');
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/2 rows/);

    const picker = byTestId(view.container, 'content-segment-picker') as HTMLSelectElement;
    changeValue(picker, 'blog');
    await flush(100);
    await primeGrid(view.container);
    await flush(50);
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/0 rows/);
    view.unmount();
  });

  it('renders technology detections with category chips', async () => {
    const { view } = await mountHub();
    await switchSurface(view, 'technology');
    expect(byTestId(view.container, 'content-technology-summary')?.textContent).toContain('Build tools');
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/3 rows/);
    view.unmount();
  });

  it('renders scores and re-reads the route on recompute', async () => {
    const { view, calls } = await mountHub();
    await switchSurface(view, 'scores');
    expect(byTestId(view.container, 'content-score-overall')?.textContent).toContain('78.4');
    expect(byTestId(view.container, 'content-score-content')?.textContent).toContain('82.5');
    const before = calls.filter((call) => call.url.includes('/scores')).length;
    click(byTestId(view.container, 'content-scores-recompute')!);
    await flush(100);
    expect(calls.filter((call) => call.url.includes('/scores')).length).toBe(before + 1);
    view.unmount();
  });

  it('creates and removes suppressions through the locked routes', async () => {
    const { view, calls } = await mountHub();
    await switchSurface(view, 'suppressed');

    const ruleInput = byTestId(view.container, 'content-suppress-rule') as HTMLInputElement;
    changeValue(ruleInput, 'seo.meta-description');
    const patternInput = byTestId(view.container, 'content-suppress-url') as HTMLInputElement;
    changeValue(patternInput, '/pages/*');
    click(byTestId(view.container, 'content-suppress-create')!);
    await flush(100);

    const posted = calls.find((call) => call.method === 'POST' && call.url.includes('/suppressions'));
    expect(posted).toBeDefined();
    expect(JSON.parse(posted!.body ?? '{}')).toEqual({
      ruleKey: 'seo.meta-description',
      scope: { urlPattern: '/pages/*' }
    });
    expect(byTestId(view.container, 'content-suppress-list')?.textContent).toContain('seo.meta-description');

    click(byTestId(view.container, 'content-unsuppress-seo.meta-description')!);
    await flush(100);
    expect(calls.some((call) => call.method === 'DELETE' && call.url.includes('/suppressions/seo.meta-description'))).toBe(true);
    expect(byTestId(view.container, 'content-suppress-empty')).not.toBeNull();
    view.unmount();
  });

  it('renders link equity with weighted totals', async () => {
    const { view } = await mountHub();
    await switchSurface(view, 'equity');
    expect(byTestId(view.container, 'content-equity-summary')?.textContent).toContain('zone-weighted');
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/2 rows/);
    view.unmount();
  });

  it('renders the redirect matrix with all five tiers', async () => {
    const { view } = await mountHub();
    await switchSurface(view, 'matrix');
    const summary = byTestId(view.container, 'content-matrix-summary')?.textContent ?? '';
    expect(summary).toContain('Pass');
    expect(summary).toContain('Target mismatch');
    expect(summary).toContain('Unverifiable');
    expect(byTestId(view.container, 'content-matrix-tiers')?.textContent).toContain('Canonical mismatch');
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/6 rows/);
    view.unmount();
  });

  it('renders WAF detections with the live block rate', async () => {
    const { view } = await mountHub();
    await switchSurface(view, 'waf');
    expect(byTestId(view.container, 'content-waf-summary')?.textContent).toContain('12.5%');
    expect(byTestId(view.container, 'cf-grid-total')?.textContent).toMatch(/2 rows/);
    view.unmount();
  });

  it('shows the no-audit prompt without an audit', async () => {
    installGridStubs();
    const { api } = fakeApiClient(specialistRoutes());
    const view = await render(<SpecialistContentHub api={api} auditId={null} />);
    await flush();
    expect(byTestId(view.container, 'content-no-audit')).not.toBeNull();
    view.unmount();
  });
});
