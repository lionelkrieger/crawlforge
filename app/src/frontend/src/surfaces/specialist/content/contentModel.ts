/**
 * Content & SEO specialist view models (WP-12-08, UI-16; FS-CRAWL-001 §8.2,
 * FS-CRAWL-002 §8.3). Pure projections over the locked read DTOs: n-grams,
 * semantic linking, structured data, technology, scores, link equity,
 * redirect-matrix tiers and WAF. No fetching, no invented fields.
 *
 * @module surfaces/specialist/content/contentModel
 */

import type {
  AuditScores,
  CategoryScore,
  Finding,
  LinkEdge,
  UrlRecordSummary
} from '../../../contracts/api/audits';
import type { NgramCannibalizationCluster, NgramRow } from '../../../contracts/api/ngrams';
import type { LinkOpportunity } from '../../../contracts/api/semantics';
import type { TechnologyDetection } from '../../../contracts/api/content';
import type { RedirectMatrixResult } from '../../../contracts/api/redirect-matrix';
import type { WafBlock, WafBlocksSummary } from '../../../contracts/api/waf';
import { templateKeyForUrl } from '../../../graphs/graphModel';

/** One n-gram explorer row. */
export interface NgramViewRow {
  readonly key: string;
  readonly ngram: string;
  readonly zone: string;
  readonly count: number;
  readonly density: number | null;
  readonly urlId: string | null;
}

/** Flattens n-gram rows deterministically (count desc, ngram, zone). */
export function ngramRows(rows: readonly NgramRow[]): readonly NgramViewRow[] {
  return [...rows]
    .sort((a, b) => b.count - a.count || (a.ngram < b.ngram ? -1 : a.ngram > b.ngram ? 1 : 0) || (a.zone < b.zone ? -1 : 1))
    .map((row, index) => ({
      key: `${row.ngram}:${row.zone}:${row.urlId ?? 'site'}:${index}`,
      ngram: row.ngram,
      zone: row.zone,
      count: row.count,
      density: row.density ?? null,
      urlId: row.urlId ?? null
    }));
}

/** The 4-zone model totals (unknown zones kept verbatim). */
export function ngramZoneCounts(rows: readonly NgramRow[]): Readonly<Record<string, number>> {
  const counts: Record<string, number> = {};
  for (const row of rows) counts[row.zone] = (counts[row.zone] ?? 0) + row.count;
  return counts;
}

/** One cannibalization row (contested n-gram on one page). */
export interface CannibalizationRow {
  readonly key: string;
  readonly ngram: string;
  readonly urlId: string;
  readonly canonicalUrl: string;
  readonly occurrences: number;
}

/** Flattens cannibalization clusters, busiest page first per n-gram. */
export function cannibalizationRows(clusters: readonly NgramCannibalizationCluster[]): readonly CannibalizationRow[] {
  return clusters.flatMap((cluster) =>
    [...cluster.pages]
      .sort((a, b) => b.occurrences - a.occurrences || (a.canonicalUrl < b.canonicalUrl ? -1 : 1))
      .map((page) => ({
        key: `${cluster.ngram}:${page.urlId}`,
        ngram: cluster.ngram,
        urlId: page.urlId,
        canonicalUrl: page.canonicalUrl,
        occurrences: page.occurrences
      }))
  );
}

/** Similarity bands for semantic link opportunities. */
export type SemanticBand = 'high' | 'medium' | 'low';

/** Band of a cosine similarity (high ≥ 0.8, medium ≥ 0.6, else low). */
export function semanticBand(similarity: number): SemanticBand {
  if (similarity >= 0.8) return 'high';
  if (similarity >= 0.6) return 'medium';
  return 'low';
}

/** One semantic opportunity row with its band. */
export interface SemanticOpportunityRow extends LinkOpportunity {
  readonly key: string;
  readonly band: SemanticBand;
}

/** Sorted semantic opportunities (similarity desc) with bands. */
export function semanticOpportunityRows(opportunities: readonly LinkOpportunity[]): readonly SemanticOpportunityRow[] {
  return [...opportunities]
    .sort((a, b) => b.similarity - a.similarity)
    .map((opportunity, index) => ({
      ...opportunity,
      key: `${opportunity.sourceUrlId}->${opportunity.targetUrlId}:${index}`,
      band: semanticBand(opportunity.similarity)
    }));
}

