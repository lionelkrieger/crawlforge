/**
 * The 13 configuration-editor tab panels (WP-09-07, UI-04).
 *
 * Binding map (form model → engine consumption):
 *  - Scope / Rules / Directives / Resources / Authentication and cookies →
 *    `scopeRules` document (CrawlScopeConfigParser, scope_rules_json).
 *  - Crawl as and capture → `scopeRules.userAgent` + `userAgentComparison`,
 *    wire `respectRobotsTxt` / `virtualRobotsTxt`, and the LIVE §5.6.1 capture
 *    controls → wire `captureMode` / `captureSettings` (WP-10-04 wiring;
 *    rendering.enabled follows the mode).
 *  - Limits → wire `limits` (null = unlimited) + `aimd` (§3.8 form group).
 *  - Analysis categories → `enabledCategories` (scoring snapshot convention)
 *    + the four CR-029 redirect toggles → wire `redirectChecks` (WP-10-05).
 *  - Click discovery and site types → wire `hashRouteMode` + `clickDiscovery`
 *    (WP-11-A1); the remaining §7.19 site-type rules are always-on detections
 *    shown read-only (D-033). Consent states → wire `consent.consentStates`
 *    (WP-11-A2) + the detection bools (WP-11-04 live controls). Thresholds /
 *    Extraction / zone weights → phase 12 (disabled-with-note, CR-022).
 *
 * @module surfaces/project/editorPanels
 */

import { useState } from 'react';
import { ActionIcon, Badge, Button, Checkbox, Group, NativeSelect, NumberInput, Select, Stack, Switch, Text, Textarea, TextInput } from '@mantine/core';
import type { CaptureModeWire, PatternCaptureWire, RobotsUnreachablePolicyWire } from '../../contracts/api/vocabulary';
import type { ConsentPlatformSelector } from '../../contracts/api/projects';
import type { CaptureSettingsFormValue, ConfigurationFormValue, ScopeRulesDocument } from './configurationModel';
import {
  ANALYSIS_CATEGORIES,
  CRAWL_AS_PRESETS,
  joinLines,
  presetFromUserAgent,
  REDIRECT_CHECK_CASES,
  ROBOTS_POLICY_OPTIONS,
  splitLines,
  toggleCategory,
  toggleRedirectCheck,
  userAgentForPreset,
  validateAimd
} from './configurationModel';
import {
  CONSENT_STATES,
  CONSENT_STATE_LABELS,
  DEFAULT_CONSENT_SAMPLE_SIZE,
  DEFAULT_PER_PAGE_CLICK_BUDGET,
  toggleConsentState
} from '../sitetypes/siteTypeModel';
import { BUILT_IN_SAFETY_EXCLUSIONS, SITE_TYPE_RULES } from '../sitetypes/siteTypeRules';
import { DisabledSection, FieldSection, KeyValueEditor, LaterPhaseSection, LimitField, PatternListField, SitemapSeedsEditor, ToggleRow } from './editorFields';
import { ListModePanel } from './ListModePanel';

/** Panel props: the whole form value + a whole-value change callback. */
export interface PanelProps {
  readonly value: ConfigurationFormValue;
  readonly onChange: (next: ConfigurationFormValue) => void;
}

/** Shallow-merges one scope-rules group into the form value. */
function withScope<K extends keyof ScopeRulesDocument>(value: ConfigurationFormValue, group: K, patch: Partial<ScopeRulesDocument[K]>): ConfigurationFormValue {
  return { ...value, scopeRules: { ...value.scopeRules, [group]: { ...value.scopeRules[group], ...patch } } };
}

// ── 1. Scope (default tab; >3 inputs) ───────────────────────────────────────

export function ScopePanel({ value, onChange }: PanelProps) {
  const scope = value.scopeRules.scope;
  return (
    <Stack gap="md" data-testid="config-panel-scope">
      <Textarea
        label="Start URLs"
        description="One URL per line. The crawl seeds; sitemaps and robots directives extend discovery."
        value={value.startUrls.join('\n')}
        placeholder="https://example.com/"
        autosize
        minRows={3}
        onChange={(event) => onChange({ ...value, startUrls: event.currentTarget.value.split(/\r?\n/).map((line) => line.trim()).filter((line) => line.length > 0) })}
        data-testid="config-start-urls"
      />
      <ListModePanel value={value.listMode} onChange={(next) => onChange({ ...value, listMode: next })} />
      <Select
        label="Host scope"
        description="Which hosts are in scope relative to the seeds."
        value={scope.mode}
        allowDeselect={false}
        data={[
          { value: 'hostOnly', label: 'Host only (exact seed hosts)' },
          { value: 'includeSubdomains', label: 'Include subdomains' },
          { value: 'wholeDomain', label: 'Whole registered domain' }
        ]}
        onChange={(next) => onChange(withScope(value, 'scope', { mode: (next ?? 'hostOnly') as typeof scope.mode }))}
        data-testid="config-scope-mode"
      />
      <PatternListField
        label="Include patterns"
        description="Regular expressions; a URL must match at least one when the list is non-empty."
        lines={scope.includePatterns}
        onChange={(next) => onChange(withScope(value, 'scope', { includePatterns: next }))}
        testid="config-include-patterns"
        placeholder="/products/.*"
      />
      <PatternListField
        label="Exclude patterns"
        description="Regular expressions evaluated after inclusion; any match skips the URL."
        lines={scope.excludePatterns}
        onChange={(next) => onChange(withScope(value, 'scope', { excludePatterns: next }))}
        testid="config-exclude-patterns"
        placeholder="/cart/.*"
      />
      <PatternListField
        label="Path prefixes"
        description="When non-empty the URL path must start with at least one prefix."
        lines={scope.pathPrefixes}
        onChange={(next) => onChange(withScope(value, 'scope', { pathPrefixes: next }))}
        testid="config-path-prefixes"
        placeholder="/docs/"
      />
      <PatternListField
        label="Asset domains"
        description="CDN hosts treated as internal for resource fetching."
        lines={scope.assetDomains}
        onChange={(next) => onChange(withScope(value, 'scope', { assetDomains: next }))}
        testid="config-asset-domains"
        placeholder="cdn.example.com"
      />
      <ToggleRow
        label="Check external links"
        description="Probe external link status without crawling beyond them."
        checked={scope.checkExternalLinks}
        onChange={(next) => onChange(withScope(value, 'scope', { checkExternalLinks: next }))}
        testid="config-check-external-links"
      />
      <NumberInput
        label="Regex timeout (ms)"
        description="Bounded pattern-evaluation timeout per URL."
        value={scope.regexTimeoutMs}
        allowDecimal={false}
        onChange={(next) => onChange(withScope(value, 'scope', { regexTimeoutMs: typeof next === 'number' ? next : 250 }))}
        data-testid="config-regex-timeout"
      />
    </Stack>
  );
}

