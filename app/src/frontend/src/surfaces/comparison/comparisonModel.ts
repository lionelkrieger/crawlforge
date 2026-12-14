/**
 * Audit comparison / change-detection engine (WP-12-09, UI-15; FS-CRAWL-001
 * §8.2 "Audit comparison" / §8.1 "Scores" cross-audit trend).
 *
 * Pure, dependency-free model over the LOCKED wire DTOs. It derives the
 * issue trend (newly introduced / resolved / remaining), structural URL
 * changes, disappearing content, and deteriorating health from the stored
 * rows the locked routes already return (`audits.compare`, `audits.listFindings`,
 * `audits.listUrls`, `audits.scores`) plus the project's host mapping. No
 * contract is edited, no new route is required, and nothing is fetched beyond
 * those loopback reads — the whole comparison is offline.
 *
 * @module surfaces/comparison/comparisonModel
 */

import type {
  AuditScores,
  AuditSummary,
  ChartPoint,
  Finding,
  MetricDelta,
  UrlRecordSummary
} from '../../contracts/api/audits';
import type { HostMapping } from '../../contracts/api/projects';

/** A finding normalized for cross-audit identity. */
export interface ComparisonFinding {
  readonly ruleKey: string;
  readonly severity: string;
  readonly category: string;
  readonly canonicalUrl: string | null;
  readonly urlId: string | null;
  readonly message: string;
}

/** Issue trend between two audits. */
export interface IssueTrend {
  readonly newFindings: readonly ComparisonFinding[];
  readonly resolvedFindings: readonly ComparisonFinding[];
  readonly remainingFindings: readonly ComparisonFinding[];
}

/** One URL whose presence changed between the audits. */
export interface ContentUrlChange {
  readonly canonicalUrl: string;
  readonly statusCode: number | null;
  readonly title: string | null;
  readonly indexable: boolean;
}

/** Structural changes: URLs added and removed (canonical-URL identity). */
export interface StructuralChanges {
  readonly addedUrls: readonly ContentUrlChange[];
  readonly removedUrls: readonly ContentUrlChange[];
}

/** One category score delta (null category = overall). */
export interface ScoreDelta {
  readonly category: string | null;
  readonly baseScore: number | null;
  readonly targetScore: number | null;
  readonly delta: number | null;
}

/** Deteriorating-health signals. */
export interface HealthTrend {
  readonly overallScoreDelta: number | null;
  readonly deterioratingCategories: readonly string[];
  readonly worseningMetrics: readonly MetricDelta[];
}

/** The full comparison payload consumed by the UI-15 surface. */
export interface AuditComparisonModel {
  readonly baseAuditId: string;
  readonly targetAuditId: string;
  readonly issues: IssueTrend;
  readonly structural: StructuralChanges;
  readonly disappearingContent: readonly ContentUrlChange[];
  readonly health: HealthTrend;
  readonly contentUrls: readonly string[];
}

/** One audit-history row with its stored score snapshot and retention slot. */
export interface AuditHistoryEntry {
  readonly auditId: string;
  readonly projectId: string;
  readonly state: string;
  readonly startedAt: string | null;
  readonly completedAt: string | null;
  readonly counters: AuditSummary['counters'];
  readonly overallScore: number | null;
  readonly categories: AuditScores['categories'];
  /** 1 = newest; withinDefaultWindow = still inside the §9.5 default (last 10). */
  readonly retention: { readonly position: number; readonly withinDefaultWindow: boolean };
}

/** Retention rollup for the audit-history surface. */
export interface AuditRetentionSummary {
  readonly storedCount: number;
  /** FS-CRAWL-001 §9.5 / CR-012: default retention keeps the last 10 audits. */
  readonly defaultKeepLast: number;
  readonly oldestStartedAt: string | null;
  readonly newestStartedAt: string | null;
}

/** Default per-project audit retention (FS-CRAWL-001 §9.5, CR-012). */
export const DEFAULT_AUDIT_RETENTION = 10;

/** Metric keys whose upward movement is adverse. */
const WORSENING_WHEN_UP: readonly string[] = [
  'scoring.findings.total',
  'scoring.findings.by-severity',
  'scoring.findings.by-category',
  'waf-blocks'
];

/** Metric keys whose downward movement is adverse. */
const WORSENING_WHEN_DOWN: readonly string[] = [
  'scoring.urls.indexable',
  'scoring.urls.total'
];

/** Stable identity of a finding across audits (rule key + canonical URL). */
export function findingIdentity(finding: ComparisonFinding): string {
  return `${finding.ruleKey}|${finding.canonicalUrl ?? ''}`;
}

