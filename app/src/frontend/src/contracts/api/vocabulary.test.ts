/**
 * Vocabulary mirror guard tests (WP-10-A1, D-021).
 *
 * Component-level proof that the frontend contracts accept every additive
 * value of the amendment: the three new AuditCategory members, the two new
 * WafChallengeClass tokens, IndexabilityFlags.canonicalElsewhere, the
 * capture-mode vocabularies, the CR-029 redirect toggles and the phase-09/10
 * finding rule keys. The C# FrontendMirrorParityTests lock these catalogs
 * against the backend assembly; these guards lock the consumer side.
 */

import { describe, expect, it } from 'vitest';
import {
  AUDIT_CATEGORY_LABELS,
  AUDIT_CATEGORY_MEMBERS,
  AUDIT_CATEGORY_WIRE_VALUES,
  CAPTURE_MODE_WIRE_VALUES,
  CAPTURE_SOURCE_WIRE_VALUES,
  CONSENT_STATE_WIRE_VALUES,
  CONTENT_ARTIFACT_KIND_WIRE_VALUES,
  DISCOVERY_SOURCE_WIRE_VALUES,
  FINDING_RULE_KEYS,
  FINDING_RULE_KEY_VALUES,
  GOVERNANCE_VERDICT_WIRE_VALUES,
  INDEXABILITY_FLAG_BITS,
  PATTERN_CAPTURE_WIRE_VALUES,
  ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES,
  WAF_CHALLENGE_CLASS_WIRE_VALUES,
  hasIndexabilityFlag,
  isAuditCategoryMember,
  isAuditCategoryWire,
  isCaptureModeWire,
  isCaptureSourceWire,
  isConsentStateWire,
  isContentArtifactKindWire,
  isDiscoverySourceWire,
  isGovernanceVerdictWire,
  isKnownFindingRuleKey,
  isPatternCaptureWire,
  isRobotsUnreachablePolicyWire,
  isSearchIndexableFlagSet,
  isWafChallengeClassWire
} from './vocabulary';
import type {
  AuditConfiguration,
  ConfigurationCreateRequest,
  ConfigurationUpdateRequest,
  ConsentStates
} from './projects';
import type { AuditDetail, AuditStartRequest, AuditSummary, RenderBrowser, UrlArtifactsResponse, UrlRecordSummary } from './audits';
import type { RenderTestResponse, RenderedNetworkEntry } from './tools';

/**
 * AH-25 reviewed baseline for the open finding-rule-key taxonomy (78 keys at the
 * 2026-12-15 review). It is a floor, not an exact count: additive rules raise the
 * real size without failing this guard, while a removed key fails it.
 */
const FINDING_RULE_KEY_BASELINE = 78;

/**
 * AH-25: the §7.4 rule-taxonomy categories, transcribed from
 * architecture/04-audit-and-analysis-engine/01-pipeline-and-content-scoping.md §7.4.
 * The taxonomy is the requirement; the count is only its inventory, so it is never
 * asserted as a number here.
 */
const SPEC_AUDIT_CATEGORIES = [
  'Indexability', 'Content', 'Linking', 'StructuredData', 'Accessibility',
  'Performance', 'Crawl', 'Custom', 'LogIntelligence', 'AiSearchGeo', 'AnalyticsTagging',
  'Images', 'SecurityAndProtocol', 'Internationalization'
] as const;