/** Counts per semantic band. */
export function semanticBandCounts(rows: readonly SemanticOpportunityRow[]): Readonly<Record<SemanticBand, number>> {
  const counts: Record<SemanticBand, number> = { high: 0, medium: 0, low: 0 };
  for (const row of rows) counts[row.band] += 1;
  return counts;
}

/** One structured-data finding joined to its URL. */
export interface StructuredDataRow {
  readonly key: string;
  readonly urlId: string | null;
  readonly url: string | null;
  readonly template: string;
  readonly ruleKey: string;
  readonly severity: string;
  readonly message: string;
}

/** True when a finding belongs to the structured-data family. */
function isStructuredDataFinding(finding: Finding): boolean {
  return finding.category.toLowerCase() === 'structured-data' || finding.ruleKey.startsWith('structured-data.');
}

/** Joins structured-data findings to URL summaries and their templates. */
export function structuredDataRows(findings: readonly Finding[], urls: readonly UrlRecordSummary[]): readonly StructuredDataRow[] {
  const byId = new Map(urls.map((url) => [url.id, url]));
  return findings
    .filter(isStructuredDataFinding)
    .map((finding) => {
      const url = finding.urlId ? byId.get(finding.urlId) : undefined;
      const canonical = url?.canonicalUrl ?? null;
      return {
        key: finding.id,
        urlId: finding.urlId,
        url: canonical,
        template: canonical ? templateKeyForUrl(canonical) : '(unknown)',
        ruleKey: finding.ruleKey,
        severity: finding.severity,
        message: finding.message
      };
    })
    .sort((a, b) => (a.template < b.template ? -1 : a.template > b.template ? 1 : a.ruleKey < b.ruleKey ? -1 : 1));
}

/** Errors per template (count desc, template). */
export function structuredDataByTemplate(
  rows: readonly StructuredDataRow[]
): readonly { template: string; count: number; errors: number; warnings: number }[] {
  const grouped = new Map<string, { count: number; errors: number; warnings: number }>();
  for (const row of rows) {
    const entry = grouped.get(row.template) ?? { count: 0, errors: 0, warnings: 0 };
    entry.count += 1;
    if (row.severity === 'error') entry.errors += 1;
    if (row.severity === 'warning') entry.warnings += 1;
    grouped.set(row.template, entry);
  }
  return [...grouped.entries()]
    .map(([template, entry]) => ({ template, ...entry }))
    .sort((a, b) => b.count - a.count || (a.template < b.template ? -1 : 1));
}

/** Technologies sorted by confidence desc then name. */
export function technologyRows(rows: readonly TechnologyDetection[]): readonly TechnologyDetection[] {
  return [...rows].sort(
    (a, b) => b.confidence - a.confidence || (a.name < b.name ? -1 : a.name > b.name ? 1 : 0)
  );
}

/** Count of detections per vendor category. */
export function technologyCategoryCounts(rows: readonly TechnologyDetection[]): Readonly<Record<string, number>> {
  const counts: Record<string, number> = {};
  for (const row of rows) counts[row.category] = (counts[row.category] ?? 0) + 1;
  return counts;
}

/** One score row: the overall score first, then categories. */
export interface ScoreRow {
  readonly key: string;
  readonly label: string;
  readonly score: number;
  readonly findingCount: number | null;
  readonly overall: boolean;
}

/** Projects the scores payload into stable rows. */
export function scoreRows(scores: AuditScores | null): readonly ScoreRow[] {
  if (!scores) return [];
  const categories: readonly CategoryScore[] = scores.categories;
  return [
    { key: 'overall', label: 'Overall', score: scores.overall, findingCount: null, overall: true },
    ...[...categories]
      .sort((a, b) => a.category.localeCompare(b.category))
      .map((category) => ({
        key: category.category,
        label: category.category,
        score: category.score,
        findingCount: category.findingCount,
        overall: false
      }))
  ];
}

/** One link-equity row aggregated per target URL. */
export interface EquityRow {
  readonly key: string;
  readonly targetUrlId: string;
  readonly url: string | null;
  readonly weightedEquity: number;
  readonly linkCount: number;
  readonly zoneMix: Readonly<Record<string, number>>;
}

