// @vitest-environment jsdom
/**
 * Shared helpers + REAL producer fixtures for the site-type / click-discovery /
 * consent suites (WP-11-04). Fixture shapes are copied from the locked Api wire
 * contracts (ProjectWireContracts.cs AuditConfigurationWire / ConsentSettingsWire
 * / ClickDiscoverySettingsWire / ConsentStatesWire) and the navigation-inventory
 * producer reason strings (ClickDiscoveryEngine.Reason* + PostbackNavigationDetector
 * "postback") — real-producer → real-consumer, not invented shapes.
 */

import type { ReactNode } from 'react';
import { MantineProvider } from '@mantine/core';
import { crawlForgeTheme } from '../../../src/frontend/src/theme/theme';
import type { NavigationInventoryRow, Finding } from '../../../src/frontend/src/contracts/api/audits';
import {
  render,
  byTestId,
  flush,
  click,
  fire,
  ok,
  err,
  fakeFetch,
  fakeApiClient,
  installDomStubs,
  type FetchCall,
  type Mounted
} from '../shell/helpers';

export { render, byTestId, flush, click, fire, ok, err, fakeFetch, fakeApiClient, installDomStubs, type FetchCall, type Mounted };

/** All matches for a test id. */
export function byTestIdAll(container: HTMLElement, id: string): HTMLElement[] {
  return Array.from(container.querySelectorAll<HTMLElement>(`[data-testid="${id}"]`));
}

/** Trimmed text content of a node (or ''). */
export function textOf(element: Element | null): string {
  return (element?.textContent ?? '').trim();
}

/** Polls under act until the predicate holds (bounded; throws on timeout). */
export async function waitFor(predicate: () => boolean, timeoutMs = 2000): Promise<void> {
  const started = Date.now();
  while (!predicate()) {
    if (Date.now() - started > timeoutMs) throw new Error('waitFor timed out');
    await flush(10);
  }
}

/** Renders a surface inside the dark-first Mantine provider (no shell). */
export function renderSurface(ui: ReactNode): Promise<Mounted> {
  return render(
    <MantineProvider theme={crawlForgeTheme} forceColorScheme="dark">
      {ui}
    </MantineProvider>
  );
}

/** The acceptance fixture site origin (app/tests/fixture-site). */
export const FIXTURE_BASE = 'http://127.0.0.1:47311';

// ── Real producer JSON: configuration carriers (Api wire, camelCase) ─────────

/**
 * GET /api/configurations/{id} `data` carrying the WP-11-A1/A2 additive members
 * exactly as the Api serializes them (System.Text.Json camelCase; nulls kept).
 */
export const PRODUCER_SITE_TYPE_CONFIG_JSON = `{
  "id": "7",
  "projectId": "3",
  "name": "SPA + consent crawl",
  "description": null,
  "createdAt": "2026-11-30T09:00:00Z",
  "updatedAt": "2026-12-01T10:30:00Z",
  "startUrls": ["http://127.0.0.1:47311/spa/"],
  "limits": { "maxUrls": null, "maxDepth": null, "maxDurationSeconds": null, "maxResponseBytes": null },
  "aimd": null,
  "rendering": { "enabled": true, "deviceProfile": null, "infiniteScroll": false, "captureConsole": false },
  "respectRobotsTxt": true,
  "virtualRobotsTxt": null,
  "captureMode": "js",
  "hashRouteMode": true,
  "clickDiscovery": { "enabled": true, "perPageClickBudget": 8, "safetyExclusions": ["place bet", "confirm order"] },
  "consent": {
    "consentModeV2Enabled": true,
    "beaconDetectionEnabled": true,
    "beaconPatterns": [{ "name": "Fixture beacon", "pattern": "/collect", "target": "network" }],
    "consentStates": {
      "states": ["none", "accepted", "rejected"],
      "platformSelectors": [{ "platform": "Cookiebot", "acceptSelector": "#accept", "rejectSelector": "#reject" }],
      "sampleSize": 25,
      "sampleEveryUrl": false
    }
  },
  "contentScope": null,
  "rewrite": null,
  "zoneWeights": null
}`;

