/**
 * Site-type / click-discovery / consent-state form model (WP-11-04, phase 11
 * wave 11B; FS-CRAWL-001 §7.19 + §14.2.1, FS-CRAWL-002 §8.8).
 *
 * Pure model + wire mapping for the three LOCKED configuration carriers added
 * by WP-11-A1/A2 (D-028 R4 / D-029). Nothing here edits `src/contracts/` — every
 * type is imported from the locked frontend mirrors:
 *
 *  - `hashRouteMode` (bool|null) on the configuration wire — SPA hash-route mode
 *    (§7.19). null/absent = off (the spec baseline).
 *  - `clickDiscovery` {enabled, perPageClickBudget, safetyExclusions} on the
 *    configuration wire — bounded click discovery (§5.6.4). The safetyExclusions
 *    member is the user EXTENSION list; the engine's built-in destructive floor
 *    (see siteTypeRules.ts) is never removed.
 *  - `consentStates` {states, platformSelectors, sampleSize, sampleEveryUrl} on
 *    ConsentSettingsWire (§14.2.1). Absent/null PRESERVES the stored value
 *    (D-029 — differs from beaconPatterns null-clears).
 *
 * Normalization follows the configurationModel.ts redirectChecks/captureSettings
 * precedent: the form carries required, baseline-defaulted groups; emit collapses
 * an untouched (default) group back to null so a configuration update PRESERVES
 * the stored document instead of overwriting it.
 *
 * @module surfaces/sitetypes/siteTypeModel
 */

import type {
  ClickDiscoverySettings,
  ConsentPlatformSelector,
  ConsentSettings,
  ConsentStates
} from '../../contracts/api/projects';
import {
  CONSENT_STATE_WIRE_VALUES,
  isConsentStateWire,
  type ConsentStateWire
} from '../../contracts/api/vocabulary';

// ── Click discovery (§5.6.4) ────────────────────────────────────────────────

/** Engine default per-page click budget (ClickDiscoverySettings.DefaultPerPageClickBudget). */
export const DEFAULT_PER_PAGE_CLICK_BUDGET = 12;

/** Normalized click-discovery form group (wire `clickDiscovery`). */
export interface ClickDiscoveryFormValue {
  /** Whether click discovery runs after a page settles. Baseline OFF. */
  readonly enabled: boolean;
  /** Per-page triggered-control budget; null = engine default (12). */
  readonly perPageClickBudget: number | null;
  /** User extension patterns (extend the built-in floor; never remove it). */
  readonly safetyExclusions: readonly string[];
}

/** Spec baseline: discovery OFF, engine budget, no user extensions. */
export const DEFAULT_CLICK_DISCOVERY: ClickDiscoveryFormValue = {
  enabled: false,
  perPageClickBudget: null,
  safetyExclusions: []
};

/** Reads the wire click-discovery member into the normalized form group. */
export function clickDiscoveryFromWire(wire: ClickDiscoverySettings | null | undefined): ClickDiscoveryFormValue {
  return {
    enabled: wire?.enabled ?? false,
    perPageClickBudget: wire?.perPageClickBudget ?? null,
    safetyExclusions: wire?.safetyExclusions ?? []
  };
}

/** True when the group is the untouched spec baseline (emit null → preserve stored). */
export function isDefaultClickDiscovery(form: ClickDiscoveryFormValue): boolean {
  return !form.enabled && form.perPageClickBudget === null && form.safetyExclusions.length === 0;
}

/**
 * Emits the wire click-discovery member. A fully-default group collapses to null
 * (absent/null PRESERVES the stored behavior document, D-028 R4). A non-default
 * group emits the full member; an empty extension list emits `[]` (clears stored
 * extensions — the built-in floor is applied by the engine regardless).
 */
export function clickDiscoveryToWire(form: ClickDiscoveryFormValue): ClickDiscoverySettings | null {
  if (isDefaultClickDiscovery(form)) return null;
  return {
    enabled: form.enabled,
    perPageClickBudget: form.perPageClickBudget,
    safetyExclusions: form.safetyExclusions
  };
}

/** Validation for the click-discovery group (field → message; empty = valid). */
export function validateClickDiscovery(form: ClickDiscoveryFormValue): Record<string, string> {
  const errors: Record<string, string> = {};
  const budget = form.perPageClickBudget;
  if (budget !== null && (!Number.isInteger(budget) || budget < 1)) {
    errors.perPageClickBudget = 'Per-page click budget must be a whole number ≥ 1, or blank for the engine default (12).';
  }
  form.safetyExclusions.forEach((pattern, index) => {
    if (pattern.trim().length === 0) {
      errors[`safetyExclusions.${index}`] = 'Safety exclusion patterns must not be blank.';
    }
  });
  return errors;
}

// ── Hash-route mode (§7.19) ─────────────────────────────────────────────────

/** Reads the wire hash-route mode (null/absent = off, the spec baseline). */
export function hashRouteModeFromWire(wire: boolean | null | undefined): boolean {
  return wire ?? false;
}

// ── Consent states (§14.2.1; WP-11-A2 / D-029) ───────────────────────────────

/** Engine default multi-state sampling cap (§14.2.1 "about 20"). */
export const DEFAULT_CONSENT_SAMPLE_SIZE = 20;

/** The three selectable consent states, in spec order (none/accepted/rejected). */
export const CONSENT_STATES: readonly ConsentStateWire[] = CONSENT_STATE_WIRE_VALUES;

