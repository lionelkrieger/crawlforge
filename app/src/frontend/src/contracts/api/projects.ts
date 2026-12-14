/**
 * Project, configuration, and suppression DTOs.
 *
 * Routes: GET/POST /api/projects, GET/PUT/DELETE /api/projects/{id},
 * GET/POST /api/projects/{id}/configurations, GET/PUT/DELETE /api/configurations/{id},
 * POST /api/projects/{id}/suppressions, DELETE /api/projects/{id}/suppressions/{key}.
 *
 * Additive fields (FS-CRAWL-002 Appendix B): contentScope, rewrite/host-mapping,
 * consent/beacon, and zone-weight/SERP fields on project update and on the
 * configuration routes. Configuration fields compile the §5.1 references
 * present in the REST contract (limits, AIMD parameters, rendering, robots).
 *
 * @module contracts/api/projects
 */

import type { EntityId, IsoTimestamp } from '../common/primitives';
import type { ListQuery } from '../common/pagination';
import type { CaptureModeWire, ConsentStateWire, PatternCaptureWire, RobotsUnreachablePolicyWire } from './vocabulary';

/**
 * Crawl limit overrides. `null`/absent means unlimited — the Unlimited
 * Limits Resolver applies; limits never vary with license/account/remote
 * input (exclusion #8).
 */
export interface CrawlLimits {
  readonly maxUrls?: number | null;
  readonly maxDepth?: number | null;
  readonly maxDurationSeconds?: number | null;
  readonly maxResponseBytes?: number | null;
}

/**
 * AIMD politeness parameters (FS-CRAWL-002 §3): initial rate R0, additive
 * increase alpha, multiplicative decrease beta, concurrency cap kappa, and
 * the EWMA weight applied to TTFB samples.
 */
export interface AimdSettings {
  /** Initial requests-per-second rate (R0). */
  readonly initialRateR0: number;
  /** Additive increase step (alpha). */
  readonly alpha: number;
  /** Multiplicative decrease factor (beta), in (0, 1). */
  readonly beta: number;
  /** Concurrency cap (kappa). */
  readonly kappa: number;
  /** EWMA smoothing weight for TTFB samples, in (0, 1]. */
  readonly ewmaTtfbWeight: number;
}

/** Headless rendering options for the crawl (Chromium pool). */
export interface RenderingSettings {
  readonly enabled: boolean;
  /** Device profile identifier used for rendering. */
  readonly deviceProfile?: string | null;
  readonly infiniteScroll?: boolean;
  readonly captureConsole?: boolean;
}

/** One content-scope profile (Scoped Visible Text Tree include/exclude lists). */
export interface ContentScopeProfile {
  readonly id: EntityId;
  readonly name: string;
  readonly includeSelectors: readonly string[];
  readonly excludeSelectors: readonly string[];
}

/**
 * Content Area Scoping settings (FS-CRAWL-002 §4). Selectors are resilient
 * CSS selectors (Finder picker "send to" target).
 */
export interface ContentScopeSettings {
  readonly includeSelectors: readonly string[];
  readonly excludeSelectors: readonly string[];
  readonly profiles?: readonly ContentScopeProfile[];
}

/** One on-the-fly regex URL rewrite rule. */
export interface UrlRewriteRule {
  readonly pattern: string;
  readonly replacement: string;
  readonly enabled?: boolean;
}

/** One host mapping entry (migration / canonical host equivalence). */
export interface HostMapping {
  readonly fromHost: string;
  readonly toHost: string;
}

/** Rewrite / host-mapping settings (FS-CRAWL-002 §10.7). */
export interface RewriteSettings {
  readonly rules: readonly UrlRewriteRule[];
  readonly hostMappings: readonly HostMapping[];
}

/**
 * User-defined beacon pattern (FS-CRAWL-002 §14.1/§14.4; WP-10-A3, D-027).
 * A local regular expression over script sources, inline markers, or network
 * hit URLs. Mirrors the API BeaconPatternWire record.
 */
export interface BeaconPattern {
  /** User-facing beacon label. */
  readonly name: string;
  /** Regular expression. */
  readonly pattern: string;
  /** Match target: script-src | inline | network. */
  readonly target: string;
}

