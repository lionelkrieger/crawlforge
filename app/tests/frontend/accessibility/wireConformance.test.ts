// @vitest-environment jsdom
/**
 * Accessibility specialist wire conformance (WP-12-02, UI-16; FS-CRAWL-001
 * §7.10 / §8.2 "Accessibility"; the workpiece's named contract test
 * `AccessibilityFindingConformanceTests` is the backend half of this payload).
 *
 * Real-producer → real-consumer: the fixtures are the ACTUAL engine
 * `AccessibilityEvidence` documents projected the way the Api layer projects
 * them (`AuditWireMapper.ProjectEvidence`), fed through the real loader and the
 * real surface aggregation. The locked finding wire is never widened.
 */

import { describe, expect, it } from 'vitest';
import {
  ACCESSIBILITY_RULE_KEYS,
  accessibilityFamilyLabel,
  accessibilityRuleLabel,
  buildAccessibilityRows,
  buildAccessibilitySummary,
  buildRuleAggregates,
  loadAccessibility,
  violationFromFinding
} from '../../../src/frontend/src/surfaces/specialist/accessibility';
import {
  accessibilityClient,
  accessibilityUrls,
  genericLinkFinding,
  missingAltFinding,
  renderNoticeFinding,
  seedViolations,
  withoutEvidenceDetail
} from './helpers';

function urlMap() {
  return new Map(accessibilityUrls().map((record) => [record.id, record]));
}

describe('accessibility finding wire conformance (WP-12-02)', () => {
  it('maps the real missing-alt producer finding onto the surface row with locator + remediation', () => {
    const finding = missingAltFinding();
    // The Api projection the surface consumes: message lifted, details carried.
    expect(finding.message).toBe('Image has no alt attribute.');
    expect(finding.evidence?.details?.locator).toBe(
      'html > body:nth-of-type(1) > main:nth-of-type(1) > img:nth-of-type(1)'
    );

    const row = violationFromFinding(finding, urlMap());
    expect(row).not.toBeNull();
    expect(row!.ruleKey).toBe(ACCESSIBILITY_RULE_KEYS.ImageAlt);
    expect(row!.ruleLabel).toBe('Image alternative text');
    expect(row!.family).toBe('images');
    expect(row!.familyLabel).toBe('Images');
    expect(row!.severity).toBe('error');
    expect(row!.url).toBe('http://127.0.0.1:47311/pages/images.html');
    expect(row!.locator).toContain('img');
    expect(row!.xPath).toBe('/html/body/main/img[1]');
    expect(row!.elementSnippet).toBe('<img src="/static/hero.png">');
    expect(row!.remediation).toContain('alt attribute');
    expect(row!.machineDetectable).toBe(true);
    expect(row!.humanAssessment).toBeNull();
    expect(row!.requiresRendering).toBe(false);
    expect(row!.ruleSetVersion).toBe('1.1.0');
    // §8.1: Error deducts 10 points.
    expect(row!.deduction).toBe(10);
  });

  it('carries the machine-detectable vs human-assessment distinction (CAP-D1-110)', () => {
    const machine = violationFromFinding(missingAltFinding(), urlMap())!;
    expect(machine.machineDetectable).toBe(true);
    expect(machine.humanAssessment).toBeNull();

    const human = violationFromFinding(genericLinkFinding(), urlMap())!;
    expect(human.machineDetectable).toBe(false);
    expect(human.humanAssessment).toContain('surrounding sentence');
    expect(human.severity).toBe('notice');
    expect(human.deduction).toBe(1);
  });

  it('marks a render-dependent check as a notice, not a violation (§7.10)', () => {
    const row = violationFromFinding(renderNoticeFinding(), urlMap())!;
    expect(row.requiresRendering).toBe(true);
    expect(row.severity).toBe('notice');
    expect(row.locator).toBeNull();
    expect(row.xPath).toBeNull();
  });

  it('ignores non-accessibility findings and falls back to the bundled family', () => {
    const foreign = { ...missingAltFinding(), category: 'performance' };
    expect(violationFromFinding(foreign, urlMap())).toBeNull();

    // Evidence without a family still resolves the bundled family from the key.
    const stripped = withoutEvidenceDetail(missingAltFinding(), 'family');
    const row = violationFromFinding(stripped, urlMap());
    expect(row!.family).toBe('images');
  });

  it('aggregates by rule with counts, worst severity and score impact', () => {
    const findings = [
      missingAltFinding(),
      { ...missingAltFinding(), id: 'f-2' },
      genericLinkFinding(),
      renderNoticeFinding()
    ];
    const rows = buildAccessibilityRows(findings, accessibilityUrls());
    const summary = buildAccessibilitySummary(rows);

    expect(summary.total).toBe(4);
    expect(summary.errorCount).toBe(2);
    expect(summary.warningCount).toBe(0);
    expect(summary.noticeCount).toBe(2);
    expect(summary.machineDetectableCount).toBe(3);
    expect(summary.humanAssessmentCount).toBe(1);
    expect(summary.renderDependentCount).toBe(1);
    expect(summary.deductionPoints).toBe(22); // 2×10 (errors) + 1 + 1 (notices)
    expect(summary.ruleSetVersion).toBe('1.1.0');

    const aggregates = buildRuleAggregates(rows);
    const imageAlt = aggregates.find((aggregate) => aggregate.ruleKey === ACCESSIBILITY_RULE_KEYS.ImageAlt)!;
    expect(imageAlt.count).toBe(2);
    expect(imageAlt.deduction).toBe(20);
    expect(imageAlt.label).toBe(accessibilityRuleLabel(ACCESSIBILITY_RULE_KEYS.ImageAlt));
  });

  it('labels the bundled rule families', () => {
    expect(accessibilityFamilyLabel('images')).toBe('Images');
    expect(accessibilityFamilyLabel('mobile')).toBe('Mobile');
    expect(accessibilityFamilyLabel('something-new')).toBe('something-new');
  });
});

