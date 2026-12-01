/**
 * SiteTypeFindingsPanel — site-type & consent findings with evidence
 * (WP-11-04; FS-CRAWL-001 §7.19 + §14.2.1; UI-12 issue-explorer specialist view
 * and UI-16 "Analytics and tagging" consent view).
 *
 * View bindings delivered here (D-028 R11): CAP-B-X03 (soft-404), CAP-A-X18
 * (service worker), CAP-A-X15/X16 (postback / hash route), CAP-B-X05 (client-side
 * redirect), CAP-C-X05 (ViewState weight) and CAP-H-X06 / CAP-A-X19 (consent
 * coverage). Pure presentational and dependency-free: it filters a Finding[] to
 * the site-type / consent rule keys and renders each with its severity, human
 * rule label, message and local evidence (snippet / selector / details), with an
 * affected-URL drill-down. WP-11-05 mounts it (UI-12 specialist view / UI-16
 * Analytics and tagging); the generic IssueExplorer already lists these findings
 * once the backend emits them — this panel is the focused, evidence-rich view.
 *
 * @module surfaces/sitetypes/SiteTypeFindingsPanel
 */

import type { Finding, FindingEvidence } from '../../contracts/api/audits';
import { Badge, severityTone } from '../explorers/cells';
import { isSiteTypeFindingRuleKey, siteTypeRuleLabel } from './siteTypeRules';
import './sitetypes.css';

/** Panel props. */
export interface SiteTypeFindingsPanelProps {
  /** The findings to render (any rule keys; filtered unless filterToSiteTypes=false). */
  readonly findings: readonly Finding[];
  /** Filter to the site-type / consent rule keys (default true). */
  readonly filterToSiteTypes?: boolean;
  /** Section heading. */
  readonly title?: string;
  /** Affected-URL drill-down callback (receives the finding's urlId). */
  readonly onOpenUrl?: (urlId: string) => void;
  /** Root data-testid. */
  readonly testId?: string;
}

/** Renders one evidence value (string/number/boolean) compactly. */
function evidenceValue(value: unknown): string {
  if (value === null || value === undefined) return '—';
  if (typeof value === 'string') return value;
  if (typeof value === 'number' || typeof value === 'boolean') return String(value);
  return JSON.stringify(value);
}

/** The evidence block of one finding (snippet / selector / details). */
function FindingEvidenceBlock({ evidence, testId }: { readonly evidence: FindingEvidence; readonly testId: string }) {
  const details = evidence.details ?? {};
  const detailKeys = Object.keys(details);
  return (
    <div className="cf-sitetypes-evidence" data-testid={`${testId}-evidence`}>
      {evidence.selector ? (
        <div data-testid={`${testId}-selector`}>selector: {evidence.selector}</div>
      ) : null}
      {evidence.snippet ? (
        <pre className="cf-sitetypes-evidence" data-testid={`${testId}-snippet`}>{evidence.snippet}</pre>
      ) : null}
      {detailKeys.length > 0 ? (
        <div data-testid={`${testId}-details`}>
          {detailKeys.map((key) => (
            <div key={key}>
              {key}: {evidenceValue(details[key])}
            </div>
          ))}
        </div>
      ) : null}
    </div>
  );
}

/** The site-type / consent findings-with-evidence view. */
export function SiteTypeFindingsPanel({
  findings,
  filterToSiteTypes = true,
  title = 'Site-type & consent findings',
  onOpenUrl,
  testId = 'site-type-findings'
}: SiteTypeFindingsPanelProps) {
  const rows = filterToSiteTypes ? findings.filter((finding) => isSiteTypeFindingRuleKey(finding.ruleKey)) : findings;
  return (
    <section className="cf-sitetypes-section" data-testid={testId} aria-label={title}>
      <h4>
        {title} ({rows.length})
      </h4>
      {rows.length === 0 ? (
        <p className="cf-sitetypes-empty" data-testid={`${testId}-empty`}>No site-type or consent findings.</p>
      ) : (
        <ul className="cf-sitetypes-list">
          {rows.map((finding) => (
            <li
              key={finding.id}
              className="cf-sitetypes-finding"
              data-testid={`${testId}-finding`}
              data-rule-key={finding.ruleKey}
            >
              <div className="cf-sitetypes-finding-head">
                <Badge tone={severityTone(finding.severity)}>{finding.severity}</Badge>
                <span className="cf-sitetypes-finding-rule" data-testid={`${testId}-rule`}>
                  {siteTypeRuleLabel(finding.ruleKey)}
                </span>
                <span className="cf-sitetypes-finding-message" data-testid={`${testId}-message`}>
                  {finding.message}
                </span>
                {finding.urlId && onOpenUrl ? (
                  <button
                    type="button"
                    className="cf-sitetypes-page"
                    data-testid={`${testId}-open-url`}
                    data-url-id={finding.urlId}
                    onClick={() => onOpenUrl(finding.urlId as string)}
                  >
                    Open affected URL
                  </button>
                ) : null}
              </div>
              {finding.evidence ? (
                <FindingEvidenceBlock evidence={finding.evidence} testId={`${testId}-finding-${finding.id}`} />
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}