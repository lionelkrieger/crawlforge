/**
 * Accessibility specialist vocabulary (WP-12-02, UI-16; FS-CRAWL-001 §7.10,
 * §8.2 "Accessibility"; CAP-D1-100…110, CAP-D1-X01).
 *
 * Every rule key below mirrors the BUNDLED backend rule set
 * (`CrawlForge.Audit.Accessibility.AccessibilityRuleKeys`) — the catalogue is
 * local and versioned, never fetched. This module only labels and groups those
 * locked keys for the report surface; it never invents a key. The backend
 * evidence also carries the family per finding, so the surface prefers the
 * producer's own `family` and falls back to this bundled mirror for
 * forward-compatible keys.
 *
 * @module surfaces/specialist/accessibility/accessibilityKeys
 */

/** Stable accessibility rule keys (mirror of the bundled backend rule set). */
export const ACCESSIBILITY_RULE_KEYS = {
  ImageAlt: 'accessibility.image-alt',
  AriaValidRole: 'accessibility.aria-valid-role',
  AriaValidAttr: 'accessibility.aria-valid-attr',
  AriaRequiredAttr: 'accessibility.aria-required-attr',
  AriaIdRef: 'accessibility.aria-idref',
  FormLabel: 'accessibility.form-label',
  FieldsetLegend: 'accessibility.fieldset-legend',
  LandmarkMain: 'accessibility.landmark-main',
  LandmarkUnique: 'accessibility.landmark-unique',
  HeadingOrder: 'accessibility.heading-order',
  HeadingEmpty: 'accessibility.heading-empty',
  HeadingH1: 'accessibility.heading-h1',
  LinkPurpose: 'accessibility.link-purpose',
  LinkGenericText: 'accessibility.link-generic-text',
  DocumentLanguage: 'accessibility.document-language',
  DocumentLanguageValid: 'accessibility.document-language-valid',
  ColorContrast: 'accessibility.color-contrast',
  AccessibleName: 'accessibility.accessible-name',
  MobileViewport: 'accessibility.mobile-viewport',
  MobileResponsive: 'accessibility.mobile-responsive',
  MobileTapTarget: 'accessibility.mobile-tap-target',
  MobileFont: 'accessibility.mobile-font',
  MobileContentFit: 'accessibility.mobile-content-fit'
} as const;

/** Human labels for the bundled rule keys (report column + aggregation). */
export const ACCESSIBILITY_RULE_LABELS: Readonly<Record<string, string>> = {
  [ACCESSIBILITY_RULE_KEYS.ImageAlt]: 'Image alternative text',
  [ACCESSIBILITY_RULE_KEYS.AriaValidRole]: 'ARIA role validity',
  [ACCESSIBILITY_RULE_KEYS.AriaValidAttr]: 'ARIA attribute validity',
  [ACCESSIBILITY_RULE_KEYS.AriaRequiredAttr]: 'ARIA required attributes',
  [ACCESSIBILITY_RULE_KEYS.AriaIdRef]: 'ARIA ID references',
  [ACCESSIBILITY_RULE_KEYS.FormLabel]: 'Form label association',
  [ACCESSIBILITY_RULE_KEYS.FieldsetLegend]: 'Fieldset and legend grouping',
  [ACCESSIBILITY_RULE_KEYS.LandmarkMain]: 'Main landmark',
  [ACCESSIBILITY_RULE_KEYS.LandmarkUnique]: 'Distinguishable landmarks',
  [ACCESSIBILITY_RULE_KEYS.HeadingOrder]: 'Heading order',
  [ACCESSIBILITY_RULE_KEYS.HeadingEmpty]: 'Empty headings',
  [ACCESSIBILITY_RULE_KEYS.HeadingH1]: 'Single h1',
  [ACCESSIBILITY_RULE_KEYS.LinkPurpose]: 'Link purpose',
  [ACCESSIBILITY_RULE_KEYS.LinkGenericText]: 'Generic link text',
  [ACCESSIBILITY_RULE_KEYS.DocumentLanguage]: 'Document language',
  [ACCESSIBILITY_RULE_KEYS.DocumentLanguageValid]: 'Language tag validity',
  [ACCESSIBILITY_RULE_KEYS.ColorContrast]: 'Colour contrast',
  [ACCESSIBILITY_RULE_KEYS.AccessibleName]: 'Accessible names',
  [ACCESSIBILITY_RULE_KEYS.MobileViewport]: 'Viewport meta',
  [ACCESSIBILITY_RULE_KEYS.MobileResponsive]: 'Responsive design',
  [ACCESSIBILITY_RULE_KEYS.MobileTapTarget]: 'Tap target size',
  [ACCESSIBILITY_RULE_KEYS.MobileFont]: 'Font legibility',
  [ACCESSIBILITY_RULE_KEYS.MobileContentFit]: 'Content fits viewport'
};