describe('AuditCategory mirror (WP-10-A1)', () => {
  it('mirrors the §7.4 taxonomy exactly, including the three additive categories', () => {
    expect([...AUDIT_CATEGORY_MEMBERS].sort()).toEqual([...SPEC_AUDIT_CATEGORIES].sort());
    expect([...AUDIT_CATEGORY_WIRE_VALUES].sort()).toEqual(SPEC_AUDIT_CATEGORIES.map((m) => m.toLowerCase()).sort());
    expect(AUDIT_CATEGORY_MEMBERS).toContain('Images');
    expect(AUDIT_CATEGORY_MEMBERS).toContain('SecurityAndProtocol');
    expect(AUDIT_CATEGORY_MEMBERS).toContain('Internationalization');
    expect(AUDIT_CATEGORY_WIRE_VALUES).toContain('images');
    expect(AUDIT_CATEGORY_WIRE_VALUES).toContain('securityandprotocol');
    expect(AUDIT_CATEGORY_WIRE_VALUES).toContain('internationalization');
  });

  it('keeps every baseline member and wire value frozen', () => {
    const baseline = [
      'Indexability', 'Content', 'Linking', 'StructuredData', 'Accessibility',
      'Performance', 'Crawl', 'Custom', 'LogIntelligence', 'AiSearchGeo', 'AnalyticsTagging'
    ];
    expect(AUDIT_CATEGORY_MEMBERS.slice(0, 11)).toEqual(baseline);
    expect(AUDIT_CATEGORY_WIRE_VALUES.slice(0, 11)).toEqual(baseline.map((m) => m.toLowerCase()));
  });

  it('maps members to wire values by the lowercase convention', () => {
    AUDIT_CATEGORY_MEMBERS.forEach((member, index) => {
      expect(AUDIT_CATEGORY_WIRE_VALUES[index]).toBe(member.toLowerCase());
    });
  });

  it('labels the new categories with the §7.4 taxonomy names', () => {
    expect(AUDIT_CATEGORY_LABELS.images).toBe('Images');
    expect(AUDIT_CATEGORY_LABELS.securityandprotocol).toBe('Security & protocol');
    expect(AUDIT_CATEGORY_LABELS.internationalization).toBe('Internationalization');
  });

  it('guards accept the new values and reject unknown ones', () => {
    expect(isAuditCategoryWire('images')).toBe(true);
    expect(isAuditCategoryWire('securityandprotocol')).toBe(true);
    expect(isAuditCategoryWire('internationalization')).toBe(true);
    expect(isAuditCategoryWire('structureddata')).toBe(true);
    expect(isAuditCategoryWire('Security & protocol')).toBe(false);
    expect(isAuditCategoryWire('unknown-category')).toBe(false);
    expect(isAuditCategoryWire(null)).toBe(false);
    expect(isAuditCategoryMember('Images')).toBe(true);
    expect(isAuditCategoryMember('SecurityAndProtocol')).toBe(true);
    expect(isAuditCategoryMember('Internationalization')).toBe(true);
    expect(isAuditCategoryMember('images')).toBe(false);
  });
});

describe('WafChallengeClass mirror (WP-10-A1)', () => {
  it('appends the two §2.3.1 classes without touching baseline tokens', () => {
    expect(WAF_CHALLENGE_CLASS_WIRE_VALUES).toEqual([
      'unknown', 'captcha', 'interstitial', 'botblock', 'managed-challenge', 'rate-limit-soft-block'
    ]);
  });

  it('guards accept the hyphenated spec tokens', () => {
    expect(isWafChallengeClassWire('managed-challenge')).toBe(true);
    expect(isWafChallengeClassWire('rate-limit-soft-block')).toBe(true);
    expect(isWafChallengeClassWire('botblock')).toBe(true);
    expect(isWafChallengeClassWire('managedchallenge')).toBe(false);
    expect(isWafChallengeClassWire('js-interstitial')).toBe(false);
  });
});