// ── 2. Crawl as and capture ─────────────────────────────────────────────────

export function CrawlAsPanel({ value, onChange }: PanelProps) {
  const userAgent = value.scopeRules.userAgent;
  const comparison = value.scopeRules.userAgentComparison;
  const rendering = value.rendering;
  const captureSettings = value.captureSettings;
  const setCaptureSettings = (patch: Partial<CaptureSettingsFormValue>) =>
    onChange({ ...value, captureSettings: { ...captureSettings, ...patch } });
  return (
    <Stack gap="md" data-testid="config-panel-crawl-as">
      <FieldSection title="Crawl identity" note="Presets bundle the user agent (§8.8); the custom string wins over the preset.">
        <Select
          label="Crawl as"
          value={presetFromUserAgent(userAgent)}
          allowDeselect={false}
          data={[...CRAWL_AS_PRESETS]}
          onChange={(next) => onChange({ ...value, scopeRules: { ...value.scopeRules, userAgent: userAgentForPreset((next ?? 'CrawlForge default') as typeof CRAWL_AS_PRESETS[number], userAgent) } })}
          data-testid="config-crawl-as-preset"
        />
        <TextInput
          label="Custom user agent"
          description="Overrides the preset identity when non-empty."
          value={userAgent.customUserAgent ?? ''}
          onChange={(event) => onChange(withScope(value, 'userAgent', { customUserAgent: event.currentTarget.value || null }))}
          data-testid="config-custom-user-agent"
        />
        <ToggleRow
          label="Simulate Googlebot Smartphone"
          description="Send the bundled Googlebot Smartphone identity instead of the crawler identity."
          checked={userAgent.simulateGooglebot}
          onChange={(next) => onChange(withScope(value, 'userAgent', { simulateGooglebot: next }))}
          testid="config-simulate-googlebot"
        />
      </FieldSection>
      <FieldSection title="Robots handling">
        <ToggleRow
          label="Respect robots.txt"
          description="Fetch, cache per host and obey allow/disallow rules and crawl-delay."
          checked={value.respectRobotsTxt}
          onChange={(next) => onChange({ ...value, respectRobotsTxt: next })}
          testid="config-respect-robots"
        />
        <NativeSelect
          label="Unreachable robots.txt policy"
          description="§4.4.1: crawl-and-flag backs off, records a Critical finding and keeps crawling the host; skip-host stops the host instead. Applies only when robots.txt cannot be fetched (5xx/429/network)."
          value={value.robotsPolicy ?? 'crawl-and-flag'}
          data={[...ROBOTS_POLICY_OPTIONS]}
          onChange={(event) => onChange({ ...value, robotsPolicy: event.currentTarget.value as RobotsUnreachablePolicyWire })}
          data-testid="config-robots-policy"
        />
        <Textarea
          label="Virtual robots.txt"
          description="Applied when the target serves no robots.txt."
          value={value.virtualRobotsTxt ?? ''}
          autosize
          minRows={2}
          onChange={(event) => onChange({ ...value, virtualRobotsTxt: event.currentTarget.value || null })}
          data-testid="config-virtual-robots"
        />
      </FieldSection>
      <FieldSection title="User-agent comparison (§5.15)" note="Fetch a sample both as Googlebot Smartphone and as a standard Chrome browser.">
        <ToggleRow
          label="Enable comparison"
          checked={comparison.enabled}
          onChange={(next) => onChange(withScope(value, 'userAgentComparison', { enabled: next }))}
          testid="config-ua-comparison-enabled"
        />
        <LimitField
          label="Comparison sample size"
          description="Unlimited compares every URL; the default sample is 50."
          value={comparison.sampleSize}
          onChange={(next) => onChange(withScope(value, 'userAgentComparison', { sampleSize: next }))}
          testid="config-ua-comparison-sample"
          overrideDefault={50}
        />
      </FieldSection>
      <FieldSection
        title="Capture mode"
        note="§5.6.1 — how each in-scope page is captured. Non-JS fetches plain HTTP; JS renders every page; dual stores both captures and compares; adaptive samples per URL-pattern group and switches on material change."
        testid="config-rendering-section"
      >
        <NativeSelect
          label="Capture mode"
          value={value.captureMode}
          data={[
            { value: 'non-js', label: 'Non-JS (plain HTTP)' },
            { value: 'js', label: 'JS (render every page)' },
            { value: 'dual', label: 'Dual (raw + rendered)' },
            { value: 'adaptive', label: 'Adaptive (sampled rendering)' }
          ]}
          onChange={(event) => {
            const mode = event.currentTarget.value as CaptureModeWire;
            // Rendering-dependent modes enable the rendering pipeline; the
            // engine pre-flight resolves a local browser before crawling.
            onChange({ ...value, captureMode: mode, rendering: { ...rendering, enabled: mode !== 'non-js' } });
          }}
          data-testid="config-capture-mode"
        />
        {value.captureMode === 'adaptive' && (
          <>
            <NumberInput
              label="Adaptive sample size"
              description="URLs sampled per URL-path-pattern group (spec range 3–5)."
              value={captureSettings.adaptiveSampleSize}
              min={3}
              max={5}
              onChange={(next) => setCaptureSettings({ adaptiveSampleSize: typeof next === 'number' ? next : 4 })}
              data-testid="config-capture-adaptive-sample-size"
            />
            <NumberInput
              label="Material-change threshold (%)"
              description="Visible word-count change fraction that switches a group to rendered capture."
              value={captureSettings.materialThresholdPercent}
              min={1}
              max={100}
              onChange={(next) => setCaptureSettings({ materialThresholdPercent: typeof next === 'number' ? next : 20 })}
              data-testid="config-capture-material-threshold"
            />
          </>
        )}
        {value.captureMode === 'dual' && (
          <NumberInput
            label="Dual storage warning threshold (bytes)"
            description="Warn only — no hard cap. Stored captures above this total raise a warning finding."
            value={captureSettings.dualStorageThresholdBytes}
            min={0}
            step={1048576}
            onChange={(next) => setCaptureSettings({ dualStorageThresholdBytes: typeof next === 'number' ? next : 1073741824 })}
            data-testid="config-capture-dual-storage-threshold"
          />
        )}
        <NumberInput
          label="Render wait quiet period (ms)"
          description="Network/DOM quiet window before a render is considered settled."
          value={captureSettings.renderWaitQuietMs}
          min={0}
          onChange={(next) => setCaptureSettings({ renderWaitQuietMs: typeof next === 'number' ? next : 500 })}
          data-testid="config-capture-render-wait-quiet-ms"
        />
        <NumberInput
          label="Render wait hard cap (ms)"
          description="Maximum render duration regardless of activity."
          value={captureSettings.renderWaitHardCapMs}
          min={1000}
          onChange={(next) => setCaptureSettings({ renderWaitHardCapMs: typeof next === 'number' ? next : 20000 })}
          data-testid="config-capture-render-wait-hard-cap-ms"
        />
        <NumberInput
          label="Rendering pool size"
          description="Concurrent Chromium contexts. Empty = auto (half logical processors, minimum 2)."
          value={captureSettings.renderingPoolSize ?? ''}
          min={1}
          onChange={(next) => setCaptureSettings({ renderingPoolSize: typeof next === 'number' ? next : null })}
          data-testid="config-capture-rendering-pool-size"
        />
        <Stack gap="xs" data-testid="config-capture-pattern-overrides">
          <Text size="sm" fw={500}>Per-pattern overrides</Text>
          <Text size="xs" c="dimmed">Explicit pattern rules win over adaptive switching and apply on top of every mode.</Text>
          {captureSettings.patternOverrides.map((override, index) => (
            <Group key={index} gap="xs" align="flex-end" wrap="nowrap">
              <TextInput
                label="Pattern"
                placeholder="/blog/*"
                value={override.pattern}
                onChange={(event) => setCaptureSettings({
                  patternOverrides: captureSettings.patternOverrides.map((row, i) => i === index ? { ...row, pattern: event.currentTarget.value } : row)
                })}
                data-testid={`config-capture-override-pattern-${index}`}
                style={{ flex: 1 }}
              />
              <NativeSelect
                label="Capture"
                value={override.capture}
                data={[
                  { value: 'rendered', label: 'Rendered' },
                  { value: 'non-rendered', label: 'Non-rendered' }
                ]}
                onChange={(event) => setCaptureSettings({
                  patternOverrides: captureSettings.patternOverrides.map((row, i) => i === index ? { ...row, capture: event.currentTarget.value as PatternCaptureWire } : row)
                })}
                data-testid={`config-capture-override-capture-${index}`}
              />
              <Button
                variant="subtle"
                color="red"
                onClick={() => setCaptureSettings({ patternOverrides: captureSettings.patternOverrides.filter((_, i) => i !== index) })}
                data-testid={`config-capture-override-remove-${index}`}
              >
                Remove
              </Button>
            </Group>
          ))}
          <Button
            variant="light"
            onClick={() => setCaptureSettings({ patternOverrides: [...captureSettings.patternOverrides, { pattern: '', capture: 'rendered' }] })}
            data-testid="config-capture-override-add"
          >
            Add override
          </Button>
        </Stack>
        <TextInput
          label="Device profile"
          description="desktop, mobile, or tablet — the emulated viewport/identity for rendered captures."
          value={rendering.deviceProfile ?? ''}
          onChange={(event) => onChange({ ...value, rendering: { ...rendering, deviceProfile: event.currentTarget.value || null } })}
          data-testid="config-rendering-device"
        />
        <ToggleRow
          label="Infinite scroll"
          description="Drive scroll-to-bottom loading before capture."
          checked={rendering.infiniteScroll ?? false}
          onChange={(next) => onChange({ ...value, rendering: { ...rendering, infiniteScroll: next } })}
          testid="config-rendering-infinite-scroll"
        />
        <ToggleRow
          label="Capture console"
          description="Record browser console messages during renders."
          checked={rendering.captureConsole ?? false}
          onChange={(next) => onChange({ ...value, rendering: { ...rendering, captureConsole: next } })}
          testid="config-rendering-capture-console"
        />
      </FieldSection>
    </Stack>
  );
}

