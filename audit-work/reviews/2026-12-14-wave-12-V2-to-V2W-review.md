# Wave-12 V2 → V2W review — what is done, undone, improper, and V3 readiness

| Field | Value |
|---|---|
| Date | 2026-12-14 (16:04 SAST commission, owner Lionel) |
| Reviewer | lead (orchestrator) |
| Scope | `wave-12-V2` builds (04/05/06/07/08/09/11/15) → `wave-12-V2A` (A3) → `wave-12-V2W` (18 wiring + slice gate); V3 readiness |
| Authority | D-058 (owner sanction of all work to date); D-051 V2 roster; D-052/D-053/D-054/D-055/D-056/D-057 |
| Method | Ledger + handoff cross-read **and** code verification of every gap (greps/reads of the actual source, not ledger trust). No builds run during review — WP-12-18 is mid-edit by the sanctioned parallel loop; independent gate verification is deferred to the V2W gate. |
| Durable base | HEAD `58fbd21` (D-058). A3 committed `14939f5`. V2 builds committed `9f8879a`/`7536bd9`/`3434327`/`bfd258b`/`16d01aa`/`fca8a7c`. **WP-12-18 wiring is uncommitted in the working tree.** |

---

## 1. Status snapshot

- **V2 builds:** 04/06/07/08/09/11/15 `completed` (builder-verified + orchestrator-reviewed, V1 precedent). **05 `verifying`** (engine accepted; product layer incomplete — see §4.1).
- **A3:** `completed` (lead-built, `14939f5`, D-057). Contracts re-locked at v9.
- **18:** `in_progress` (lead-built, sanctioned parallel loop). Partially wired; **the V2W slice gate has NOT run.**
- **Index (per D-057):** 49 completed / 19 pending / 0 in_progress / 1 verifying. *Note: 18 is now in_progress; the index needs +1 in_progress / −1 pending reconciliation when the loop next writes it.*
- **V3:** 10/12/13/14 `pending` (all depend on 18); 16 (V3W flow-4 phase gate) `pending`.

**Bottom line:** the V2 *engine* layer is essentially complete and well-tested; the V2 *product* layer (wiring + mounting + a few missing components/persistence) is **not** complete, and the V2W gate cannot pass yet. The single largest blocker is the **segments/custom-rules/templates persistence + UI gap (05 T1)**, which sits on the gate path for both V2W and the V3W phase gate (UI-06).

---

## 2. What was done (verified)

### 2.1 V2 build workpieces