describe('capture-mode vocabularies (§5.6.1)', () => {
  it('locks captureMode wire values with the hyphenated non-js token', () => {
    expect(CAPTURE_MODE_WIRE_VALUES).toEqual(['non-js', 'js', 'dual', 'adaptive']);
    expect(isCaptureModeWire('non-js')).toBe(true);
    expect(isCaptureModeWire('js')).toBe(true);
    expect(isCaptureModeWire('dual')).toBe(true);
    expect(isCaptureModeWire('adaptive')).toBe(true);
    expect(isCaptureModeWire('nonJs')).toBe(false);
  });

  it('locks the per-pattern override vocabulary', () => {
    expect(PATTERN_CAPTURE_WIRE_VALUES).toEqual(['non-rendered', 'rendered']);
    expect(isPatternCaptureWire('non-rendered')).toBe(true);
    expect(isPatternCaptureWire('rendered')).toBe(true);
    expect(isPatternCaptureWire('js')).toBe(false);
  });

  it('locks the capture-source vocabulary', () => {
    expect(CAPTURE_SOURCE_WIRE_VALUES).toEqual(['raw', 'rendered', 'both']);
    expect(isCaptureSourceWire('raw')).toBe(true);
    expect(isCaptureSourceWire('rendered')).toBe(true);
    expect(isCaptureSourceWire('both')).toBe(true);
    expect(isCaptureSourceWire('dual')).toBe(false);
  });

  it('appends discovered-by-render and discovered-by-click to the discovery sources', () => {
    expect(DISCOVERY_SOURCE_WIRE_VALUES).toEqual(['seed', 'link', 'sitemap', 'redirect', 'list', 'render', 'click']);
    expect(isDiscoverySourceWire('render')).toBe(true);
    expect(isDiscoverySourceWire('list')).toBe(true);
    // WP-11-A1 (D-028 R1): click discovery (§5.6.4).
    expect(isDiscoverySourceWire('click')).toBe(true);
    expect(isDiscoverySourceWire('crawler')).toBe(false);
  });

  it('appends the network-waterfall, console-log and navigation-inventory artifact kinds without moving baseline kinds', () => {
    expect(CONTENT_ARTIFACT_KIND_WIRE_VALUES).toEqual([
      'body', 'screenshot', 'rendereddom', 'networkwaterfall', 'consolelog', 'navigationinventory', 'robotstxt', 'rendereddatalayer'
    ]);
    expect(isContentArtifactKindWire('networkwaterfall')).toBe(true);
    expect(isContentArtifactKindWire('rendereddom')).toBe(true);
    expect(isContentArtifactKindWire('rendered-dom')).toBe(false);
    // WP-11-A1 (D-028 R3): non-crawlable navigation inventory (§5.6.4/§7.19).
    expect(isContentArtifactKindWire('navigationinventory')).toBe(true);
    expect(isContentArtifactKindWire('navigation-inventory')).toBe(false);
    // WP-12-A1 (D-041/CR-032): fetched robots.txt body (§4.4.1).
    expect(isContentArtifactKindWire('robotstxt')).toBe(true);
    expect(isContentArtifactKindWire('robots-txt')).toBe(false);
  });
});

describe('rendered network waterfall mirror (§5.6.2, CR-031)', () => {
  it('accepts waterfall entries on the render-test response additively', () => {
    const entry: RenderedNetworkEntry = {
      url: 'http://127.0.0.1:47311/assets/hero.jpg',
      resourceType: 'image',
      method: 'GET',
      statusCode: 200,
      mimeType: 'image/jpeg',
      transferredBytes: 204_800,
      encodedDataLength: 204_800,
      timingJson: '{"requestStart":12,"ttfb":40,"end":95}',
      fromCache: false,
      fromServiceWorker: false
    };
    const response: RenderTestResponse = {
      screenshotBase64: null,
      renderedHtml: '<html></html>',
      consoleMessages: [],
      networkWaterfall: [entry]
    };
    expect(response.networkWaterfall?.[0].transferredBytes).toBe(204_800);
    expect(response.networkWaterfall?.[0].fromServiceWorker).toBe(false);

    // Baseline render responses stay valid without a waterfall.
    const baseline: RenderTestResponse = {
      screenshotBase64: null,
      renderedHtml: '<html></html>',
      consoleMessages: []
    };
    expect(baseline.networkWaterfall).toBeUndefined();

    // Unobserved optional facts may be omitted.
    const minimal: RenderedNetworkEntry = {
      url: 'http://127.0.0.1:47311/',
      resourceType: 'document',
      method: 'GET',
      statusCode: 200
    };
    expect(minimal.transferredBytes).toBeUndefined();
    expect(minimal.fromCache).toBeUndefined();
  });
});