/** Normalizes a URL through the project's staging↔production host mapping. */
export function normalizeComparisonUrl(
  url: string,
  hostMappings?: readonly HostMapping[] | null
): string {
  try {
    const parsed = new URL(url);
    const mapping = hostMappings?.find(
      (entry) => entry.fromHost.toLowerCase() === parsed.hostname.toLowerCase()
    );
    // Always key on host + path + query (no scheme) so staging and production
    // URLs compare equal; the mapping rewrites a matched host first.
    parsed.hostname = mapping?.toHost ?? parsed.hostname;
    return parsed.host + parsed.pathname + parsed.search;
  } catch {
    return url;
  }
}

/** Maps a wire finding onto the comparison shape, resolving its canonical URL. */
export function toComparisonFinding(
  finding: Finding,
  urlByCanonicalId: ReadonlyMap<string, UrlRecordSummary>
): ComparisonFinding {
  const record = finding.urlId ? urlByCanonicalId.get(finding.urlId) : undefined;
  return {
    ruleKey: finding.ruleKey,
    severity: finding.severity,
    category: finding.category,
    canonicalUrl: record?.canonicalUrl ?? null,
    urlId: finding.urlId,
    message: finding.message
  };
}

/** Builds the issue trend (new / resolved / remaining) from two finding sets. */
export function buildIssueTrend(
  baseFindings: readonly ComparisonFinding[],
  targetFindings: readonly ComparisonFinding[]
): IssueTrend {
  const baseKeys = new Set(baseFindings.map(findingIdentity));
  const targetKeys = new Set(targetFindings.map(findingIdentity));
  const unique = (rows: readonly ComparisonFinding[], keep: (key: string) => boolean): ComparisonFinding[] => {
    const seen = new Set<string>();
    const out: ComparisonFinding[] = [];
    for (const row of rows) {
      const key = findingIdentity(row);
      if (!keep(key) || seen.has(key)) {
        continue;
      }
      seen.add(key);
      out.push(row);
    }
    return out.sort(
      (a, b) =>
        a.ruleKey.localeCompare(b.ruleKey) ||
        (a.canonicalUrl ?? '').localeCompare(b.canonicalUrl ?? '')
    );
  };

  return {
    newFindings: unique(targetFindings, (key) => !baseKeys.has(key)),
    resolvedFindings: unique(baseFindings, (key) => !targetKeys.has(key)),
    remainingFindings: unique(targetFindings, (key) => baseKeys.has(key) && targetKeys.has(key))
  };
}

/** Maps a URL record onto the change-detection shape. */
export function toContentUrlChange(record: UrlRecordSummary): ContentUrlChange {
  return {
    canonicalUrl: record.canonicalUrl,
    statusCode: record.statusCode,
    title: record.title,
    indexable: record.indexable
  };
}

/** Builds structural changes (added / removed URLs) with optional host mapping. */
export function buildStructuralChanges(
  baseUrls: readonly UrlRecordSummary[],
  targetUrls: readonly UrlRecordSummary[],
  hostMappings?: readonly HostMapping[] | null
): StructuralChanges {
  const baseKeys = new Set(baseUrls.map((url) => normalizeComparisonUrl(url.canonicalUrl, hostMappings)));
  const targetKeys = new Set(targetUrls.map((url) => normalizeComparisonUrl(url.canonicalUrl, hostMappings)));
  const added = targetUrls
    .filter((url) => !baseKeys.has(normalizeComparisonUrl(url.canonicalUrl, hostMappings)))
    .map(toContentUrlChange)
    .sort((a, b) => a.canonicalUrl.localeCompare(b.canonicalUrl));
  const removed = baseUrls
    .filter((url) => !targetKeys.has(normalizeComparisonUrl(url.canonicalUrl, hostMappings)))
    .map(toContentUrlChange)
    .sort((a, b) => a.canonicalUrl.localeCompare(b.canonicalUrl));
  return { addedUrls: added, removedUrls: removed };
}

/** Indexable base pages that are absent from the target (disappearing content). */
export function buildDisappearingContent(
  baseUrls: readonly UrlRecordSummary[],
  targetUrls: readonly UrlRecordSummary[],
  hostMappings?: readonly HostMapping[] | null
): readonly ContentUrlChange[] {
  const targetKeys = new Set(targetUrls.map((url) => normalizeComparisonUrl(url.canonicalUrl, hostMappings)));
  return baseUrls
    .filter((url) => url.indexable && !targetKeys.has(normalizeComparisonUrl(url.canonicalUrl, hostMappings)))
    .map(toContentUrlChange)
    .sort((a, b) => a.canonicalUrl.localeCompare(b.canonicalUrl));
}