/** Consent / beacon detection settings (MarTech, Consent Mode v2). */
export interface ConsentSettings {
  readonly consentModeV2Enabled: boolean;
  readonly beaconDetectionEnabled: boolean;
  /**
   * Additive (WP-10-A3, D-027): user-defined beacon pattern content persisted
   * to the existing BeaconPatternsJson column. Absent/null preserves the stored
   * value; an empty array clears it. The two existing bools are unchanged.
   */
  readonly beaconPatterns?: readonly BeaconPattern[] | null;
  /**
   * Additive (WP-11-A2, D-029): consent-state definitions (§14.2.1) persisted to
   * the NEW schema-v7 consent_states_json column on both projects and
   * configurations. Absent/null PRESERVES the stored value (unlike beaconPatterns
   * null-clears). The beaconPatterns member and beacon_patterns_json are untouched.
   */
  readonly consentStates?: ConsentStates | null;
}

/**
 * Consent-state definitions (FS-CRAWL-001 §14.2.1; additive WP-11-A2, D-029).
 * Selects one or more consent states for rendered capture, optional custom
 * platform selectors, and the multi-state sampling behaviour. Mirrors
 * ConsentStatesWire; the multi-state producer is WP-11-03/04.
 */
export interface ConsentStates {
  /** Selected consent-state tokens (none/accepted/rejected); at least one required. */
  readonly states: readonly ConsentStateWire[];
  /** Custom platform consent selectors (§14.2.1); null/absent = built-in selectors only. */
  readonly platformSelectors?: readonly ConsentPlatformSelector[] | null;
  /** Multi-state sampling cap in URLs (§14.2.1: about 20 by default); null/absent = engine default. */
  readonly sampleSize?: number | null;
  /** True renders every URL in all selected states; null/absent/false = sample (default). */
  readonly sampleEveryUrl?: boolean | null;
}

/** Custom consent selectors for one platform (§14.2.1; WP-11-A2). */
export interface ConsentPlatformSelector {
  /** Platform identifier (for example "Cookiebot" or a custom name). */
  readonly platform: string;
  /** CSS selector that accepts consent; null/absent = built-in/none. */
  readonly acceptSelector?: string | null;
  /** CSS selector that rejects consent; null/absent = built-in/none. */
  readonly rejectSelector?: string | null;
}

/**
 * DOM-zone link-equity weights and SERP metric options. Zone keys are the
 * analyzer's DOM-zone classification keys; weights scale link equity.
 */
export interface ZoneWeightSettings {
  readonly zoneWeights: Readonly<Record<string, number>>;
  readonly serpMetricsEnabled?: boolean;
}

/**
 * Explicit per-URL-pattern capture override (FS-CRAWL-001 §5.6.1; WP-10-A1).
 * Explicit settings take precedence over adaptive switching and apply on top
 * of every capture mode.
 */
export interface CapturePatternOverride {
  /** URL path pattern the override applies to (for example "/blog/*"). */
  readonly pattern: string;
  /** Rendered or non-rendered capture for matching URLs. */
  readonly capture: PatternCaptureWire;
}

/**
 * Capture-mode settings document (FS-CRAWL-001 §5.6.1/§5.6.2; WP-10-A1).
 * Absent/null applies the engine defaults documented per field. Mirrors
 * CrawlForge.Contracts.Crawl.CaptureSettings; every knob is configurable and
 * none is license-driven (exclusion #8). The dual storage threshold warns
 * only — there is no hard cap.
 */
export interface CaptureSettings {
  /** Adaptive sample size per URL-pattern group; spec range 3–5, default 4. */
  readonly adaptiveSampleSizePerGroup?: number;
  /** Material-change visible word-count fraction; default 0.20 (20%). */
  readonly materialChangeWordCountThreshold?: number;
  /** Dual-mode stored-capture warning threshold in bytes; default 1 GiB, no hard cap. */
  readonly dualStorageWarningThresholdBytes?: number;
  /** Render wait-rule quiet period in ms; default 500. */
  readonly renderWaitQuietMs?: number;
  /** Render wait-rule hard cap in ms; default 20000. */
  readonly renderWaitHardCapMs?: number;
  /** Concurrent Chromium contexts; null/absent = half logical processors, minimum 2. */
  readonly renderingPoolSize?: number | null;
  /** Explicit per-pattern overrides; absent/empty = none. */
  readonly patternOverrides?: readonly CapturePatternOverride[] | null;
}

/**
 * Inappropriate-redirect check toggles (CR-029; WP-10-A1). Four independent
 * cases, all ON by default — absent/null means every check enabled. Mirrors
 * CrawlForge.Contracts.Crawl.RedirectCheckSettings; each finding names the
 * case, the triggering hop and the final target.
 */
