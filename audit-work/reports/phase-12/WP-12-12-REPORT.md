# WP-12-12 — Analytics and tagging explorer: container inventory, blocked views

Builder `cf-wp-12-12` (tencent / minimax-m4), 2026-12-23. Brief:
`audit-work/coordination/prompt-12-minimax-wp-12-12.md`; YAML
`buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml:1441-1481`.
HEAD at start `6496dbb` (prior WP-12-12 work checkpointed as `296a8b5`, preserved).
No commits, no `npm install`, no fixture/backend start, no captured baseline touched.

## Built

1. **Container inventory on the shared virtualized grid** (FS-CRAWL-002 §14.6, first bullet) —
   `app/src/frontend/src/surfaces/martech/ContainerInventory.tsx` (new), rendered by
   `AnalyticsTaggingSurface.tsx` in the Tag inventory view. Columns: Vendor, Container ID,
   Coverage, Placement.
   - Coverage comes from `analytics.coverage`; the loader reads **every** window (limit 200,
     loop until the envelope `pagination.total` is reached, bounded at 100 windows with an
     explicit error) — never the first page only.
   - Vendor is joined from the `analytics.list` tag rows the surface already loaded.
   - Sort and instant filter are applied locally over the complete container list, because the
     coverage route accepts neither `search` nor `sort`.
   - Existing observed-tags table, `/collect` hit table, finding display and data layer view
     are unchanged and still render.
2. **Tests** — `app/tests/frontend/martech/containerInventory.test.tsx` (new, 9 cases: real wire
   shapes, every-window proof, missing data, empty audit, envelope error, sort/filter/keyboard,
   container filter, row model). `analyticsTaggingSurface.test.tsx` gained one coverage route
   so the surface has no spurious error.

## Check 1 — consent defaults, updates and first tag fire with times for one URL: **NO**

- `ConsentModeAnalyzer` builds the timeline (`ConsentModeAnalyzer.cs:117-142`), but defaults and
  updates carry only `{sequence, states, excerpt}` (`:183-188`) — document order, no time.
- That payload (`ConsentModeAnalysisResult.ConsentStateJson`,
  `CrawlForge.Contracts/Intelligence/MarTechContracts.cs:85-89`) has **no consumer**: the engine
  persists only findings and two metric rows (`AuditExecutionEngine.cs:2939-2949`). The persisted
  `consent_state` element holds `{detected, markers, platformHints}` only
  (`CrawlForge.Audit/Pipeline/ElementInventoryExtractor.cs:451-488`).
- First tag fire and hit markers **are** persisted, in the `analytics.consent-mode-missing`
  finding evidence: `firstAnalyticsHitAt`, `consentPlatformLoadAt`, `hit[n].url/capturedAt/gcs`
  (`ConsentModeAnalyzer.cs:221-262`); `gcd` is not written.
- No route or contract member delivers a per-URL timeline: `AnalyticsResponseWire`
  (`CrawlForge.Api/Controllers/IntelligenceWireContracts.cs:164-168`),
  `AnalyticsController.cs:74-110`, `AnalyticsResponse`
  (`app/src/frontend/src/contracts/api/analytics.ts:47-52`).
- **View left out.** Needed: (a) the engine persists `ConsentStateJson` (or an artifact);
  (b) a capture-time source for command times — `RenderedDataLayerEvent` has none
  (`CrawlForge.Contracts/Crawl/RenderingContracts.cs:85`); (c) additive `consentTimeline` member
  on `AnalyticsResponseWire` + `AnalyticsResponse` (`defaults[]`/`updates[]` with `declaredAt`,
  `firstTagFireAt`, `hits[]` with `url, capturedAt, gcs, gcd`), populated when `urlId` is given.

## Check 2 — coverage by directory for a large audit from existing routes: **NO**

- `analytics.coverage` groups by container only (`AnalyticsController.cs:120-156`;
  `ContainerCoverageWire`, `IntelligenceWireContracts.cs:170-176`; `analytics.ts:69-82`).
