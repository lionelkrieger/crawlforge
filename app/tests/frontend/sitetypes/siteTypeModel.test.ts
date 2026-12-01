/**
 * Site-type / click-discovery / consent-state form model proofs (WP-11-04).
 * Pure model + wire mapping against the LOCKED carriers (no contract edits).
 */

import { describe, expect, it } from 'vitest';
import {
  CONSENT_STATES,
  DEFAULT_CLICK_DISCOVERY,
  DEFAULT_CONSENT_STATES,
  DEFAULT_PER_PAGE_CLICK_BUDGET,
  clickDiscoveryFromWire,
  clickDiscoveryToWire,
  consentStatesFromWire,
  consentStatesToWire,
  consentToWire,
  hashRouteModeFromWire,
  isDefaultClickDiscovery,
  isDefaultConsentStates,
  toggleConsentState,
  validateClickDiscovery,
  validateConsentStates
} from '../../../src/frontend/src/surfaces/sitetypes/siteTypeModel';
import { BUILT_IN_SAFETY_EXCLUSIONS } from '../../../src/frontend/src/surfaces/sitetypes/siteTypeRules';

describe('click discovery model (§5.6.4)', () => {
  it('absent/null wire normalizes to the spec baseline (OFF, engine budget, no extensions)', () => {
    expect(clickDiscoveryFromWire(null)).toEqual(DEFAULT_CLICK_DISCOVERY);
    expect(clickDiscoveryFromWire(undefined)).toEqual(DEFAULT_CLICK_DISCOVERY);
    expect(DEFAULT_PER_PAGE_CLICK_BUDGET).toBe(12);
    expect(isDefaultClickDiscovery(DEFAULT_CLICK_DISCOVERY)).toBe(true);
  });

  it('reads a populated wire member', () => {
    const form = clickDiscoveryFromWire({ enabled: true, perPageClickBudget: 8, safetyExclusions: ['place bet'] });
    expect(form).toEqual({ enabled: true, perPageClickBudget: 8, safetyExclusions: ['place bet'] });
    expect(isDefaultClickDiscovery(form)).toBe(false);
  });

  it('a fully-default group emits null (PRESERVES the stored document, D-028 R4)', () => {
    expect(clickDiscoveryToWire(DEFAULT_CLICK_DISCOVERY)).toBeNull();
  });

  it('a non-default group emits the full member; empty extensions emit [] (clears stored)', () => {
    expect(clickDiscoveryToWire({ enabled: true, perPageClickBudget: null, safetyExclusions: [] }))
      .toEqual({ enabled: true, perPageClickBudget: null, safetyExclusions: [] });
    expect(clickDiscoveryToWire({ enabled: false, perPageClickBudget: 5, safetyExclusions: ['x'] }))
      .toEqual({ enabled: false, perPageClickBudget: 5, safetyExclusions: ['x'] });
  });

  it('round-trips a populated member without loss', () => {
    const wire = { enabled: true, perPageClickBudget: 8, safetyExclusions: ['place bet', 'confirm order'] };
    expect(clickDiscoveryToWire(clickDiscoveryFromWire(wire))).toEqual(wire);
  });

  it('validates the budget (whole number ≥ 1 or null) and non-blank patterns', () => {
    expect(validateClickDiscovery({ enabled: true, perPageClickBudget: 0, safetyExclusions: [] })).toHaveProperty('perPageClickBudget');
    expect(validateClickDiscovery({ enabled: true, perPageClickBudget: 1.5, safetyExclusions: [] })).toHaveProperty('perPageClickBudget');
    expect(validateClickDiscovery({ enabled: true, perPageClickBudget: null, safetyExclusions: ['  '] })).toHaveProperty('safetyExclusions.0');
    expect(validateClickDiscovery({ enabled: true, perPageClickBudget: 8, safetyExclusions: ['place bet'] })).toEqual({});
  });

  it('the built-in safety floor is the engine list and includes the never-place-bet patterns', () => {
    expect(BUILT_IN_SAFETY_EXCLUSIONS).toContain('place bet');
    expect(BUILT_IN_SAFETY_EXCLUSIONS).toContain('deposit');
    expect(BUILT_IN_SAFETY_EXCLUSIONS).toContain('logout');
    expect(BUILT_IN_SAFETY_EXCLUSIONS.length).toBe(30);
  });
});

describe('hash-route mode model (§7.19)', () => {
  it('null/absent wire = off (the spec baseline); true = on', () => {
    expect(hashRouteModeFromWire(null)).toBe(false);
    expect(hashRouteModeFromWire(undefined)).toBe(false);
    expect(hashRouteModeFromWire(true)).toBe(true);
    expect(hashRouteModeFromWire(false)).toBe(false);
  });
});