| WP | Delivered | Tests (canonical) | Notes |
|---|---|---|---|
| **04** LinkGraph | Click-depth BFS (`ComputeClickDepthsAsync`), whole-graph aggregate persistence (`PersistAggregateAsync`, idempotent), **new** `AnchorTextAnalyzer` + `LinkStructureAnalyzer`, additive metric keys, read-model node/edge/aggregate fields | LinkGraph **105/0** (75 baseline + 30) | Engine complete; zone/equity wiring pre-existed. Cross-layer conformance test handed to 18 (§3.4). |
| **05** Templates/Segments/CustomRules/Prioritizer | **Four new engine families**: `TemplateIdentifier`/`Aggregator`/`SiteAnalyzer` + DOM signature; `SegmentEvaluator`/`Store`(in-memory)/`SiteAnalyzer`; `CustomRuleEvaluator`/`Host`/`SiteEvaluator`; `FindingPriorityScorer` | Templates **81/0**, CustomRules **19/0** | **Engine-only.** No UI components, no persisted store, no REST/hub/MCP (T1). T2 resolved by A3. |
| **06** Intelligence | `DbVectorSimilarityStore` (SQLite `vec_cosine`/MySQL `JSON_TABLE`, failure-isolated fallback), band fix `OpportunityBandLow=0.75` + `bandLow=max(0.75,caller)`, #38 `SharedCanonicalTarget` cluster evidence, G24 `ContentScopeResolver` rejects invalid scope | NGrams\|Embeddings **166/0**, Scoping **5/0** | Engine complete. Endpoint/auto-run/hub producers are 18's seam (§3). |
| **07** Custom extraction | `CustomContentPipeline` (per-audit runner, §7.17 gate, never throws) + `CustomRulePreview`; `surfaces/specialist/extraction` (UI-04 config, UI-16 explorers, UI-19 selector builder) + TS payload codec | Custom **109/0**, extraction **48/0** | Engine + components complete. Additive wire member routed to 18 (D-055). |
| **08** Specialist content | Nine UI-16 surfaces + `SpecialistContentHub` (shared segment picker, drill-down) + model/data | specialist **36/0** | Components complete. Unaccounted session, ratified D-056. |
| **09** Comparison/history | `AuditHistoryReader` + `AuditChangeDetectionReader`; `surfaces/comparison` UI-15 + UI-07 on **locked** routes | Scoring **96/0**, comparison **28/0** | Complete. No contract mutation (D-054). |
| **11** Logs/GEO | `LlmsProbePlanner` (pure same-origin probe); `LogsSurface` (UI-17) + `GeoReadinessSurface` (UI-16) | Intelligence LogAnalyzer\|Geo **162/0**, logs+geo **15/0** | Components complete. Unaccounted session, ratified 7536bd9. |
| **15** Visualization | `graphModel` (zone/orphan/relationship/aggregates), `taxonomyModel`, `RelationshipGraphSurface`, `VisualizationWorkbench`, charts treemap/health-trend | graphs **40/0**, charts **133/0** | Components complete. Unaccounted session, ratified D-056. |

### 2.2 WP-12-A3 (lead-built, committed `14939f5`, D-057)

Additive `FindingDto.BusinessImportance` (`int?`) + `FindingDto.RemediationEffort` (`FindingRemediationEffort?`) + same on `FindingDraft`; **migration v9** `finding-priority-columns`; `FindingEmitter.ResolvePriority` (draft ?? catalog; effort via `FindingPriorityMapping.FromDifficulty`) and **removal** of the `priority`/`remediationDifficulty` EvidenceJson stamping (CR-020 typed-fields rule); REST `FindingWire` members + findings filters/sort; MCP carries them; TS `audits.ts` mirror + `FrontendMirrorParityTests` lock. Verification: Contracts 93/0, ContractConformance 152/0, Migrations 68/0, Audit 1215/0, Mcp 87/0, Repositories 145/0, sln build 0/0, governance PASS. **Contracts re-locked.**

### 2.3 WP-12-18 wiring landed so far (uncommitted; loop-reported + spot-verified)

- **DI** (`EngineServicesModule`): `IAnchorTextAnalyzer`/`ILinkStructureAnalyzer` (04); Template/Segment/CustomRule engines + `FindingPriorityScorer` (05); `CustomContentPipeline` (07); `IVectorSimilarityStore`→`DbVectorSimilarityStore`→`SemanticLinkingPipeline` (06); `AuditHistoryReader`/`AuditChangeDetectionReader` (09).
- **Execution**: typed finding members propagated in `RecordCrawlDraftsAsync`, re-audit raw-SQL copy, `SecurityFindingPersistence` (A3 §2.1–2.3); `PersistCustomContentAsync` now runs `CustomContentPipeline`, legacy parser removed (07 §4.1); template/segment site passes failure-isolated in `RunSitePassesAsync` (05 §3.2).
- **UI mounts**: specialist hub (UI-16 incl. WAF), comparison (UI-15), visualization (UI-14), Logs (UI-17), audit history (UI-07); `LinkGraphSurface` zone color mode (fixes the 15 typecheck defect).
- **UI-04 extraction tab + additive `CustomExtraction` wire** (D-055): `ProjectWireContracts`/`ProjectWireMapper`/`ConfigurationsController`, `projects.ts` mirror, `configurationModel` codecs, `ExtractionConfigPanel` swap (project vitest 87/0).
- **Verified (loop):** sln build 0/0; `npm run build` PASS; shell+report+project vitest 243/0.