export interface RedirectCheckSettings {
  /** Case 1: a hop redirects to a different host. Default true. */
  readonly crossHost?: boolean;
  /** Case 2: a hop uses a temporary status 302/303/307. Default true. */
  readonly temporaryStatus?: boolean;
  /** Case 3: the final target is non-indexable per CR-024. Default true. */
  readonly nonIndexableTarget?: boolean;
  /** Case 4: an HTTPS URL redirects to HTTP. Default true. */
  readonly httpsDowngrade?: boolean;
}

/**
 * Click-discovery settings (FS-CRAWL-001 §5.6.4; additive WP-11-A1, D-028 R4).
 * An optional rendered-capture behavior persisted as an additive member
 * (`clickDiscovery`) of the EXISTING configuration behavior document
 * (`scopeRulesJson`) — no schema migration. Every knob optional: null/absent
 * applies the engine default (the producer WP-11-02/05 owns the defaults).
 * Mirrors ClickDiscoverySettingsWire; the configuration carrier only.
 */
export interface ClickDiscoverySettings {
  /** Whether click discovery runs after a page settles; null/absent = engine default (off). */
  readonly enabled?: boolean | null;
  /** Maximum triggered elements per page (§5.6.4 bounds); null/absent = engine default. */
  readonly perPageClickBudget?: number | null;
  /** Destructive-action pattern display data — controls matching these text/label/attribute
   * substrings are never triggered (§5.6.4); null/absent = the engine's built-in list. */
  readonly safetyExclusions?: readonly string[] | null;
}

/**
 * Additive extension settings shared by PUT /api/projects/{id} and the
 * configuration routes (FS-CRAWL-002 Appendix B).
 */
export interface ExtensionSettings {
  readonly contentScope?: ContentScopeSettings;
  readonly rewrite?: RewriteSettings;
  readonly consent?: ConsentSettings;
  readonly zoneWeights?: ZoneWeightSettings;
}

/** Project summary row (GET /api/projects). */
export interface ProjectSummary {
  readonly id: EntityId;
  readonly name: string;
  readonly description: string | null;
  readonly tags: readonly string[];
  readonly scopeSummary: string | null;
  readonly createdAt: IsoTimestamp;
  readonly updatedAt: IsoTimestamp;
}

/** Full project record, including additive extension settings. */
export interface Project extends ProjectSummary, ExtensionSettings {}

/** GET /api/projects — pagination and search text. */
export interface ProjectListQuery extends ListQuery {
  readonly search?: string;
}

/** POST /api/projects — name, description, tags, scope summary. */
export interface ProjectCreateRequest {
  readonly name: string;
  readonly description?: string;
  readonly tags?: readonly string[];
  readonly scopeSummary?: string;
}

/** PUT /api/projects/{id} — project fields plus additive extension settings. */
export interface ProjectUpdateRequest extends ExtensionSettings {
  readonly name?: string;
  readonly description?: string | null;
  readonly tags?: readonly string[];
  readonly scopeSummary?: string | null;
}

/** Configuration summary row (GET /api/projects/{id}/configurations). */
export interface ConfigurationSummary {
  readonly id: EntityId;
  readonly projectId: EntityId;
  readonly name: string;
  readonly description: string | null;
  readonly createdAt: IsoTimestamp;
  readonly updatedAt: IsoTimestamp;
}

/**
 * Additive capture-mode configuration fields (WP-10-A1, D-021) shared by the
 * configuration read/create/update wire shapes. Absent/null keeps the baseline
 * non-JS behaviour with engine-default settings and all CR-029 redirect checks
 * enabled. Mirrors the additive CrawlConfigurationDto members CaptureMode,
 * CaptureSettings and RedirectChecks.
 */
export interface CaptureConfigurationFields {
  /** Capture mode (§5.6.1); null/absent = baseline non-JS. New configurations default to non-js. */
  readonly captureMode?: CaptureModeWire | null;
  /** Capture-mode settings document (§5.6.1/§5.6.2 knobs); null/absent = engine defaults. */
  readonly captureSettings?: CaptureSettings | null;
  /** CR-029 inappropriate-redirect toggles; null/absent = all four checks on. */
  readonly redirectChecks?: RedirectCheckSettings | null;
}

/**
 * Additive site-type configuration fields (WP-11-A1, D-028 R4) shared by the
 * configuration read/create/update wire shapes. Persisted to the EXISTING
 * behavior document (`scopeRulesJson`) via ProjectWireMapper.ApplyExtensions —
 * no schema migration. Absent/null preserves the stored value (hash-route mode
 * defaults off per §7.19). Mirrors the additive AuditConfigurationWire members
 * HashRouteMode and ClickDiscovery.
 */
