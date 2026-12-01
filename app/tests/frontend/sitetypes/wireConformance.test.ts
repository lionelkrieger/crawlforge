// @vitest-environment jsdom
/**
 * Wire-conformance proofs for the WP-11-04 configuration carriers + navigation
 * inventory (frontend counterpart of SiteTypeConfigWireConformanceTests /
 * NavigationInventoryWireTests). Real-producer → real-consumer: the fixtures are
 * the ACTUAL Api REST JSON shapes (ProjectWireContracts.cs camelCase) fed through
 * the real form binding and back, and the stored NavigationInventory artifact
 * shape fed through the real read-route consumer.
 */

import { describe, expect, it } from 'vitest';
import type { NavigationInventoryRow } from '../../../src/frontend/src/contracts/api/audits';
import {
  configurationFromWire,
  configurationToCreateRequest,
  configurationToUpdateRequest,
  type ConfigurationWireDto
} from '../../../src/frontend/src/surfaces/project/configurationModel';
import { loadNavigationInventory, filterInventoryByPage } from '../../../src/frontend/src/surfaces/sitetypes/navigationInventory';
import {
  FIXTURE_BASE,
  PRODUCER_BASELINE_CONFIG_JSON,
  PRODUCER_SITE_TYPE_CONFIG_JSON,
  fakeApiClient,
  inventoryRouteFakes,
  producerInventoryRows
} from './helpers';

describe('configuration carriers ↔ REST DTO conformance (WP-11-A1/A2)', () => {
  it('binds the real producer JSON (hashRouteMode + clickDiscovery + consentStates) without loss', () => {
    const dto = JSON.parse(PRODUCER_SITE_TYPE_CONFIG_JSON) as ConfigurationWireDto;
    const form = configurationFromWire(dto);
    expect(form.hashRouteMode).toBe(true);
    expect(form.clickDiscovery).toEqual({ enabled: true, perPageClickBudget: 8, safetyExclusions: ['place bet', 'confirm order'] });
    expect(form.consentStates.states).toEqual(['none', 'accepted', 'rejected']);
    expect(form.consentStates.platformSelectors).toEqual([{ platform: 'Cookiebot', acceptSelector: '#accept', rejectSelector: '#reject' }]);
    expect(form.consentStates.sampleSize).toBe(25);
    expect(form.consentStates.sampleEveryUrl).toBe(false);
    // The detection bools + beaconPatterns ride the consent passthrough.
    expect(form.consent?.consentModeV2Enabled).toBe(true);
    expect(form.consent?.beaconPatterns).toEqual([{ name: 'Fixture beacon', pattern: '/collect', target: 'network' }]);
  });

  it('round-trips the carriers through the update payload', () => {
    const dto = JSON.parse(PRODUCER_SITE_TYPE_CONFIG_JSON) as ConfigurationWireDto;
    const payload = configurationToUpdateRequest(configurationFromWire(dto));
    const json = JSON.parse(JSON.stringify(payload)) as Record<string, unknown>;
    expect(json.hashRouteMode).toBe(true);
    expect(json.clickDiscovery).toEqual({ enabled: true, perPageClickBudget: 8, safetyExclusions: ['place bet', 'confirm order'] });
    const consent = json.consent as Record<string, unknown>;
    expect(consent.consentModeV2Enabled).toBe(true);
    expect(consent.beaconDetectionEnabled).toBe(true);
    expect(consent.consentStates).toEqual({
      states: ['none', 'accepted', 'rejected'],
      platformSelectors: [{ platform: 'Cookiebot', acceptSelector: '#accept', rejectSelector: '#reject' }],
      sampleSize: 25,
      sampleEveryUrl: false
    });
  });

  it('round-trips the carriers through the create payload', () => {
    const dto = JSON.parse(PRODUCER_SITE_TYPE_CONFIG_JSON) as ConfigurationWireDto;
    const payload = configurationToCreateRequest(configurationFromWire(dto));
    const json = JSON.parse(JSON.stringify(payload)) as Record<string, unknown>;
    expect(json.hashRouteMode).toBe(true);
    expect((json.clickDiscovery as Record<string, unknown>).enabled).toBe(true);
    expect((json.consent as Record<string, unknown>).consentStates).toBeDefined();
  });

  it('absent members normalize to baseline and emit null (PRESERVE stored, D-029)', () => {
    const dto = JSON.parse(PRODUCER_BASELINE_CONFIG_JSON) as ConfigurationWireDto;
    const form = configurationFromWire(dto);
    expect(form.hashRouteMode).toBe(false);
    expect(form.clickDiscovery).toEqual({ enabled: false, perPageClickBudget: null, safetyExclusions: [] });
    expect(form.consentStates.states).toEqual(['none']);
    const json = JSON.parse(JSON.stringify(configurationToUpdateRequest(form))) as Record<string, unknown>;
    expect(json.hashRouteMode).toBe(false);
    expect(json.clickDiscovery).toBeNull();
    // The consent wire field is optional (ConsentSettings | undefined): the
    // form-side null collapses to undefined and is OMITTED on serialize, so the
    // stored consent document is PRESERVED (D-029). clickDiscovery is nullable
    // and keeps its null sentinel.
    expect(json.consent).toBeUndefined();
  });

  it('a user-edited consent-states group merges under consent on emit', () => {
    const dto = JSON.parse(PRODUCER_BASELINE_CONFIG_JSON) as ConfigurationWireDto;
    const form = configurationFromWire(dto);
    const edited = { ...form, consentStates: { states: ['accepted', 'rejected'] as const, platformSelectors: [], sampleSize: null, sampleEveryUrl: true } };
    const json = JSON.parse(JSON.stringify(configurationToUpdateRequest(edited))) as Record<string, unknown>;
    const consent = json.consent as Record<string, unknown>;
    expect(consent.consentStates).toEqual({ states: ['accepted', 'rejected'], platformSelectors: null, sampleSize: null, sampleEveryUrl: true });
    expect(consent.consentModeV2Enabled).toBe(false);
  });
});

describe('navigation-inventory route conformance (WP-11-A1)', () => {
  it('the stored artifact rows are the locked camelCase {control,reason,page} shape', () => {
    // The producer persists a camelCase JSON array (NavigationInventoryArtifactWriter);
    // the read route deserializes it into NavigationInventoryRow. Round-trip the JSON.
    const json = JSON.parse(JSON.stringify(producerInventoryRows())) as NavigationInventoryRow[];
    expect(Object.keys(json[0]).sort()).toEqual(['control', 'page', 'reason']);
    expect(json[0]).toEqual({ control: 'Place bet', reason: 'destructive-action pattern: never triggered', page: `${FIXTURE_BASE}/spa/promotions` });
  });

  it('the real read route feeds the per-page consumer', async () => {
    const { api } = fakeApiClient(inventoryRouteFakes());
    const rows = await loadNavigationInventory(api, '11');
    expect(rows).not.toBeNull();
    const postback = filterInventoryByPage(rows ?? [], `${FIXTURE_BASE}/postback.aspx`);
    expect(postback).toHaveLength(1);
    expect(postback[0].reason).toBe('postback');
    const destructive = filterInventoryByPage(rows ?? [], `${FIXTURE_BASE}/spa/promotions`);
    expect(destructive.map((row) => row.control)).toEqual(['Place bet', 'Deposit']);
  });
});