// ── 3. Limits ───────────────────────────────────────────────────────────────

export function LimitsPanel({ value, onChange }: PanelProps) {
  const aimdErrors = validateAimd(value.aimd);
  const setAimd = (patch: Partial<typeof value.aimd>) => onChange({ ...value, aimd: { ...value.aimd, ...patch } });
  const number = (next: string | number, fallback: number) => (typeof next === 'number' ? next : fallback);
  return (
    <Stack gap="md" data-testid="config-panel-limits">
      <FieldSection title="Crawl ceilings" note="Unlimited by default (null sentinel). Overrides are explicit and never clamped; a running audit keeps its starting snapshot.">
        <LimitField
          label="Total page ceiling"
          description="Maximum URLs fetched in one audit."
          value={value.limits.maxUrls}
          onChange={(next) => onChange({ ...value, limits: { ...value.limits, maxUrls: next } })}
          testid="config-limit-max-urls"
        />
        <LimitField
          label="Crawl depth ceiling"
          description="Maximum link hops from any seed URL."
          value={value.limits.maxDepth}
          onChange={(next) => onChange({ ...value, limits: { ...value.limits, maxDepth: next } })}
          testid="config-limit-max-depth"
          overrideDefault={10}
        />
        <LimitField
          label="Audit duration ceiling (seconds)"
          description="Optional wall-clock cap for an audit."
          value={value.limits.maxDurationSeconds}
          onChange={(next) => onChange({ ...value, limits: { ...value.limits, maxDurationSeconds: next } })}
          testid="config-limit-max-duration"
          overrideDefault={3600}
        />
        <LimitField
          label="Response size ceiling (bytes)"
          description="Maximum bytes accepted per response."
          value={value.limits.maxResponseBytes}
          onChange={(next) => onChange({ ...value, limits: { ...value.limits, maxResponseBytes: next } })}
          testid="config-limit-max-response-bytes"
          overrideDefault={5_000_000}
        />
      </FieldSection>
      <FieldSection title="AIMD auto-adaptive politeness" note="Per-host rate and concurrency adapt from TTFB and response health (FS-CRAWL-002 §3). Validation mirrors §4.3.">
        <NumberInput
          label="Initial rate R0 (requests/sec)"
          value={value.aimd.initialRateR0}
          onChange={(next) => setAimd({ initialRateR0: number(next, 2) })}
          error={aimdErrors.initialRateR0}
          data-testid="config-aimd-r0"
        />
        <NumberInput
          label="Additive increase alpha"
          value={value.aimd.alpha}
          onChange={(next) => setAimd({ alpha: number(next, 0.5) })}
          error={aimdErrors.alpha}
          data-testid="config-aimd-alpha"
        />
        <NumberInput
          label="Multiplicative decrease beta"
          description="Must be in (0, 1)."
          value={value.aimd.beta}
          onChange={(next) => setAimd({ beta: number(next, 0.5) })}
          error={aimdErrors.beta}
          data-testid="config-aimd-beta"
        />
        <NumberInput
          label="Concurrency cap kappa"
          description="Maximum simultaneous fetch workers per host."
          value={value.aimd.kappa}
          allowDecimal={false}
          onChange={(next) => setAimd({ kappa: number(next, 4) })}
          error={aimdErrors.kappa}
          data-testid="config-aimd-kappa"
        />
        <NumberInput
          label="EWMA TTFB weight"
          description="Smoothing weight in (0, 1]."
          value={value.aimd.ewmaTtfbWeight}
          onChange={(next) => setAimd({ ewmaTtfbWeight: number(next, 0.2) })}
          error={aimdErrors.ewmaTtfbWeight}
          data-testid="config-aimd-ewma"
        />
      </FieldSection>
      <DisabledSection
        title="Additional ceilings"
        note="Per-domain page ceiling, URL throughput ceiling, request timeout, retry budget and redirect hop ceiling are enforced by the engine today; per-configuration fields await the WP-09-06 DTO extension (handoff)."
        testid="config-limits-pending"
      >
        <NumberInput label="Per-domain page ceiling" placeholder="Unlimited" data-testid="config-limit-per-domain" disabled />
        <NumberInput label="URL throughput ceiling (URLs/sec)" placeholder="Unlimited" data-testid="config-limit-throughput" disabled />
        <NumberInput label="Request timeout (seconds)" placeholder="Engine default" data-testid="config-limit-timeout" disabled />
        <NumberInput label="Retry budget" placeholder="Engine default" data-testid="config-limit-retries" disabled />
        <NumberInput label="Redirect hop ceiling" placeholder="Engine default (20)" data-testid="config-limit-redirect-hops" disabled />
      </DisabledSection>
    </Stack>
  );
}

