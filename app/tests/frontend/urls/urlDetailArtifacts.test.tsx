// @vitest-environment jsdom
/**
 * A2b (WP-10-04 finish) URL-detail rendered-artifact wiring proof. The panel
 * binds the rendered-tab artifact loader to the REAL additive route
 * audits.getUrlArtifacts (WP-10-A2/D-023): mounting the panel over a fake wire
 * that serves the artifact response must (1) record a call to the artifacts
 * route, (2) bind the console / waterfall / DOM / screenshot viewers from that
 * response, and (3) display the browser identity carried by the URL detail wire
 * (§5.6.3). All data flows through the typed loopback client over real wire JSON.
 */

import { afterEach, describe, expect, it } from 'vitest';
import { UrlDetailPanel } from '../../../src/frontend/src/surfaces/explorers/urls/UrlDetailPanel';
import type { UrlDetailWireView } from '../../../src/frontend/src/surfaces/explorers/urls/types';
import type { UrlArtifactsResponse } from '../../../src/frontend/src/contracts/api/audits';
import { createLoopbackApiClient } from '../../../src/frontend/src/store/apiClient';
import { renderTool, fakeServices } from '../tools/helpers';
import { ok, fakeFetch, flush, byTestId, installDomStubs } from '../shell/helpers';
import { textOf } from './helpers';
import { lateMetaDetail, lateMetaArtifacts } from '../rendered/helpers';

afterEach(() => {
  document.body.replaceChildren();
});

const BROWSER = { product: 'Chrome', version: '141.0.7390.54' };

/** Mounts the panel over a fake wire serving detail + artifacts. */
async function mountPanel() {
  installDomStubs();
  const detail: UrlDetailWireView = { ...lateMetaDetail(), renderBrowser: BROWSER };
  const artifacts: UrlArtifactsResponse = {
    ...lateMetaArtifacts(),
    captureSource: 'both',
    renderBrowser: BROWSER
  };
  // '/artifacts' MUST precede '/urls/' — fakeFetch matches the first fragment
  // contained in the URL, and the artifacts URL also contains '/urls/'.
  const { fetchLike, calls } = fakeFetch({
    '/artifacts': () => ok(artifacts),
    '/urls/': () => ok(detail)
  });
  const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:5000', fetch: fetchLike });
  const view = await renderTool(
    <UrlDetailPanel detail={detail} auditId="audit-1" api={api} />,
    fakeServices().services
  );
  await flush(25);
  return { view, calls };
}

describe('UrlDetailPanel — A2b rendered-artifact loader binding', () => {
  it('calls audits.getUrlArtifacts and binds the artifact viewers', async () => {
    const { view, calls } = await mountPanel();
    expect(calls.some((call) => call.url.includes('/artifacts'))).toBe(true);
    expect(textOf(byTestId(view.container, 'rendered-console-text-0'))).toBe('late-meta script ran');
    expect(byTestId(view.container, 'rendered-waterfall-row-0')).not.toBeNull();
    expect(textOf(byTestId(view.container, 'rendered-dom-pre'))).toContain('Rendered title after script');
    const img = byTestId(view.container, 'rendered-screenshot-img') as HTMLImageElement;
    expect(img.getAttribute('src')).toContain('data:image/png;base64,');
    view.unmount();
  });

  it('displays the browser identity from the URL detail wire', async () => {
    const { view } = await mountPanel();
    const browser = byTestId(view.container, 'url-detail-render-browser');
    expect(browser).not.toBeNull();
    expect(textOf(browser)).toContain('Chrome');
    expect(textOf(browser)).toContain('141.0.7390.54');
    view.unmount();
  });

  it('omits the browser identity line for a non-rendered URL', async () => {
    installDomStubs();
    const detail: UrlDetailWireView = { ...lateMetaDetail(), renderBrowser: null };
    const { fetchLike } = fakeFetch({ '/urls/': () => ok(detail) });
    const api = createLoopbackApiClient({ baseUrl: 'http://127.0.0.1:5000', fetch: fetchLike });
    const view = await renderTool(
      <UrlDetailPanel detail={detail} auditId="audit-1" api={api} />,
      fakeServices().services
    );
    await flush(25);
    expect(byTestId(view.container, 'url-detail-render-browser')).toBeNull();
    view.unmount();
  });
});