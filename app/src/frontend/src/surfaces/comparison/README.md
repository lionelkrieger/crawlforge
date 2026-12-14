# Comparison surface (WP-12-09) — component notes

UI-15 (audit comparison) and UI-07 (audit history & retention), plus the pure
comparison/change-detection model and the locked-route loaders.

- `comparisonModel.ts` — pure derivations over the LOCKED wire DTOs: issue trend
  (new/resolved/remaining by rule key + canonical URL), structural URL changes,
  disappearing indexable content, score deltas, deteriorating health, score
  trend points, audit history + retention slots, host-mapped URL alignment.
- `comparisonData.ts` — loaders over `audits.list`, `audits.listFindings`,
  `audits.listUrls`, `audits.compare`, `audits.scores`, `audits.compareContent`.
  Offline-first: any failure degrades to an honest null/empty + message.
- `AuditComparisonSurface.tsx` — UI-15 (two audit selectors, issue trend,
  structural changes, disappearing content, health, offline content comparison).
- `AuditHistorySurface.tsx` — UI-07 (stored audits + retention slots + the
  accepted `ScoreTrendSurface`).
- `index.ts` — barrel for the wiring workpiece (WP-12-18).

No contract is edited and no new route is required. Shell mounting and DI
registration are owned by WP-12-18; see `WP-12-09-HANDOFF.md` (in the sibling
`Scoring/` folder) for exact symbols and call sites.
