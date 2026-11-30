# Phase-11 Readiness Questionnaire — owner answers

- **Purpose:** capture the owner decisions that unblock phase-11 dispatch (READINESS.md §9 conditions 2–4).
- **Source:** [READINESS.md](READINESS.md) §7 (Q11-xx) and §6 seam matrix. Citations below reference it.
- **How answers are recorded:** the lead asks each item, writes the owner's choice into `ANSWER`, and at the
  end logs the binding decisions in `audit-work/decisions-log.md` (D-028+) and turns the contract answers into
  a serialized `WP-11-A1` amendment. Confirmations of already-resolved items are logged as Tier-2 rulings.
- **Status key:** `[ ]` pending · `[x]` answered. Recommendation is the lead's proposal, not a decision.

Phase-10 is now **closed** (criteria #50/#51/#52 completed, ledger `69ed687`), so READINESS §9 condition 1 is
satisfied and D1/D2/D3/S1/S2 carryovers (Q11-05-4) are resolved. The remaining blockers are the contract,
config-carrier and seam-owner families below.

---

## A. Contract amendment scope (new serialized WP-11-A1) — BLOCKING

### R1 · Click discovery source (Q11-02-1)
`contract_tests` requires a `click` discovery source, but `DiscoverySource` (CrawlEnums.cs) and the TS mirror
have only seed/link/sitemap/redirect/list/render. Adding it touches the locked contract.
- **Option A (Recommended):** add additive enum member `DiscoverySource.Click` (+ TS mirror) in WP-11-A1.
- **Option B:** keep existing sources; record "discovered by click" as an evidence field on `Render`/`Link`.
- ANSWER: **A — add `DiscoverySource.Click` additive enum member (+ TS mirror) in WP-11-A1.** (owner, 2026-11-30)

### R2 · Site-type rule keys (Q11-01-2)
`spa.hash-route`, `redirect.client-side`, `navigation.postback`, `performance.viewstate-weight` are named in
WP-11-01 contract_tests but absent from the locked `FindingRuleKeys` vocabulary.
- **Option A (Recommended):** add these four additive rule-key constants in the same WP-11-A1.
- **Option B:** defer site-type rules to a later phase.
- ANSWER: **A — add the four site-type rule-key constants in WP-11-A1.** (owner, 2026-11-30)

### R3 · Non-crawlable navigation inventory wire (Q11-02-4)
`NavigationInventoryWireTests` expects a `(control, reason, page)` query; no such REST route exists.
- **Option A (Recommended):** new additive read-only route (e.g. `audits.getNavigationInventory`) + UI-13
  binding, in WP-11-A1.
- **Option B:** project the inventory from existing `findings` evidence under an existing route (no new route).
- ANSWER: **A — new additive read-only route (`audits.getNavigationInventory`) + UI-13 binding in WP-11-A1.** (owner, 2026-11-30)

## B. Configuration carrier & migration — BLOCKING

### R4 · Carrier for hash-route mode, consent states, click-discovery settings (Q11-01-3 / Q11-03-2 / Q11-04-3)
None of these config fields exist. They can ride additive JSON members on existing columns (no migration,
D-025 fast-track, mirrors WP-10-A3) or need a schema v7 column.
- **Option A (Recommended):** all three ride additive JSON members on existing config/consent columns;
  `schema_migration: false`; WP-11-A1 is fast-track (light gate + ContractConformance). No v7.
- **Option B:** introduce schema v7 column(s) for one or more fields (serialized migration workpiece).
- ANSWER: **A — all three ride additive JSON members on existing columns; `schema_migration: false`; WP-11-A1 fast-track. No v7.** (owner, 2026-11-30)

## C. Seam owners (dispatch packet) — BLOCKING

### R5 · Rendering seam + non-GET safety block owner, wave 11A (Q11-02-3 / §6)
§5.6.4 requires the rendering control layer to block every non-GET/HEAD request. WP-11-02 owns only
`Rendering/ClickDiscovery/`; the shared CDP files have no phase-11 owner. One rendering seam owner is needed.
- **Option A (Recommended):** name **WP-11-02** the single wave-11A rendering seam owner, explicitly granted
  the CDP request-interception safety gate (CdpPageSession/CdpConnection). WP-11-03 hands off (its wait rule
  is already delivered, so it needs no rendering edits).
- **Option B:** a separate amendment workpiece owns the CDP safety-gate edits.
- ANSWER: **A — WP-11-02 is the single wave-11A rendering seam owner, granted the CDP non-GET/HEAD safety gate; WP-11-03 hands off.** (owner, 2026-11-30)

### R6 · Click-discovery dispatch point / capture seam (Q11-05-1 / §6)
Click results must reach the frontier after settle. `Crawler/Capture/` has no phase-11 owner.
- **Option A (Recommended):** dispatch at the **engine call site** (`AuditExecutionEngine` render loop), owned
  by WP-11-05 (`Host/Execution/`); extend the existing capture call, no `Crawler/Capture/` edit.
- **Option B:** dispatch inside `CaptureModeCoordinator` (assign a new `Crawler/Capture/` owner).
- ANSWER: **A — dispatch at the engine call site (`AuditExecutionEngine` render loop), owned by WP-11-05; no `Crawler/Capture/` edit.** (owner, 2026-11-30)

### R7 · UI-04 editor + URL-detail explorer seam owner, wave 11B (§6)
`surfaces/project/` (configuration editor) and `surfaces/explorers/UrlDetailPanel.tsx` have no phase-11 owner;
WP-11-04 must add tabs/inventory there, WP-11-05 mounts in the shell.
- **Option A (Recommended):** grant **WP-11-04** `surfaces/project/` + `UrlDetailPanel.tsx` for wave 11B;
  WP-11-05 keeps `App.tsx`/`store/`/`shell/` mounting in wave 11C.
- **Option B:** WP-11-05 owns those seams too (serialized, slower).
- ANSWER: **A — WP-11-04 owns `surfaces/project/` + `UrlDetailPanel.tsx` for wave 11B; WP-11-05 keeps `App.tsx`/`store/`/`shell/` mounting in wave 11C.** (owner, 2026-11-30)

## D. Confirmations (already resolved / Tier-2 orchestrator rulings)

### R8 · Consent / #50 ownership (Q11-03-3, S2)
Resolved by D-024(S2)/D-027: phase 10 owns consent tag-before-consent (#50 closed). Confirm WP-11-03 adds only
consent-**state** rendering (multi-state selection/sampling) and re-verifies, with a single finding producer
(`ConsentModeAnalyzer`); no second consent producer.
- ANSWER: **Confirmed.** Phase 10 owns tag-before-consent (#50 closed); WP-11-03 adds consent-state rendering only, single producer. (owner, 2026-11-30)

### R9 · Re-verification, not rebuild (Q11-01-1 / Q11-03-1)
Phase 10 already delivered rendered soft-404 (`indexability.soft-404`), service-worker detection, cookieless
canonicalization and the wait rule (streaming exclusion + 20s cap). Confirm WP-11-01/WP-11-03 treat these as
**re-verifications** of phase-10 evidence (single producer), not new rules.
- ANSWER: **Confirmed.** Soft-404, service-worker, cookieless, wait rule are re-verifications, not rebuilds. (owner, 2026-11-30)

### R10 · Click discovery in scope now (Q11-02-2)
`capabilities.yaml:531` calls click discovery "a later extension", but D-016 + CR-009 §5.6.4 make it in-scope
with mandatory safety now. Confirm D-016/CR-009 governs; the lead corrects the stale register note.
- ANSWER: **Confirmed.** D-016/CR-009 governs; click discovery in scope now; lead corrects capabilities.yaml:531 note. (owner, 2026-11-30)

### R11 · Specialist-surface mounting + unclaimed view bindings (Q11-04-1 / Q11-04-2)
`ExplorerId` is a closed union. Confirm new inventory/specialist surfaces mount **standalone** (like
`RenderedComparisonSurface`), no union change record; and assign the unclaimed CAP-B-X03 / CAP-A-X18 /
CAP-H-X06 view bindings (UI-12/13/16) to WP-11-04 for the gate.
- ANSWER: **Confirmed.** Standalone mounting (no ExplorerId change); CAP-B-X03/CAP-A-X18/CAP-H-X06 view bindings assigned to WP-11-04. (owner, 2026-11-30)

### R12 · Evidence sharing, trap list, provenance (Q11-01-4 / Q11-05-2 / Q11-05-3 / Q11-03-4)
Confirm: (a) the lead runs one UI-started audit per criterion and records the same evidence against all
owners; (b) the gate's 11-trap list is authoritative over WP-11-05's 9-trap verification_commands; (c) the
consent pass reads the stored CDP `NetworkWaterfall` artifact (as D1 implemented), not a proxy capture.
- ANSWER: **Confirmed.** One UI-started audit per criterion shared across owners; gate 11-trap list authoritative; consent reads stored CDP NetworkWaterfall. (owner, 2026-11-30)

---

## Answer log (filled by the lead during the walk-through)

| Item | Owner answer | Recorded |
|---|---|---|
| R1 | A — add `DiscoverySource.Click` enum member in WP-11-A1 | 2026-11-30 |
| R2 | A — add the four site-type rule keys in WP-11-A1 | 2026-11-30 |
| R3 | A — new additive `audits.getNavigationInventory` route + UI-13 binding | 2026-11-30 |
| R4 | A — all additive JSON, `schema_migration:false`, fast-track; no v7 | 2026-11-30 |
| R5 | A — WP-11-02 single wave-11A rendering seam owner + CDP safety gate | 2026-11-30 |
| R6 | A — engine call site dispatch, WP-11-05; no Crawler/Capture edit | 2026-11-30 |
| R7 | A — WP-11-04 owns surfaces/project + UrlDetailPanel (wave 11B) | 2026-11-30 |
| R8 | Confirmed — phase 10 owns #50; WP-11-03 consent-state rendering only | 2026-11-30 |
| R9 | Confirmed — soft-404/service-worker/cookieless/wait rule re-verified | 2026-11-30 |
| R10 | Confirmed — D-016/CR-009 governs; correct stale register note | 2026-11-30 |
| R11 | Confirmed — standalone mounting; view bindings → WP-11-04 | 2026-11-30 |
| R12 | Confirmed — shared evidence; 11-trap gate authoritative; CDP waterfall | 2026-11-30 |

**All 12 items answered 2026-11-30 (owner Lionel, via lead walk-through).** Blocking families R1–R7 resolve
READINESS §9 condition 2; seam owners R5–R7 resolve condition 3; confirmations R8–R9 resolve condition 4.
Binding decisions logged in `audit-work/decisions-log.md` (D-028). Contract answers R1–R4 become serialized
**WP-11-A1** (additive-only, `schema_migration:false`, D-025 fast-track).
