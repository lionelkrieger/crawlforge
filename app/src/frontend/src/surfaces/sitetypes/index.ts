/**
 * Site-type / click-discovery / consent surfaces barrel (WP-11-04, phase 11
 * wave 11B).
 *
 * UI-04 "Click discovery and site types" + "Consent states" tab logic lives in
 * surfaces/project/editorPanels.tsx (the 13-tab editor) backed by the model here.
 * This barrel exports the reusable, mountable pieces for WP-11-05 (wave 11C):
 *  - the form model + wire mapping for the locked carriers (siteTypeModel);
 *  - the §7.19 rule catalog + click-safety floor + finding labels (siteTypeRules);
 *  - the navigation-inventory read surface + UI-12/13 views (navigationInventory,
 *    NavigationInventoryPanel, NavigationInventorySection);
 *  - the UI-12/16 site-type & consent findings-with-evidence view
 *    (SiteTypeFindingsPanel).
 *
 * Mounting / routes / nav entries are WP-11-05 wiring — see WP-11-04-HANDOFF.md.
 * Everything here codes against the locked frontend contracts (no contract edits).
 *
 * @module surfaces/sitetypes
 */

// Pure model + wire mapping (locked carriers).
export {
  CONSENT_STATES,
  CONSENT_STATE_LABELS,
  DEFAULT_CLICK_DISCOVERY,
  DEFAULT_CONSENT_SAMPLE_SIZE,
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
  validateConsentStates,
  type ClickDiscoveryFormValue,
  type ConsentStatesFormValue
} from './siteTypeModel';

// Rule catalog + safety floor + finding labels (display data).
export {
  BUILT_IN_SAFETY_EXCLUSIONS,
  SITE_TYPE_FINDING_RULE_KEYS,
  SITE_TYPE_RULES,
  SITE_TYPE_RULE_LABELS,
  SOFT_404_RULE_KEY,
  isSiteTypeFindingRuleKey,
  siteTypeRuleLabel,
  type SiteTypeRuleInfo
} from './siteTypeRules';

// Navigation-inventory read surface + classification.
export {
  classifyNavigationReason,
  filterInventoryByPage,
  isNeverTriggered,
  loadNavigationInventory,
  navigationReasonLabel,
  navigationReasonTone,
  type NavigationInventoryLoader,
  type NavigationReasonKind
} from './navigationInventory';

// Components.
export { NavigationInventoryPanel, type NavigationInventoryPanelProps } from './NavigationInventoryPanel';
export { NavigationInventorySection, type NavigationInventorySectionProps } from './NavigationInventorySection';
export { SiteTypeFindingsPanel, type SiteTypeFindingsPanelProps } from './SiteTypeFindingsPanel';