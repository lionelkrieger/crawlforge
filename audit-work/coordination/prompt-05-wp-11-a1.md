# Prompt 05 — WP-11-A1: Phase-11 Contract Amendment (D-028)

**To:** builder `cf-wp-11-a1` · **From:** lead (orchestrator) · **Date:** 2026-12-01
**Workpiece:** WP-11-A1 (wave-11A0, runs alone) — `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml`
**Authority:** D-028 (owner answers R1–R4, 2026-11-30) · AGENT-INSTRUCTIONS §11 (serialized amendments), §10.2 (build isolation), §12.4 (tiered discovery)

---

## 1. Mission

Deliver the additive contract amendment that unblocks phase 11. **Additive only** — no member renamed or
renumbered, **no schema migration** (`schema_migration: false`, D-025 fast-track). You are the ONLY agent
authorized to edit `CrawlForge.Contracts\` and `frontend\src\contracts\` while this workpiece is open;
contracts re-lock when the lead accepts your work.

Precedent to mirror: **WP-10-A3** (commits `8665fd6`, `a8c9a7c`) for write-wire JSON carriers, and
**WP-10-A2** for the read-route + artifact-kind pattern (`UrlArtifactsWireConformanceTests`).

## 2. Read first

1. `buildplan/AGENT-INSTRUCTIONS.md` (§5 ledger, §10.2 isolation, §11 amendments, §12.4 discovery).
2. The WP-11-A1 block in the phase-11 YAML (deliverables, contract_tests, owned_paths, done_when).
3. `audit-work/decisions-log.md` D-028 (owner answers), D-025(c) (fast track), D-027/A3 precedent.
4. Spec: `architecture/03-crawl-engine/03-rendering-and-proxy-routing.md` §5.6.4;
   `architecture/04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md` §7.19;
   `architecture/05-api-hub-and-mcp/01-rest-api-contract.md` §10.2;
   `architecture/04-audit-and-analysis-engine/06-ai-geo-and-martech-auditing.md` §14.2.1/§14.4.
5. Code precedent: `CrawlEnums.cs` (DiscoverySource), `FindingRuleKeys.cs`, `ContentArtifactKind`,
   `ProjectWireContracts.cs`/`ProjectWireMapper.cs` (A3 beaconPatterns), `AuditsController.cs`
   (getUrlArtifacts route), `tests/CrawlForge.ContractConformance.Tests/` (LiveBackendFixture patterns),
   frontend `contracts/api/vocabulary.ts`, `routes.ts`, `projects.ts`.

## 3. Scope items (commit per item, prefix `WP-11-A1:`)

**A. DiscoverySource.Click (R1).** Additive enum member `Click` (wire name `click`) in
`CrawlForge.Contracts/Enums/CrawlEnums.cs` + TS mirror `vocabulary.ts`. Update EnumVocabularyTests,
AdditivePolicyTests, FrontendMirrorParityTests. No existing member touched.

**B. Site-type rule keys (R2).** Additive `FindingRuleKeys` constants: `spa.hash-route`,
`redirect.client-side`, `navigation.postback`, `performance.viewstate-weight` (wire strings exactly these).
Vocabulary/parity tests updated.

**C. Navigation-inventory read route (R3).** Additive `ContentArtifactKind.NavigationInventory`
(wire `navigationinventory`, mirror the `consolelog` precedent) + `NavigationInventoryRow` wire
`(control, reason, page)` + read-only route `audits.getNavigationInventory`
(`GET /api/audits/{id}/navigation-inventory`, paged per the agent data contract) with C# + TS mirrors
(`routes.ts`). Conformance: `NavigationInventoryWireConformanceTests` stores a navigation-inventory
artifact through the REAL artifact write path (LiveBackendFixture), then reads it through the REAL route —
producer output into the real consumer, never a mocked shape. The click-discovery PRODUCER is WP-11-02/05
scope; you deliver the storage kind + read contract only.

**D. JSON config carriers (R4).** Additive write-wire members, persisted to EXISTING JSON columns via
`ProjectWireMapper.ApplyExtensions` (A3 pattern); absent/null member preserves the stored value:
- hash-route mode (bool, default off per §7.19) + click-discovery settings (enabled bool + per-page click
  budget + safety exclusion display data) on the configuration/capture write wire;
- consent-state definitions on `ConsentSettingsWire` (states none/accepted/rejected, platform selectors,
  ~20-URL sampling cap per §14.2.1) — the A3 `beaconPatterns` member stays untouched.
Conformance: `SiteTypeConfigWireConformanceTests` + `ConsentStateConfigWireConformanceTests` through the
REAL create + update routes and PUT /api/projects/{id} round-trip. **Remember: `ConfigurationCreateRequest`
requires `startUrls` (not `seeds`) — the A3 test fix `a8c9a7c`.**
- **Investigate persistence FIRST.** Identify the existing JSON column for each carrier before writing code.
  If any carrier has NO suitable existing column, STOP that item and report to the lead (Tier-2 discovery) —
  do NOT add a column or migration, do NOT guess.

Also update: `payload-inventory.json` coverage refs for every new payload; frontend contract guards
(`contracts-map.ts` etc.) and parity tests; `tests/frontend/contracts/` mirrors.

## 4. Rules

- owned_paths ONLY (phase-11 YAML WP-11-A1 block): Contracts, Api, Contracts.Tests, ContractConformance.Tests,
  frontend/src/contracts, tests/frontend/contracts. Nothing else.
- NEVER edit: architecture/, register/, buildplan/, decisions-log.md, fixture-site/expected-results.json.
- No audits, no fixture runs, no app launches (lead owns all live proof). No push/force/reset/rebase/amend;
  stage explicit paths only; commit per item with a clear message.
- Build isolation: your agent id is `cf-wp-11-a1` (CF_AGENT_ID-scoped obj/bin). **Division of labour (same as
  WP-10-04): you write code via file tools and commit; the lead runs EVERY build/test/typecheck.** Your
  session may be confined — if a spawned command is denied, do not retry around it; send the lead what you
  need run. The lead returns compiler/test errors verbatim for fast fixes.
- Tier-1 (spec contradiction / expected-results mismatch): stop the item, report. Tier-2 (missing field,
  stale note, wiring decision): report to the lead same day; do not silently resolve.

## 5. Proof (lead runs; you provide the inventory)

Light amendment gate (D-025 fast-track): Contracts.Tests + ContractConformance.Tests green incl. additive
policy; full solution build 0/0; frontend typecheck + build green; both checkers PASS. Then the lead
re-locks contracts and dispatches wave 11A.

## 6. Report

`audit-work/reports/phase-11/WP-11-A1-REPORT.md` (commit it): per-item file:line changes, commit hashes,
full new/changed test inventory, persistence-column findings for item D, any discoveries/deferrals,
tree-hygiene notes (do not commit regenerated captured/*.json drift — flag meaningful changes for the lead).
Ping the lead with commit hashes + test inventory when code-complete.