- `analytics.list` returns tag rows with `urlId: null` (`AnalyticsController.cs:91-100`) over at
  most 10,000 detections (`:86`), so per-URL container presence is not exposed anywhere.
- `audits.listUrls` carries no container data and caps its search at 10,000 rows
  (`AuditExplorerController.cs:90-184`); `audits.chartSeries` reads metric rows capped at 10,000
  (`:521-541`) and the per-URL vendor metric (`MarTechMetricContributions.FromAudit`) has no caller.
- **View left out.** Needed: an additive server aggregate, e.g.
  `GET /api/audits/{id}/analytics/coverage/directories` (or `groupBy=directory` on
  `analytics.coverage`) returning `DirectoryCoverage { directory, containerId, indexablePages,
  pagesWithContainer, coverage }` computed over all indexable pages, plus the matching
  `ContainerCoverage`-style member in `analytics.ts` / `contracts-map.ts:363`.

## Column without data (reported, not invented)

Placement: persisted in `analytics_detections.placement` (`AuditExecutionEngine.cs:2921-2923`)
but absent from `AnalyticsTagWire` (`IntelligenceWireContracts.cs:145-151`). Every cell reads
"Not recorded", the header offers no sort, and a note says the API does not expose it.
Needed: an additive `placement` member on `AnalyticsTagWire` / `AnalyticsTag`.

## Configuration forms (not built; configuration editor is outside owned paths)

| Form (§14.6) | State | Where |
|---|---|---|
| Consent auditing | **exists** | `surfaces/project/editorPanels.tsx:816-841` (`ConsentPanel`: Consent Mode v2 detection, Beacon detection); consent states §14.2.1 at `:846-940` |
| Custom beacon patterns | **form missing** (wire exists) | `contracts/api/projects.ts:101-127`, `ProjectWireContracts.cs:54-79`; no editor control, value only preserved through `surfaces/sitetypes/siteTypeModel.ts:215-238` |
| Primary container override | **missing** (no wire, no form) | column `CoreEntities.cs:191`, read at `MarTechOptions.cs:111` |
| dataLayer JSON schema | **missing** (no wire, no form) | column `CoreEntities.cs:195`, read at `MarTechOptions.cs:112` |

## Verification (`CF_AGENT_ID=cf-wp-12-12`, dotnet from `app/`)

| Command | Exit | Result |
|---|---|---|
| `dotnet test E:\Crawlforge\app\tests\CrawlForge.Intelligence.Tests --filter FullyQualifiedName~MarTech` | 0 | Passed! Failed: 0, Passed: 57, Skipped: 0, Total: 57 |
| `cd E:\Crawlforge\app\src\frontend && npm run build` | 0 | 1687 modules transformed, built in 1.08 s |
| `cd E:\Crawlforge\app\src\frontend && npx vitest run ../../tests/frontend/martech` | 0 | 2 files, 10 tests passed |

Port 47312 was occupied by the contract gate-runner for the whole session; the MarTech suite
contains no `LiveBackendFixture` reference, so nothing was started on that port.
Extra, read-only and not a gate: a file-scoped `tsc --noEmit` over the four MarTech files exited 0.

`git status`: my writes are only
`app/src/frontend/src/surfaces/martech/{ContainerInventory.tsx,AnalyticsTaggingSurface.tsx}` and
`app/tests/frontend/martech/{containerInventory.test.tsx,analyticsTaggingSurface.test.tsx}`.
Every other listed change belongs to other agents.

## What WP-12-16 needs to mount

- Mount `AnalyticsTaggingSurface` at UI-16 with `{ api, auditId }`; no new route, nav contract or
  store slice is required for the inventory.
- The Tag inventory view now issues a second request, `analytics.coverage` (paged, limit 200 until
  total), alongside `analytics.list`; both are existing routes on `AnalyticsController`.
- The per-URL timeline and the directory treemap stay unbuilt until the members above land; the
  surface must not claim them.
