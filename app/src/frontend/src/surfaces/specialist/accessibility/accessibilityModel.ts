/**
 * Accessibility specialist aggregation (WP-12-02, UI-16; FS-CRAWL-001 §7.10 /
 * §8.2 "Accessibility", §8.1 scoring).
 *
 * Pure, local computation over the LOCKED finding wire rows: each persisted
 * accessibility finding carries its element locator, remediation guidance and
 * the machine-detectable / human-assessment distinction in
 * `evidence.details` (the Api layer projects the engine's
 * `AccessibilityEvidence` document there — `AuditWireMapper.ProjectEvidence`).
 * This module turns those rows into the surface's violation rows, the
 * by-rule aggregation and the §8.1 score impact. No fetch, no contract edit.
 *
 * @module surfaces/specialist/accessibility/accessibilityModel
 */

import type { Finding, UrlRecordSummary } from '../../../contracts/api/audits';
import type { JsonValue } from '../../../contracts/common/primitives';
import {
  accessibilityFamilyLabel,
  accessibilityRuleLabel,
  accessibilitySeverityRank,
  accessibilitySeverityWeight,
  ACCESSIBILITY_RULE_FAMILIES
} from './accessibilityKeys';

/** One accessibility violation row rendered by the UI-16 surface. */
export interface AccessibilityViolationRow {
  readonly id: string;
  readonly ruleKey: string;
  readonly ruleLabel: string;
  readonly family: string;
  readonly familyLabel: string;
  readonly severity: string;
  readonly severityRank: number;
  readonly urlId: string | null;
  readonly url: string;
  readonly message: string;
  /** CSS-like element locator, when element-scoped. */
  readonly locator: string | null;
  /** XPath element locator, when element-scoped. */
  readonly xPath: string | null;
  /** Bounded start-tag snippet, when element-scoped. */
  readonly elementSnippet: string | null;
  /** Remediation guidance from the bundled rule descriptor. */
  readonly remediation: string | null;
  /** True when a machine can decide the violation (CAP-D1-110). */
  readonly machineDetectable: boolean;
  /** Human-assessment guidance for heuristic signals (CAP-D1-110). */
  readonly humanAssessment: string | null;
  /** True for a render-dependent "not evaluated" notice (§7.10). */
  readonly requiresRendering: boolean;
  /** Bundled rule-set version that produced the finding. */
  readonly ruleSetVersion: string | null;
  /** §8.1 deduction points contributed by this finding. */
  readonly deduction: number;
}

/** One rule in the by-rule aggregation. */
export interface AccessibilityRuleAggregate {
  readonly ruleKey: string;
  readonly label: string;
  readonly family: string;
  readonly familyLabel: string;
  readonly count: number;
  /** Most severe wire severity among the rule's findings. */
  readonly severity: string;
  readonly severityRank: number;
  readonly machineDetectable: boolean;
  readonly humanAssessment: string | null;
  readonly remediation: string | null;
  readonly deduction: number;
}

/** Aggregated accessibility report surface (UI-16). */
export interface AccessibilitySummary {
  readonly ruleSetVersion: string | null;
  readonly total: number;
  readonly errorCount: number;
  readonly warningCount: number;
  readonly noticeCount: number;
  readonly passCount: number;
  readonly machineDetectableCount: number;
  readonly humanAssessmentCount: number;
  readonly renderDependentCount: number;
  /** §8.1 severity-weighted deduction points (Error 10 / Warning 3 / Notice 1). */
  readonly deductionPoints: number;
  readonly byRule: readonly AccessibilityRuleAggregate[];
  readonly byFamily: Readonly<Record<string, number>>;
}

/** Reads a string detail; null for absent/non-string (wire-tolerant). */
function detailString(details: Readonly<Record<string, JsonValue>> | undefined, key: string): string | null {
  const value = details?.[key];
  return typeof value === 'string' ? value : null;
}

/** Reads a boolean detail with a fallback (wire-tolerant). */
function detailBoolean(
  details: Readonly<Record<string, JsonValue>> | undefined,
  key: string,
  fallback: boolean
): boolean {
  const value = details?.[key];
  return typeof value === 'boolean' ? value : fallback;
}

/** True when the finding is a render-dependent "not evaluated" notice. */
function isRenderDependentNotice(details: Readonly<Record<string, JsonValue>> | undefined): boolean {
  return detailString(details, 'requiresRendering') === 'true' || detailBoolean(details, 'requiresRendering', false);
}

/**
 * Converts one locked finding wire row into a surface violation row.
 * Returns null for a non-accessibility row (the loader already filters, but a
 * mixed caller must not render other categories).
 */
