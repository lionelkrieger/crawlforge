/**
 * Shared fixtures + harness for the accessibility specialist suites (WP-12-02).
 *
 * Real-producer → real-consumer: the evidence fixtures are the ACTUAL engine
 * `AccessibilityEvidence` camelCase JSON (CrawlForge.Audit.Accessibility\
 * AccessibilityEvidence, serialized by AccessibilityAnalyzer with
 * JsonNamingPolicy.CamelCase), projected exactly the way the Api layer does
 * (AuditWireMapper.ProjectEvidence: `message` is lifted out, every other
 * non-null property becomes `evidence.details`). The findings route responder
 * honours the locked `category`/`offset`/`limit` query so the loader and
 * virtualization proofs run against real server-windowed shapes.
 */

import type { Finding, UrlRecordSummary } from '../../../src/frontend/src/contracts/api/audits';
import type { JsonValue } from '../../../src/frontend/src/contracts/common/primitives';
import { fakeApiClient, render, flush, type FetchCall } from '../shell/helpers';
import { installGridStubs, primeGrid } from '../grid/helpers';
import { AccessibilitySurface } from '../../../src/frontend/src/surfaces/specialist/accessibility';

export { fakeApiClient, render, flush, byTestId, click, type FetchCall } from '../shell/helpers';
export { installGridStubs, primeGrid, setScrollGeometry } from '../grid/helpers';

export const AUDIT_ID = 'audit-11';

/** Canonical engine evidence for the fixture missing-alt violation. */
export const MISSING_ALT_EVIDENCE = {
  ruleKey: 'accessibility.image-alt',
  ruleSetVersion: '1.1.0',
  family: 'images',
  locator: 'html > body:nth-of-type(1) > main:nth-of-type(1) > img:nth-of-type(1)',
  xPath: '/html/body/main/img[1]',
  elementSnippet: '<img src="/static/hero.png">',
  message: 'Image has no alt attribute.',
  remediation: 'Add an alt attribute describing the image\'s purpose; use alt="" for purely decorative images.',
  requiresRendering: false,
  details: { element: 'img', src: '/static/hero.png' },
  machineDetectable: true,
  humanAssessment: null
} as const;

/** Canonical engine evidence for a heuristic (human-assessment) signal. */
export const GENERIC_LINK_EVIDENCE = {
  ruleKey: 'accessibility.link-generic-text',
  ruleSetVersion: '1.1.0',
  family: 'links',
  locator: 'html > body:nth-of-type(1) > main:nth-of-type(1) > a:nth-of-type(1)',
  xPath: '/html/body/main/a[1]',
  elementSnippet: '<a href="/report">click here</a>',
  message: "Link text 'click here' is generic and lacks out-of-context purpose.",
  remediation: 'Replace generic link text with text that describes the destination out of context.',
  requiresRendering: false,
  details: { text: 'click here', href: '/report' },
  machineDetectable: false,
  humanAssessment: 'Confirm the surrounding sentence does not carry the purpose the link text omits.'
} as const;

/** Canonical engine evidence for a render-dependent notice. */
export const RENDER_NOTICE_EVIDENCE = {
  ruleKey: 'accessibility.color-contrast',
  ruleSetVersion: '1.1.0',
  family: 'contrast',
  locator: null,
  xPath: null,
  elementSnippet: null,
  message:
    "Check 'accessibility.color-contrast' requires rendering (layout/computed style) and was not evaluated: rendering mode is disabled for this audit.",
  remediation: 'Raise the text/background contrast ratio to at least 4.5:1 (3:1 for large text).',
  requiresRendering: true,
  details: { requiresRendering: 'true', renderingEnabled: 'false' },
  machineDetectable: true,
  humanAssessment: null
} as const;

/**
 * Projects an engine evidence document onto the Api finding wire exactly as
 * `AuditWireMapper.ProjectEvidence` does: `message` is lifted to the finding
 * message, `snippet`/`selector` are read verbatim, and every other non-null
 * property becomes a JSON `evidence.details` entry.
 */
export function projectEvidenceToFinding(
  id: string,
  severity: string,
  urlId: string | null,
  evidence: Readonly<Record<string, unknown>>,
  category = 'accessibility'
): Finding {
  const { message, snippet, selector, ...rest } = evidence as Record<string, unknown>;
  const details: Record<string, JsonValue> = {};
  for (const [key, value] of Object.entries(rest)) {
    if (value === null || value === undefined) continue;
    details[key] = JSON.parse(JSON.stringify(value)) as JsonValue;
  }
  return {
    id,
    ruleKey: typeof evidence.ruleKey === 'string' ? evidence.ruleKey : 'accessibility.unknown',
    severity,
    category,
    urlId,
    message: typeof message === 'string' ? message : 'accessibility finding',
    evidence: {
      snippet: typeof snippet === 'string' ? snippet : null,
      selector: typeof selector === 'string' ? selector : null,
      details
    }
  };
}

