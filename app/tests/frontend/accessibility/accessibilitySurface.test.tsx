// @vitest-environment jsdom
/**
 * AccessibilitySurface component proofs (WP-12-02, UI-16; FS-CRAWL-001 §7.10 /
 * §8.2; FS-CRAWL-002 §7.1 virtualization):
 *  - ≤50 DOM rows at any dataset size (10,000-row fixture) with server-true
 *    totals and mid-dataset scroll;
 *  - the fixture missing-alt violation lists with its locator + remediation;
 *  - row activation drills into the URL detail view via onOpenUrl;
 *  - offline / empty / envelope-error states.
 * All data flows through the typed loopback client over real wire JSON.
 */

import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  domRowCount,
  mountAccessibility,
  seedViolations,
  missingAltFinding,
  genericLinkFinding,
  byTestId,
  click,
  flush,
  render,
  setScrollGeometry,
  installGridStubs
} from './helpers';

afterEach(() => {
  document.body.innerHTML = '';
});

describe('AccessibilitySurface — virtualization (FS-CRAWL-002 §7.1)', () => {
  it('keeps ≤50 DOM rows over a 10,000-row dataset with server-true totals', async () => {
    const { view } = await mountAccessibility({ findings: seedViolations(10000) });
    expect(byTestId(view.container, 'accessibility')).not.toBeNull();
    expect(domRowCount(view.container)).toBeGreaterThan(0);
    expect(domRowCount(view.container)).toBeLessThanOrEqual(50);
    expect(byTestId(view.container, 'cf-grid-total')!.textContent).toMatch(/10[,.]000 rows|10000 rows/);
    view.unmount();
  });

  it('keeps ≤50 DOM rows after scrolling into the middle of the dataset', async () => {
    const { view } = await mountAccessibility({ findings: seedViolations(10000) });
    const body = byTestId(view.container, 'cf-grid-body')!;
    setScrollGeometry(body, { scrollTop: 5000 * 36 });
    await flush(40);
    expect(domRowCount(view.container)).toBeLessThanOrEqual(50);
    expect(byTestId(view.container, 'cf-grid-row-5000')).not.toBeNull();
    expect(byTestId(view.container, 'cf-grid-row-0')).toBeNull();
    view.unmount();
  });
});

describe('AccessibilitySurface — violation rendering (§7.10)', () => {
  it('lists the missing-alt violation on /pages/images.html with locator and remediation', async () => {
    const { view } = await mountAccessibility({ findings: [missingAltFinding()] });

    const locator = byTestId(view.container, 'accessibility-locator-f-a11y-1');
    expect(locator).not.toBeNull();
    expect(locator!.textContent).toContain('img:nth-of-type(1)');

    const remediation = byTestId(view.container, 'accessibility-remediation-f-a11y-1');
    expect(remediation).not.toBeNull();
    expect(remediation!.textContent).toContain('alt attribute');

    // The URL column carries the fixture page.
    const urlCell = byTestId(view.container, 'accessibility-url-f-a11y-1');
    expect(urlCell!.textContent).toContain('/pages/images.html');

    // Summary + by-rule aggregation.
    expect(byTestId(view.container, 'accessibility-total')!.textContent).toContain('1 violation');
    expect(byTestId(view.container, 'accessibility-score-impact')!.textContent).toContain('score impact 10');
    expect(byTestId(view.container, 'accessibility-rule-accessibility.image-alt')).not.toBeNull();
    view.unmount();
  });

  it('aggregates by rule and separates machine-decidable from human assessment', async () => {
    const { view } = await mountAccessibility({
      findings: [missingAltFinding(), { ...missingAltFinding(), id: 'f-2' }, genericLinkFinding()]
    });
    expect(byTestId(view.container, 'accessibility-total')!.textContent).toContain('3 violations');
    expect(byTestId(view.container, 'accessibility-machine')!.textContent).toContain('2 machine-decidable');
    expect(byTestId(view.container, 'accessibility-human')!.textContent).toContain('1 need human assessment');
    expect(byTestId(view.container, 'accessibility-rule-accessibility.image-alt')!.getAttribute('data-count')).toBe('2');
    view.unmount();
  });

  it('drills into the URL detail view through onOpenUrl', async () => {
    const onOpenUrl = vi.fn();
    const { view } = await mountAccessibility({ findings: [missingAltFinding()] }, { onOpenUrl });
    const cell = view.container.querySelector('[data-cf-row="0"][data-cf-col="1"]');
    expect(cell).not.toBeNull();
    click(cell!);
    expect(onOpenUrl).toHaveBeenCalledWith('7');
    view.unmount();
  });
});

describe('AccessibilitySurface — empty / offline / error states', () => {
  it('shows the offline state without a backend client', async () => {
    const { AccessibilitySurface } = await import('../../../src/frontend/src/surfaces/specialist/accessibility');
    installGridStubs();
    const view = await render(<AccessibilitySurface api={null} auditId="audit-11" />);
    await flush();
    expect(byTestId(view.container, 'accessibility-offline')).not.toBeNull();
    view.unmount();
  });

  it('shows the clean empty state for a zero-row audit', async () => {
    const { view } = await mountAccessibility({ findings: [] });
    expect(byTestId(view.container, 'accessibility-empty')).not.toBeNull();
    view.unmount();
  });

  it('surfaces findings envelope errors', async () => {
    const { view } = await mountAccessibility({ findingsError: 'findings unavailable' });
    expect(byTestId(view.container, 'accessibility-error')!.textContent).toContain('findings unavailable');
    view.unmount();
  });
});
