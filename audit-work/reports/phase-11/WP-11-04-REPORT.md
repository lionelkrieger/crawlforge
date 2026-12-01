# WP-11-04 report — Site-Type, Click-Discovery & Consent Configuration UI + Safety Inventory Views

| Field | Value |
|---|---|
| Workpiece | WP-11-04 (phase 11, wave 11B) |
| Builder | `cf-wp-11-04` |
| Seam | D-028 R7 editor + explorer seam owner (`surfaces/project/` + `explorers/urls/UrlDetailPanel.tsx`) |
| Status | **PROOF GREEN — wave-11B CLOSED** (lead accepted 2026-12-01): frontend typecheck 0, build 0, sitetypes/project/urls 178/178; Host build 0/0; Electron tsc 0; both checkers PASS. Wave-11C mounting = WP-11-05. |
| Capabilities | CAP-A-X15, CAP-A-X16, CAP-A-X17, CAP-A-X18, CAP-A-X19, CAP-B-X03, CAP-B-X05, CAP-C-X05, CAP-H-X06 (view bindings) |
| Decisions | D-028 (R7/R11), D-029, D-033 (Tier-2 ruling) |

## 1. Summary

Built the frontend configuration + inventory views for the phase-11 site-type / click /
consent features, consuming the **locked** WP-11-A1/A2 TS contract carriers and the
`audits.getNavigationInventory` read route. No `src/contracts/` shape was edited; no
`App.tsx` / `store/` / `shell/` / `explorers/index.ts` / `ExplorerId` edit (WP-11-05 seam).
The two CR-022 disabled UI-04 placeholders were extended **in place** to live controls
(13 verbatim tab labels + `config-panel-*` testids preserved). Exportable specialist
views + a precise mounting hand-off are delivered for WP-11-05.

## 2. Per-item commits (file:line)

### Item A — `sitetypes/` model + reusable views · commit `c236724`
- `app/src/frontend/src/surfaces/sitetypes/siteTypeModel.ts` — `ClickDiscoveryFormValue` / `ConsentStatesFormValue`, `clickDiscoveryFromWire`/`ToWire`, `consentStatesFromWire`/`ToWire`, `hashRouteModeFromWire`, `consentToWire` (preserve bools + beaconPatterns), `toggleConsentState`, validators. Default groups collapse to **null** on emit (PRESERVE stored, D-028 R4 / D-029).
- `app/src/frontend/src/surfaces/sitetypes/siteTypeRules.ts` — `BUILT_IN_SAFETY_EXCLUSIONS` (30-pattern engine floor, display data), `SITE_TYPE_RULES` (§7.19 always-on catalog), `SITE_TYPE_FINDING_RULE_KEYS` + `SITE_TYPE_RULE_LABELS` (locked `FINDING_RULE_KEYS`), `SOFT_404_RULE_KEY`.
- `app/src/frontend/src/surfaces/sitetypes/navigationInventory.ts` — `loadNavigationInventory` (real route, offset/limit paging to server total), `filterInventoryByPage`, `classifyNavigationReason` (producer-faithful), `navigationReasonLabel`/`Tone`, `isNeverTriggered`, `NavigationInventoryLoader`.
- `app/src/frontend/src/surfaces/sitetypes/NavigationInventoryPanel.tsx` — UI-12/13 presentational list (dependency-free).
- `app/src/frontend/src/surfaces/sitetypes/NavigationInventorySection.tsx` — UI-13 per-page fetch wrapper (honest bare degradation).
- `app/src/frontend/src/surfaces/sitetypes/SiteTypeFindingsPanel.tsx` — UI-12/16 findings-with-evidence view (rule-key filter + drill-down).
- `app/src/frontend/src/surfaces/sitetypes/sitetypes.css`, `index.ts` (barrel).

### Item B — live UI-04 tabs · commit `70e11f8`
- `app/src/frontend/src/surfaces/project/configurationModel.ts:337/343/349` — `ConfigurationFormValue` gains `hashRouteMode` / `clickDiscovery` / `consentStates`; `:456` read mapping; `:495` (create) / `:529` (update) `consent: consentToWire(...)` + `hashRouteMode` + `clickDiscovery` emit.
- `app/src/frontend/src/surfaces/project/editorPanels.tsx:703` — `ClickDiscoveryPanel` (enable toggle, per-page budget, built-in safety floor chips + extendable exclusion textarea, hash-route mode toggle, always-on §7.19 rule rows, ViewState threshold disabled-with-note).
- `app/src/frontend/src/surfaces/project/editorPanels.tsx:793` — `ConsentPanel` (live Consent Mode v2 / beacon detection toggles, none/accepted/rejected checkboxes, custom platform selectors, multi-state sampling).

### Item C — UI-13 explorer seam · commit `49ddb8d`
- `app/src/frontend/src/surfaces/explorers/urls/UrlDetailPanel.tsx:35` import; `:197` discovered-by-click badge (`detail.discoverySource === 'click'`); `:245` `NavigationInventorySection` (per-page inventory via resolved client).

### Item D — frontend proofs · commit `e22ae89`
- `app/tests/frontend/sitetypes/{helpers.tsx,siteTypeModel.test.ts,navigationInventory.test.ts,wireConformance.test.ts,inventoryViews.test.tsx}` (new).
- `app/tests/frontend/project/configurationEditor.test.tsx` — replaced the two phase-11 disabled-with-note tests with live-control proofs; phase-12 thresholds/extraction disabled test kept.