// ── 4. Rules ────────────────────────────────────────────────────────────────

export function RulesPanel({ value, onChange }: PanelProps) {
  const canonicalization = value.scopeRules.canonicalization;
  const rules = value.rewrite?.rules ?? [];
  const mappings = value.rewrite?.hostMappings ?? [];
  const [ruleRows, setRuleRows] = useState(() => rules.map((rule) => ({ ...rule })));
  const [mappingRows, setMappingRows] = useState(() => mappings.map((mapping) => ({ ...mapping })));

  const emitRewrite = (nextRules: typeof ruleRows, nextMappings: typeof mappingRows) => {
    setRuleRows(nextRules);
    setMappingRows(nextMappings);
    onChange({
      ...value,
      rewrite: {
        rules: nextRules.filter((rule) => rule.pattern.trim().length > 0).map((rule) => ({ pattern: rule.pattern, replacement: rule.replacement, enabled: rule.enabled ?? true })),
        hostMappings: nextMappings.filter((mapping) => mapping.fromHost.trim().length > 0).map((mapping) => ({ fromHost: mapping.fromHost, toHost: mapping.toHost }))
      }
    });
  };

  return (
    <Stack gap="md" data-testid="config-panel-rules">
      <FieldSection title="URL canonicalization (§5.2)">
        <Select
          label="Query parameter policy"
          value={canonicalization.queryPolicy}
          allowDeselect={false}
          data={[
            { value: 'keepAll', label: 'Keep all parameters' },
            { value: 'keepWhitelist', label: 'Keep whitelisted only' },
            { value: 'stripAll', label: 'Strip all parameters' }
          ]}
          onChange={(next) => onChange(withScope(value, 'canonicalization', { queryPolicy: (next ?? 'keepAll') as typeof canonicalization.queryPolicy }))}
          data-testid="config-query-policy"
        />
        <PatternListField
          label="Query whitelist"
          description="Parameter names kept under the whitelist policy."
          lines={canonicalization.queryWhitelist}
          onChange={(next) => onChange(withScope(value, 'canonicalization', { queryWhitelist: next }))}
          testid="config-query-whitelist"
          placeholder="page"
        />
        <Select
          label="Trailing slash"
          value={canonicalization.trailingSlash}
          allowDeselect={false}
          data={[
            { value: 'preserve', label: 'Preserve' },
            { value: 'append', label: 'Append' },
            { value: 'strip', label: 'Strip' }
          ]}
          onChange={(next) => onChange(withScope(value, 'canonicalization', { trailingSlash: (next ?? 'preserve') as typeof canonicalization.trailingSlash }))}
          data-testid="config-trailing-slash"
        />
        <ToggleRow
          label="Strip cookieless session segments"
          description="Remove session identifiers from paths when no cookie jar is present."
          checked={canonicalization.stripCookielessSessionSegments}
          onChange={(next) => onChange(withScope(value, 'canonicalization', { stripCookielessSessionSegments: next }))}
          testid="config-strip-session-segments"
        />
        <PatternListField
          label="Additional session parameters"
          description="Extra parameter names treated as session trackers."
          lines={canonicalization.additionalSessionParameters}
          onChange={(next) => onChange(withScope(value, 'canonicalization', { additionalSessionParameters: next }))}
          testid="config-session-parameters"
          placeholder="sid"
        />
      </FieldSection>
      <FieldSection title="URL rewrite rules (§10.7)" note="On-the-fly regex rewrites applied at request time; invalid patterns are rejected at configuration time.">
        {ruleRows.map((rule, index) => (
          <Group key={index} gap="xs" wrap="nowrap" align="flex-start">
            <TextInput
              value={rule.pattern}
              placeholder="Pattern (regex)"
              aria-label={`Rewrite pattern ${index + 1}`}
              onChange={(event) => emitRewrite(ruleRows.map((r, i) => (i === index ? { ...r, pattern: event.currentTarget.value } : r)), mappingRows)}
              data-testid={`config-rewrite-pattern-${index}`}
              style={{ flex: 2 }}
            />
            <TextInput
              value={rule.replacement}
              placeholder="Replacement"
              aria-label={`Rewrite replacement ${index + 1}`}
              onChange={(event) => emitRewrite(ruleRows.map((r, i) => (i === index ? { ...r, replacement: event.currentTarget.value } : r)), mappingRows)}
              data-testid={`config-rewrite-replacement-${index}`}
              style={{ flex: 2 }}
            />
            <Switch
              label="Enabled"
              checked={rule.enabled ?? true}
              onChange={(event) => emitRewrite(ruleRows.map((r, i) => (i === index ? { ...r, enabled: event.currentTarget.checked } : r)), mappingRows)}
              data-testid={`config-rewrite-enabled-${index}`}
            />
            <ActionIcon variant="subtle" color="red" aria-label={`Remove rewrite rule ${index + 1}`} onClick={() => emitRewrite(ruleRows.filter((_, i) => i !== index), mappingRows)} data-testid={`config-rewrite-remove-${index}`}>
              ×
            </ActionIcon>
          </Group>
        ))}
        <div>
          <Button variant="light" size="compact-xs" onClick={() => emitRewrite([...ruleRows, { pattern: '', replacement: '', enabled: true }], mappingRows)} data-testid="config-rewrite-add">
            Add rewrite rule
          </Button>
        </div>
      </FieldSection>
      <FieldSection title="Host mappings" note="Migration / canonical host equivalence (staging ↔ production).">
        {mappingRows.map((mapping, index) => (
          <Group key={index} gap="xs" wrap="nowrap" align="flex-start">
            <TextInput
              value={mapping.fromHost}
              placeholder="From host"
              aria-label={`Host mapping from ${index + 1}`}
              onChange={(event) => emitRewrite(ruleRows, mappingRows.map((m, i) => (i === index ? { ...m, fromHost: event.currentTarget.value } : m)))}
              data-testid={`config-hostmap-from-${index}`}
              style={{ flex: 1 }}
            />
            <TextInput
              value={mapping.toHost}
              placeholder="To host"
              aria-label={`Host mapping to ${index + 1}`}
              onChange={(event) => emitRewrite(ruleRows, mappingRows.map((m, i) => (i === index ? { ...m, toHost: event.currentTarget.value } : m)))}
              data-testid={`config-hostmap-to-${index}`}
              style={{ flex: 1 }}
            />
            <ActionIcon variant="subtle" color="red" aria-label={`Remove host mapping ${index + 1}`} onClick={() => emitRewrite(ruleRows, mappingRows.filter((_, i) => i !== index))} data-testid={`config-hostmap-remove-${index}`}>
              ×
            </ActionIcon>
          </Group>
        ))}
        <div>
          <Button variant="light" size="compact-xs" onClick={() => emitRewrite(ruleRows, [...mappingRows, { fromHost: '', toHost: '' }])} data-testid="config-hostmap-add">
            Add host mapping
          </Button>
        </div>
      </FieldSection>
      <LaterPhaseSection title="Content area scoping" phase={12} feature="Scoped Visible Text Tree include/exclude enforcement" testid="config-content-scope-section">
        <PatternListField
          label="Include selectors"
          lines={value.contentScope?.includeSelectors ?? []}
          onChange={(next) => onChange({ ...value, contentScope: { includeSelectors: next, excludeSelectors: value.contentScope?.excludeSelectors ?? [] } })}
          testid="config-content-include"
          disabled
        />
        <PatternListField
          label="Exclude selectors"
          lines={value.contentScope?.excludeSelectors ?? []}
          onChange={(next) => onChange({ ...value, contentScope: { includeSelectors: value.contentScope?.includeSelectors ?? [], excludeSelectors: next } })}
          testid="config-content-exclude"
          disabled
        />
      </LaterPhaseSection>
    </Stack>
  );
}

