# WP-12-09 — Comparisons, Audit History, Trends & Change Detection

Builder: `cf-wp-12-09` (SUCCESSOR #2; predecessor `09e420e6` died via network
transport ~11:22 with no closing message and no source work). Provider/model:
`longcat / LongCat-2.5-Preview` (standard tier, D-051 wave-12-V2 batch 4).
Started fresh: no predecessor files existed in `owned_paths`.

## 1. What existed (baseline, inspected, not duplicated)

- `Audit\Scoring\` already had `AuditComparisonReader` (new/resolved findings by
  (rule_key, canonical_url), metric deltas, score deltas — fully offline),
  `AuditScoringService`, `AuditScoreRecorder`, `FindingSuppressionService`,
  `SuppressionMatcher`, `ScoringRecomputeCoordinator`, `ScoringMetricKeys`.
- `AuditComparisonReader` is already registered in DI
  (`Host\Composition\EngineServicesModule.cs:473`) and consumed by MCP
  (`McpModule.cs:80`).
- The locked REST surface already had `GET /api/audits/compare`
  (`AuditsController.cs:513`, incl. `hostMapping`), `GET
  /api/audits/compare/content` (`ContentExplorerController.cs:60`), `GET
  /api/audits/{id}/scores` (`AuditExplorerController.cs:599`) and `GET
  /api/audits` with a `projectId` filter (`AuditsController.cs:353`).
- The locked frontend contracts already had `AuditCompareResponse`,
  `AuditScores`, `MetricDelta`, `ContentCompareResponse` and the route bindings.
- `ScoreTrendSurface` (`surfaces/dashboards/`) existed but was unmounted.

So the engine gap was **trend/change detection** and the whole **UI-15/UI-07
surface layer**; the REST read surface was already present.

## 2. What this workpiece added (all inside `owned_paths`)

### Backend engine — `app\src\backend\CrawlForge.Audit\Scoring\`
- `AuditHistoryModels.cs` — `AuditCountersSnapshot` (consumer counter keys),
  `AuditCategoryScore`, `AuditHistoryEntry`, `AuditScoreTrendPoint`,
  `AuditHistoryResult`.
- `AuditHistoryReader.cs` — reads stored `audits` + `audit_scores` for a
  project and assembles the audit history and the chronological score trend.
  Fully offline; `ParseCounters` mirrors `AuditWireMapper.ParseCounters`
  (`discovered/fetched/failed` → `queued/fetched/error`, additive `wafBlocked`).
- `AuditChangeDetectionModels.cs` — `IssueTrend` (new/resolved/**remaining**),
  `StructuralChanges` (added/removed URLs), `ContentUrlChange`,
  `HealthTrend` (overall delta, deteriorating categories, adverse metrics),
  `AuditChangeDetectionResult`.
- `AuditChangeDetectionReader.cs` — derives issue trend, structural changes,
  disappearing content (indexable base pages absent from the target) and
  deteriorating health from stored findings / `url_records` / `audit_scores` /
  `metric_summaries`. `IsWorsening` classifies known metric directions.

### Frontend surfaces — `app\src\frontend\src\surfaces\comparison\`
- `comparisonModel.ts` — pure change-detection engine over the locked wire DTOs
  (issue trend, structural changes, disappearing content, score deltas, health,
  score trend, history + retention slots, staging↔production host-mapped URL
  alignment).
- `comparisonData.ts` — loaders over the locked routes (`audits.list`,
  `audits.listFindings`, `audits.listUrls`, `audits.compare`, `audits.scores`,
  `audits.compareContent`); offline-first degradation.
- `AuditComparisonSurface.tsx` — **UI-15**: two audit selectors, newly
  introduced / resolved / remaining issue trend, structural added/removed URLs,
  disappearing content, deteriorating health, and a per-shared-URL offline
  content comparison (title/headings/text/metadata).
- `AuditHistorySurface.tsx` — **UI-07**: stored audits with counters, stored
  score snapshot and retention slot (§9.5 default = last 10), plus the score
  trend through the accepted `ScoreTrendSurface`.
- `index.ts`, `README.md`.

### Tests — owned test folders
- `app\tests\CrawlForge.Audit.Tests\Scoring\`
  - `AuditHistoryReaderTests.cs` (5 tests)
  - `AuditChangeDetectionReaderTests.cs` (7 tests)
  - `ComparisonConformanceTests.cs` (2 tests — contract_tests payload 1:
    locks the camelCase wire field names and the base/target→before/after
    mapping through the real engine output)
  - `Support\ScoringRealStack.cs` — added `AddAuditAtAsync(startedAt,
    snapshotJson, countersJson)` (existing `AddAuditAsync` delegates to it).
- `app\tests\frontend\comparison\`
  - `comparisonModel.test.ts` (13)
  - `auditComparisonSurface.test.tsx` (8)
  - `comparison.conformance.test.ts` (3 — describe **ComparisonConformanceTests**)
  - `contentComparison.conformance.test.ts` (4 — describe
    **ContentComparisonConformanceTests**; asserts the offline single-route read)
  - `helpers.ts` (real-wire fake route table).

## 3. Wiring / registration / mounting handed to WP-12-18 (D-053)

Nothing below was written by this builder.

### 3.1 DI registration (Host/Composition — WP-12-18)
Add next to the existing `AuditComparisonReader` registration at
`Host\Composition\EngineServicesModule.cs:473`:

```csharp
services.AddSingleton(p => new AuditHistoryReader(p.GetRequiredService<IDbProvider>()));
services.AddSingleton(p => new AuditChangeDetectionReader(p.GetRequiredService<IDbProvider>()));
```

(`AuditComparisonReader` is already registered there.)

### 3.2 REST (Api/Controllers — WP-12-18)
No new route is required: UI-15/UI-07 are built entirely on the locked routes
listed in §1. Do **not** add fields to `AuditCompareResponse` /
`ContentCompareResponseWire`; that is a contract change (Tier-1). The rich
`AuditChangeDetectionResult` / `AuditHistoryResult` are engine read models
available for a future additive amendment or MCP resource if the owner wants
them exposed.

### 3.3 Frontend mounting (shell — WP-12-18)
Import from `src/frontend/src/surfaces/comparison` (barrel `index.ts`):

- **UI-15**: mount `AuditComparisonSurface` inside `FE\shell\AuditViews.tsx`
  `ReportView` (add a report-nav button `report-nav-comparison`), passing
  `api={services.api}`, `projectId` (active project), `baseAuditId` /
  `targetAuditId` (optional; the surface auto-selects completed audits),
  `hostMappings` (project host mapping from the store/project detail), and
  optionally `initialContentUrl`.
- **UI-07**: mount `AuditHistorySurface` in the project view
  (`FE\shell\ProjectViews.tsx`) with `api`, `projectId`, `onOpenAudit` (shell
  navigation to the audit report) and `factory` (chart renderer). Testids:
  `audit-history`, `audit-history-count`, `audit-history-retention`,
  `audit-history-row-<id>`.

## 4. Tier-2 discoveries (raised, not acted on)

1. **Locked compare wire is narrower than the workpiece payload description.**
   `AuditCompareResponse` carries only `newFindings` / `resolvedFindings` /
   `metricDeltas`; "remaining", structural changes, disappearing content and
   health trend are derived by the frontend model from
   `audits.listFindings` / `audits.listUrls` / `audits.scores`. This respects the
   contract lock. If the owner wants the rich payload server-side, it is an
   additive contract amendment (`WP-12-A<n>`), not a builder edit.
2. **`audits.chartSeries?metric=score-trend` has no producer.**
   `surfaces/dashboards/dashboardData.ts:96` requests it, but
   `AuditScoreRecorder` writes only `scoring.*` keys and the route filters by a
   single `audit_id`. The dashboard's `scoreTrend` is therefore always empty.
   UI-07 builds the trend from `audits.scores` per audit instead. Wiring the
   dashboard trend needs either a recorder-owned per-audit `score-trend` metric
   (new additive metric key, must not collide with `ScoringMetricKeys.All`
   ownership) or a project-scoped route (Tier-1).
3. **UI-07 appears in both WP-12-09 and WP-12-10.** `owned_paths` are disjoint:
   this workpiece delivers the audit-history/retention *surface* under
   `surfaces/comparison`; WP-12-10 owns the per-project retention *policy*
   editor under `surfaces/settings`. No file overlap.
4. **Per-project audit retention is not wired.** `RetentionPruner` is registered
   and used only for schedule-run history (`ScheduledAuditService`). No locked
   project DTO carries a retention policy, so UI-07 reports the §9.5 default
   (last 10) and labels it as such. Per-project retention wiring belongs to
   WP-12-10.
5. **`AuditHistoryReader.ParseCounters` duplicates
   `AuditWireMapper.ParseCounters`** (Api). This is intentional (the Audit
   project references only Contracts); keep the two in sync if the counter
   mapping ever changes.

## 5. Verification (exact commands, exit 0)

```
$env:CF_AGENT_ID='cf-wp-12-09'
dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~Scoring
→ Passed!  - Failed: 0, Passed: 96, Skipped: 0, Total: 96, Duration: 3 s
→ exit 0

cd E:\Crawlforge\app\src\frontend && npm run build
→ ✓ 1622 modules transformed.
→ dist/index.html 0.39 kB; dist/assets/index-*.css 255.40 kB; dist/assets/index-*.js 1,773.33 kB
→ ✓ built in 948ms
→ exit 0
```

Additional (not a verification command): `npm run typecheck` → exit 0;
`npx vitest run ../../tests/frontend/comparison` → 4 files, 28 tests passed.

`done_when` (two fixture audits compared in UI-15; offline content comparison;
UI-07 lists both audits with retention info) is **not claimed** — it is proven by
the orchestrator's wave-12-V2W gate after WP-12-18 mounts these components.

## 6. Concurrency notes

- `cf-wp-12-07` owns `Audit\Custom\` + `surfaces\specialist\extraction\`. During
  this build its in-progress files briefly failed `tsc`; no file of 07's was
  edited. Final `typecheck` and `build` are green.
- No commits made; no `npm install`; no fixture harness / app launch; no writes
  outside the four `owned_paths`.