### Item E — hand-off + report · commit `7a45cc3`
- `app/src/frontend/src/surfaces/sitetypes/WP-11-04-HANDOFF.md` — mounting contract for WP-11-05.
- `audit-work/reports/phase-11/WP-11-04-REPORT.md` — this report.

### Fix — consent wire boundary + stale key list · commit `5014bd6` (lead-verified)
- `app/src/frontend/src/surfaces/project/configurationModel.ts:495/529` — TS2322 fix: the consent wire field is optional (`ConsentSettings | undefined`, `projects.ts:243`), so the form-side null collapses to undefined at the emit boundary (`consentToWire(...) ?? undefined`); an unconfigured consent member is OMITTED on serialize → absent PRESERVES stored (D-029). `clickDiscovery` stays nullable (null sentinel); `hashRouteMode` bool|null.
- `app/tests/frontend/project/wireConformance.test.ts:116` — create-payload key list updated to the truthful post-fix 15 keys (+`clickDiscovery`, +`hashRouteMode`; consent absent for a fresh default form) with default-value assertions. `sitetypes/wireConformance.test.ts` + `project/configurationEditor.test.tsx` fresh-config assertions aligned to `toBeUndefined()`. No emitted member removed; no contract edit. Lead confirmed absent-when-unconfigured is the contract-faithful D-029 behavior.

## 3. New / changed test inventory

**New `tests/frontend/sitetypes/`:**
- `siteTypeModel.test.ts` — carrier normalization, default→null collapse, round-trip, validation, `toggleConsentState`, `consentToWire` preserve/merge, built-in floor (30 patterns incl. place bet/deposit/logout).
- `navigationInventory.test.ts` — real-route consumer (envelope, paging 200+50, first-page-fail→null, later-page-fail→partial), `filterInventoryByPage`, producer reason classification + tones, `isNeverTriggered`.
- `wireConformance.test.ts` — real Api JSON → `configurationFromWire` → create/update round-trip for `hashRouteMode`/`clickDiscovery`/`consent.consentStates`; absent→baseline→null preserve; user-edited states merge; stored `NavigationInventoryRow` {control,reason,page} shape + per-page consumer.
- `inventoryViews.test.tsx` — `NavigationInventoryPanel` (badges/empty/loading/error), `NavigationInventorySection` (real fetch + per-page filter, unavailable note, injected loader), `UrlDetailPanel` (click badge + 4 per-page rows; honest bare degradation), `SiteTypeFindingsPanel` (filter to 4 site-type/consent keys, evidence, drill-down, unfiltered mode).

**Changed `tests/frontend/project/configurationEditor.test.tsx`:** +6 live phase-11 tests (click discovery wire binding, hash-route mode, always-on site-type rows + disabled ViewState threshold, consent detection bools, consent states + sampling merge, fresh-config null preserve); −2 disabled-with-note tests.

## 4. WP-11-05 mounting hand-off (summary)

Full note: `app/src/frontend/src/surfaces/sitetypes/WP-11-04-HANDOFF.md`.
- **Already live** (existing mounts): UI-04 both tabs (via `ConfigurationEditor` in `HubDashboard`/`ConfigurationsList`); UI-13 per-page inventory + click badge (via `UrlDetailPanel` in `UrlExplorer`). Form round-trip uses the existing `configurationModel` emit/read — no new store action.
- **WP-11-05 mounts standalone** (no `ExplorerId` change): UI-12 audit-wide `NavigationInventoryPanel` (bind `loadNavigationInventory(api, auditId)`); UI-16 Analytics-and-tagging `SiteTypeFindingsPanel` (filter findings, `onOpenUrl` drill-down). Import from the `surfaces/sitetypes` barrel.
- **Producer dependency:** inventory data appears once WP-11-05 dispatches click discovery (`Host/Execution/`) and persists `NavigationInventory` artifacts; the read route is already delivered (WP-11-A1). Frontend needs no change when the producer lands.

## 5. Discoveries

- **D-033 (Tier-2, ruled by lead 2026-12-01):** the brief's "site-type rule toggles" are only partially wire-backed — the locked A1 carrier has `hashRouteMode` only. The other §7.19 rules (client-side redirect, postback, ViewState weight, rendered soft-404, service worker) are always-on detections with no config carrier; rendered read-only ("always on"), not invented toggles. ViewState threshold stays CR-022 disabled-with-note (phase-12 Thresholds). No wire shape invented; baseline preserved.
- **Path correction:** owned_path/ledger listed `explorers/UrlDetailPanel.tsx`; the real file is `explorers/urls/UrlDetailPanel.tsx` (only one). Lead corrected the ledger; that file is the seam edited.
- **Cross-reference reads (living architecture beyond context_files):** 04/02 §7.19 (site-type rules), 06/02 §8.2/§8.8 (report surfaces / editor tabs), 06/04 §1/§4 (UI-04/12/13/16 bindings); backend `ClickDiscoverySettings.cs` (built-in floor + budget default), `ClickDiscoveryEngine.cs` / `PostbackNavigationDetector.cs` (reason strings), `AuditArtifactsController.cs` (route paging), `ProjectWireMapper.cs` (carrier null-preserve semantics) — read to mirror producer shapes faithfully; none edited.

## 6. Verification commands (lead runs; builder spawns none)

```
cd E:\Crawlforge\app
npm run typecheck
npm run build
npm run test -- --run tests/frontend/sitetypes
npm run test -- --run tests/frontend/project tests/frontend/urls
```
The phase-gate fixture acceptance + UI walk (criteria #53/#54, UI-04/12/13/16) runs at wave 11C after WP-11-05 wiring + producer dispatch.