/** The real producer finding for the fixture missing-alt violation. */
export function missingAltFinding(): Finding {
  return projectEvidenceToFinding('f-a11y-1', 'error', '7', MISSING_ALT_EVIDENCE);
}

/** The real producer finding for the generic-link heuristic signal. */
export function genericLinkFinding(): Finding {
  return projectEvidenceToFinding('f-a11y-2', 'notice', '8', GENERIC_LINK_EVIDENCE);
}

/** The real producer finding for a render-dependent notice. */
export function renderNoticeFinding(): Finding {
  return projectEvidenceToFinding('f-a11y-3', 'notice', '7', RENDER_NOTICE_EVIDENCE);
}

/** Returns a copy of a finding with one `evidence.details` key removed. */
export function withoutEvidenceDetail(finding: Finding, key: string): Finding {
  const details: Record<string, JsonValue> = { ...(finding.evidence?.details ?? {}) };
  delete details[key];
  return { ...finding, evidence: { ...finding.evidence, details } };
}

/** A minimal URL record set for the fixture pages. */
export function accessibilityUrls(): UrlRecordSummary[] {
  return [
    {
      id: '7',
      canonicalUrl: 'http://127.0.0.1:47311/pages/images.html',
      statusCode: 200,
      statusClass: '2xx',
      contentType: 'text/html',
      depth: 1,
      indexable: true,
      title: 'Images'
    },
    {
      id: '8',
      canonicalUrl: 'http://127.0.0.1:47311/pages/report.html',
      statusCode: 200,
      statusClass: '2xx',
      contentType: 'text/html',
      depth: 1,
      indexable: true,
      title: 'Report'
    }
  ];
}

/** Deterministic large violation dataset for the virtualization proof. */
export function seedViolations(count: number): Finding[] {
  const rules = [
    'accessibility.image-alt',
    'accessibility.color-contrast',
    'accessibility.form-label',
    'accessibility.heading-order',
    'accessibility.mobile-viewport'
  ];
  const severities = ['error', 'warning', 'notice'] as const;
  const findings: Finding[] = [];
  for (let index = 0; index < count; index += 1) {
    const ruleKey = rules[index % rules.length];
    const evidence = {
      ruleKey,
      ruleSetVersion: '1.1.0',
      family: 'images',
      locator: `html > body:nth-of-type(1) > img:nth-of-type(${index + 1})`,
      xPath: `/html/body/img[${index + 1}]`,
      elementSnippet: `<img src="/static/image-${index}.png">`,
      message: `Violation ${index} for ${ruleKey}.`,
      remediation: 'Fix the element so it meets the bundled rule.',
      requiresRendering: false,
      details: {},
      machineDetectable: true,
      humanAssessment: null
    };
    findings.push(projectEvidenceToFinding(`f-seed-${index}`, severities[index % severities.length], String(index % 500), evidence));
  }
  return findings;
}

/** Options for the accessibility route table. */
export interface AccessibilityRoutesOptions {
  readonly findings?: readonly Finding[];
  readonly urls?: readonly UrlRecordSummary[];
  /** Fail the findings route with an envelope error. */
  readonly findingsError?: string;
}

/**
 * The accessibility route table: the findings responder honours the locked
 * `category` filter plus offset/limit pagination; the urls responder pages the
 * URL records. Same substring routing contract as the shell harness.
 */
export function accessibilityRoutes(options: AccessibilityRoutesOptions = {}) {
  const findings = options.findings ?? [missingAltFinding(), genericLinkFinding()];
  const urls = options.urls ?? accessibilityUrls();
  return {
    '/findings': (call: FetchCall) => {
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      if (options.findingsError) {
        return { data: null, error: { code: 'internal', message: options.findingsError } };
      }
      const category = query.get('category');
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      const matched = findings.filter((finding) => !category || finding.category === category);
      return {
        data: matched.slice(offset, offset + limit),
        pagination: { offset, limit, total: matched.length }
      };
    },
    '/urls': (call: FetchCall) => {
      const query = new URL(call.url, 'http://127.0.0.1').searchParams;
      const offset = Number(query.get('offset') ?? '0');
      const limit = Number(query.get('limit') ?? '200');
      return {
        data: urls.slice(offset, offset + limit),
        pagination: { offset, limit, total: urls.length }
      };
    }
  };
}

/** Typed fake client over the accessibility routes. */
export function accessibilityClient(options: AccessibilityRoutesOptions = {}) {
  return fakeApiClient(accessibilityRoutes(options));
}

/** Mounts the surface over the fake wire and primes the grid viewport. */
export async function mountAccessibility(options: AccessibilityRoutesOptions = {}, props: Record<string, unknown> = {}) {
  installGridStubs();
  const { api, calls } = accessibilityClient(options);
  const view = await render(<AccessibilitySurface api={api} auditId={AUDIT_ID} {...props} />);
  await flush(150);
  await primeGrid(view.container);
  await flush(50);
  return { view, calls, api };
}

/** Counts mounted grid row DOM nodes. */
export function domRowCount(container: HTMLElement): number {
  return container.querySelectorAll('[data-testid^="cf-grid-row-"]').length;
}