/** Aggregates zone-weighted link equity per target URL, strongest first. */
export function equityRows(links: readonly LinkEdge[], urls: readonly UrlRecordSummary[]): readonly EquityRow[] {
  const byId = new Map(urls.map((url) => [url.id, url]));
  const grouped = new Map<string, { weighted: number; links: number; zones: Record<string, number> }>();
  for (const link of links) {
    const entry = grouped.get(link.targetUrlId) ?? { weighted: 0, links: 0, zones: {} };
    entry.weighted += link.weightedEquity ?? link.equityWeight ?? 0;
    entry.links += 1;
    const zone = link.domZone ?? 'unknown';
    entry.zones[zone] = (entry.zones[zone] ?? 0) + 1;
    grouped.set(link.targetUrlId, entry);
  }
  return [...grouped.entries()]
    .map(([targetUrlId, entry]) => ({
      key: targetUrlId,
      targetUrlId,
      url: byId.get(targetUrlId)?.canonicalUrl ?? null,
      weightedEquity: Math.round(entry.weighted * 1000) / 1000,
      linkCount: entry.links,
      zoneMix: entry.zones
    }))
    .sort((a, b) => b.weightedEquity - a.weightedEquity || a.targetUrlId.localeCompare(b.targetUrlId));
}

/** The five redirect-matrix verdict tiers (§10.3 precedence) plus annotation. */
export type MatrixTier = 'chain-exceeded' | 'final-non-200' | 'target-mismatch' | 'canonical-mismatch' | 'pass' | 'unverifiable';

/** Ordered tier descriptors (first failure wins). */
export const MATRIX_TIERS: readonly { id: MatrixTier; label: string; severity: string }[] = [
  { id: 'chain-exceeded', label: 'Chain exceeded / loop', severity: 'error' },
  { id: 'final-non-200', label: 'Final non-200', severity: 'error' },
  { id: 'target-mismatch', label: 'Target mismatch', severity: 'error' },
  { id: 'canonical-mismatch', label: 'Canonical mismatch', severity: 'warning' },
  { id: 'pass', label: 'Pass', severity: 'pass' },
  { id: 'unverifiable', label: 'Unverifiable (WAF-blocked)', severity: 'notice' }
];

/** Classifies a wire verdict token into the precedence tier. */
export function matrixTier(verdict: string): MatrixTier {
  const token = verdict.toLowerCase();
  if (token.includes('chain-exceeded') || token.includes('loop')) return 'chain-exceeded';
  if (token.includes('final-non-200')) return 'final-non-200';
  if (token.includes('target-mismatch')) return 'target-mismatch';
  if (token.includes('canonical-mismatch')) return 'canonical-mismatch';
  if (token.includes('pass')) return 'pass';
  return 'unverifiable';
}

/** One matrix group: tier descriptor plus its rows. */
export interface MatrixGroup {
  readonly tier: MatrixTier;
  readonly label: string;
  readonly severity: string;
  readonly rows: readonly RedirectMatrixResult[];
}

/** Groups matrix results by precedence tier (ordered tiers, empty included). */
export function matrixGroups(results: readonly RedirectMatrixResult[]): readonly MatrixGroup[] {
  return MATRIX_TIERS.map((tier) => ({
    tier: tier.id,
    label: tier.label,
    severity: tier.severity,
    rows: results.filter((result) => matrixTier(result.verdict) === tier.id)
  }));
}

/** WAF provider counts from the live summary (falls back to grouped blocks). */
export function wafProviderCounts(
  summary: WafBlocksSummary | null,
  blocks: readonly WafBlock[]
): Readonly<Record<string, number>> {
  if (summary) return summary.byProvider;
  const counts: Record<string, number> = {};
  for (const block of blocks) counts[block.provider] = (counts[block.provider] ?? 0) + 1;
  return counts;
}

/** WAF challenge-class counts from the live summary (falls back to blocks). */
export function wafChallengeCounts(
  summary: WafBlocksSummary | null,
  blocks: readonly WafBlock[]
): Readonly<Record<string, number>> {
  if (summary) return summary.byChallengeClass;
  const counts: Record<string, number> = {};
  for (const block of blocks) counts[block.challengeClass] = (counts[block.challengeClass] ?? 0) + 1;
  return counts;
}

/** Formats the block rate as a percentage with one decimal. */
export function formatBlockRate(summary: WafBlocksSummary | null): string {
  if (!summary) return '—';
  return `${(summary.blockRate * 100).toFixed(1)}%`;
}