---

## 3. What is left undone

### 3.1 In WP-12-18's own "remaining" list
1. **UI-19** Finder send-to-extraction/scoping + dynamic query fields (07).
2. **UI-13** dynamic columns (07).
3. **UI-06 segments view** — *blocked*: no persisted segment store, no REST route, no component (05 T1; see §4.1).
4. **REST wire (D-053):** `SemanticsController` async job (`state:queued`) + `embedding-progress`/`embedding-completed` hub producers + `DefaultSimilarityThreshold` 0.5→0.75 + `Similar` via `IVectorSimilarityStore.LoadPairsAsync`; configuration-time content-scope validation (G24); additive n-gram cluster-evidence wire (#38).
5. **Issue-explorer (UI-12/UI-16)** typed priority columns/filters (A3 §2.5); MCP findings-query filters (A3 §2.6 — separate MCP surface amendment).
6. **The fixture acceptance walk** (`--surfaces UI-04,UI-06,UI-07,UI-12,UI-13,UI-14,UI-15,UI-16,UI-17,UI-19,UI-20`) — **not run**.

### 3.2 Additional gaps verified in code that are NOT in 18's remaining list (silently undone)
7. **Semantic pipeline auto-run after crawl (06 §3.3).** `ISemanticLinkAnalyzer`→`SemanticLinkingPipeline` is registered (`EngineServicesModule.cs:544`) and reachable via the **manual** `POST /api/audits/{id}/semantics/run`, but there is **no call site in `Host/Execution`** — embeddings never run in a normal audit. `SemanticsController.Run` is still **synchronous** (awaits inline, returns `"completed"`, `DefaultSimilarityThreshold=0.5`). G22 is not product-complete.
8. **UI-16 Templates + Custom-issue-rules panes (05 §3.4).** No components exist (`surfaces/{templates,customRules}` absent); `AuditViews.tsx` report-nav has no templates/custom-rules entry. 05 was engine-only.
9. **GeoReadinessSurface (UI-16, 11).** Built (`surfaces/geo/GeoReadinessSurface.tsx`, 12.8 KB) but **unmounted** — no import in `AuditViews`/`ProjectViews`. (Logs UI-17 *is* mounted.)
10. **Export-reader Parse switch (D-055 Tier-2 #1).** `ExportDatasetReader.LoadExtractionRulesAsync` (:677) still `JsonSerializer.Deserialize<List<CustomExtractionRule>>` — search/snippet payloads emit the object form and lose typed export columns. Not switched to `CustomDefinitionPayload.Parse`.
11. **`custom-rule-test` REST route (07 §4.3).** No route/`CustomRulePreview` usage in `Api/Controllers` — the UI-04 "test before crawling" affordance has no backend.
12. **Cross-layer `LinkGraphConformanceTests` (04 §3.4).** The `ContractConformance.Tests` REST-wire invariant was handed to 18/conformance; not delivered.
13. **Segment picker in every report surface (05 deliverable 2 / done_when).** Not built (depends on the segment store/route gap).
14. **Direct DTO producers bypass the emitter (A3 §2.4).** Crawler analyzers (broken-link, redirect chain, orphans) construct `FindingDto` directly, so no catalog priority/effort stamping applies. Needs a ruling: route through `FindingEmitter`/`ResolvePriority` or stamp at call sites.

---

## 4. What is not done properly (deviations / quality / governance)

### 4.1 WP-12-05 product layer incomplete against its own done_when — **the key blocker**
05's `done_when` requires *"UI-06 segments CRUD works and the segment picker appears in report surfaces"* and its `contract_tests` name `SegmentConformanceTests` (segment definition **CRUD** + segment-filtered report queries) and `CustomIssueRuleConformanceTests`. But 05 delivered **engine only**:
- `SegmentStore` is **in-memory** (no `segments` table/DTO; lost on restart).
- **No locked contract type** for segments/custom-rules/templates/priorities; **no REST/hub/MCP** routes.
- **No UI components** for UI-06 segments, UI-16 templates/custom-rules, or the report-surface segment picker.

This is a genuine spec/contract gap (05 T1), correctly *not* mutated by the builder. It needs an **orchestrator ruling**: either (a) raise a serialized amendment (**WP-12-A4**) adding persisted segment/custom-rule stores + DTOs + REST routes + the surface components (precedent A3), or (b) rule to expose engine records directly / defer UI-06 persistence. **UI-06 is in both the V2W gate and the V3W phase-gate surface lists, so this cannot be silently deferred without an owner ruling.** 05 must stay `verifying` until resolved.

### 4.2 Semantic feature dead in normal audits
Registered but not auto-run; synchronous endpoint; 0.5 default; no hub progress (§3.2 #7). The engine is correct and banded, but the product proof (embeddings produced during a fixture audit, progress over the hub) is absent.

### 4.3 Governance exceptions (sanctioned by D-058, recorded for transparency)
- 11/15/08 were built by sessions with **no lead dispatch record**, self-described "lead-built", and **self-marked the build plan** (orchestrator-only rule). Ratified by orchestrator review; `assigned_agent` corrected. **Now sanctioned** (D-058).
- 18 used **seam exceptions outside its owned_paths**: `Audit/Security/SecurityFindingPersistence.cs` (A3 propagation) and `graphs/LinkGraphSurface.tsx` (15's path, zone-mode prop). Recorded in the 18 YAML comment; acceptable as wiring necessity but should be logged as owned-path deviations.
- The parallel loop **self-marks and leaves work uncommitted**; the orchestrator-of-record must reconcile/commit promptly to avoid stale-file races (observed during this review's earlier reconciliation).

### 4.4 Carried Tier-2 deviations (accepted, deferred — not blockers)
- **15 typecheck defect** (`VisualizationWorkbench.tsx:157` `colorMode='zone'` vs `LinkGraphSurface` prop) — committed broken in `9f8879a` (build passed, typecheck failed); **fixed in 18's working tree**. Verify at gate.
- **MCP enum casing** (A3 §2.7): MCP PascalCase (`Medium`) vs REST lowercase (`medium`); uniform vocabulary needs `McpProtocol.JsonOptions` change.
- **MySQL cosine mirror** (06): `Intelligence.csproj` has no `Data.MySql` reference; MySQL branch mirrors `MySqlDialect.CosineSimilaritySql`, no live MySQL test. **Vector index** absent (migration deferred; bounded by similarity window + `MaxAnalyzedUrls`).
- **Compare wire narrower than payload** (09/D-054): remaining/structural/disappearing/health derived client-side; rich server payload = deferred additive amendment.
- **Score-trend producer absent** (09): `audits.chartSeries?metric=score-trend` has no producer; UI-07 builds trend from `audits.scores`; dashboard `scoreTrend` empty.
- **Per-project retention not wired** (09): `RetentionPruner` covers schedule history only; policy editor = WP-12-10.
- **`BatchedLinkEdgeWriter` dead code** (04): `INSERT INTO link_edges` omits `dom_zone`/`zone_evidence`; no production caller today; would break the invariant if wired.
- **`AuditHistoryReader.ParseCounters` duplicates `AuditWireMapper.ParseCounters`** (09): intentional (Audit→Contracts only); keep in sync.

---

## 5. What must still be done to prepare for V3

V3 = **10** (schedules/clients/retention/archive/settings), **12** (MarTech), **13** (plugins), **14** (hub/metrics/shell/recovery/diagnostics) — all `depends_on: [WP-12-18]` (+ cross-phase 09-11 / 11-05 / 09-06) — then **16** (V3W flow-4 phase gate, full-surface walk).

**Ordered prerequisites:**

1. **Resolve the 05 segments/custom-rules/templates contract + UI gap (§4.1).** Owner ruling: raise **WP-12-A4** (persisted stores + DTOs + REST + surface components + segment picker) or an explicit defer/expose ruling. This is the critical-path blocker for UI-06 on both gates.
2. **Finish WP-12-18** — clear §3.1 *and* the silently-undone §3.2 items: semantic auto-run + async endpoint + hub producers; UI-16 templates/custom-rules/geo panes; UI-19/UI-13 dynamic columns; export-reader Parse switch; custom-rule-test route; issue-explorer priority controls; cross-layer LinkGraph conformance; direct-DTO-producer priority ruling.
3. **Run the V2W slice gate**: `run_fixture_acceptance.py --surfaces UI-04,UI-06,UI-07,UI-12,UI-13,UI-14,UI-15,UI-16,UI-17,UI-19,UI-20` with `/__fixture/requests nonGet == []`; prove every V2 `done_when`. **hy4 second review** of 18 (D-037/D-051). Then mark **05 completed**.
4. **Re-lock contracts** after any amendment; **regenerate `CODEMAP.generated.md`** (`--inventory`) and run the **WiringGate** (`dotnet test governance --filter Category=WiringGate`, D-039) — clear the wave's ~15 WIRE-02 dead-class findings via 18's registrations; handle new/fixed WIRE findings per the governance README.
5. **Route the hub-producer ownership.** `embedding-progress`/`embedding-completed` are needed by the semantic job (06/18) **and** counted in **14**'s hub-coverage conformance (G05 remainder, all 19 events). Decide whether 18 or 14 produces them so they are neither double-built nor missed. Same for metric families (G06 → 14).
6. **Confirm V3 cross-phase deps** (WP-09-11, WP-11-05, WP-09-06) are closed before dispatching 10/12/13/14. Note **10** owns the retention policy editor (UI-07 shared with 09, disjoint paths) and the user-dictionary settings (UI-21, mounted at V3W by 16). **14** inherits the G05/G06 hub/metric coverage gaps.
7. **16 (V3W) is the flow-4 phase gate** (full-surface walk UI-06…UI-24). Its `owned_paths` are the shared wiring paths but **lack `Api/Controllers`** — if V3 needs REST wire changes, grant it (precedent D-053 for 18).

**V3 cannot start until 18 is complete and the V2W gate passes** (D-025(b)/D-040 slice ordering). The 05 gap (§4.1) is the item most likely to slip the schedule and needs an owner decision now.

---

## 6. Decisions needed from the owner / orchestrator

| # | Decision | Recommendation |
|---|---|---|
| 1 | 05 segments/custom-rules/templates persistence + UI (T1) | Raise **WP-12-A4** serialized amendment (stores + DTOs + REST + components + picker), lead-built, before V2W gate; OR explicit owner defer of UI-06. **Critical path.** |
| 2 | Direct DTO producers bypass emitter (A3 §2.4) | Route crawler analyzers through `FindingEmitter.ResolvePriority` (uniform catalog stamping) — small 18 wiring task. |
| 3 | Hub-producer ownership (embedding-progress/completed, metric families) | Assign producers to **18** (semantic job) with **14** consuming/covering; or move all to 14. Avoid gap/duplication. |
| 4 | MCP findings-query filters + enum casing (A3 §2.6–2.7) | Defer to a later MCP surface amendment (not V2W-blocking); typed members already ride the resource JSON. |
| 5 | Rich compare payload / score-trend producer / vector index / MySQL cosine (09/06 Tier-2s) | Defer (accepted D-054/D-053); track as follow-ups. |

---

*Review by lead under D-058. Code-verified gaps cite file:line. Independent fixture/gate verification is deferred to the V2W gate (18 mid-edit during review). This document is orchestrator-owned; builders do not edit it.*