export function violationFromFinding(
  finding: Finding,
  urlById: ReadonlyMap<string, UrlRecordSummary>
): AccessibilityViolationRow | null {
  if (finding.category !== 'accessibility') return null;

  const details = finding.evidence?.details;
  const severity = finding.severity.toLowerCase();
  const ruleKey = finding.ruleKey;
  const family = detailString(details, 'family') ?? ACCESSIBILITY_RULE_FAMILIES[ruleKey] ?? 'unknown';
  const urlId = finding.urlId;

  return {
    id: finding.id,
    ruleKey,
    ruleLabel: accessibilityRuleLabel(ruleKey),
    family,
    familyLabel: accessibilityFamilyLabel(family),
    severity,
    severityRank: accessibilitySeverityRank(severity),
    urlId,
    url: (urlId && urlById.get(urlId)?.canonicalUrl) || urlId || '—',
    message: finding.message,
    locator: detailString(details, 'locator'),
    xPath: detailString(details, 'xPath'),
    elementSnippet: detailString(details, 'elementSnippet'),
    remediation: detailString(details, 'remediation'),
    machineDetectable: detailBoolean(details, 'machineDetectable', true),
    humanAssessment: detailString(details, 'humanAssessment'),
    requiresRendering: isRenderDependentNotice(details),
    ruleSetVersion: detailString(details, 'ruleSetVersion'),
    deduction: accessibilitySeverityWeight(severity)
  };
}

/** Builds the surface rows for a finding set (URL identity joined locally). */
export function buildAccessibilityRows(
  findings: readonly Finding[],
  urls: readonly UrlRecordSummary[]
): readonly AccessibilityViolationRow[] {
  const urlById = new Map<string, UrlRecordSummary>();
  for (const record of urls) urlById.set(record.id, record);

  const rows: AccessibilityViolationRow[] = [];
  for (const finding of findings) {
    const row = violationFromFinding(finding, urlById);
    if (row) rows.push(row);
  }

  rows.sort(
    (a, b) =>
      a.severityRank - b.severityRank ||
      a.ruleLabel.localeCompare(b.ruleLabel) ||
      a.url.localeCompare(b.url) ||
      a.id.localeCompare(b.id)
  );
  return rows;
}

/** Aggregates one rule's rows (count, worst severity, deduction, guidance). */
function aggregateRule(rows: readonly AccessibilityViolationRow[]): AccessibilityRuleAggregate {
  const first = rows[0];
  let worst = rows[0];
  let deduction = 0;
  for (const row of rows) {
    deduction += row.deduction;
    if (row.severityRank < worst.severityRank) worst = row;
  }

  return {
    ruleKey: first.ruleKey,
    label: first.ruleLabel,
    family: first.family,
    familyLabel: first.familyLabel,
    count: rows.length,
    severity: worst.severity,
    severityRank: worst.severityRank,
    machineDetectable: first.machineDetectable,
    humanAssessment: first.humanAssessment,
    remediation: first.remediation,
    deduction
  };
}

/** Builds the by-rule aggregation, most frequent first. */
export function buildRuleAggregates(rows: readonly AccessibilityViolationRow[]): readonly AccessibilityRuleAggregate[] {
  const groups = new Map<string, AccessibilityViolationRow[]>();
  for (const row of rows) {
    const bucket = groups.get(row.ruleKey);
    if (bucket) bucket.push(row);
    else groups.set(row.ruleKey, [row]);
  }

  return [...groups.values()]
    .map(aggregateRule)
    .sort(
      (a, b) =>
        b.count - a.count ||
        a.severityRank - b.severityRank ||
        a.label.localeCompare(b.label)
    );
}

/** Builds the aggregated accessibility report surface. */
export function buildAccessibilitySummary(rows: readonly AccessibilityViolationRow[]): AccessibilitySummary {
  let errorCount = 0;
  let warningCount = 0;
  let noticeCount = 0;
  let passCount = 0;
  let machineDetectableCount = 0;
  let humanAssessmentCount = 0;
  let renderDependentCount = 0;
  let deductionPoints = 0;
  let ruleSetVersion: string | null = null;
  const byFamily: Record<string, number> = {};

  for (const row of rows) {
    switch (row.severity) {
      case 'error': errorCount += 1; break;
      case 'warning': warningCount += 1; break;
      case 'notice': noticeCount += 1; break;
      case 'pass': passCount += 1; break;
      default: break;
    }

    if (row.requiresRendering) renderDependentCount += 1;
    if (row.machineDetectable) machineDetectableCount += 1;
    else humanAssessmentCount += 1;
    if (ruleSetVersion === null && row.ruleSetVersion !== null) ruleSetVersion = row.ruleSetVersion;
    byFamily[row.family] = (byFamily[row.family] ?? 0) + 1;
    deductionPoints += row.deduction;
  }

  return {
    ruleSetVersion,
    total: rows.length,
    errorCount,
    warningCount,
    noticeCount,
    passCount,
    machineDetectableCount,
    humanAssessmentCount,
    renderDependentCount,
    deductionPoints,
    byRule: buildRuleAggregates(rows),
    byFamily
  };
}
