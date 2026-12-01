# Prompt 09 — WP-11-04: Site-Type / Click-Discovery / Consent Config UI + Safety Inventory Views (wave 11B)

**To:** builder `cf-wp-11-04` · **From:** lead · **Date:** 2026-12-01
**Workpiece block (authoritative):** `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml` → WP-11-04
**Authority:** D-028 (R7 editor+explorer seam owner, R11 view bindings), D-029 · AGENT-INSTRUCTIONS §4/§5/§12.4

## Mission
Build the frontend configuration + inventory views for the phase-11 site-type/click/consent features,
consuming the LOCKED WP-11-A1/A2 contract carriers and the navigation-inventory read route. You are the
wave-11B editor + explorer seam owner (D-028 R7); WP-11-05 mounts your components in wave 11C.

## Read first
1. `buildplan/AGENT-INSTRUCTIONS.md` (§4, §5, §10.2, §12.4).
2. Your WP-11-04 block (deliverables, owned_paths, contract_tests, done_when, capabilities).
3. `audit-work/decisions-log.md` D-028 (R7/R11), D-029.
4. Spec: `architecture/06-frontend-shell-and-ui/02-virtualization-and-explorers.md` §8.8/§8.2;
   `04-ui-surface-map.md` §1/§4 (UI-04, UI-12, UI-13, UI-16).
5. `app/CODEMAP.md` (UI-04 editor tab pattern, explorer mounting) + the LOCKED TS contract mirrors:
   `src/contracts/` (hashRouteMode + clickDiscovery on the config wire; consentStates on ConsentSettingsWire;
   the audits.getNavigationInventory route + NavigationInventoryRow). Inspect the CURRENT UI-04 tabs first —
   phase 10 already added consent-mode config; do NOT duplicate existing tabs, extend/add per the block.

## Scope
- UI-04 "Click discovery and site types" tab: click-discovery toggle, hash-route mode, site-type rule toggles,
  safety-exclusions display. "Consent states" tab: state definitions (none/accepted/rejected + platform
  selectors + sampling) from the consentStates carrier + banner handling. Round-trip through the config DTO
  (SiteTypeConfigWireConformanceTests is the contract proof).
- UI-13 non-crawlable navigation inventory per page (postbacks, click-only controls, skipped destructive
  controls with reasons) via the audits.getNavigationInventory route (NavigationInventoryWireTests).
- UI-12/UI-16 site-type + consent findings with evidence (view bindings for CAP-B-X03/CAP-A-X18/CAP-H-X06 etc.).

## Seam boundaries
- owned_paths ONLY: `src/surfaces/sitetypes/` (new) + `tests/frontend/sitetypes/` (new) + `src/surfaces/project/`
  + `src/surfaces/explorers/UrlDetailPanel.tsx` + `tests/frontend/project/`.
- You do NOT mount into App.tsx / store/ / shell/ — that is WP-11-05 (wave 11C). Build the components exportable
  and hand off a precise mounting note (component props, store wiring, route/tab registration). Do not edit
  backend, contracts, or peer surfaces.
- Consume the LOCKED carriers; do not edit `src/contracts/` shapes (they are locked). If a carrier is missing a
  field you need, STOP and report (Tier-2) — do not invent wire shapes.

## Division of labour
You write code via file tools and commit per item (prefix `WP-11-04:`); the LEAD runs every
typecheck/build/test. Confined session: if a spawned command is denied, send the lead what to run. The lead
returns errors verbatim. Start NO audits/fixture runs/app launches.

## Rules
Never edit architecture/, register/, buildplan/, decisions-log.md, expected-results.json, locked contracts.
No push/force/reset/rebase/amend; stage explicit paths. Tier-1 stops the item; Tier-2 report same day.

## Report
`audit-work/reports/phase-11/WP-11-04-REPORT.md` (commit it): per-item file:line, hashes, new/changed test
inventory, the WP-11-05 mounting hand-off note, discoveries. Ping the lead with hashes + inventory when
code-complete. Begin by reading your block + the current UI-04 tabs + CODEMAP, then send the lead your plan.
