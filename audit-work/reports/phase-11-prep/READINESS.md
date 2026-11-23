# Phase-11 readiness review — Flow 3: Site Types, SPA and Crawl Safety

Status: **CONDITIONAL NO-GO for dispatch on the day phase 10 closes** (see §9 for the exact
preconditions). Analysis only: no product code, plan, spec or register was changed. All citations
are `file:line` against the working tree at 2026-11-23. Excluded from all searches: `bin`, `obj`,
`node_modules`, `dist`, `tools-env`, `app/packaging/vendor`.

## 0. Snapshot and caveats

- Phase 10 is still open: `buildplan/index.yaml:77-84` (`status: "in_progress"`) and WP-10-04 is
  `in_progress` (`buildplan/phases/phase-10-flow-2-rendering-and-capture-modes.yaml:198-205`).
  WP-10-A2 is still `pending` (`...phase-10...yaml:351-356`). Phase 11's whole dependency chain
  starts at WP-10-04 (`buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml:9,42,86,120`).
- D-023 approved WP-10-A2 (`audit-work/decisions-log.md:29`); its in-flight contract edits are
  **uncommitted** (12 files, `git status`; e.g. `app/src/backend/CrawlForge.Contracts/Entities/CoreEntities.cs`
  +13 lines for `RenderBrowserProduct`/`RenderBrowserVersion`, and
  `app/src/frontend/src/contracts/api/vocabulary.ts` adding `consolelog`). Do not treat those as
  landed. Committed schema is still **v5** (`app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.Migrations.cs:73-96`);
  WP-10-A2 promises v6 (`phase-10...yaml:389`). Phase 11 config needs would be a later migration.
- Gate rehearsal: #51 PASS, #52 core PASS, #50 PARTIAL; defects D1 (consent `CapturedRequests`),
  D2 (silent render failure / missing logger), D3 (sitemap column) at
  `audit-work/reports/phase-10/gate-rehearsal-20261123/REHEARSAL-REPORT.md:10-24,132-138`;
  open spec questions S1 (adaptive guarantee) and S2 (consent ownership) at `:152-163`. The brief for
  this review rules that the consent fix stays in phase 10; S2 is therefore answered for D1 only and
  must not become a phase-11 rebuild.
- D-022 rhythm applies from phase 11: light inter-wave gates, full suites/conformance/governance once
  at the phase gate, reviewer spot-checks (`audit-work/decisions-log.md:28`;
  `buildplan/AGENT-INSTRUCTIONS.md:197,184`). Phase-11 YAML already implements it
  (`phase-11...yaml:20-34`).
- Baseline code facts: composition root `app/CODEMAP.md:71-106`; render/capture path `:157-180`;
  mounted rendered surfaces `:414-425`; known gaps #28–#33 `:692-701`.

Per-workpiece verdicts:

| WP | Metadata match | Phase-10 code already delivered | Seam risk | Verdict |
|---|---|---|---|---|
| WP-11-01 | Mostly; #53/gate trap ownership split | Rendered soft-404, service worker, cookieless | Low (new folders) | AMBER |
| WP-11-02 | **No** — no `DiscoverySource.Click`, no config fields, no inventory wire; no WP-11 amendment | Wait rule not here, but safety gate belongs to shared CDP layer | **High** (Rendering + Contracts + Capture) | **RED** |
| WP-11-03 | **No** — wait rule already exists; consent state fields/wires absent; #50 owned by WP-10-04 | Wait rule, consent analyzer, waterfall→`CapturedRequests` fix | **High** (Rendering + MarTech + consent D1) | **RED** |
| WP-11-04 | Mostly; UI-16/`ExplorerId` decision open; three capability view bindings unclaimed | UI-04 tab strip and config editor exist | Medium (mounting owned by 11C) | AMBER |
| WP-11-05 | Paths exactly match WP-10-04's shared seams; correct serial owner | Re-verifies phase-10 traps | Medium (migration + capture seams unowned) | AMBER |

---

## 1. WP-11-01 — Site-Type Rules

### 1.1 Metadata match after phase 10

- `depends_on_workpieces: ["WP-10-04"]` (`phase-11...yaml:42`) is the right dependency but is not yet
  satisfiable: WP-10-04 is `in_progress` (`phase-10...yaml:201`) and its artifact read-back is
  `BuildStoredContextAsync` (`app/src/backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:2871-2889`).
- `context_files` (`phase-11...yaml:43-45`) and `architecture_sections` (`:46-50`) still resolve:
  `architecture/04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md:29-38` (§7.12),
  `:89-102` (§7.19) and `architecture/03-crawl-engine/02-frontier-fetching-and-waf.md:58-68` (§5.2).
- `owned_paths` (`:67-69`): `CrawlForge.Audit/Indexability/SiteTypes/` is new. Existing indexability
  code lives in `Audit/Indexability/` (`Soft404Detector.cs:81-84`, `ResponseRenderedComparer.cs:37,57-63`);
  no path collision, but the new rules must be *called* from `AuditPipeline` — a shared seam owned by
  WP-11-05 (`phase-11...yaml:231`).
- Capability IDs (`phase-11...yaml:51-56`) all exist in the register
  (`audit-work/register/capabilities.yaml:910` CAP-B-X03, `:936` CAP-B-X05, `:499` CAP-A-X15,
  `:510` CAP-A-X16, `:1278` CAP-C-X05). The register note at `:531` for CAP-A-X17 (a neighbour
  capability) contradicts CR-009 — see Q11-02-2.

### 1.2 Phase-10 code this workpiece would otherwise rebuild