describe('IndexabilityFlags mirror (CR-024)', () => {
  it('freezes the baseline bits and appends canonicalElsewhere = 16', () => {
    expect(INDEXABILITY_FLAG_BITS).toEqual({
      none: 0,
      noindex: 1,
      nofollow: 2,
      robotsBlocked: 4,
      nonIndexableStatus: 8,
      canonicalElsewhere: 16
    });
  });

  it('composes flags and applies the search-indexable semantics', () => {
    const flags = INDEXABILITY_FLAG_BITS.noindex | INDEXABILITY_FLAG_BITS.canonicalElsewhere;
    expect(hasIndexabilityFlag(flags, 'canonicalElsewhere')).toBe(true);
    expect(hasIndexabilityFlag(flags, 'noindex')).toBe(true);
    expect(hasIndexabilityFlag(flags, 'nofollow')).toBe(false);
    expect(isSearchIndexableFlagSet(INDEXABILITY_FLAG_BITS.none)).toBe(true);
    expect(isSearchIndexableFlagSet(INDEXABILITY_FLAG_BITS.canonicalElsewhere)).toBe(false);
    expect(isSearchIndexableFlagSet(flags)).toBe(false);
  });
});

describe('FindingRuleKeys mirror (gap 6 + CR-029/CR-030 + phase 10 + phase 11 site types)', () => {
  it('mirrors every new key with its exact stable string', () => {
    expect(FINDING_RULE_KEYS.CrawlerTrapDetected).toBe('crawler-trap.detected');
    expect(FINDING_RULE_KEYS.CanonicalizationSessionSegmentRemoved).toBe('canonicalization.session-segment-removed');
    expect(FINDING_RULE_KEYS.CrawlCookielessRedirectLoop).toBe('crawl.cookieless-redirect-loop');
    expect(FINDING_RULE_KEYS.UaComparisonMaterialDifference).toBe('ua-comparison.material-difference');
    expect(FINDING_RULE_KEYS.RedirectsChain).toBe('redirects.chain');
    expect(FINDING_RULE_KEYS.RedirectsLoop).toBe('redirects.loop');
    expect(FINDING_RULE_KEYS.RedirectsInappropriate).toBe('redirects.inappropriate');
    expect(FINDING_RULE_KEYS.ContentDuplicateTitle).toBe('content.duplicate-title');
    expect(FINDING_RULE_KEYS.ContentDuplicateDescription).toBe('content.duplicate-description');
    expect(FINDING_RULE_KEYS.ContentDuplicateContent).toBe('content.duplicate-content');
    expect(FINDING_RULE_KEYS.UrlSessionParameters).toBe('url.session-parameters');
    expect(FINDING_RULE_KEYS.UrlTrackingParameters).toBe('url.tracking-parameters');
    expect(FINDING_RULE_KEYS.UrlTrailingSlashInconsistency).toBe('url.trailing-slash-inconsistency');
    expect(FINDING_RULE_KEYS.UrlDuplicateUrls).toBe('url.duplicate-urls');
    expect(FINDING_RULE_KEYS.ImageOversized).toBe('image.oversized');
    expect(FINDING_RULE_KEYS.ImageFormat).toBe('image.format');
    expect(FINDING_RULE_KEYS.StructuredDataMissingRecommended).toBe('structured-data.missing-recommended');
    expect(FINDING_RULE_KEYS.RedirectsInappropriateCrossHost).toBe('redirects.inappropriate-cross-host');
    expect(FINDING_RULE_KEYS.RedirectsInappropriateTemporaryStatus).toBe('redirects.inappropriate-temporary-status');
    expect(FINDING_RULE_KEYS.RedirectsInappropriateNonIndexableTarget).toBe('redirects.inappropriate-non-indexable-target');
    expect(FINDING_RULE_KEYS.RedirectsInappropriateHttpsDowngrade).toBe('redirects.inappropriate-https-downgrade');
    expect(FINDING_RULE_KEYS.StructuredDataDeprecatedTerm).toBe('structured-data.deprecated-term');
    expect(FINDING_RULE_KEYS.ContentJavascriptDependentTemplate).toBe('content.javascript-dependent-template');
    expect(FINDING_RULE_KEYS.RenderTitleDelta).toBe('render.title-delta');
    expect(FINDING_RULE_KEYS.RenderCanonicalDelta).toBe('render.canonical-delta');
    expect(FINDING_RULE_KEYS.RenderMetaRobotsDelta).toBe('render.meta-robots-delta');
    expect(FINDING_RULE_KEYS.RenderNoindexDelta).toBe('render.noindex-delta');
    expect(FINDING_RULE_KEYS.RenderServiceWorkerRegistered).toBe('render.service-worker-registered');
    // WP-11-A1 (D-028 R2): site-type rules (§7.19).
    expect(FINDING_RULE_KEYS.SpaHashRoute).toBe('spa.hash-route');
    expect(FINDING_RULE_KEYS.RedirectClientSide).toBe('redirect.client-side');
    expect(FINDING_RULE_KEYS.NavigationPostback).toBe('navigation.postback');
    expect(FINDING_RULE_KEYS.PerformanceViewstateWeight).toBe('performance.viewstate-weight');
  });

  it('keeps the baseline keys frozen and the catalog duplicate-free', () => {
    expect(FINDING_RULE_KEYS.WafChallengeDetected).toBe('waf-challenge-detected');
    expect(FINDING_RULE_KEYS.RedirectMatrixPass).toBe('redirect-matrix.pass');
    expect(FINDING_RULE_KEYS.HreflangHeaderHtmlConflict).toBe('hreflang.header-html-conflict');
    // AH-25: the rule-key taxonomy is OPEN (new rules are additive), so the size is a
    // MIN ratchet, not an exact count: the catalog may grow, but a key may never
    // silently disappear. Raise the baseline only after reviewing the removal.
    // The exact mirror of the backend catalog is locked by
    // FrontendMirrorParityTests.FindingRuleKeysMirrorMatchesTheLockedCatalog.
    expect(FINDING_RULE_KEY_VALUES.length).toBeGreaterThanOrEqual(FINDING_RULE_KEY_BASELINE);
    expect(new Set(FINDING_RULE_KEY_VALUES).size).toBe(FINDING_RULE_KEY_VALUES.length);
    for (const key of FINDING_RULE_KEY_VALUES) {
      expect(key).toMatch(/^[a-z0-9]+(?:[.-][a-z0-9]+)*$/);
    }
  });

  it('recognizes mirrored keys while the taxonomy stays open', () => {
    expect(isKnownFindingRuleKey('redirects.inappropriate-https-downgrade')).toBe(true);
    expect(isKnownFindingRuleKey('render.noindex-delta')).toBe(true);
    expect(isKnownFindingRuleKey('future.unlisted-key')).toBe(false);
  });
});