/** Human labels for the consent-state tokens. */
export const CONSENT_STATE_LABELS: Readonly<Record<ConsentStateWire, string>> = {
  none: 'None (no interaction)',
  accepted: 'Accepted',
  rejected: 'Rejected'
};

/** Normalized consent-state form group (wire `consent.consentStates`). */
export interface ConsentStatesFormValue {
  /** Selected states; at least one required when the member is present. */
  readonly states: readonly ConsentStateWire[];
  /** Custom platform selectors (null/empty = built-in selectors only). */
  readonly platformSelectors: readonly ConsentPlatformSelector[];
  /** Multi-state sampling cap in URLs; null = engine default (~20). */
  readonly sampleSize: number | null;
  /** True renders every URL in all selected states; false = sample (default). */
  readonly sampleEveryUrl: boolean;
}

/** Spec baseline: only `none`, built-in selectors, engine sampling. */
export const DEFAULT_CONSENT_STATES: ConsentStatesFormValue = {
  states: ['none'],
  platformSelectors: [],
  sampleSize: null,
  sampleEveryUrl: false
};

/** Reads the wire consent-states member into the normalized form group. */
export function consentStatesFromWire(wire: ConsentStates | null | undefined): ConsentStatesFormValue {
  if (!wire) return { ...DEFAULT_CONSENT_STATES, states: [...DEFAULT_CONSENT_STATES.states], platformSelectors: [] };
  const states = (wire.states ?? []).filter(isConsentStateWire);
  return {
    states: states.length > 0 ? states : ['none'],
    platformSelectors: wire.platformSelectors ?? [],
    sampleSize: wire.sampleSize ?? null,
    sampleEveryUrl: wire.sampleEveryUrl ?? false
  };
}

/** True when the group is the untouched baseline (emit null → preserve stored). */
export function isDefaultConsentStates(form: ConsentStatesFormValue): boolean {
  return (
    form.states.length === 1 &&
    form.states[0] === 'none' &&
    form.platformSelectors.length === 0 &&
    form.sampleSize === null &&
    !form.sampleEveryUrl
  );
}

/**
 * Emits the wire consent-states member. A fully-default group collapses to null
 * (absent/null PRESERVES the stored consent_states_json, D-029). A non-default
 * group emits the member with at least one state (the wire requires it).
 */
export function consentStatesToWire(form: ConsentStatesFormValue): ConsentStates | null {
  if (isDefaultConsentStates(form)) return null;
  const states = form.states.length > 0 ? form.states : (['none'] as ConsentStateWire[]);
  return {
    states,
    platformSelectors: form.platformSelectors.length > 0 ? form.platformSelectors : null,
    sampleSize: form.sampleEveryUrl ? null : form.sampleSize,
    sampleEveryUrl: form.sampleEveryUrl
  };
}

/** Toggles one consent state; never empties the selection (falls back to none). */
export function toggleConsentState(current: readonly ConsentStateWire[], state: ConsentStateWire, selected: boolean): readonly ConsentStateWire[] {
  const set = new Set(current);
  if (selected) set.add(state);
  else set.delete(state);
  if (set.size === 0) return ['none'];
  return CONSENT_STATES.filter((candidate) => set.has(candidate));
}

/** Validation for the consent-states group (field → message; empty = valid). */
export function validateConsentStates(form: ConsentStatesFormValue): Record<string, string> {
  const errors: Record<string, string> = {};
  if (form.states.length === 0) {
    errors.states = 'Select at least one consent state.';
  }
  form.states.forEach((state, index) => {
    if (!isConsentStateWire(state)) errors[`states.${index}`] = `Unknown consent state '${state}'.`;
  });
  if (!form.sampleEveryUrl && form.sampleSize !== null && (!Number.isInteger(form.sampleSize) || form.sampleSize < 1)) {
    errors.sampleSize = 'Sample size must be a whole number ≥ 1, or blank for the engine default (~20).';
  }
  form.platformSelectors.forEach((selector, index) => {
    if (selector.platform.trim().length === 0) {
      errors[`platformSelectors.${index}.platform`] = 'Platform name must not be blank.';
    }
  });
  return errors;
}

// ── Consent settings merge (preserve the two detection bools + beaconPatterns) ─

/**
 * Merges the normalized consent-states group back into the wire consent settings,
 * preserving the existing detection bools and beaconPatterns member. Returns null
 * when there is nothing to carry (no consent settings AND a default states group),
 * so a configuration update preserves the stored consent document.
 *
 * `consentStates` null PRESERVES the stored states (D-029); the two bools default
 * to false when no consent settings exist yet (the wire requires them).
 */
export function consentToWire(
  consent: ConsentSettings | null | undefined,
  states: ConsentStatesFormValue
): ConsentSettings | null {
  const statesWire = consentStatesToWire(states);
  const hasConsent = consent !== null && consent !== undefined;
  if (!hasConsent && statesWire === null) return null;
  return {
    consentModeV2Enabled: consent?.consentModeV2Enabled ?? false,
    beaconDetectionEnabled: consent?.beaconDetectionEnabled ?? false,
    // beaconPatterns: absent preserves stored (WP-10-A3); pass through untouched.
    ...(consent?.beaconPatterns !== undefined ? { beaconPatterns: consent.beaconPatterns } : {}),
    consentStates: statesWire
  };
}