// ── 5. Directives ───────────────────────────────────────────────────────────

export function DirectivesPanel({ value, onChange }: PanelProps) {
  const directives = value.scopeRules.directives;
  const set = (patch: Partial<typeof directives>) => onChange(withScope(value, 'directives', patch));
  return (
    <Stack gap="md" data-testid="config-panel-directives">
      <FieldSection title="Directive handling (§5.12)" note="Googlebot-following defaults. Detection and reporting of directives are unaffected — these toggles govern discovery and crawl decisions only.">
        <ToggleRow label="Follow links on nofollow pages" description="Page-level rel=nofollow." checked={directives.followPageNofollow} onChange={(next) => set({ followPageNofollow: next })} testid="config-follow-page-nofollow" />
        <ToggleRow label="Follow individual nofollow links" description="Link-level rel=nofollow." checked={directives.followLinkNofollow} onChange={(next) => set({ followLinkNofollow: next })} testid="config-follow-link-nofollow" />
        <ToggleRow label="Crawl noindex pages" description="Fetch pages marked noindex so they can be reported." checked={directives.crawlNoindexPages} onChange={(next) => set({ crawlNoindexPages: next })} testid="config-crawl-noindex" />
        <ToggleRow label="Use canonical targets as discovery" checked={directives.useCanonicalDiscovery} onChange={(next) => set({ useCanonicalDiscovery: next })} testid="config-canonical-discovery" />
        <ToggleRow label="Use hreflang and pagination discovery" description="rel=alternate hreflang and rel next/previous." checked={directives.useHreflangAndPaginationDiscovery} onChange={(next) => set({ useHreflangAndPaginationDiscovery: next })} testid="config-hreflang-discovery" />
        <ToggleRow label="Follow meta refresh targets" checked={directives.followMetaRefresh} onChange={(next) => set({ followMetaRefresh: next })} testid="config-meta-refresh" />
        <ToggleRow label="Follow iframe sources" checked={directives.followIframes} onChange={(next) => set({ followIframes: next })} testid="config-follow-iframes" />
      </FieldSection>
      <FieldSection
        title="Sitemap seeds (§5.1)"
        note="Additional sitemap URLs expanded at crawl start, in addition to sitemaps discovered from robots.txt and the site. Absolute http(s) URLs only."
        testid="config-sitemap-seeds-section"
      >
        <SitemapSeedsEditor
          seeds={value.sitemapSeeds}
          onChange={(next) => onChange({ ...value, sitemapSeeds: next })}
          testid="config-sitemap-seeds"
        />
      </FieldSection>
    </Stack>
  );
}

