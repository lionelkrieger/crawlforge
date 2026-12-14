/**
 * Log analyzer view model (WP-12-11, UI-17; FS-CRAWL-002 §11.9).
 *
 * Pure projections over the locked log wire rows: import-state presentation,
 * correlation tab descriptors, and bounded chart series derived from real rows
 * (hit timeline by last-seen day, hit-count distribution). No fetching and no
 * invented fields.
 *
 * @module surfaces/logs/logsModel
 */

import type { ChartPoint } from '../../contracts/api/audits';
import type { LogCorrelationRow, LogCorrelationSummary, LogCorrelationView, LogImport, LogImportCounters } from '../../contracts/api/logs';

/** One correlation tab: wire view plus its UI label and finding severity. */
export interface CorrelationTab {
  readonly id: LogCorrelationView;
  readonly label: string;
  readonly description: string;
}

/** The three §11.5 correlation views, in review order. */
export const CORRELATION_TABS: readonly CorrelationTab[] = [
  {
    id: 'orphans',
    label: 'True orphans',
    description: 'URLs with search-bot hits that the crawl never discovered (Warning).'
  },
  {
    id: 'budget-waste',
    label: 'Budget waste',
    description: 'Search-bot hits above threshold on non-200, non-indexable or trap URLs (Warning).'
  },
  {
    id: 'uncrawled-indexable',
    label: 'Uncrawled indexable',
    description: 'Indexable crawled URLs with zero search-bot hits in the window (Notice).'
  }
];

/** Badge tone for an import state. */
export function importStateTone(state: LogImport['state']): 'info' | 'success' | 'danger' | 'warning' {
  switch (state) {
    case 'completed':
      return 'success';
    case 'failed':
      return 'danger';
    case 'running':
      return 'info';
    default:
      return 'warning';
  }
}

/** Short import counter line. */
export function formatCounters(counters: LogImportCounters | undefined): string {
  if (!counters) return 'no counters yet';
  return `${counters.linesAccepted.toLocaleString()} accepted · ${counters.linesRejected.toLocaleString()} rejected · ${counters.linesParsed.toLocaleString()} parsed`;
}

/** Correlation summary chips (same counts as the explorer meta). */
export function summaryChips(summary: LogCorrelationSummary | null | undefined): readonly { label: string; value: number }[] {
  return [
    { label: 'Orphans', value: summary?.orphanCount ?? 0 },
    { label: 'Budget waste', value: summary?.budgetWasteCount ?? 0 },
    { label: 'Uncrawled indexable', value: summary?.uncrawledIndexableCount ?? 0 }
  ];
}

/**
 * Hit timeline as pre-bucketed points: rows grouped by the UTC day of their
 * last-seen timestamp, ordered ascending. Rows without a timestamp are
 * skipped (the wire carries null for never-seen URLs).
 */
export function timelineFromRows(rows: readonly LogCorrelationRow[]): readonly ChartPoint[] {
  const counts = new Map<string, number>();
  for (const row of rows) {
    if (!row.lastSeen) continue;
    const day = row.lastSeen.slice(0, 10);
    counts.set(day, (counts.get(day) ?? 0) + row.hits);
  }
  return [...counts.entries()]
    .sort(([left], [right]) => (left < right ? -1 : left > right ? 1 : 0))
    .map(([label, value]) => ({ label, value }));
}

/** Hit-count distribution buckets (1, 2–5, 6–20, 21–100, 100+). */
export function hitDistribution(rows: readonly LogCorrelationRow[]): readonly ChartPoint[] {
  const buckets: ChartPoint[] = [
    { label: '1', value: 0 },
    { label: '2–5', value: 0 },
    { label: '6–20', value: 0 },
    { label: '21–100', value: 0 },
    { label: '100+', value: 0 }
  ];
  const counts = buckets.map((bucket) => bucket.value);
  for (const row of rows) {
    const hits = row.hits;
    const index = hits <= 1 ? 0 : hits <= 5 ? 1 : hits <= 20 ? 2 : hits <= 100 ? 3 : 4;
    counts[index] += 1;
  }
  return buckets.map((bucket, index) => ({ label: bucket.label, value: counts[index] }));
}