/** Builds per-category score deltas (overall included, category null). */
export function buildScoreDeltas(base: AuditScores, target: AuditScores): readonly ScoreDelta[] {
  const categories = new Set<string>([
    ...base.categories.map((entry) => entry.category),
    ...target.categories.map((entry) => entry.category)
  ]);
  const deltas: ScoreDelta[] = [
    {
      category: null,
      baseScore: base.overall,
      targetScore: target.overall,
      delta: round(target.overall - base.overall, 2)
    }
  ];
  for (const category of [...categories].sort()) {
    const before = base.categories.find((entry) => entry.category === category)?.score ?? null;
    const after = target.categories.find((entry) => entry.category === category)?.score ?? null;
    deltas.push({
      category,
      baseScore: before,
      targetScore: after,
      delta: before === null || after === null ? null : round(after - before, 2)
    });
  }
  return deltas;
}

/** Builds the deteriorating-health signals from score and metric deltas. */
export function buildHealthTrend(
  scoreDeltas: readonly ScoreDelta[],
  metricDeltas: readonly MetricDelta[]
): HealthTrend {
  const overall = scoreDeltas.find((delta) => delta.category === null);
  return {
    overallScoreDelta: overall?.delta ?? null,
    deterioratingCategories: scoreDeltas
      .filter((delta) => delta.category !== null && delta.delta !== null && delta.delta < 0)
      .map((delta) => delta.category as string),
    worseningMetrics: metricDeltas.filter(isWorseningMetric)
  };
}

/** True when a metric delta moved adversely (unknown metrics are ignored). */
export function isWorseningMetric(delta: MetricDelta): boolean {
  if (WORSENING_WHEN_UP.includes(delta.metric)) {
    return delta.delta > 0;
  }
  if (WORSENING_WHEN_DOWN.includes(delta.metric)) {
    return delta.delta < 0;
  }
  return false;
}

/** Builds the cross-audit score trend points (oldest first) for the chart surface. */
export function buildScoreTrend(entries: readonly AuditHistoryEntry[]): readonly ChartPoint[] {
  return entries
    .filter((entry) => entry.startedAt !== null && entry.overallScore !== null)
    .slice()
    .sort((a, b) => (a.startedAt as string).localeCompare(b.startedAt as string))
    .map((entry) => ({
      label: (entry.startedAt as string).slice(0, 10),
      value: entry.overallScore as number
    }));
}

/** Builds the newest-first audit history with retention slots. */
export function buildAuditHistory(
  audits: readonly AuditSummary[],
  scoresByAuditId: ReadonlyMap<string, AuditScores | null>
): readonly AuditHistoryEntry[] {
  const sorted = audits
    .slice()
    .sort((a, b) => (b.startedAt ?? '').localeCompare(a.startedAt ?? ''));
  return sorted.map((audit, index) => {
    const scores = scoresByAuditId.get(audit.id) ?? null;
    return {
      auditId: audit.id,
      projectId: audit.projectId,
      state: audit.state,
      startedAt: audit.startedAt,
      completedAt: audit.completedAt,
      counters: audit.counters,
      overallScore: scores?.overall ?? null,
      categories: scores?.categories ?? [],
      retention: {
        position: index + 1,
        withinDefaultWindow: index + 1 <= DEFAULT_AUDIT_RETENTION
      }
    };
  });
}

/** Builds the retention rollup for the history surface. */
export function buildRetentionSummary(entries: readonly AuditHistoryEntry[]): AuditRetentionSummary {
  const started = entries
    .map((entry) => entry.startedAt)
    .filter((value): value is string => value !== null);
  return {
    storedCount: entries.length,
    defaultKeepLast: DEFAULT_AUDIT_RETENTION,
    oldestStartedAt: started.length > 0 ? started[started.length - 1] : null,
    newestStartedAt: started.length > 0 ? started[0] : null
  };
}

/** Canonical URLs present in both audits (content-comparison candidates). */
export function sharedContentUrls(
  baseUrls: readonly UrlRecordSummary[],
  targetUrls: readonly UrlRecordSummary[],
  hostMappings?: readonly HostMapping[] | null
): readonly string[] {
  const targetKeys = new Set(targetUrls.map((url) => normalizeComparisonUrl(url.canonicalUrl, hostMappings)));
  return baseUrls
    .map((url) => url.canonicalUrl)
    .filter((url) => targetKeys.has(normalizeComparisonUrl(url, hostMappings)));
}

function round(value: number, digits: number): number {
  const factor = 10 ** digits;
  return Math.round(value * factor) / factor;
}