// ── 6. Resources and external scope ─────────────────────────────────────────

export function ResourcesPanel({ value, onChange }: PanelProps) {
  const resources = value.scopeRules.resources;
  const set = (patch: Partial<typeof resources>) => onChange(withScope(value, 'resources', patch));
  return (
    <Stack gap="md" data-testid="config-panel-resources">
      <FieldSection title="Resource fetching (§5.13)" note="HTML documents are always fetched — they are the audit subject. Every other type obeys its toggle; off types are recorded as metadata only.">
        <ToggleRow label="Fetch JavaScript files" checked={resources.fetchScripts} onChange={(next) => set({ fetchScripts: next })} testid="config-fetch-scripts" />
        <ToggleRow label="Fetch stylesheets" checked={resources.fetchStylesheets} onChange={(next) => set({ fetchStylesheets: next })} testid="config-fetch-stylesheets" />
        <ToggleRow label="Fetch images" checked={resources.fetchImages} onChange={(next) => set({ fetchImages: next })} testid="config-fetch-images" />
        <ToggleRow label="Fetch fonts" checked={resources.fetchFonts} onChange={(next) => set({ fetchFonts: next })} testid="config-fetch-fonts" />
        <ToggleRow label="Fetch other file types" description="PDFs and other documents." checked={resources.fetchOtherFiles} onChange={(next) => set({ fetchOtherFiles: next })} testid="config-fetch-other" />
      </FieldSection>
      <Text size="xs" c="dimmed">
        External link checking and asset domains live on the Scope tab.
      </Text>
    </Stack>
  );
}

// ── 7. Authentication and cookies ───────────────────────────────────────────

export function AuthPanel({ value, onChange }: PanelProps) {
  return (
    <Stack gap="md" data-testid="config-panel-auth">
      <FieldSection title="Cookie jar (§5.11)" note="The jar retains and replays site-set cookies per audit. Turning it off crawls cookieless; user-supplied cookies below are explicit credentials and are sent either way.">
        <ToggleRow
          label="Enable cookie jar"
          description="Retain site-set cookies (Set-Cookie) and replay them on subsequent requests. Required for cookie-gated sites."
          checked={value.scopeRules.cookieJar.enabled}
          onChange={(next) => onChange(withScope(value, 'cookieJar', { enabled: next }))}
          testid="config-cookie-jar"
        />
      </FieldSection>
      <KeyValueEditor
        label="User cookies"
        description="Name/value pairs merged into every in-scope request (§5.1)."
        value={value.scopeRules.cookies}
        onChange={(next) => onChange(withScope(value, 'cookies', next))}
        testid="config-user-cookies"
        namePlaceholder="Cookie name"
        valuePlaceholder="Cookie value"
      />
      <KeyValueEditor
        label="Custom request headers"
        description="Sent on every request; an explicit User-Agent header wins over the crawl identity."
        value={value.scopeRules.headers}
        onChange={(next) => onChange(withScope(value, 'headers', next))}
        testid="config-custom-headers"
        namePlaceholder="Header name"
        valuePlaceholder="Header value"
      />
      <DisabledSection
        title="Form login"
        note="The form-login authenticator engine is delivered (WP-09-03); per-configuration login fields await the WP-09-06 DTO extension (handoff)."
        testid="config-form-login-section"
      >
        <TextInput label="Login URL" data-testid="config-login-url" disabled />
        <TextInput label="Username field selector" data-testid="config-login-username-selector" disabled />
        <TextInput label="Password field selector" data-testid="config-login-password-selector" disabled />
      </DisabledSection>
    </Stack>
  );
}

// ── 8. Click discovery and site types (phase 11) ────────────────────────────

export function ClickDiscoveryPanel({ value, onChange }: PanelProps) {
  const click = value.clickDiscovery;
  const setClick = (patch: Partial<typeof click>) => onChange({ ...value, clickDiscovery: { ...click, ...patch } });
  return (
    <Stack gap="md" data-testid="config-panel-click-discovery">
      <FieldSection
        title="Click discovery (§5.6.4)"
        note="Opt-in. After a page settles, the engine clicks navigation controls that have no crawlable <a href>, within a per-page budget, and inventories every control. Destructive controls are NEVER triggered; discovered routes are marked discovered-by-click."
        testid="config-click-discovery-section"
      >
        <ToggleRow
          label="Enable click discovery"
          description="Inventory and trigger non-crawlable navigation controls in rendered capture. Off by default (the spec baseline)."
          checked={click.enabled}
          onChange={(next) => setClick({ enabled: next })}
          testid="config-click-discovery-enabled"
        />
        <NumberInput
          label="Per-page click budget"
          description={`Maximum triggered controls per page. Blank = engine default (${DEFAULT_PER_PAGE_CLICK_BUDGET}).`}
          placeholder={String(DEFAULT_PER_PAGE_CLICK_BUDGET)}
          min={1}
          value={click.perPageClickBudget ?? ''}
          onChange={(next) => setClick({ perPageClickBudget: next === '' ? null : (typeof next === 'number' ? next : Number(next)) })}
          data-testid="config-click-budget"
        />
      </FieldSection>

      <FieldSection
        title="Safety exclusions (§5.6.4 — mandatory)"
        note="Controls whose text/label/attributes contain a destructive pattern are never triggered. The built-in floor below always applies and cannot be removed; your patterns EXTEND it."
        testid="config-safety-section"
      >
        <Text size="xs" c="dimmed">Built-in safety floor (never triggered, never removable):</Text>
        <Group gap={4} data-testid="config-safety-builtin">
          {BUILT_IN_SAFETY_EXCLUSIONS.map((pattern) => (
            <Badge key={pattern} variant="light" color="red" size="sm" data-testid="config-safety-builtin-chip">{pattern}</Badge>
          ))}
        </Group>
        <Textarea
          label="Additional exclusion patterns"
          description="One pattern per line (case-insensitive containment). Extends the built-in floor; leave empty for the floor only."
          autosize
          minRows={2}
          placeholder="confirm subscription&#10;close account"
          value={joinLines(click.safetyExclusions)}
          onChange={(event) => setClick({ safetyExclusions: splitLines(event.currentTarget.value) })}
          data-testid="config-safety-exclusions"
        />
      </FieldSection>

      <FieldSection
        title="Site-type rules (§7.19)"
        note="Hash-route mode is the configurable site-type setting. The remaining detections always run in rendered capture and are reported as findings — they have no per-rule off switch (D-033)."
        testid="config-site-types-section"
      >
        <ToggleRow
          label="Hash-route mode"
          description="Preserve #/ and #! fragments as distinct routes in rendered capture (off by default). Hash routes are always reported regardless."
          checked={value.hashRouteMode}
          onChange={(next) => onChange({ ...value, hashRouteMode: next })}
          testid="config-hash-route-mode"
        />
        <Stack gap="xs" data-testid="config-site-type-rules">
          {SITE_TYPE_RULES.map((rule) => (
            <Group key={rule.ruleKey} gap="xs" align="baseline" wrap="nowrap" data-testid="config-site-type-rule" data-rule-key={rule.ruleKey}>
              <Badge variant="light" color={rule.configurable ? 'blue' : 'gray'} size="sm">
                {rule.configurable ? 'Mode above' : 'Always on'}
              </Badge>
              <div>
                <Text size="sm" fw={600}>{rule.label}</Text>
                <Text size="xs" c="dimmed">{rule.description}</Text>
              </div>
            </Group>
          ))}
        </Stack>
        <DisabledSection
          title="ViewState weight threshold"
          note="The __VIEWSTATE / __EVENTVALIDATION size threshold (default 100 KB) is configurable in the phase-12 Thresholds tab. Available in a later build."
          testid="config-viewstate-threshold-section"
        >
          <NumberInput label="ViewState threshold (KB)" placeholder="100" data-testid="config-viewstate-threshold" disabled />
        </DisabledSection>
      </FieldSection>
    </Stack>
  );
}