describe('configuration wire shapes accept the additive fields', () => {
  const baselineConfiguration: AuditConfiguration = {
    id: '7',
    projectId: '3',
    name: 'Baseline',
    description: null,
    createdAt: '2026-11-19T00:00:00Z',
    updatedAt: '2026-11-19T00:00:00Z',
    startUrls: ['http://127.0.0.1:47311/'],
    limits: {},
    aimd: { initialRateR0: 2, alpha: 0.5, beta: 0.5, kappa: 4, ewmaTtfbWeight: 0.2 },
    rendering: { enabled: false },
    respectRobotsTxt: true
  };

  it('stays valid without any capture fields (additive optionality)', () => {
    expect(baselineConfiguration.captureMode).toBeUndefined();
    expect(baselineConfiguration.captureSettings).toBeUndefined();
    expect(baselineConfiguration.redirectChecks).toBeUndefined();
  });

  it('accepts captureMode, captureSettings and redirectChecks on read/create/update', () => {
    const read: AuditConfiguration = {
      ...baselineConfiguration,
      captureMode: 'adaptive',
      captureSettings: {
        adaptiveSampleSizePerGroup: 4,
        materialChangeWordCountThreshold: 0.2,
        dualStorageWarningThresholdBytes: 1_073_741_824,
        renderWaitQuietMs: 500,
        renderWaitHardCapMs: 20_000,
        renderingPoolSize: null,
        patternOverrides: [{ pattern: '/blog/*', capture: 'rendered' }]
      },
      redirectChecks: { crossHost: true, temporaryStatus: true, nonIndexableTarget: true, httpsDowngrade: false }
    };
    const create: ConfigurationCreateRequest = {
      name: 'Dual probe',
      startUrls: ['http://127.0.0.1:47311/'],
      captureMode: 'dual',
      captureSettings: { patternOverrides: [{ pattern: '/product/*', capture: 'non-rendered' }] },
      redirectChecks: { httpsDowngrade: false }
    };
    const update: ConfigurationUpdateRequest = {
      captureMode: 'js',
      captureSettings: null,
      redirectChecks: null
    };
    expect(isCaptureModeWire(read.captureMode)).toBe(true);
    expect(read.captureSettings?.patternOverrides?.[0].capture).toBe('rendered');
    expect(read.redirectChecks?.httpsDowngrade).toBe(false);
    expect(create.captureMode).toBe('dual');
    expect(update.captureMode).toBe('js');
    // Null documents restore the defaults (all redirect checks on, engine knobs).
    expect(update.redirectChecks).toBeNull();
  });

  it('accepts hashRouteMode and clickDiscovery on read/create/update (WP-11-A1)', () => {
    // Absent/null preserves the stored value; hash-route defaults off (§7.19).
    expect(baselineConfiguration.hashRouteMode).toBeUndefined();
    expect(baselineConfiguration.clickDiscovery).toBeUndefined();

    const read: AuditConfiguration = {
      ...baselineConfiguration,
      hashRouteMode: true,
      clickDiscovery: {
        enabled: true,
        perPageClickBudget: 25,
        safetyExclusions: ['logout', 'delete', 'place bet', 'checkout']
      }
    };
    const create: ConfigurationCreateRequest = {
      name: 'SPA probe',
      startUrls: ['http://127.0.0.1:47311/'],
      hashRouteMode: true,
      clickDiscovery: { enabled: true, perPageClickBudget: 10 }
    };
    const update: ConfigurationUpdateRequest = {
      hashRouteMode: false,
      clickDiscovery: null
    };
    expect(read.hashRouteMode).toBe(true);
    expect(read.clickDiscovery?.safetyExclusions).toContain('place bet');
    expect(create.clickDiscovery?.perPageClickBudget).toBe(10);
    expect(create.clickDiscovery?.safetyExclusions).toBeUndefined();
    expect(update.hashRouteMode).toBe(false);
    // Null document preserves the stored click-discovery settings (absent/null semantics).
    expect(update.clickDiscovery).toBeNull();
  });

  it('accepts the additive consent-state definitions (§14.2.1, WP-11-A2)', () => {
    expect(CONSENT_STATE_WIRE_VALUES).toEqual(['none', 'accepted', 'rejected']);
    for (const token of CONSENT_STATE_WIRE_VALUES) {
      expect(isConsentStateWire(token)).toBe(true);
    }
    expect(isConsentStateWire('dismissed')).toBe(false);

    const consentStates: ConsentStates = {
      states: ['none', 'accepted', 'rejected'],
      platformSelectors: [{ platform: 'Cookiebot', acceptSelector: '#accept', rejectSelector: '#reject' }],
      sampleSize: 20,
      sampleEveryUrl: false
    };
    const create: ConfigurationCreateRequest = {
      name: 'Fixture consent states',
      startUrls: ['http://127.0.0.1:47311/'],
      consent: { consentModeV2Enabled: false, beaconDetectionEnabled: false, consentStates }
    };
    const update: ConfigurationUpdateRequest = {
      consent: { consentModeV2Enabled: false, beaconDetectionEnabled: false, consentStates }
    };
    expect(create.consent?.consentStates).toEqual(consentStates);
    expect(update.consent?.consentStates).toEqual(consentStates);
    // Absent/null preserves the stored value (carrier semantics).
    const preserve: ConfigurationUpdateRequest = { consent: { consentModeV2Enabled: false, beaconDetectionEnabled: false, consentStates: null } };
    expect(preserve.consent?.consentStates).toBeNull();
  });

  it('accepts captureSource and discoverySource on URL rows', () => {
    const row: UrlRecordSummary = {
      id: 'u1',
      canonicalUrl: 'http://127.0.0.1:47311/pages/js-content.html',
      statusCode: 200,
      statusClass: '2xx',
      contentType: 'text/html',
      depth: 1,
      indexable: true,
      title: null,
      captureSource: 'both',
      discoverySource: 'render'
    };
    expect(isCaptureSourceWire(row.captureSource)).toBe(true);
    expect(isDiscoverySourceWire(row.discoverySource)).toBe(true);
    const baselineRow: UrlRecordSummary = { ...row, captureSource: undefined, discoverySource: undefined };
    expect(baselineRow.captureSource).toBeUndefined();
  });
});