- **Rendered soft-404 is already delivered.** §7.12 line 37 ("soft-404 detection runs on the rendered
  document and takes precedence") is implemented in
  `app/src/backend/CrawlForge.Audit/Indexability/Soft404Detector.cs:81-84`; the wiring design and
  evidence are in `audit-work/reports/phase-10/STEP-4-WIRING-PLAN.md:291-305`, and the rehearsal
  records a **pass** with `indexability.soft-404`
  (`audit-work/reports/phase-10/gate-rehearsal-20261123/REHEARSAL-REPORT.md:62`). WP-11-01's
  deliverable "Rendered soft-404 ..." (`phase-11...yaml:75`) must become a *re-verification*, not a
  rebuild, or it will double-emit the one finding per URL that WP-09-05 dedup deliberately preserves
  (STEP-4-WIRING-PLAN.md:300-301).
- **Service-worker detection is already delivered** by WP-10-02
  (`phase-10...yaml:146`; `app/src/backend/CrawlForge.Contracts/Constants/FindingRuleKeys.cs:265`;
  `ResponseRenderedComparer.cs:263-264`; rehearsal `:63`). Yet WP-11-01's `fixture_traps`
  (`:58`) omit `service-worker` while WP-11-05's (`:221`) and the gate (`:33`) include it; criterion
  #53 names it (`buildplan/index.yaml:196`). Do not re-emit `render.service-worker-registered`.
- **Cookieless sessions already pass** in the HTTP regression (17/17, rehearsal `:85-89`) and the
  canonicalization rule is specified at `03/02 §5.2:63`; WP-11-01's own `done_when` already says
  "remains pass from flow 1" (`:78`).

### 1.3 Owned paths and seams

- No overlap with other wave-11A workpieces: `Audit/Indexability/SiteTypes/` (`:68`) vs
  `Crawler/Rendering/ClickDiscovery/` (`:105`) and `Crawler/Rendering/WaitRules/` + `Intelligence/MarTech/Consent/`
  (`:146-147`).
- Shared seam needed: **pipeline/rule registration**. New analyzers must be registered and invoked
  per `app/CODEMAP.md:532-543` ("new audit rule" checklist); `AuditRuleHost` adapter list is
  `EngineServicesModule.cs:161-177` and the catalog is `:223-226,307-333`. None of those files are in
  WP-11-01's `owned_paths`; seam owner for wave 11A/11C must be WP-11-05 (`phase-11...yaml:231`).

### 1.4 Spec gaps / ambiguities — loop section 8 questions (do not resolve)

- **Q11-01-1 (soft-404 duplicate ownership).** §7.12:37 already assigns rendered soft-404 to the
  pipeline's sole detector, and phase 10 implemented it (`Soft404Detector.cs:81-84`), but WP-11-01
  `deliverables` (`:75`) and `contract_tests` (`:60`) claim a `content.soft-404 (rendered)` site-type
  payload. Is the phase-11 deliverable a new rule key alongside `indexability.soft-404`, or a
  re-verification of the existing one? Exact citations: `phase-11...yaml:75,60`;
  `architecture/04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md:37`;
  `STEP-4-WIRING-PLAN.md:300-301`; `REHEARSAL-REPORT.md:62`.
- **Q11-01-2 (site-type rule keys are not in the locked vocabulary).** `contract_tests` names
  `spa.hash-route`, `redirect.client-side`, `navigation.postback`, `performance.viewstate-weight`
  (`phase-11...yaml:60`), but none of these strings exist in
  `app/src/backend/CrawlForge.Contracts/Constants/FindingRuleKeys.cs` (render family only at `:222-265`;
  full-file search found no matches). Which owner adds them, and through which amendment, given the
  contract lock (`buildplan/AGENT-INSTRUCTIONS.md:148-151`)?
- **Q11-01-3 (hash-route mode has no config carrier).** §7.19:96 says hash-route mode is off by
  default; `CrawlConfigurationDto` (`CoreEntities.cs:136-221`) and `CaptureSettings`
  (`Crawl/CaptureContracts.cs:48-55`) carry no hash-route field. Does the toggle live in a new
  additive JSON payload (no migration) or a schema v7 column? Citations: `phase-11...yaml:62,71`;
  `architecture/04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md:96`;
  `CoreEntities.cs:201-213`.
- **Q11-01-4 (criterion #53 ownership).** #53 is gated in phase 11 (`index.yaml:93,196`) and owned by
  WP-11-05 (`index.yaml:196`), but WP-11-01's `acceptance_criteria_refs: [53]` (`:79`) and
  phase-10's WP-10-04 `done_when` already claims the soft-404 portion (`phase-10...yaml:238`). Confirm
  the evidence-sharing rule so the same audit is not re-run under two owners.

### 1.5 Phase-10 lesson risks and the tests/walks that catch them

| Risk | Catch test / walk |
|---|---|
| Double recording of soft-404 (phase-10 "single producer" lesson, STEP-4-WIRING-PLAN.md:300-301; D-021 alt takeover, CODEMAP:203-206) | `SiteTypeFindingConformanceTests` must assert exactly one `indexability.soft-404` for `/spa/does-not-exist`; UI walk UI-12 must show a single row. |
| Wire-shape mismatch on new rule keys/evidence (CLAUDE.md:43; WireShapeContractTests precedent CODEMAP:509-515) | `SiteTypeFindingConformanceTests` feeds the real producer into `FindingEmitter`→`findings`; `HashRouteCaptureConformanceTests` asserts distinct route rows for `#/products` and `#!/about`. |
| Component never invoked (CODEMAP §13 / §12 checklist g at :604-614) | `dotnet test --filter FullyQualifiedName~SiteTypes` alone is not enough; the wave-11C `--mode js` fixture run with the six traps (`:33,239`) must show the findings, and UI-12 must show each with evidence (`:78`). |

---

## 2. WP-11-02 — Click Discovery & Safety Rules

### 2.1 Metadata match after phase 10 — **does not match**

- `depends_on_workpieces: ["WP-10-04"]` (`:86`) is correct but not yet satisfiable (§0).
- `context_files` (`:87-88`) and §5.6.4
  (`architecture/03-crawl-engine/03-rendering-and-proxy-routing.md:70-82`) still exist; the section's
  mandatory safety clause is at `:77-81` (block every non-GET/HEAD request in the **rendering control
  layer**, destructive pattern list, no form filling, per-page bounds).
- `owned_paths` (`:104-106`) = `Crawler/Rendering/ClickDiscovery/` + `Crawler.Tests/ClickDiscovery/`.
  This is a **new subtree inside WP-10-01's completed `Crawler/Rendering/` root**
  (`phase-10...yaml:80`). Nothing in that root implements the network-level safety gate: a search for
  `HttpMethod|non-GET|BlockNon|POST` under `CrawlForge.Crawler/Rendering/` returned no matches.
  The CDP request path is `CdpConnection.cs:126`, `CdpPageSession.cs:263-274`,
  `NetworkWaterfallRecorder.cs:329-338`. WP-11-02 cannot edit those files under §4 of the manual.
- **Discovery source `click` does not exist.** `DiscoverySource` is
  `app/src/backend/CrawlForge.Contracts/Enums/CrawlEnums.cs:86-107` (Seed/Link/Sitemap/Redirect/List/Render)
  and the TS mirror `app/src/frontend/src/contracts/api/vocabulary.ts:158-166` has
  `['seed','link','sitemap','redirect','list','render']`. The contract test explicitly expects
  "discovery source click" (`phase-11...yaml:97`). Adding it requires the locked-contract amendment
  path (`AGENT-INSTRUCTIONS.md:148-151,316-322`); **phase 11 has no `WP-11-A<n>` workpiece**
  (`index.yaml:92`; `phase-11...yaml:11-17,36`).
- **No configuration carrier.** §5.6.4:75 ("optional configuration setting for rendered capture")
  has no field in `CrawlConfigurationDto` (`CoreEntities.cs:136-221`) or `CaptureSettings`
  (`CaptureContracts.cs:48-55`); the frontend has no `clickDiscovery` token (search of
  `app/src/frontend/src` returned none). WP-11-04's config tab (`:195`) cannot round-trip it.
- **No non-crawlable navigation inventory wire.** `contract_tests` names a query with
  `(control, reason, page)` (`:98`), but `app/src/frontend/src/contracts/api/routes.ts:1-149` has no
  such route (only `audits.getUrlArtifacts` at `:148-149`).
- Capability CAP-A-X17 exists (`capabilities.yaml:521-531`), but its note at `:531` says click
  discovery is "a later extension" — see Q11-02-2.

### 2.2 Phase-10 code that overlaps

- The rendered-DOM link discovery path is already a generic, source-parameterised call:
  `AuditExecutionEngine.cs:1472-1479` calls `DiscoverLinksAsync(..., DiscoverySource.Render)`;
  `DiscoverLinksAsync` signature at `:2674` already takes a `DiscoverySource`. A click-discovery
  component should *reuse* this rather than add a second enqueue path (double-recording risk).
- The settle point after which §5.6.4:75 says clicks begin is already the capture call at
  `AuditExecutionEngine.cs:1468-1471` → `CaptureModeCoordinator.CaptureAsync`
  (`app/src/backend/CrawlForge.Crawler/Capture/CaptureModeCoordinator.cs:125`) → CDP wait in
  `CdpPageSession.WaitForSettleAsync` (`CdpPageSession.cs:263-274`). Neither `Crawler/Capture/` nor
  `Host/Execution/` is in WP-11-02's owned paths; the dispatch hook belongs to WP-11-05's
  `Host/Execution/` seam (`:229`) or needs an explicit capture-seam owner.
- The fixture's safety recorder and destructive controls already exist
  (`app/tests/fixture-site/README.md:23-31`; `expected-results.json:462-478`), and all six rehearsal
  runs showed `nonGet == []` (`REHEARSAL-REPORT.md:118-130`) — but no click discovery ran, so that is
  not yet proof of the safety gate.

### 2.3 Seam owners

- **Wave 11A rendering seam:** split today between WP-11-02 (`Rendering/ClickDiscovery/`) and
  WP-11-03 (`Rendering/WaitRules/`). Name one rendering seam owner in the dispatch packet; the other
  builder hands off, never edits `CdpPageSession.cs`/`CdpConnection.cs`.
- **Wave 11A capture seam:** `Crawler/Capture/` has **no phase-11 owner**. Decide whether click
  dispatch is added at the engine call site (WP-11-05, wave 11C) or inside the coordinator (new owner).
- **Wave 11A contract seam:** no WP-11 amendment owner for `DiscoverySource.Click`, the config fields,
  the inventory wire and any rule keys. Contract changes must be serialized; D-025 item (c) proposes
  a fast track where no migration is needed (see `D-025-DRAFT.md`).

### 2.4 Spec gaps / ambiguities — loop section 8 questions (do not resolve)

- **Q11-02-1 (click discovery source missing).** Contract test requires a `click` discovery source
  (`phase-11...yaml:97`) but `CrawlEnums.cs:86-107` and `vocabulary.ts:158-166` have none. Is
  `DiscoverySource.Click` an additive amendment owned by a new `WP-11-A1`, or should "discovered by
  click" be an evidence field on the existing `Render`/`Link` source? Citations as in §2.1.
- **Q11-02-2 (register vs spec/owner decision).** `capabilities.yaml:531` says "Optional bounded
  click-discovery mode is a later extension of this capability", while D-016
  (`audit-work/decisions-log.md:22`) says click discovery is in scope from the start and CR-009 §5.6.4
  (`03/03...md:70-82`) makes the safety rules mandatory now. Which governs for phase 11?
- **Q11-02-3 (who enforces the non-GET block).** §5.6.4:78 requires the **rendering control layer** to
  block non-GET/HEAD; WP-11-02 owns only `Rendering/ClickDiscovery/` (`:105`) and no such block
  exists in the shared CDP files (`CdpConnection.cs:126`, `CdpPageSession.cs:263-274`; search result
  §2.1). Is a new shared-seam amendment required, or is an in-folder CDP interceptor acceptable?
- **Q11-02-4 (inventory wire).** `NavigationInventoryWireTests` expects a query with
  `(control, reason, page)` (`:98`) but no route exists (`routes.ts:1-149`). Is this a new additive
  REST route (contract amendment + UI-13 binding) or a projection of `findings` evidence under an
  existing route?
- **Q11-02-5 (click discovery off-state).** `done_when` (`:112`) requires the controls to appear in
  the non-crawlable inventory when click discovery is **off**; §7.19:97 assigns that inventory to
  rendered capture. Does the off-state require a js-mode run (and does the harness support a toggle
  in UI-04 when the config field does not yet exist)?

### 2.5 Risks and catch tests

| Risk (phase-10 lesson) | Catch |
|---|---|
| Wire-shape mismatch on new discovery source + config DTO (CLAUDE.md:43) | `ClickDiscoveryConformanceTests` must feed the real producer row into `AuditWireMapper`/hub/`url_records`, and `SiteTypeConfigWireConformanceTests` round-trips UI-04→REST→frozen snapshot. |
| Safety gate never mounted/never invoked (unwired-code lesson, CODEMAP:3-5, §13) | `ClickSafetyConformanceTests` asserts `GET /__fixture/requests` `nonGet == []` and no Place bet/Deposit/Logout activation; the **UI-started** js fixture run for `click-only-navigation,never-place-bet` (`:33,239`) is the only completion evidence, not a unit test with a fake clicker. |
| Double recording of the three discovered routes through the existing `DiscoverLinksAsync` path (`:1472-1479`) | Component test asserting one `url_records` row per route and `discoverySource` exactly the agreed wire value; harness verdict `click-only-navigation` (expected-results.json:448-459). |
| UI-13 inventory never mounted (WP-10-03 report:55-59,124-127) | UI walk over UI-13 with the postback/click controls and the "never triggered" reason (WP-11-04 `done_when` at `:200`; gate surface list `:34`). |

---

## 3. WP-11-03 — Wait Rule & Consent-State Rendering

### 3.1 Metadata match after phase 10 — **does not match**

- `depends_on_workpieces: ["WP-10-04"]` (`:120`) correct but not yet satisfiable (§0).
- `context_files` (`:121-123`) resolve: `03/03...md:43-57` (§5.6.2) and `04/06...md:100-105` (§14.2),
  `:148-157` (§14.2.1).
- `owned_paths` (`:145-149`): `Crawler/Rendering/WaitRules/` is again a new subtree inside
  WP-10-01's rendering root (`phase-10...yaml:80`); `Intelligence/MarTech/Consent/` is new, while the
  existing consent analyzer is `app/src/backend/CrawlForge.Intelligence/MarTech/ConsentModeAnalyzer.cs:58-108`
  (flat, not under `Consent/`). No path collision, but a semantic overlap that must not double-emit.
- Capabilities (`:129-132`): CAP-A-X10 exists (`capabilities.yaml:442`), CAP-A-X19 (`:543-553`),
  CAP-H-X06 (`:2297`). CAP-H-X06 is `partial` in the YAML and its UI-16 binding is
  `06/04...md:283`; WP-11-04's capability list (`:174-180`) does **not** include CAP-H-X06, so the
  view binding is currently unclaimed (see Q11-04-2).
- `acceptance_criteria_refs: [50, 54]` (`:158`) conflicts with the criteria ledger: #50 is owned by
  phase 10 / WP-10-04 (`index.yaml:193`) and phase 10 is still `in_progress` (`index.yaml:80`). S2 in
  the rehearsal (`REHEARSAL-REPORT.md:160-163`) is precisely this question; the brief for this review
  rules the D1 consent fix stays in phase 10.

### 3.2 Phase-10 code this workpiece would otherwise rebuild

- **The wait rule already exists, including streaming exclusion.** §5.6.2:53 is implemented by
  `app/src/backend/CrawlForge.Crawler/Rendering/RenderWaitRule.cs:3-23,53-68` (500 ms quiet, 20 s hard
  cap), `NetworkWaterfallRecorder.cs:15-23,63-73,329-338` (websocket/eventsource and streaming MIME
  types excluded; `InFlightNonStreamingCount`), and
  `CdpPageSession.WaitForSettleAsync` (`CdpPageSession.cs:248-274`) which already consumes
  `Recorder.InFlightNonStreamingCount`. `CaptureSettings` carries the knobs
  (`CaptureContracts.cs:38-55`). WP-11-03's deliverable "long-lived websocket/SSE connections
  excluded from the quiet-network test" (`:151`) is therefore **already delivered** by WP-10-01.
- **The live-websocket trap failure is not a wait-rule gap.** Rehearsal D2
  (`REHEARSAL-REPORT.md:137`) says the page kept `captureSource=raw` with **no render-failure warning**:
  `EngineServicesModule.cs:108-120` composes `CaptureModeCoordinatorFactory` **without an `ILogger`**, so
  `CaptureModeCoordinator.cs:166` `_logger?.LogWarning` is silent. Fixing D2 is phase-10 ownership
  (WP-10-04 + WP-10-01), not a new `WaitRules/` component.
- **Consent analysis already exists.** `ConsentModeAnalyzer.cs:58-108` builds the consent timeline,
  reads `context.CapturedRequests`, classifies analytics hits and emits `without-default` /
  `before-consent-load` findings; `MarTechAuditor.cs:48-50,141,185` consumes the same. D1 is a wiring
  defect: `AuditExecutionEngine.cs:2889` passes `null` for `CapturedRequests`
  (`PageAuditContext` signature `PipelineContracts.cs:84-92`). The phase-10 fix must land there;
  WP-11-03 must not add a second consent finding producer.
- **dataLayer/Consent Mode v2 capture already exists in component form** at
  `app/src/backend/CrawlForge.Intelligence/MarTech/DataLayerInspector.cs:63,113` and
  `ConsentModeAnalyzer.cs:110-119`; `ConsentModeEnabled` and schema fields exist at
  `CoreEntities.cs:177-191` (§14.4). What does **not** exist is §14.2.1 multi-state selection,
  platform selectors, sampling and per-state comparison.

### 3.3 Seam owners

- Wave 11A rendering seam: shared with WP-11-02 (§2.3). One owner; no edits to `CdpPageSession.cs`.
- Consent seam: D1 fix belongs to WP-10-04 (`Host/Execution/`, `AuditExecutionEngine.cs:2889`) and must
  close before phase 11; WP-11-03 owns only new state-selection/capture code. Log the boundary in the
  dispatch packet so no two agents own consent findings.
- Config/contract seam: no consent-state wire exists (`CoreEntities.cs:177-179` is a single boolean;
  no `ConsentState` enum in `CrawlEnums.cs:86-107` and no TS token in `vocabulary.ts:158-166`). Needs a
  serialized amendment owner for wave 11A.

### 3.4 Spec gaps / ambiguities — loop section 8 questions (do not resolve)

- **Q11-03-1 (wait-rule deliverable already satisfied).** WP-11-03 `deliverables:151` re-specifies
  the streaming exclusion and the 20 s cap; the code is `RenderWaitRule.cs:3-23,53-68` +
  `NetworkWaterfallRecorder.cs:329-338` + `CdpPageSession.cs:263-274`, and `live-websocket` is a
  criterion-#54 trap (`expected-results.json:434-445`). Is the phase-11 deliverable limited to the
  D2 observability/reliability fix owned by phase 10 (`REHEARSAL-REPORT.md:137`), or is a second rule
  intended? Do not resolve; route to the owner.
- **Q11-03-2 (consent-state config wire).** §14.2.1:153-157 requires none/accepted/rejected states,
  platform selectors and ~20-URL sampling; `CoreEntities.cs:177-179` has only `ConsentModeEnabled`,
  `CaptureSettings` (`CaptureContracts.cs:48-55`) has no state field. Which additive contract member
  carries this, and does it need a schema migration (v7) or a JSON payload column?
- **Q11-03-3 (#50 ownership).** `phase-11...yaml:158` cites #50, `index.yaml:193` assigns #50 to
  WP-10-04, and S2 (`REHEARSAL-REPORT.md:160-163`) is unresolved in the decisions log
  (`audit-work/decisions-log.md:30-35` has no S2 row). Confirm that phase 11 re-verifies consent only
  after the phase-10 D1 fix, with a single finding producer (`ConsentModeAnalyzer.cs:83-108`).
- **Q11-03-4 (network-hit provenance).** §14.2:104 says `gcs`/`gcd` are correlated from
  **proxy-captured network requests** (§5.9), while phase 10 captures rendered traffic directly over
  CDP (`03/03...md:48-50`; `CODEMAP:168-169`; CR-006 note in `PHASE-10-REPORT.md:31-34`). Should the
  consent pass read the stored `NetworkWaterfall` artifact (WP-10-A2 route, `phase-10...yaml:375-376`)
  rather than a proxy capture? Citations: `04/06...md:100-105`; `CaptureModeCoordinator.cs:386`
  (currently passes `CapturedRequests: null`); `AuditExecutionEngine.cs:2889`.

### 3.5 Risks and catch tests

| Risk | Catch |
|---|---|
| Wire-shape mismatch on consent rows/telemetry (CLAUDE.md:43) | `WaitRuleConformanceTests` asserts the settle decision from the **real** recorder (`NetworkWaterfallRecorder.InFlightNonStreamingCount`) with a websocket fixture; `ConsentStateConformanceTests` feeds real `ConsentModeAnalyzer` output into the UI-16 wire. |
| Double recording / two consent producers (phase-10 D1, WP-10-03 report:34) | Component test asserting one tag-before-consent finding per URL; phase-gate js run of `consent-banner` (`expected-results.json:314-326`) with fixture `tagHits=1`. |
| Never-mounted UI (WP-10-03 report:55-59,127) | UI walk UI-04 "Consent states" tab selects a state and UI-16 Analytics and tagging shows the finding (`:157`); gate surface list `:34`. |
| Silent failure mistaken for pass (D2, REHEARSAL:137) | Harness verdict for `live-websocket` must require a **rendered** row (`captureSource != raw`) and a RenderedDom artifact, not just absence of a 20 s timeout; assert a warning is logged when render fails. |

---

## 4. WP-11-04 — Config UI + Safety Inventory Views

### 4.1 Metadata match after phase 10

- `depends_on_workpieces: ["WP-11-01","WP-11-02","WP-11-03"]` (`:165`) is correct; all three are RED/AMBER above.
- `context_files` (`:166-168`) resolve: `06/02...md:96-105` (§8.8) and `:23-43` (§8.2);
  `06/04...md:12-46` (§1) and `:62-...` (§4). §8.8:102 already lists "click discovery and site-type
  options; consent states" as editor groups; §1:44 lists the 13 UI-04 tabs.
- `owned_paths` (`:191-193`) = new `surfaces/sitetypes/` + `tests/frontend/sitetypes/`. No overlap
  with wave 11A. However the **phase-10 editor work lives in `surfaces/project/`**
  (`phase-10...yaml:288`; `STEP-4-WIRING-PLAN.md:186-197`) and has no phase-11 owner: adding tabs to
  `ConfigurationEditor` requires that seam.
- Capabilities (`:174-180`) omit CAP-B-X03, CAP-A-X18 and CAP-H-X06, although the UI map binds them:
  CAP-B-X03 → UI-12/UI-13 (`06/04...md:159`), CAP-A-X18 → UI-12 (`:119`), CAP-H-X06 → UI-16 (`:283`).
  WP-11-01 `ui_surfaces` includes UI-12/13/16 (`:57`) and WP-11-03 includes UI-16 (`:133`), but neither
  YAML entry claims the *view binding* for those capabilities. `check_traceability.py` is run at every
  gate (`phase-11...yaml:26`) — this may fail on drift. Do not resolve; raise Q11-04-2.

### 4.2 Phase-10 code that overlaps

- The configuration editor and tab strip already exist and were extended in phase 10
  (`CODEMAP:426-429`; `STEP-4-WIRING-PLAN.md:188-193`, "Crawl as and capture" / `crawl-as` tab,
  `CategoriesPanel`). WP-11-04 must add tabs there, not create a parallel editor.
- UI-13 URL detail already has a "Rendered vs raw" section mounted by phase 10
  (`CODEMAP:414-417`; `UrlDetailPanel.tsx:438-444`, testid `url-detail-rendered`). The non-crawlable
  inventory should reuse that panel's mounting path; WP-10-03 report `:92,129` records that URL detail
  had no tab strip and that adding one is a shell decision.
- UI-16 already hosts `RenderedComparisonSurface` mounted directly from `ReportView`
  (`CODEMAP:417-420`; `AuditViews.tsx:458-459`), because `ExplorerId` is a closed eleven-member union
  (`WP-10-03-REPORT.md:94,128`). The same wiring decision recurs for new specialist surfaces.
- The 13-tab UI-04 contract and `MAX_DOM_ROWS` virtualization are already enforced
  (`06/04...md:44`; `06/02...md:113-129`; `CODEMAP:403`).

### 4.3 Seam owners

- Wave 11B surfaces must be **mounted by WP-11-05 in wave 11C**: `App.tsx`, `store/`, `shell/`
  (`phase-11...yaml:232-234`, deliverable `:236`). WP-11-04 delivers components + handoff only — this
  is exactly the WP-10-03 failure mode (`WP-10-03-REPORT.md:55-59,124-127`).
- `surfaces/project/` (configuration editor) has **no phase-11 owner**; assign one in wave 11B.
- UI-13 `UrlDetailPanel.tsx` is inside `surfaces/explorers/`, not owned by any wave-11 workpiece;
  WP-11-05's `shell/` ownership does not cover it. Name an explicit explorer seam owner (or extend
  WP-11-05's ownership via amendment).

### 4.4 Spec gaps / ambiguities — loop section 8 questions (do not resolve)

- **Q11-04-1 (ExplorerId registration).** §8.2:41 and UI map §1:34 require a Rendered comparison surface
  and list new specialists, but `ExplorerId` is a closed FS-CRAWL-002 §8.3 union
  (`WP-10-03-REPORT.md:94,128`). Must the phase-11 inventory view be mounted standalone like
  `RenderedComparisonSurface`, or does the union need a change record? This is a wiring decision the
  spec does not settle.
- **Q11-04-2 (unclaimed view bindings).** CAP-B-X03, CAP-A-X18 and CAP-H-X06 are bound to UI-12/13/16
  (`06/04...md:159,119,283`) but appear in neither WP-11-04's `capabilities` (`:174-180`) nor as
  explicit view bindings in WP-11-01/03 (`phase-11...yaml:51-56,129-132`). Which workpiece owns those
  bindings for the phase gate?
- **Q11-04-3 (config fields do not exist).** The tab deliverables (`:195`) need click-discovery,
  hash-route-mode and consent-state fields; none exist (`CoreEntities.cs:136-221`,
  `CaptureContracts.cs:48-55`, `vocabulary.ts:158-166`). Confirm the amendment route before the builder
  starts; otherwise the tab will be a disabled stub (CR-022, `06/04...md:46`).
- **Q11-04-4 (re-run semantics).** `done_when` (`:200`) requires a re-run that flips
  `click-only-navigation` between discovered-by-click and inventory. §14.2.1:155-157 says content
  analysis uses the no-interaction render; confirm the harness changes only the click toggle and
  consent state between the two runs, not the fixture expectations (`CLAUDE.md:19`,
  `AGENT-INSTRUCTIONS.md:334`).

### 4.5 Risks and catch tests

| Risk | Catch |
|---|---|
| Never mounted / placeholder-only surface (WP-10-03 report:55-59,127; `AGENT-INSTRUCTIONS.md:342-346`) | Gate UI walk `--surfaces UI-04,UI-10,UI-12,UI-13,UI-16` (`:34`); WP-11-04 `done_when` must evidence configure→trigger→view, not just component vitest. |
| Wire-shape mismatch on config DTO (`SiteTypeConfigWireConformanceTests`, `NavigationInventoryWireTests` at `:183-187`) | Round-trip test through real `ConfigurationsController` PUT → frozen `ConfigurationSnapshotJson` → engine, plus TS type assertions (`contracts-map.ts`); mirror the WP-10-04 capture-tab pattern (`STEP-4-WIRING-PLAN.md:188-193`). |
| Double navigation rows (postback + click-only + click discovery) | UI-13 inventory test asserting one row per control with a reason; harness `postback-links` (expected-results.json:230-241) and `click-only-navigation` (`:448-459`). |
| Safety inventory shows a destructive control as "clicked" | UI walk must show the Place bet control as never-triggered (`:200`), cross-checked with `nonGet == []` (fixture README:27). |

---

## 5. WP-11-05 — Phase 11 Serial Wiring & Flow-3 Gate

### 5.1 Metadata match after phase 10

- `depends_on_workpieces` (`:208`) includes all four — correct. `owned_paths` (`:228-234`) are
  **byte-for-byte the same shared seams as WP-10-04** (`phase-10...yaml:225-231`): `Host/Execution/`,
  `Host/Composition/`, `Audit/Pipeline/`, `App.tsx`, `store/`, `shell/`. That is correct *serially*
  only if phase 10 is closed and WP-10-04 committed first (`index.yaml:80`, `AGENT-INSTRUCTIONS.md:185`).
- `context_files` (`:209-211`) resolve: `07/03...md:16-22` (§2) and `03/03...md:70-82` (§5.6.4).
- Capabilities (`:217-219`): CAP-A-X17 and CAP-B-X03 exist (`capabilities.yaml:521,910`).
- Fixture traps (`:221`) include `service-worker` and `cookieless-session` which phase 10 already
  proved (§1.2), and the gate trap list (`:33`) adds both plus `client-side-redirect`,
  `postback-links`, `large-viewstate`, `consent-banner`. WP-11-05's own `verification_commands`
  (`:239`) omit `cookieless-session` and `service-worker` — the two lists are inconsistent; the gate
  is authoritative (`AGENT-INSTRUCTIONS.md:195`). Raise Q11-05-2.
- Gate rhythm is correct: light `after_each_wave` (`:22-27`) and full suite/conformance/governance +
  fixture runs in `after_waves.wave-11C` (`:28-34`), per D-022 (`decisions-log.md:28`).

### 5.2 Phase-10 code that overlaps (do not rebuild)

- One coordinator per audit already created/disposed in `AuditExecutionEngine.cs:625,662-676`;
  per-audit pool composition at `CaptureModeCoordinator.cs:543-570` via
  `RenderingPoolOptions.FromCaptureSettings` (`RenderingPoolOptions.cs:119`); shared singleton at
  `EngineServicesModule.cs:100-102`. WP-11-05's "click-discovery dispatch in the render loop" (`:236`)
  must **extend** the existing call at `AuditExecutionEngine.cs:1468-1471`, not re-create a coordinator.
- Rendered-DOM links and capture findings already drain at `:1472-1479` and `:1542-1557`; page context
  reads stored RenderedDom at `:2871-2889`.
- Rule catalog and DI already carry phase-10 families (`EngineServicesModule.cs:161-177,223-226,307-333`;
  `CODEMAP:194-206`). New site-type keys must be added there, not in a second catalog.
- Frontend shell mounting recipes already exist (`CODEMAP:385-425`; `STEP-4-WIRING-PLAN.md:186-197`).

### 5.3 Seam owners

- Wave 11C seam owner = WP-11-05 for the six listed paths; **not** for `Crawler/Capture/`,
  `Crawler/Rendering/`, `surfaces/project/`, `surfaces/explorers/UrlDetailPanel.tsx`,
  `CrawlForge.Contracts/`, `frontend/src/contracts/` or `CrawlForge.Data.Migrations/` — all of which
  phase 11 needs. Each needs an explicit owner in the dispatch packet (D-025 item (a)).
- Migrations: v5 is committed (`SchemaCatalog.Migrations.cs:91-96`); v6 belongs to WP-10-A2
  (`phase-10...yaml:389`). Any phase-11 schema change must be a serialized migration workpiece
  (`AGENT-INSTRUCTIONS.md:316-322`, D-025 item (c) keeps migrations serialized).

### 5.4 Spec gaps / ambiguities — loop section 8 questions (do not resolve)

- **Q11-05-1 (capture seam unowned).** §5.6.4:75-82 wants click results added to the frontier and
  non-crawlable routes inventoried, but `CaptureModeCoordinator.CaptureAsync`
  (`CaptureModeCoordinator.cs:125`) has no phase-11 owner and WP-11-05 may only edit `Host/Execution/`.
  Is the dispatch point the engine call (`AuditExecutionEngine.cs:1468`) or the coordinator?
- **Q11-05-2 (trap list mismatch).** Gate `:33` runs eleven traps including `cookieless-session` and
  `service-worker`; WP-11-05 `verification_commands:239` runs nine. Which list defines `done_when`
  evidence (`AGENT-INSTRUCTIONS.md:199-205`)?
- **Q11-05-3 (criteria #53/#54 evidence sharing).** Both criteria are gated in phase 11
  (`index.yaml:93`) and owned by WP-11-05 (`index.yaml:196-197`), but WP-11-02/03/04 each cite them in
  their `done_when` (`:112,157,200`). Confirm the lead runs one UI-started js audit per criterion and
  records the same evidence against all owners rather than re-running under different builders.
- **Q11-05-4 (adaptive/consent carryovers).** S1 (`REHEARSAL-REPORT.md:153-159`) and D1/D2/D3
  (`:132-138`) are phase-10 items. Confirm they are closed before the phase-11 gate uses the same
  harness and `expected-results.json` (`AGENT-INSTRUCTIONS.md:334`: expectations are never edited).

### 5.5 Risks and catch tests

| Risk | Catch |
|---|---|
| Wire-shape mismatch across every new payload (CLAUDE.md:43) | `Flow3EndToEndConformanceTests` (`:222-224`) must run harness-driven with real UI-started audits; the phase-gate `ContractConformance` command (`:31`) runs the full suite once. |
| Unwired components / never-mounted surfaces (CODEMAP:3-5, §13; WP-10-03 report:124-127) | `--surfaces UI-04,UI-10,UI-12,UI-13,UI-16` (`:34`) plus each builder's UI walk; reviewer checks `git status`/`git diff --stat` for writes outside `owned_paths` (`AGENT-INSTRUCTIONS.md:184`). |
| Double recording (rule catalog + finding emitter, e.g. CODEMAP:203-206) | Assert single producer per rule key in `SiteTypeFindingConformanceTests`, `ClickSafetyConformanceTests`, `ConsentStateConformanceTests`; harness `findings-updated` counts per trap. |
| Silent failure accepted as pass (rehearsal D2) | Gate must assert positive rendered evidence (RenderedDom artifact + `captureSource=rendered/both`), not merely absence of a timeout; `never-place-bet` must remain `nonGet == []` (fixture README:27). |

---

## 6. Owned-path overlap matrix and seam owners

| Seam | Claimed by phase 11 | Overlap | Required owner for the wave |
|---|---|---|---|
| `CrawlForge.Audit/Indexability/SiteTypes/` | WP-11-01 | none in wave 11A | WP-11-01 builder |
| `Crawler/Rendering/ClickDiscovery/` | WP-11-02 | nested under WP-10-01's rendered `Crawler/Rendering/` root (`phase-10...yaml:80`) | **one** rendering seam owner for 11A (02 or 03), not both |
| `Crawler/Rendering/WaitRules/` | WP-11-03 | same root; duplicates `RenderWaitRule.cs` | same rendering seam owner; otherwise drop as already delivered |
| `Crawler/Capture/` | **nobody** | needed for click dispatch after settle (`CaptureModeCoordinator.cs:125`) | new owner or route through WP-11-05 `Host/Execution/` (Q11-05-1) |
| `Intelligence/MarTech/Consent/` | WP-11-03 | existing flat `ConsentModeAnalyzer.cs:58-108` | WP-11-03 for new state capture; phase-10 D1 owner for `CapturedRequests` |
| `surfaces/sitetypes/` | WP-11-04 | none | WP-11-04 builder |
| `surfaces/project/` (UI-04 editor) | **nobody** | phase-10-owned (`phase-10...yaml:288`), needs phase-11 tabs | new owner for wave 11B |
| `surfaces/explorers/UrlDetailPanel.tsx` | **nobody** | phase-10 mounting (`CODEMAP:414-417`) | new explorer seam owner for wave 11B |
| `Host/Execution/`, `Host/Composition/`, `Audit/Pipeline/`, `App.tsx`, `store/`, `shell/` | WP-11-05 | identical to WP-10-04 (`phase-10...yaml:225-231`) | WP-11-05 (serial, wave 11C) |
| `CrawlForge.Contracts/`, `frontend/src/contracts/` | **nobody** | locked after WP-10-A2 re-lock; needsDiscoverySource.Click, config fields, rule keys, inventory wire | serialized amendment owner (new `WP-11-A1`) |
| `CrawlForge.Data.Migrations/` | **nobody** in phase 11 | v5 committed, v6 in flight (`SchemaCatalog.Migrations.cs:91-96`; `phase-10...yaml:389`) | serialized migration owner only if a new column is required |

`check_buildplan.py` already checks in-wave `owned_paths` overlap (`audit-work/register/check_buildplan.py:16`);
it will not catch the unowned seams above — those are dispatch-packet decisions, not plan errors.

## 7. Consolidated spec questions needing an owner answer

Q11-01-1 soft-404 key/ownership · Q11-01-2 site-type rule keys absent from locked vocabulary ·
Q11-01-3 hash-route config carrier · Q11-01-4 #53 evidence sharing · Q11-02-1 `DiscoverySource.Click` ·
Q11-02-2 register "later extension" vs D-016/CR-009 · Q11-02-3 non-GET block owner ·
Q11-02-4 inventory wire · Q11-02-5 click-off state · Q11-03-1 wait rule already delivered ·
Q11-03-2 consent-state config wire · Q11-03-3 #50 ownership / S2 · Q11-03-4 proxy vs CDP network
provenance · Q11-04-1 `ExplorerId` · Q11-04-2 unclaimed view bindings · Q11-04-3 config fields absent ·
Q11-04-4 re-run semantics · Q11-05-1 capture seam · Q11-05-2 trap list mismatch · Q11-05-3 criteria
evidence sharing · Q11-05-4 phase-10 carryovers. All are loop §8 discoveries
(`audit-work/SOURCE-OF-TRUTH-LOOP.md:88-90`; `AGENT-INSTRUCTIONS.md:348-352`); none is resolved here.

## 8. Phase-10 lesson → catch-test cross-reference

| Lesson from phase 10 | Phase-11 catch test / UI walk |
|---|---|
| Wire-shape mismatch (AIMD, host-throttle, REST counters, re-audit id) — CLAUDE.md:43, CODEMAP:509-515 | `SiteTypeFindingConformanceTests`, `HashRouteCaptureConformanceTests`, `WaitRuleConformanceTests`, `ConsentStateConformanceTests`, `ClickDiscoveryConformanceTests`, `ClickSafetyConformanceTests`, `SiteTypeConfigWireConformanceTests`, `NavigationInventoryWireTests`, `Flow3EndToEndConformanceTests`. |
| Registration without consumption / unwired code (CODEMAP:3-5, §13:616-657) | Production-path tests that invoke the engine, plus harness `--mode js` traps (`:33,239`); reviewer checks handoffs are applied in wave 11C. |
| Double recording (D-021 alt takeover, CODEMAP:203-206; soft-404 single emitter, STEP-4-WIRING-PLAN.md:300-301) | One-finding-per-key assertions in the conformance tests; harness finding counts for `soft-404-client-route`, `consent-banner`, `postback-links`. |
| Components never mounted (WP-10-03 report:55-59,124-133) | Gate UI walk `:34` over UI-04/10/12/13/16 with configure/trigger/view evidence; no component-only completion. |
| Silent render failure mistaken for pass (D2, REHEARSAL:137) | Positive rendered-evidence assertions for `live-websocket` and every js trap; `nonGet == []` for `never-place-bet`. |
| Schema v3/v5 migration shape lessons (PHASE-10-REPORT.md:54-56) | Any v7 migration must render its own shape as of its version (`SchemaCatalog.Migrations.cs:73-96`); conformance tests on both providers. |

## 9. Go/no-go: conditions to dispatch

**No-go today.** Dispatch only when all of the following are true:

1. Phase 10 closes: WP-10-A2 accepted and contracts re-locked, WP-10-04 completed, `index.yaml:80`
   set to `completed`, and D1/D2/D3 fixed or explicitly re-owned (`REHEARSAL-REPORT.md:132-138`).
2. The owner answers the four blocking families before builder dispatch: Q11-01-2/Q11-02-1/Q11-02-4
   (new locked contract members, including a click discovery source and inventory wire),
   Q11-01-3/Q11-03-2/Q11-04-3 (config carrier and migration), Q11-02-3/Q11-05-1 (seam owners), and
   Q11-03-3 (consent/#50 ownership). Answers must become an amendment/CR, not a builder guess.
3. The dispatch packet names one owner per shared seam per wave (§6), including the currently unowned
   `Crawler/Capture/`, `surfaces/project/`, `UrlDetailPanel.tsx`, contracts and migrations seams.
4. WP-11-01 and WP-11-03 deliverables are rewritten as re-verifications of phase-10 evidence for
   soft-404, service worker, cookieless, the wait rule and consent tag-before-consent — pending the
   owner's answer to Q11-01-1 and Q11-03-1.

If (1)–(4) hold, the current three-wave structure (`phase-11...yaml:11-17`) is otherwise sound under
D-022: wave 11A three standalone builders, wave 11B one UI builder, wave 11C one serial wiring
workpiece, light gates between waves and the full block at the phase gate.