// ── 9. Consent states (phase 11) ────────────────────────────────────────────

export function ConsentPanel({ value, onChange }: PanelProps) {
  const consent = value.consent ?? { consentModeV2Enabled: false, beaconDetectionEnabled: false };
  const states = value.consentStates;
  const setStates = (patch: Partial<typeof states>) => onChange({ ...value, consentStates: { ...states, ...patch } });
  const setSelector = (index: number, patch: Partial<ConsentPlatformSelector>) =>
    setStates({ platformSelectors: states.platformSelectors.map((row, i) => (i === index ? { ...row, ...patch } : row)) });
  return (
    <Stack gap="md" data-testid="config-panel-consent">
      <FieldSection
        title="Consent detection (§14.2)"
        note="Detect Consent Mode v2 signals and analytics/beacon hits, sequenced against the consent state. Detection runs in rendered capture."
        testid="config-consent-section"
      >
        <ToggleRow
          label="Consent Mode v2 detection"
          description="Report a missing Consent Mode v2 default signal before tags fire (analytics.consent-mode-missing)."
          checked={consent.consentModeV2Enabled}
          onChange={(next) => onChange({ ...value, consent: { ...consent, consentModeV2Enabled: next } })}
          testid="config-consent-mode-v2"
        />
        <ToggleRow
          label="Beacon detection"
          description="Detect analytics / marketing beacon hits and sequence them against consent."
          checked={consent.beaconDetectionEnabled}
          onChange={(next) => onChange({ ...value, consent: { ...consent, beaconDetectionEnabled: next } })}
          testid="config-beacon-detection"
        />
      </FieldSection>

      <FieldSection
        title="Consent states (§14.2.1)"
        note="Select the consent states to render each sampled page in. Built-in selectors operate Cookiebot / OneTrust / CookieYes / Complianz / Agency Support Consent; add a custom platform below for any other banner."
        testid="config-consent-states-section"
      >
        <Group gap="md" data-testid="config-consent-states">
          {CONSENT_STATES.map((state) => (
            <Checkbox
              key={state}
              label={CONSENT_STATE_LABELS[state]}
              checked={states.states.includes(state)}
              onChange={(event) => setStates({ states: toggleConsentState(states.states, state, event.currentTarget.checked) })}
              data-testid={`config-consent-state-${state}`}
            />
          ))}
        </Group>

        <Stack gap="xs" data-testid="config-consent-platforms">
          <Text size="xs" c="dimmed">Custom platform selectors (empty = built-in selectors only):</Text>
          {states.platformSelectors.map((selector, index) => (
            <Group key={index} gap="xs" align="flex-end" wrap="nowrap" data-testid="config-consent-platform" data-platform={selector.platform}>
              <TextInput
                label="Platform"
                placeholder="Cookiebot"
                value={selector.platform}
                onChange={(event) => setSelector(index, { platform: event.currentTarget.value })}
                data-testid={`config-consent-platform-name-${index}`}
                style={{ flex: 1 }}
              />
              <TextInput
                label="Accept selector"
                placeholder="#CybotCookiebotDialogBodyButtonAccept"
                value={selector.acceptSelector ?? ''}
                onChange={(event) => setSelector(index, { acceptSelector: event.currentTarget.value || null })}
                data-testid={`config-consent-platform-accept-${index}`}
                style={{ flex: 2 }}
              />
              <TextInput
                label="Reject selector"
                placeholder="#CybotCookiebotDialogBodyButtonDecline"
                value={selector.rejectSelector ?? ''}
                onChange={(event) => setSelector(index, { rejectSelector: event.currentTarget.value || null })}
                data-testid={`config-consent-platform-reject-${index}`}
                style={{ flex: 2 }}
              />
              <ActionIcon
                variant="subtle"
                color="red"
                aria-label={`Remove platform ${index + 1}`}
                onClick={() => setStates({ platformSelectors: states.platformSelectors.filter((_, i) => i !== index) })}
                data-testid={`config-consent-platform-remove-${index}`}
              >
                ×
              </ActionIcon>
            </Group>
          ))}
          <div>
            <Button
              variant="light"
              size="compact-xs"
              onClick={() => setStates({ platformSelectors: [...states.platformSelectors, { platform: '', acceptSelector: null, rejectSelector: null }] })}
              data-testid="config-consent-platform-add"
            >
              Add platform
            </Button>
          </div>
        </Stack>
      </FieldSection>

      <FieldSection
        title="Multi-state sampling (§14.2.1)"
        note="By default a sample of pages (about 20) is rendered in every selected state. Render every URL instead for a full multi-state pass."
        testid="config-consent-sampling-section"
      >
        <ToggleRow
          label="Render every URL in all selected states"
          description="Off = sample (the spec default). On = every URL is rendered in each selected state."
          checked={states.sampleEveryUrl}
          onChange={(next) => setStates({ sampleEveryUrl: next })}
          testid="config-consent-sample-every"
        />
        <NumberInput
          label="Sample size (URLs)"
          description={`Blank = engine default (~${DEFAULT_CONSENT_SAMPLE_SIZE}). Ignored when rendering every URL.`}
          placeholder={String(DEFAULT_CONSENT_SAMPLE_SIZE)}
          min={1}
          disabled={states.sampleEveryUrl}
          value={states.sampleSize ?? ''}
          onChange={(next) => setStates({ sampleSize: next === '' ? null : (typeof next === 'number' ? next : Number(next)) })}
          data-testid="config-consent-sample-size"
        />
      </FieldSection>
    </Stack>
  );
}

