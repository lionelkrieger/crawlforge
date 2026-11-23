# Phase-11 readiness — one-page summary

**Go / no-go: NO-GO today; conditional GO when phase 10 closes and the owner answers the blocking
discoveries.** Phase 10 is still `in_progress` (`buildplan/index.yaml:77-84`), WP-10-A2 is still
`pending` (`phase-10...yaml:351-356`) with 12 uncommitted contract files, and D1–D3 remain open
(`audit-work/reports/phase-10/gate-rehearsal-20261123/REHEARSAL-REPORT.md:132-138`). Phase 11's
`depends_on_phases` and `depends_on_workpieces` are correct
(`phase-11...yaml:9,42,86,120,165,208`); its architecture sections and capability IDs still resolve;
but wave 11A cannot be dispatched safely because the contracts it needs do not exist and its
wait-rule/soft-404/consent deliverables duplicate phase-10 work. After phase 10 closes and the four
blocking answer families below are recorded, the three-wave structure (11A → 11B → 11C) is sound
under D-022 (`audit-work/decisions-log.md:28`).

## Top five risks

1. **Missing contract surface — RED.** No `DiscoverySource.Click`
   (`CrawlForge.Contracts/Enums/CrawlEnums.cs:86-107`; TS mirror `vocabulary.ts:158-166`), no
   click/hash-route/consent-state config field (`CoreEntities.cs:136-221`, `CaptureContracts.cs:48-55`),
   no site-type rule keys (`FindingRuleKeys.cs:222-265` has only the render family) and no
   non-crawlable navigation route (`routes.ts:1-149`). Phase 11 has **no amendment workpiece**
   (`index.yaml:92`). Catch: `ClickDiscoveryConformanceTests`, `SiteTypeFindingConformanceTests`,
   `SiteTypeConfigWireConformanceTests`, `NavigationInventoryWireTests`.
2. **Rebuilding delivered phase-10 code / double recording.** Rendered soft-404
   (`Soft404Detector.cs:81-84`), service worker (`FindingRuleKeys.cs:265`), cookieless, the streaming-
   tolerant wait rule (`RenderWaitRule.cs:3-23,53-68`; `NetworkWaterfallRecorder.cs:329-338`;
   `CdpPageSession.cs:263-274`) and consent analysis (`ConsentModeAnalyzer.cs:58-108`) already exist.
   Catch: one-finding-per-key assertions plus the UI-started js trap run and UI-12/UI-13/UI-16 walks.
3. **Unowned shared seams.** `Crawler/Capture/`, `surfaces/project/`, `UrlDetailPanel.tsx`, contracts
   and migrations have no phase-11 owner; `Crawler/Rendering/` is split between two wave-11A builders
   (READINESS §6). Catch: name one owner per seam per wave in the dispatch packet; reviewer checks
   `git status`/`git diff --stat` against `owned_paths` (`AGENT-INSTRUCTIONS.md:184`).
4. **Never-mounted components.** WP-10-03's rendered components were delivered but unmounted
   (`WP-10-03-REPORT.md:55-59,124-127`); WP-11-04's components depend on WP-11-05 shell wiring.
   Catch: gate `--surfaces UI-04,UI-10,UI-12,UI-13,UI-16` (`phase-11...yaml:34`) with configure/trigger/view
   evidence, not component vitest alone.
5. **Silent failure mistaken for a pass / unsafe click.** Rehearsal D2 logged no render failure
   (`EngineServicesModule.cs:108-120` has no logger); `never-place-bet` must stay `nonGet == []`
   (fixture README:27; expected-results.json:462-478). Catch: require positive rendered artifacts for
   `live-websocket` and assert the safety recorder after every run.

## Spec questions needing an owner answer (loop §8; none resolved here)

- **Discovery keys:** what carries "discovered by click", site-type rule keys and the inventory wire —
  a new additive `WP-11-A1`, or evidence on existing wires? (Q11-01-2, Q11-02-1, Q11-02-4).
- **Config carrier:** do hash-route mode, click discovery and consent states live in existing JSON
  payloads (no migration) or a schema v7 column? (Q11-01-3, Q11-03-2, Q11-04-3).
- **Seam owners:** who enforces the non-GET/HEAD block in the shared CDP layer, who dispatches clicks
  in `Crawler/Capture/`, and who owns UI-04/`UrlDetailPanel`/migrations? (Q11-02-3, Q11-05-1).
- **Ownership conflicts:** register note "click discovery is a later extension"
  (`capabilities.yaml:531`) vs D-016/CR-009 (Q11-02-2); #50 owned by WP-10-04
  (`index.yaml:193`) but cited by WP-11-03 (Q11-03-3); #53 evidence shared by four workpieces
  (Q11-01-4, Q11-05-3); gate trap list vs verification list (Q11-05-2).
- **Already-delivered deliverables:** is WP-11-01's rendered soft-404 / WP-11-03's wait rule a
  re-verification only? (Q11-01-1, Q11-03-1). Plus Q11-03-4 (proxy vs CDP network provenance),
  Q11-04-1 (`ExplorerId`), Q11-04-4 (re-run semantics), Q11-05-4 (phase-10 carryovers).
  Full list with citations: READINESS §7.

## D-025 items in recommended order

1. **(c) Fast track for migration-free additive amendments — SAFE NOW.** Unblocks a `WP-11-A1`
   without waiting for the full serialized block; migrations stay serialized
   (`AGENT-INSTRUCTIONS.md:318`; `index.yaml:37`).
2. **(e) Broader architecture reading, tiered discoveries, same-day ruling log — NEEDS PRECONDITION**
   (owner must approve the mandatory §3 change and name the logging agent).
3. **(a) Workpiece-level cross-phase dependencies + one owner per shared seam per wave — NEEDS
   PRECONDITION** (phase-14/12 YAML amendments under §11). Directly fixes risk 3.
4. **(b) Phase 12 as three vertical slices with smoke tests — NEEDS PRECONDITION** (phase-12 YAML
   restructure).
5. **(d) Close #1–#48 at their proving gate; parallel phase-15 tracks — NEEDS PRECONDITION** (ledger
   re-owning; note #18 is deferred by D-020 and the two ledger/phase files disagree).

Housekeeping (SAFE NOW): fix the phase-13 and phase-15 `file:` paths in `index.yaml:106,124` and
reconcile criterion #18 (`index.yaml:129,161` vs `phase-15...yaml:18`).

Read the full analysis in `audit-work/reports/phase-11-prep/READINESS.md`, the exact proposed edits in
`D-025-DRAFT.md`, and the dispatch script in `PHASE-11-COORDINATOR-PROMPT.md`.
