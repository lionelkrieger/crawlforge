// @vitest-environment jsdom
import { expect, it } from 'vitest';
import { AnalyticsTaggingSurface } from '../../../src/frontend/src/surfaces/martech/AnalyticsTaggingSurface';
import { act } from 'react';
import { click, fakeServices, fire, flush, ok, render, type } from '../shell/helpers';

it('shows observed tags, consent counts, and finding evidence for the selected audit', async () => {
  const { services, calls } = fakeServices({
    '/api/audits/7/urls': () => ok([{ id: '8', canonicalUrl: 'http://127.0.0.1/pages/consent.html' }]),
    '/api/audits/7/analytics/coverage': () => ok(
      [{ containerId: 'GTM-TEST', containerName: null, indexablePages: 2, pagesWithContainer: 1, coverage: 0.5 }],
      { offset: 0, limit: 200, total: 1 }),
    '/api/audits/7/analytics': call => ok({
      dataLayer: new URL(call.url).searchParams.get('urlId') === '8' ? {
        urlId: '8', url: 'http://127.0.0.1/pages/consent.html', source: 'rendered', truncated: true,
        events: [{ sequence: 0, event: 'page_view', excerpt: '{event: "page_view"}', wellFormed: true }]
      } : undefined,
      tags: [{ name: 'Observed beacon', containerId: 'GTM-TEST', kind: 'network', urlId: null, occurrences: 2 }],
      consent: { consentModeV2Present: true, beaconPresent: true, pagesWithConsent: 1, pagesWithoutConsent: 2 },
      findings: [{ id: '4', ruleKey: 'analytics.consent-mode-missing', severity: 'warning', category: 'analytics',
        urlId: '8', message: 'Analytics tags fired without any default consent declaration.', evidence: { details: {
          facet: 'without-default', 'hit[0].url': 'http://127.0.0.1/collect?ev=page_view&consent=none',
          'hit[0].capturedAt': '2026-12-22T00:00:00Z'
        } } }]
    })
  });
  const { container, unmount } = await render(<AnalyticsTaggingSurface api={services.api!} auditId="7" />);
  const button = (name: string) => [...container.querySelectorAll('button')].find(element => element.textContent === name)!;
  try {
    expect(container.textContent).toContain('Observed beacon');
    type(container.querySelector<HTMLInputElement>('input[name=container]')!, 'GTM-TEST');
    fire(container.querySelector('form')!, 'submit');
    await flush();
    expect(new URL(calls.at(-1)!.url).searchParams.get('containerId')).toBe('GTM-TEST');
    click(button('Consent'));
    expect(container.textContent).toContain('Pages without consent2');
    click(button('Findings'));
    expect(container.textContent).toContain('Analytics tags fired without any default consent declaration.');
    expect(container.querySelector('table')?.textContent).toContain('/collect?ev=page_view&consent=none');
    click(button('Data layer'));
    await flush();
    const select = container.querySelector('select')!;
    act(() => {
      select.value = '8';
      select.dispatchEvent(new Event('change', { bubbles: true }));
    });
    await flush();
    expect(container.textContent).toContain('page_view');
    expect(container.textContent).toContain('event limit reached');
    click(button('Refresh analytics'));
    await flush();
    expect(calls.filter(call => new URL(call.url).searchParams.get('urlId') === '8')).toHaveLength(2);
  } finally {
    unmount();
  }
});