/** Rule family labels (the bundled `AccessibilityRuleSet.Families`). */
export const ACCESSIBILITY_FAMILY_LABELS: Readonly<Record<string, string>> = {
  images: 'Images',
  aria: 'ARIA',
  forms: 'Forms',
  structure: 'Structure',
  links: 'Links',
  language: 'Language',
  contrast: 'Contrast',
  names: 'Names',
  mobile: 'Mobile',
  unknown: 'Other'
};

/** Bundled family per rule key (fallback when evidence omits the family). */
export const ACCESSIBILITY_RULE_FAMILIES: Readonly<Record<string, string>> = {
  [ACCESSIBILITY_RULE_KEYS.ImageAlt]: 'images',
  [ACCESSIBILITY_RULE_KEYS.AriaValidRole]: 'aria',
  [ACCESSIBILITY_RULE_KEYS.AriaValidAttr]: 'aria',
  [ACCESSIBILITY_RULE_KEYS.AriaRequiredAttr]: 'aria',
  [ACCESSIBILITY_RULE_KEYS.AriaIdRef]: 'aria',
  [ACCESSIBILITY_RULE_KEYS.FormLabel]: 'forms',
  [ACCESSIBILITY_RULE_KEYS.FieldsetLegend]: 'forms',
  [ACCESSIBILITY_RULE_KEYS.LandmarkMain]: 'structure',
  [ACCESSIBILITY_RULE_KEYS.LandmarkUnique]: 'structure',
  [ACCESSIBILITY_RULE_KEYS.HeadingOrder]: 'structure',
  [ACCESSIBILITY_RULE_KEYS.HeadingEmpty]: 'structure',
  [ACCESSIBILITY_RULE_KEYS.HeadingH1]: 'structure',
  [ACCESSIBILITY_RULE_KEYS.LinkPurpose]: 'links',
  [ACCESSIBILITY_RULE_KEYS.LinkGenericText]: 'links',
  [ACCESSIBILITY_RULE_KEYS.DocumentLanguage]: 'language',
  [ACCESSIBILITY_RULE_KEYS.DocumentLanguageValid]: 'language',
  [ACCESSIBILITY_RULE_KEYS.ColorContrast]: 'contrast',
  [ACCESSIBILITY_RULE_KEYS.AccessibleName]: 'names',
  [ACCESSIBILITY_RULE_KEYS.MobileViewport]: 'mobile',
  [ACCESSIBILITY_RULE_KEYS.MobileResponsive]: 'mobile',
  [ACCESSIBILITY_RULE_KEYS.MobileTapTarget]: 'mobile',
  [ACCESSIBILITY_RULE_KEYS.MobileFont]: 'mobile',
  [ACCESSIBILITY_RULE_KEYS.MobileContentFit]: 'mobile'
};

/** Locked finding severity wire values, most severe first. */
export const ACCESSIBILITY_SEVERITY_ORDER = ['error', 'warning', 'notice', 'pass'] as const;

/** §8.1 severity deduction weights (Error 10, Warning 3, Notice 1, Pass 0). */
export const ACCESSIBILITY_SEVERITY_WEIGHTS: Readonly<Record<string, number>> = {
  error: 10,
  warning: 3,
  notice: 1,
  pass: 0
};

/** Numeric severity rank (lower = more severe); unknown tokens sort last. */
export function accessibilitySeverityRank(severity: string): number {
  const index = (ACCESSIBILITY_SEVERITY_ORDER as readonly string[]).indexOf(severity.toLowerCase());
  return index < 0 ? ACCESSIBILITY_SEVERITY_ORDER.length : index;
}

/** §8.1 deduction weight of one finding severity. */
export function accessibilitySeverityWeight(severity: string): number {
  return ACCESSIBILITY_SEVERITY_WEIGHTS[severity.toLowerCase()] ?? 0;
}

/** True when a rule key belongs to the bundled accessibility family. */
export function isAccessibilityRuleKey(ruleKey: string): boolean {
  return Object.prototype.hasOwnProperty.call(ACCESSIBILITY_RULE_LABELS, ruleKey);
}

/** Human label for a rule key (falls back to the raw key). */
export function accessibilityRuleLabel(ruleKey: string): string {
  return ACCESSIBILITY_RULE_LABELS[ruleKey] ?? ruleKey;
}

/** Human label for a rule family (falls back to title-cased raw key). */
export function accessibilityFamilyLabel(family: string): string {
  return ACCESSIBILITY_FAMILY_LABELS[family] ?? family;
}
