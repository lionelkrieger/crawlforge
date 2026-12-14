/**
 * Comparison surface barrel (WP-12-09). UI-15 (audit comparison) and UI-07
 * (audit history & retention) plus the pure comparison/change-detection model
 * and the locked-route loaders. Shell mounting is owned by the slice wiring
 * workpiece (WP-12-18).
 *
 * @module surfaces/comparison
 */

export { AuditComparisonSurface, type AuditComparisonSurfaceProps } from './AuditComparisonSurface';
export { AuditHistorySurface, type AuditHistorySurfaceProps } from './AuditHistorySurface';
export {
  loadAuditComparison,
  loadAuditHistory,
  loadAuditOptions,
  loadContentComparison,
  type AuditComparisonState,
  type AuditHistoryState
} from './comparisonData';
export {
  buildAuditHistory,
  buildDisappearingContent,
  buildHealthTrend,
  buildIssueTrend,
  buildRetentionSummary,
  buildScoreDeltas,
  buildScoreTrend,
  buildStructuralChanges,
  DEFAULT_AUDIT_RETENTION,
  findingIdentity,
  isWorseningMetric,
  normalizeComparisonUrl,
  sharedContentUrls,
  toComparisonFinding,
  type AuditHistoryEntry,
  type AuditRetentionSummary,
  type ComparisonFinding,
  type ContentUrlChange,
  type HealthTrend,
  type IssueTrend,
  type ScoreDelta,
  type StructuralChanges
} from './comparisonModel';