// ── 10. Analysis categories ─────────────────────────────────────────────────

export function CategoriesPanel({ value, onChange }: PanelProps) {
  const enabled = new Set(value.enabledCategories ?? ANALYSIS_CATEGORIES.map((category) => category.key));
  return (
    <Stack gap="md" data-testid="config-panel-categories">
      <FieldSection
        title="Analysis categories"
        note="Enabled per configuration, not application-wide; a disabled category contributes no score. Written into the audit snapshot at start (lead wiring)."
      >
        {ANALYSIS_CATEGORIES.map((category) => (
          <ToggleRow
            key={category.key}
            label={category.label}
            checked={enabled.has(category.key)}
            onChange={(next) => onChange({ ...value, enabledCategories: toggleCategory(value.enabledCategories, category.key, next) })}
            testid={`config-category-${category.key}`}
          />
        ))}
      </FieldSection>
      <FieldSection
        title="Inappropriate redirect checks (CR-029)"
        note="Four independent cases, all on by default; each emits its own redirects.inappropriate-* finding naming the case, hop and final target. Bound to the configuration's redirectChecks wire document (absent/null = all on)."
      >
        {REDIRECT_CHECK_CASES.map((redirectCase) => (
          <ToggleRow
            key={redirectCase.key}
            label={redirectCase.label}
            description={redirectCase.description}
            checked={value.redirectChecks[redirectCase.key]}
            onChange={(next) => onChange({ ...value, redirectChecks: toggleRedirectCheck(value.redirectChecks, redirectCase.key, next) })}
            testid={`config-redirect-check-${redirectCase.key}`}
          />
        ))}
      </FieldSection>
    </Stack>
  );
}

// ── 11. Thresholds (phase 12) ───────────────────────────────────────────────

export function ThresholdsPanel({ value: _value, onChange: _onChange }: PanelProps) {
  return (
    <Stack gap="md" data-testid="config-panel-thresholds">
      <LaterPhaseSection title="Issue thresholds" phase={12} feature="Per-project thresholds and finding prioritisation (WP-12-05)" testid="config-thresholds-section">
        <NumberInput label="Error threshold" placeholder="Engine default" data-testid="config-threshold-error" disabled />
        <NumberInput label="Warning threshold" placeholder="Engine default" data-testid="config-threshold-warning" disabled />
        <NumberInput label="Prioritisation weight" placeholder="Engine default" data-testid="config-threshold-weight" disabled />
      </LaterPhaseSection>
    </Stack>
  );
}

// ── 12. Extraction and search (phase 12) ────────────────────────────────────

export function ExtractionPanel({ value: _value, onChange: _onChange }: PanelProps) {
  return (
    <Stack gap="md" data-testid="config-panel-extraction">
      <LaterPhaseSection title="Custom extraction" phase={12} feature="Extraction rules, dynamic columns and JS snippets (WP-12-07)" testid="config-extraction-section">
        <Textarea label="Extraction rules" placeholder="One CSS selector rule per line" data-testid="config-extraction-rules" disabled />
        <ToggleRow label="Capture JavaScript snippets" checked={false} onChange={() => undefined} testid="config-extraction-snippets" disabled />
      </LaterPhaseSection>
      <LaterPhaseSection title="Custom search" phase={12} feature="Saved search queries over crawled content (WP-12-07)" testid="config-search-section">
        <Textarea label="Search queries" placeholder="One query per line" data-testid="config-search-queries" disabled />
      </LaterPhaseSection>
    </Stack>
  );
}

// ── 13. Advanced ────────────────────────────────────────────────────────────

export function AdvancedPanel({ value, onChange }: PanelProps) {
  const zoneWeights = value.zoneWeights ?? { zoneWeights: {}, serpMetricsEnabled: false };
  return (
    <Stack gap="md" data-testid="config-panel-advanced">
      <LaterPhaseSection title="Link equity zone weights" phase={12} feature="DOM-zone weighted equity and SERP metrics (WP-12-04)" testid="config-zone-weights-section">
        <ToggleRow
          label="SERP metrics"
          checked={zoneWeights.serpMetricsEnabled ?? false}
          onChange={(next) => onChange({ ...value, zoneWeights: { ...zoneWeights, serpMetricsEnabled: next } })}
          testid="config-serp-metrics"
          disabled
        />
        <NumberInput label="Main content weight" placeholder="1.0" data-testid="config-zone-weight-main" disabled />
        <NumberInput label="Footer weight" placeholder="0.4" data-testid="config-zone-weight-footer" disabled />
      </LaterPhaseSection>
      <DisabledSection
        title="Per-configuration proxy"
        note="The intercepting proxy engine is delivered (WP-09-03); application-wide proxy settings live in Settings › Proxy. Per-configuration overrides await the WP-09-06 DTO extension (handoff)."
        testid="config-proxy-section"
      >
        <TextInput label="Proxy URL" placeholder="http://127.0.0.1:8080" data-testid="config-proxy-url" disabled />
        <ToggleRow label="Sign requests" checked={false} onChange={() => undefined} testid="config-proxy-signing" disabled />
      </DisabledSection>
      <Text size="xs" c="dimmed" data-testid="config-list-mode-note">
        List-mode audits (explicit URL lists) are chosen at audit start, not per configuration.
      </Text>
    </Stack>
  );
}
