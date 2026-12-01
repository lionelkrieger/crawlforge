/**
 * Site-type rule catalog + click-safety floor + finding labels (WP-11-04).
 *
 * DISPLAY DATA only — this module invents no wire shapes. It mirrors:
 *  - the §7.19 site-type rules (FS-CRAWL-001) for the UI-04 "Click discovery and
 *    site types" tab. Per spec these are ALWAYS-ON detection behaviors; the only
 *    wire-backed site-type toggle is hash-route mode (`hashRouteMode`). The
 *    remaining rules are shown read-only ("always on"), never as fake toggles
 *    (Tier-2 discovery logged in WP-11-04-REPORT.md: the locked carrier has no
 *    per-rule enable field, and §7.19 mandates the detections run regardless).
 *  - the engine's built-in destructive-action pattern floor
 *    (CrawlForge.Crawler ClickDiscoverySettings.BuiltInDestructivePatterns) for
 *    the safety-exclusions display. The wire `clickDiscovery.safetyExclusions`
 *    EXTENDS this floor; the floor itself is never removable (§5.6.4 safety).
 *  - the locked FINDING_RULE_KEYS mirror for the site-type / consent finding
 *    labels used by the UI-12 / UI-16 evidence views.
 *
 * @module surfaces/sitetypes/siteTypeRules
 */

import { FINDING_RULE_KEYS } from '../../contracts/api/vocabulary';

// ── Built-in click-safety floor (§5.6.4; engine BuiltInDestructivePatterns) ───

/**
 * The built-in destructive-action patterns the click-discovery engine NEVER
 * triggers (case-insensitive containment over control text/label/attributes).
 * Mirrors ClickDiscoverySettings.BuiltInDestructivePatterns verbatim. This is the
 * non-removable safety floor; user `safetyExclusions` only ADD to it.
 */
export const BUILT_IN_SAFETY_EXCLUSIONS: readonly string[] = [
  'logout',
  'log out',
  'sign out',
  'signout',
  'sign off',
  'delete',
  'remove',
  'deposit',
  'withdraw',
  'withdrawal',
  'bet',
  'place bet',
  'place',
  'buy',
  'purchase',
  'checkout',
  'check out',
  'pay',
  'payment',
  'submit',
  'transfer',
  'unsubscribe',
  'deactivate',
  'cancel account',
  'close account',
  'confirm order',
  'place order',
  'add to cart',
  'book now',
  'reserve now'
];

// ── §7.19 site-type rule catalog (UI-04 display) ─────────────────────────────

/** One site-type rule as shown in the editor tab. */
export interface SiteTypeRuleInfo {
  /** Finding rule key (locked mirror where available; open taxonomy otherwise). */
  readonly ruleKey: string;
  /** Human label. */
  readonly label: string;
  /** What the rule detects / does (§7.19). */
  readonly description: string;
  /**
   * Whether the rule has a wire-backed configuration toggle. Only hash-route
   * mode does (`hashRouteMode`); the rest are always-on detections (§7.19).
   */
  readonly configurable: boolean;
}

/** Rendered soft-404 rule key (Audit IndexabilityRuleKeys.Soft404; builder-local). */
export const SOFT_404_RULE_KEY = 'indexability.soft-404';

/**
 * The §7.19 site-type rules. Hash routing is always reported; hash-route MODE
 * (off by default) is the configurable part. Service workers are bypassed for
 * every render and a registration is reported informationally. ViewState weight
 * is measured per page (threshold configurable in a later build — phase 12).
 */
export const SITE_TYPE_RULES: readonly SiteTypeRuleInfo[] = [
  {
    ruleKey: FINDING_RULE_KEYS.SpaHashRoute,
    label: 'Hash routing',
    description:
      'Hash routes are always reported (search engines do not index them). Hash-route mode (below) preserves #/ and #! fragments as distinct routes in rendered capture.',
    configurable: true
  },
  {
    ruleKey: FINDING_RULE_KEYS.RedirectClientSide,
    label: 'Client-side redirects',
    description:
      'Script-performed navigations after load (frame navigation and history changes) are recorded as a distinct redirect type in the chain, with timing, and reported.',
    configurable: false
  },
  {
    ruleKey: FINDING_RULE_KEYS.NavigationPostback,
    label: 'Postback navigation',
    description:
      'Uncrawlable postback navigation (__doPostBack, ASP.NET form posts) is inventoried and reported per page and per URL pattern. Never triggered.',
    configurable: false
  },
  {
    ruleKey: FINDING_RULE_KEYS.PerformanceViewstateWeight,
    label: 'ViewState weight',
    description:
      'The size of __VIEWSTATE and __EVENTVALIDATION is measured per page and reported above a threshold (default 100 KB). The threshold control arrives with the phase-12 Thresholds tab.',
    configurable: false
  },
  {
    ruleKey: FINDING_RULE_KEYS.RenderServiceWorkerRegistered,
    label: 'Service workers',
    description:
      'Service workers are bypassed for every render; a registered service worker is reported as informational (it can serve stale or alternate content to crawlers).',
    configurable: false
  },
  {
    ruleKey: SOFT_404_RULE_KEY,
    label: 'Rendered soft-404',
    description:
      'Pages that return 200 but render a not-found / empty body are classified as soft-404 from the rendered evidence (re-verified in phase 11; delivered in phase 10).',
    configurable: false
  }
];

// ── Site-type / consent finding labels (UI-12 / UI-16 evidence views) ─────────

/**
 * Rule keys bound to the WP-11-04 view surfaces: the four §7.19 site-type rules
 * (CAP-A-X15/X16, CAP-B-X05, CAP-C-X05), service-worker detection (CAP-A-X18),
 * rendered soft-404 (CAP-B-X03) and consent-mode coverage (CAP-H-X06 / CAP-A-X19).
 */
export const SITE_TYPE_FINDING_RULE_KEYS: readonly string[] = [
  FINDING_RULE_KEYS.SpaHashRoute,
  FINDING_RULE_KEYS.RedirectClientSide,
  FINDING_RULE_KEYS.NavigationPostback,
  FINDING_RULE_KEYS.PerformanceViewstateWeight,
  FINDING_RULE_KEYS.RenderServiceWorkerRegistered,
  SOFT_404_RULE_KEY,
  FINDING_RULE_KEYS.AnalyticsConsentModeMissing
];

/** Human labels for the site-type / consent finding rule keys. */
export const SITE_TYPE_RULE_LABELS: Readonly<Record<string, string>> = {
  [FINDING_RULE_KEYS.SpaHashRoute]: 'Hash route',
  [FINDING_RULE_KEYS.RedirectClientSide]: 'Client-side redirect',
  [FINDING_RULE_KEYS.NavigationPostback]: 'Postback navigation',
  [FINDING_RULE_KEYS.PerformanceViewstateWeight]: 'ViewState weight',
  [FINDING_RULE_KEYS.RenderServiceWorkerRegistered]: 'Service worker registered',
  [SOFT_404_RULE_KEY]: 'Soft 404',
  [FINDING_RULE_KEYS.AnalyticsConsentModeMissing]: 'Consent Mode v2 missing'
};

/** True when a finding rule key is one of the site-type / consent view bindings. */
export function isSiteTypeFindingRuleKey(ruleKey: string): boolean {
  return SITE_TYPE_FINDING_RULE_KEYS.includes(ruleKey);
}

/** Human label for a site-type / consent rule key (falls back to the key itself). */
export function siteTypeRuleLabel(ruleKey: string): string {
  return SITE_TYPE_RULE_LABELS[ruleKey] ?? ruleKey;
}