/** A baseline configuration JSON with NO site-type members (absent = preserve/off). */
export const PRODUCER_BASELINE_CONFIG_JSON = `{
  "id": "8",
  "projectId": "3",
  "name": "Baseline crawl",
  "description": null,
  "createdAt": "2026-11-30T09:00:00Z",
  "updatedAt": "2026-12-01T10:30:00Z",
  "startUrls": ["http://127.0.0.1:47311/"],
  "limits": { "maxUrls": null, "maxDepth": null, "maxDurationSeconds": null, "maxResponseBytes": null },
  "aimd": null,
  "rendering": { "enabled": false, "deviceProfile": null, "infiniteScroll": false, "captureConsole": false },
  "respectRobotsTxt": true,
  "virtualRobotsTxt": null,
  "consent": null,
  "contentScope": null,
  "rewrite": null,
  "zoneWeights": null
}`;

// ── Real producer rows: navigation inventory (NavigationInventoryRow) ────────

/**
 * The stored NavigationInventory artifact rows as the read route returns them —
 * reason strings mirror ClickDiscoveryEngine.Reason* constants and the postback
 * detector's "postback" reason verbatim (the producer is the read authority).
 */
export function producerInventoryRows(): NavigationInventoryRow[] {
  return [
    { control: 'Place bet', reason: 'destructive-action pattern: never triggered', page: `${FIXTURE_BASE}/spa/promotions` },
    { control: 'Deposit', reason: 'destructive-action pattern: never triggered', page: `${FIXTURE_BASE}/spa/promotions` },
    { control: "__doPostBack('ctl00$MainContent','Next')", reason: 'postback', page: `${FIXTURE_BASE}/postback.aspx` },
    { control: 'Results tab', reason: 'click-only route (discovered by click)', page: `${FIXTURE_BASE}/spa/` },
    { control: 'Promotions tab', reason: 'click-only route (click discovery disabled)', page: `${FIXTURE_BASE}/spa/` },
    { control: 'Load more', reason: 'per-page click budget exceeded', page: `${FIXTURE_BASE}/spa/` },
    { control: 'Toggle view', reason: 'state change without URL change', page: `${FIXTURE_BASE}/spa/` }
  ];
}

/** Real site-type / consent findings (FindingWire JSON; locked rule keys). */
export function producerSiteTypeFindings(): Finding[] {
  return [
    {
      id: 'f-hash', ruleKey: 'spa.hash-route', severity: 'warning', category: 'indexability', urlId: 'url-spa',
      message: 'Hash routes are not indexable; enable hash-route mode to capture #/ views.',
      evidence: { details: { fragment: '#/promotions', modeEnabled: false } }
    },
    {
      id: 'f-postback', ruleKey: 'navigation.postback', severity: 'warning', category: 'linking', urlId: 'url-postback',
      message: 'Uncrawlable postback navigation: 1 postback control(s).',
      evidence: { details: { controlCount: 1, urlPattern: '/postback.aspx' } }
    },
    {
      id: 'f-sw', ruleKey: 'render.service-worker-registered', severity: 'info', category: 'rendering', urlId: 'url-spa',
      message: 'A service worker is registered; it was bypassed for rendering.',
      evidence: { selector: 'navigator.serviceWorker', details: { scope: '/' } }
    },
    {
      id: 'f-consent', ruleKey: 'analytics.consent-mode-missing', severity: 'warning', category: 'analytics', urlId: 'url-home',
      message: 'Consent Mode v2 default signal is missing before tags fire.',
      evidence: { snippet: "gtag('config','G-XXXX')", details: { beforeConsent: true } }
    },
    {
      id: 'f-other', ruleKey: 'title.missing', severity: 'warning', category: 'content', urlId: 'url-home',
      message: 'Title is missing.', evidence: null
    }
  ];
}

/** Fake routes serving the navigation-inventory read route (paged). */
export function inventoryRouteFakes(rows: readonly NavigationInventoryRow[] = producerInventoryRows()) {
  return {
    '/navigation-inventory': (call: FetchCall) => {
      const url = new URL(call.url);
      const offset = Number.parseInt(url.searchParams.get('offset') ?? '0', 10) || 0;
      const limit = Number.parseInt(url.searchParams.get('limit') ?? '50', 10) || 50;
      return ok(rows.slice(offset, offset + limit), { offset, limit, total: rows.length });
    }
  } as Record<string, (call: FetchCall) => unknown>;
}