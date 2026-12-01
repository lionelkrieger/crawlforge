# Prompt 07 — WP-11-02: Click Discovery & Safety Rules (wave 11A)

**To:** builder `cf-wp-11-02` · **From:** lead · **Date:** 2026-12-01
**Workpiece block (authoritative):** `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml` → WP-11-02
**Authority:** D-028 (R5 rendering seam owner, R6 dispatch), D-016/CR-009 §5.6.4 · AGENT-INSTRUCTIONS §4/§5/§12.4

## Mission
Implement bounded click discovery + the MANDATORY safety rules, and the non-crawlable navigation inventory.
You are the SINGLE wave-11A rendering seam owner (D-028 R5). `DiscoverySource.Click`, the
`NavigationInventory` artifact kind + read route, and the `clickDiscovery` config carrier were added by
WP-11-A1 and are LOCKED — use them, do not edit contracts.

## Read first
1. `buildplan/AGENT-INSTRUCTIONS.md` (§4, §5, §10.2, §12.4).
2. Your WP-11-02 block (deliverables, owned_paths incl. the granted CDP files, contract_tests, done_when).
3. `audit-work/decisions-log.md` D-028 (R5/R6), D-016, D-029; D-026 (consent beacon precedent).
4. Spec: `architecture/03-crawl-engine/03-rendering-and-proxy-routing.md` §5.6.4 (click discovery + safety).
5. `app/CODEMAP.md` render/capture path; the CDP layer `CdpPageSession.cs`/`CdpConnection.cs`;
   `NetworkWaterfallRecorder`; the WP-11-A1 `NavigationInventoryRow` storage contract.

## Scope
- Click-discovery engine: inventory rendered elements with click listeners / ARIA link-button roles that
  change the route without a crawlable href; bounded by the `clickDiscovery` config (enabled, perPageClickBudget).
- SAFETY (non-negotiable, §5.6.4): block EVERY non-GET/HEAD request at the rendering control layer; NEVER
  trigger destructive-action patterns (Place bet / Deposit / Logout / Delete / etc.). This is the crawl-safety
  assertion the gate checks (`nonGet == []`, never-place-bet).
- Persist the navigation inventory as the `NavigationInventory` content artifact (WP-11-A1 kind) so the
  read route returns (control, reason, page). The read route already exists — you produce the stored rows.
- Click-discovery DISPATCH to the frontier is the engine call site, owned by WP-11-05 (wave 11C, D-028 R6).
  Hand off a clear dispatch contract; do NOT edit Host/Execution or Crawler/Capture yourself.

## Seam boundaries
- owned_paths: `CrawlForge.Crawler/Rendering/ClickDiscovery/` + tests, PLUS the granted shared CDP files
  `Crawler/Rendering/CdpPageSession.cs` and `CdpConnection.cs` (for the non-GET/HEAD safety gate ONLY).
- Keep CDP edits minimal and safety-focused; WP-11-03 HANDS OFF these files to you (it does not edit them).
  Do not refactor unrelated rendering logic. Do NOT edit Crawler/Capture, Host/Execution, contracts, shell.
- Wave-11A peers: WP-11-01 (Audit/SiteTypes), WP-11-03 (Rendering/Consent + WaitRules). Never edit their paths.

## Division of labour
You write code via file tools and commit per item (prefix `WP-11-02:`); the LEAD runs every build/test.
Confined session: if a spawned command is denied, send the lead what to run; don't retry around it. The lead
returns errors verbatim. Start NO audits/fixture runs/app launches (the safety gate is proven by the lead's
live fixture run at the phase gate, plus your unit/conformance tests).

## Rules
Never edit architecture/, register/, buildplan/, decisions-log.md, expected-results.json, locked contracts.
No push/force/reset/rebase/amend; stage explicit paths. Tier-1 stops the item; Tier-2 report same day.

## Report
`audit-work/reports/phase-11/WP-11-02-REPORT.md` (commit it): per-item file:line, hashes, test inventory,
the safety-gate design (how non-GET/HEAD is blocked + destructive patterns excluded), the dispatch hand-off
note for WP-11-05, discoveries. Ping the lead with hashes + inventory when code-complete. Begin by reading
your block + the CDP layer, then send the lead your plan (esp. the safety-gate approach).