describe('consent states model (§14.2.1; D-029)', () => {
  it('absent/null wire normalizes to none-only baseline', () => {
    expect(consentStatesFromWire(null)).toEqual(DEFAULT_CONSENT_STATES);
    expect(consentStatesFromWire(undefined).states).toEqual(['none']);
    expect(isDefaultConsentStates(DEFAULT_CONSENT_STATES)).toBe(true);
    expect(CONSENT_STATES).toEqual(['none', 'accepted', 'rejected']);
  });

  it('reads a populated wire member', () => {
    const form = consentStatesFromWire({
      states: ['none', 'accepted', 'rejected'],
      platformSelectors: [{ platform: 'Cookiebot', acceptSelector: '#a', rejectSelector: '#r' }],
      sampleSize: 25,
      sampleEveryUrl: false
    });
    expect(form.states).toEqual(['none', 'accepted', 'rejected']);
    expect(form.platformSelectors).toHaveLength(1);
    expect(form.sampleSize).toBe(25);
    expect(isDefaultConsentStates(form)).toBe(false);
  });

  it('filters unknown state tokens and falls back to none when empty', () => {
    expect(consentStatesFromWire({ states: ['bogus'] as never }).states).toEqual(['none']);
    expect(consentStatesFromWire({ states: ['accepted', 'bogus'] as never }).states).toEqual(['accepted']);
  });

  it('a fully-default group emits null (PRESERVES stored consent_states_json, D-029)', () => {
    expect(consentStatesToWire(DEFAULT_CONSENT_STATES)).toBeNull();
  });

  it('a non-default group emits the member; sampleEveryUrl ignores sampleSize', () => {
    const wire = consentStatesToWire({ states: ['accepted'], platformSelectors: [], sampleSize: 25, sampleEveryUrl: true });
    expect(wire).toEqual({ states: ['accepted'], platformSelectors: null, sampleSize: null, sampleEveryUrl: true });
  });

  it('toggleConsentState never empties the selection (falls back to none) and keeps spec order', () => {
    expect(toggleConsentState(['none'], 'none', false)).toEqual(['none']);
    expect(toggleConsentState(['none'], 'accepted', true)).toEqual(['none', 'accepted']);
    expect(toggleConsentState(['accepted', 'none'], 'rejected', true)).toEqual(['none', 'accepted', 'rejected']);
    expect(toggleConsentState(['accepted'], 'accepted', false)).toEqual(['none']);
  });

  it('validates at least one state, known tokens, sample size and platform names', () => {
    expect(validateConsentStates({ ...DEFAULT_CONSENT_STATES, states: [] })).toHaveProperty('states');
    expect(validateConsentStates({ ...DEFAULT_CONSENT_STATES, sampleSize: 0 })).toHaveProperty('sampleSize');
    expect(validateConsentStates({ ...DEFAULT_CONSENT_STATES, platformSelectors: [{ platform: '  ' }] })).toHaveProperty('platformSelectors.0.platform');
    expect(validateConsentStates({ states: ['accepted'], platformSelectors: [], sampleSize: null, sampleEveryUrl: false })).toEqual({});
  });
});

describe('consent settings merge (preserve bools + beaconPatterns)', () => {
  it('null consent + default states emits null (nothing to carry)', () => {
    expect(consentToWire(null, DEFAULT_CONSENT_STATES)).toBeNull();
    expect(consentToWire(undefined, DEFAULT_CONSENT_STATES)).toBeNull();
  });

  it('preserves the detection bools and beaconPatterns when states are default', () => {
    const consent = { consentModeV2Enabled: true, beaconDetectionEnabled: false, beaconPatterns: [{ name: 'b', pattern: '/collect', target: 'network' as const }] };
    const wire = consentToWire(consent, DEFAULT_CONSENT_STATES);
    expect(wire).toEqual({ consentModeV2Enabled: true, beaconDetectionEnabled: false, beaconPatterns: consent.beaconPatterns, consentStates: null });
  });

  it('merges a non-default states group under consent, defaulting the bools when absent', () => {
    const wire = consentToWire(null, { states: ['accepted', 'rejected'], platformSelectors: [], sampleSize: null, sampleEveryUrl: false });
    expect(wire).toEqual({
      consentModeV2Enabled: false,
      beaconDetectionEnabled: false,
      consentStates: { states: ['accepted', 'rejected'], platformSelectors: null, sampleSize: null, sampleEveryUrl: false }
    });
  });
});