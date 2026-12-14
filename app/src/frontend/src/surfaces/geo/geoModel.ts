/**
 * GEO readiness view model (WP-12-11, UI-16; FS-CRAWL-002 §13.2/§13.6).
 *
 * Pure projections over the locked `geo.llmsTxt` / `geo.governance` wire rows:
 * per-host llms.txt status cards, an advisory governance matrix with explicit
 * conflict detection, and header counts. No fetching, no invented fields.
 *
 * @module surfaces/geo/geoModel
 */

import type { BotGovernanceRow, LlmsTxtValidation } from '../../contracts/api/geo';
import type { GovernanceVerdictWire } from '../../contracts/api/vocabulary';

/** Status bucket of one host's llms.txt. */
export type LlmsStatus = 'valid' | 'invalid' | 'missing';

/** One host card in the llms.txt status list. */
export interface LlmsHostCard {
  readonly host: string;
  readonly url: string;
  readonly status: LlmsStatus;
  readonly present: boolean;
  readonly valid: boolean;
  readonly issues: readonly string[];
  readonly checkedAt: string;
}

/** One normalized governance matrix row (advisory only). */
export interface GovernanceMatrixView {
  readonly key: string;
  readonly agent: string;
  readonly host: string | null;
  readonly effective: 'allowed' | 'blocked';
  readonly robots: boolean | null;
  readonly llms: boolean | null;
  readonly verdict: GovernanceVerdictWire;
  readonly unreachable: boolean;
  readonly statusCode: number | null;
  readonly error: string | null;
  readonly observedAt: string | null;
  /** Explicit disagreement between robots.txt, llms.txt and the effective verdict, when any. */
  readonly conflict: string | null;
  readonly notes: string | null;
}

/** Header counts for the GEO surface. */
export interface GeoSummary {
  readonly hosts: number;
  readonly validHosts: number;
  readonly invalidHosts: number;
  readonly missingHosts: number;
  readonly agents: number;
  readonly allowed: number;
  readonly blocked: number;
  readonly unspecified: number;
  readonly unreachable: number;
  readonly conflicts: number;
}

/** Status of a host's llms.txt (missing wins over invalid). */
export function llmsStatus(validation: LlmsTxtValidation): LlmsStatus {
  if (!validation.present) return 'missing';
  return validation.valid ? 'valid' : 'invalid';
}

/** Sorted host cards (host ascending, stable). */
export function llmsHostCards(rows: readonly LlmsTxtValidation[]): readonly LlmsHostCard[] {
  return [...rows]
    .sort((left, right) => (left.host < right.host ? -1 : left.host > right.host ? 1 : 0))
    .map((validation) => ({
      host: validation.host,
      url: validation.url,
      status: llmsStatus(validation),
      present: validation.present,
      valid: validation.valid,
      issues: validation.issues,
      checkedAt: validation.checkedAt
    }));
}

/**
 * The verdict shown for a row. The wire's additive `verdict` wins; otherwise
 * the frozen boolean projection is projected honestly (`allowed` → allow,
 * blocked with a known robots/llms denial → deny, otherwise unspecified).
 */
export function governanceVerdict(row: BotGovernanceRow): GovernanceVerdictWire {
  if (row.verdict) return row.verdict;
  if (row.allowed) return row.robotsTxtAllowed === false || row.llmsTxtAllowed === false ? 'deny' : 'allow';
  if (row.robotsTxtAllowed === false || row.llmsTxtAllowed === false) return 'deny';
  return 'unspecified';
}

/**
 * Conflicts the matrix surfaces as badges (§13.2: robots allows an agent while
 * a response/meta layer denies it, or the effective verdict contradicts the
 * individual sources). First matching reason wins; null when consistent.
 */
export function governanceConflict(row: BotGovernanceRow): string | null {
  if (row.robotsTxtAllowed !== null && row.llmsTxtAllowed !== null && row.robotsTxtAllowed !== row.llmsTxtAllowed) {
    return 'robots.txt and llms.txt disagree';
  }
  if (row.robotsTxtAllowed === false && row.allowed) {
    return 'effective access allows a robots-blocked agent';
  }
  if (row.robotsTxtAllowed === true && !row.allowed) {
    return 'effective access blocks a robots-allowed agent';
  }
  if (row.verdict === 'deny' && row.allowed) {
    return 'deny verdict contradicts the effective allow';
  }
  if (row.verdict === 'allow' && !row.allowed) {
    return 'allow verdict contradicts the effective block';
  }
  return null;
}

/** Normalizes governance rows in wire order with conflict detection. */
export function governanceMatrix(rows: readonly BotGovernanceRow[]): readonly GovernanceMatrixView[] {
  return rows.map((row, index) => {
    const verdict = governanceVerdict(row);
    return {
      key: `${row.botName}:${row.host ?? '*'}:${index}`,
      agent: row.botName,
      host: row.host,
      effective: row.allowed ? 'allowed' : 'blocked',
      robots: row.robotsTxtAllowed,
      llms: row.llmsTxtAllowed,
      verdict,
      unreachable: verdict === 'unreachable',
      statusCode: row.statusCode ?? null,
      error: row.error ?? null,
      observedAt: row.observedAt ?? null,
      conflict: governanceConflict(row),
      notes: row.notes
    };
  });
}

/** Header counts across both wire lists. */
export function geoSummary(
  llms: readonly LlmsTxtValidation[],
  governance: readonly BotGovernanceRow[]
): GeoSummary {
  const cards = llmsHostCards(llms);
  const matrix = governanceMatrix(governance);
  return {
    hosts: cards.length,
    validHosts: cards.filter((card) => card.status === 'valid').length,
    invalidHosts: cards.filter((card) => card.status === 'invalid').length,
    missingHosts: cards.filter((card) => card.status === 'missing').length,
    agents: new Set(matrix.map((row) => row.agent)).size,
    allowed: matrix.filter((row) => row.verdict === 'allow').length,
    blocked: matrix.filter((row) => row.verdict === 'deny').length,
    unspecified: matrix.filter((row) => row.verdict === 'unspecified').length,
    unreachable: matrix.filter((row) => row.unreachable).length,
    conflicts: matrix.filter((row) => row.conflict !== null).length
  };
}

/** Human label for a verdict token. */
export function verdictLabel(verdict: GovernanceVerdictWire): string {
  switch (verdict) {
    case 'allow':
      return 'allowed';
    case 'deny':
      return 'denied';
    case 'unreachable':
      return 'unreachable';
    default:
      return 'unspecified';
  }
}

/** Evidence text for an unreachable row: status/error plus observed time. */
export function unreachableEvidence(row: GovernanceMatrixView): string {
  const status = row.statusCode !== null ? `HTTP ${row.statusCode}` : row.error ?? 'no response';
  return row.observedAt ? `${status} · observed ${row.observedAt}` : status;
}
