/**
 * Accessibility specialist surface barrel (WP-12-02, UI-16).
 *
 * UI-16 Accessibility specialist surface: violations with locators and
 * remediation, aggregation by rule, machine-detectable vs human-assessment
 * distinction, rule-set version and §8.1 score impact. Reads the LOCKED
 * findings/URL query surface.
 *
 * Mounting / routes / nav entries are coordinator wiring — see the WP-12-02
 * handoff. Everything here codes against the locked frontend contracts.
 *
 * @module surfaces/specialist/accessibility
 */

// Pure logic (wire-bound readers / aggregation).
export {
  ACCESSIBILITY_RULE_KEYS,
  ACCESSIBILITY_RULE_LABELS,
  ACCESSIBILITY_FAMILY_LABELS,
  ACCESSIBILITY_RULE_FAMILIES,
  ACCESSIBILITY_SEVERITY_ORDER,
  ACCESSIBILITY_SEVERITY_WEIGHTS,
  accessibilitySeverityRank,
  accessibilitySeverityWeight,
  isAccessibilityRuleKey,
  accessibilityRuleLabel,
  accessibilityFamilyLabel
} from './accessibilityKeys';
export {
  violationFromFinding,
  buildAccessibilityRows,
  buildRuleAggregates,
  buildAccessibilitySummary,
  type AccessibilityViolationRow,
  type AccessibilityRuleAggregate,
  type AccessibilitySummary
} from './accessibilityModel';
export { loadAccessibility, type AccessibilityResult } from './accessibilityData';

// Components.
export { AccessibilitySurface, type AccessibilitySurfaceProps } from './AccessibilitySurface';