describe('rendered-artifact mirrors (WP-10-A2, D-023)', () => {
  it('accepts the consolelog artifact kind and rejects hyphenated drift', () => {
    expect(CONTENT_ARTIFACT_KIND_WIRE_VALUES).toContain('consolelog');
    expect(isContentArtifactKindWire('consolelog')).toBe(true);
    expect(isContentArtifactKindWire('console-log')).toBe(false);
    expect(isContentArtifactKindWire('consoleLog')).toBe(false);
  });

  it('carries renderBrowser on audit and URL wire rows additively', () => {
    const browser: RenderBrowser = { product: 'Chrome', version: '141.0.7390.54' };
    const row: UrlRecordSummary = {
      id: 'u1',
      canonicalUrl: 'http://127.0.0.1:47311/pages/late-meta.html',
      statusCode: 200,
      statusClass: '2xx',
      contentType: 'text/html',
      depth: 1,
      indexable: true,
      title: null,
      renderBrowser: browser
    };
    expect(row.renderBrowser?.product).toBe('Chrome');

    const audit: AuditSummary = {
      id: 'a1',
      projectId: 'p1',
      configurationId: 'c1',
      state: 'completed',
      phase: 'finished',
      startedAt: '2026-11-23T00:00:00Z',
      completedAt: '2026-11-23T00:05:00Z',
      counters: { queued: 1, fetched: 1, error: 0, blocked: 0 },
      renderBrowser: browser
    };
    expect(audit.renderBrowser?.version).toBe('141.0.7390.54');

    // Non-rendered records: absent or null, never a fabricated identity.
    const baselineRow: UrlRecordSummary = { ...row, renderBrowser: null };
    expect(baselineRow.renderBrowser).toBeNull();
    const absentRow: UrlRecordSummary = { ...row, renderBrowser: undefined };
    expect(absentRow.renderBrowser).toBeUndefined();
  });

  it('accepts the URL-artifacts response with every stored artifact kind', () => {
    const response: UrlArtifactsResponse = {
      renderedDom: '<html></html>',
      screenshotBase64: 'iVBORw0KGgo=',
      consoleMessages: [{ level: 'warn', text: 'deprecated API', timestamp: null }],
      networkWaterfall: [
        { url: 'http://127.0.0.1:47311/app.js', resourceType: 'script', method: 'GET', statusCode: 200 }
      ],
      captureSource: 'rendered',
      renderBrowser: { product: 'Chrome', version: '141.0.7390.54' }
    };
    expect(isCaptureSourceWire(response.captureSource)).toBe(true);
    expect(response.consoleMessages?.[0].level).toBe('warn');
    expect(response.networkWaterfall?.[0].statusCode).toBe(200);
    expect(response.renderBrowser?.product).toBe('Chrome');
  });
});
describe('robots resilience and crawl-input mirrors (WP-12-A1, D-041/CR-032)', () => {
  it('appends the unreachable governance verdict and locks the policy tokens', () => {
    // C# mirror: GovernanceVerdict.Unreachable appended after deny = 2.
    expect(GOVERNANCE_VERDICT_WIRE_VALUES).toEqual(['unspecified', 'allow', 'deny', 'unreachable']);
    expect(isGovernanceVerdictWire('unreachable')).toBe(true);
    expect(isGovernanceVerdictWire('blocked')).toBe(false);
    expect(ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES).toEqual(['crawl-and-flag', 'skip-host']);
    expect(isRobotsUnreachablePolicyWire('crawl-and-flag')).toBe(true);
    expect(isRobotsUnreachablePolicyWire('skip-host')).toBe(true);
    expect(isRobotsUnreachablePolicyWire('crawlandflag')).toBe(false);
  });

  it('mirrors indexability.robots-unreachable in the finding rule keys', () => {
    expect(FINDING_RULE_KEYS.IndexabilityRobotsUnreachable).toBe('indexability.robots-unreachable');
    expect(isKnownFindingRuleKey('indexability.robots-unreachable')).toBe(true);
  });

  it('accepts robotsPolicy and sitemapSeeds on configuration read/create/update', () => {
    const fields = { robotsPolicy: 'skip-host', sitemapSeeds: ['http://127.0.0.1:47311/sitemap.xml'] } as const;
    const create: ConfigurationCreateRequest = { name: 'robots', startUrls: ['http://127.0.0.1:47311/'], ...fields };
    const update: ConfigurationUpdateRequest = { robotsPolicy: 'crawl-and-flag', sitemapSeeds: [] };
    const read = { robotsPolicy: 'skip-host', sitemapSeeds: ['http://127.0.0.1:47311/sitemap.xml'] } as Pick<AuditConfiguration, 'robotsPolicy' | 'sitemapSeeds'>;
    expect(create.robotsPolicy).toBe('skip-host');
    expect(update.sitemapSeeds).toEqual([]);
    expect(read.sitemapSeeds?.[0]).toBe('http://127.0.0.1:47311/sitemap.xml');

    // Absent members preserve the stored/default behaviour.
    const defaults: ConfigurationUpdateRequest = {};
    expect(defaults.robotsPolicy).toBeUndefined();
    expect(defaults.sitemapSeeds).toBeUndefined();
  });

  it('accepts listBounded on audit start and runWithoutRobotsRules on audit detail', () => {
    const start: AuditStartRequest = {
      configurationId: 'config-1',
      urlList: ['http://127.0.0.1:47311/'],
      listBounded: true
    };
    expect(start.listBounded).toBe(true);

    const summary: AuditSummary = {
      id: 'audit-1',
      projectId: 'project-1',
      configurationId: 'config-1',
      state: 'completed',
      phase: 'finished',
      startedAt: '2026-12-12T10:00:00Z',
      completedAt: '2026-12-12T10:01:00Z',
      counters: { queued: 0, fetched: 1, error: 0, blocked: 0 }
    };
    const detail: AuditDetail = {
      ...summary,
      elapsedSeconds: 60,
      throughputPerSecond: 0.0167,
      estimatedRemainderSeconds: null,
      runWithoutRobotsRules: true
    };
    expect(detail.runWithoutRobotsRules).toBe(true);

    // Baseline rows stay valid without the additive members.
    const baseline: AuditDetail = { ...summary, elapsedSeconds: 1, throughputPerSecond: 1, estimatedRemainderSeconds: null };
    expect(baseline.runWithoutRobotsRules).toBeUndefined();
    const baselineStart: AuditStartRequest = { configurationId: 'config-1' };
    expect(baselineStart.listBounded).toBeUndefined();
  });
});
