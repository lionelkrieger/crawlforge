/**
 * Performance / Core Web Vitals specialist surface barrel (WP-12-02, UI-16).
 *
 * UI-16 Performance specialist surface: per-URL lab vitals (LCP/INP/CLS/TTFB),
 * performance budgets, code coverage and page composition. Consumes the
 * persisted findings and the metric_summaries chart-series read surface.
 *
 * Mounting / routes / nav entries are coordinator wiring — see the WP-12-02
 * handoff. Everything here codes against the locked frontend contracts.
 *
 * @module surfaces/specialist/performance
 */

// Pure logic (wire-bound readers / aggregation).
export {
  PERFORMANCE_METRIC_KEYS,
  PERFORMANCE_RULE_KEYS,
  VITAL_METRIC_KEYS,
  LAB_METRIC_KEYS,
  COMPOSITION_METRIC_KEYS,
  PERFORMANCE_SURFACE_METRIC_KEYS,
  PERFORMANCE_METRIC_LABELS,
  PERFORMANCE_RULE_LABELS,
  VITAL_BANDS,
  vitalBand,
  vitalBandRank,
  performanceMetricLabel,
  performanceRuleLabel,
  performanceMetricUnit,
  type MetricUnit,
  type VitalBandName
} from './performanceKeys';
export {
  buildVitalRows,
  buildBudgetRows,
  buildPerformanceSummary,
  type PerformanceVitalRow,
  type PerformanceBudgetRow,
  type PerformanceComposition,
  type PerformanceSummary
} from './performanceModel';
export { loadPerformance, type PerformanceResult } from './performanceData';

// Components.
export { PerformanceSurface, type PerformanceSurfaceProps } from './PerformanceSurface';