describe('accessibility loader ↔ locked findings query (WP-12-02)', () => {
  it('reads category=accessibility through the locked route and joins URL identity', async () => {
    const { api, calls } = accessibilityClient();
    const result = await loadAccessibility(api, 'audit-11');

    expect(result.error).toBeNull();
    expect(result.rows).toHaveLength(2);
    expect(result.summary.total).toBe(2);
    expect(result.rows[0].ruleKey).toBe(ACCESSIBILITY_RULE_KEYS.ImageAlt);

    const findingsCalls = calls.filter((call) => call.url.includes('/findings'));
    expect(findingsCalls.length).toBeGreaterThan(0);
    expect(findingsCalls[0].url).toContain('category=accessibility');
    expect(findingsCalls[0].url).toContain('limit=200');
    // URL identity comes from the locked URL list route.
    expect(calls.some((call) => call.url.includes('/urls'))).toBe(true);
  });

  it('drains a large finding set through envelope pagination', async () => {
    const findings = seedViolations(450);
    const { api, calls } = accessibilityClient({ findings, urls: accessibilityUrls() });
    const result = await loadAccessibility(api, 'audit-11');

    expect(result.error).toBeNull();
    expect(result.rows).toHaveLength(450);
    expect(result.summary.total).toBe(450);
    const findingsCalls = calls.filter((call) => call.url.includes('/findings'));
    expect(findingsCalls.length).toBeGreaterThanOrEqual(3);
  });

  it('degrades to an honest empty result with the envelope error', async () => {
    const { api } = accessibilityClient({ findingsError: 'findings unavailable' });
    const result = await loadAccessibility(api, 'audit-11');
    expect(result.rows).toHaveLength(0);
    expect(result.error).toContain('findings unavailable');
  });

  it('degrades honestly without a backend client', async () => {
    const result = await loadAccessibility(null, 'audit-11');
    expect(result.rows).toHaveLength(0);
    expect(result.error).toContain('offline');
  });
});