export interface SiteTypeConfigurationFields {
  /** SPA hash-route mode (§7.19); null/absent = off (default). */
  readonly hashRouteMode?: boolean | null;
  /** Click-discovery settings (§5.6.4); null/absent = not configured. */
  readonly clickDiscovery?: ClickDiscoverySettings | null;
}

/**
 * Additive robots-resilience and crawl-input configuration fields
 * (WP-12-A1, D-041/CR-032) shared by the configuration read/create/update wire
 * shapes. Persisted to the EXISTING behavior document (`scopeRulesJson`) via
 * the configuration write/read path — no schema migration. Absent/null
 * preserves the stored value (robots policy defaults to crawl-and-flag; no
 * sitemap seeds). Mirrors the additive AuditConfigurationWire members
 * RobotsPolicy and SitemapSeeds.
 */
export interface RobotsResilienceConfigurationFields {
  /** Unreachable-robots.txt policy (§4.4.1); null/absent = crawl-and-flag default. */
  readonly robotsPolicy?: RobotsUnreachablePolicyWire | null;
  /** Sitemap seed URLs expanded at crawl start (§5.1); null/absent = none configured. */
  readonly sitemapSeeds?: readonly string[] | null;
}

/**
 * Full audit configuration. Fields compile the §5.1 configuration surface
 * referenced by the REST contract: seed URLs, limits, AIMD politeness,
 * rendering, robots handling — plus the additive extension settings.
 */
export interface AuditConfiguration extends ConfigurationSummary, ExtensionSettings, CaptureConfigurationFields, SiteTypeConfigurationFields, RobotsResilienceConfigurationFields {
  /** Seed URLs for the crawl. */
  readonly startUrls: readonly string[];
  readonly limits: CrawlLimits;
  readonly aimd: AimdSettings;
  readonly rendering: RenderingSettings;
  /** Honor robots.txt rules during the crawl. */
  readonly respectRobotsTxt: boolean;
  /** Virtual robots.txt body applied when the target serves none. */
  readonly virtualRobotsTxt?: string | null;
  /**
   * Additive (WP-12-18, D-055): opaque custom-definition JSON document
   * (extraction rules, search items, JS snippets) persisted on the
   * configuration. Null/absent = no custom definitions.
   */
  readonly customExtraction?: string | null;
}

/** POST /api/projects/{id}/configurations — configuration fields (project from path). */
export interface ConfigurationCreateRequest extends ExtensionSettings, CaptureConfigurationFields, SiteTypeConfigurationFields, RobotsResilienceConfigurationFields {
  readonly name: string;
  readonly description?: string;
  readonly startUrls: readonly string[];
  readonly limits?: CrawlLimits;
  readonly aimd?: AimdSettings;
  readonly rendering?: RenderingSettings;
  readonly respectRobotsTxt?: boolean;
  readonly virtualRobotsTxt?: string | null;
  /** Additive (WP-12-18, D-055): opaque custom-definition JSON document. */
  readonly customExtraction?: string | null;
}

/** PUT /api/configurations/{id} — any subset of configuration fields. */
export interface ConfigurationUpdateRequest extends ExtensionSettings, CaptureConfigurationFields, SiteTypeConfigurationFields, RobotsResilienceConfigurationFields {
  readonly name?: string;
  readonly description?: string | null;
  readonly startUrls?: readonly string[];
  readonly limits?: CrawlLimits;
  readonly aimd?: AimdSettings;
  readonly rendering?: RenderingSettings;
  readonly respectRobotsTxt?: boolean;
  readonly virtualRobotsTxt?: string | null;
  /** Additive (WP-12-18, D-055): non-null replaces the persisted document. */
  readonly customExtraction?: string | null;
}

/** Finding suppression scope (rule key and/or finding scope, §7.5). */
export interface SuppressionScope {
  readonly urlId?: EntityId;
  readonly urlPattern?: string;
}

/** POST /api/projects/{id}/suppressions — rule key and/or finding scope. */
export interface SuppressionCreateRequest {
  readonly ruleKey?: string;
  readonly scope?: SuppressionScope;
}

/** Suppression state returned by create/delete (section 7.5). */
export interface SuppressionState {
  /** Stable suppression key (path parameter for unsuppress). */
  readonly key: string;
  readonly projectId: EntityId;
  readonly ruleKey: string | null;
  readonly scope: SuppressionScope | null;
  readonly suppressed: boolean;
  readonly createdAt: IsoTimestamp;
}

/** Generic deletion confirmation for DELETE routes. */
export interface DeletionConfirmation {
  readonly id: EntityId;
  readonly deleted: boolean;
}
