# Prompt 06 — WP-11-01: Site-Type Rules (wave 11A)

**To:** builder `cf-wp-11-01` · **From:** lead · **Date:** 2026-12-01
**Workpiece block (authoritative):** `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml` → WP-11-01
**Authority:** D-028 (R9 re-verification), D-029 · AGENT-INSTRUCTIONS §4 owned_paths, §5 ledger, §12.4 discovery

## Mission
Implement the site-type analysis rules in your NEW folder `CrawlForge.Audit/Indexability/SiteTypes/`:
hash-route detection, client-side redirect detection, postback navigation detection, ViewState weight.
The four rule keys (`spa.hash-route`, `redirect.client-side`, `navigation.postback`,
`performance.viewstate-weight`) were added by WP-11-A1 and are LOCKED — use them, do not edit contracts.

## Read first
1. `buildplan/AGENT-INSTRUCTIONS.md` (§4, §5, §10.2, §12.4).
2. Your WP-11-01 block (deliverables, owned_paths, contract_tests, done_when).
3. `audit-work/decisions-log.md` D-028 (esp. R9), D-029.
4. Spec: `architecture/04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md` §7.19/§7.12;
   `architecture/03-crawl-engine/02-frontier-fetching-and-waf.md` §5.2.
5. `app/CODEMAP.md` (rule registration, how to add an analyzer) + the phase-10 `Soft404Detector`
   (the SINGLE rendered soft-404 producer) and an existing site-type/indexability analyzer as your pattern.

## Re-verification, NOT rebuild (D-028 R9) — critical
- Rendered soft-404: phase 10 already emits `indexability.soft-404` (Soft404Detector). RE-VERIFY the SPA
  shell verdict; do NOT add a second soft-404 rule key or producer.
- Service-worker detection (`render.service-worker-registered`) and cookieless-session canonicalization:
  re-verify they remain pass; do not rebuild.
- Your NEW work is the four site-type rules only.

## Seam boundaries
- owned_paths ONLY: `CrawlForge.Audit/Indexability/SiteTypes/` + `tests/CrawlForge.Audit.Tests/SiteTypes/`.
- You do NOT own rendering, frontier, Host/Execution, contracts, or the shell. Rule REGISTRATION in the
  pipeline is WP-11-05 (wave 11C) — hand off a clear registration note; do not edit Audit/Pipeline yourself.
- Hash-route CAPTURE (distinct route rows) may need frontier/canonicalization behavior outside your folder.
  The `hashRouteMode` config carrier exists (WP-11-A1). If capture-side changes are needed outside your
  owned_paths, STOP that sub-item and report to the lead (Tier-2) for routing — do not edit unowned seams.
- Wave-11A peers: WP-11-02 owns Crawler/Rendering (incl. CDP safety); WP-11-03 owns Rendering/Consent +
  WaitRules. Never edit their paths.

## Division of labour
You write code via file tools and commit per item (prefix `WP-11-01:`); the LEAD runs every build/test.
Your session may be confined — if a spawned command is denied, don't retry around it; send the lead what to
run. The lead returns compiler/test errors verbatim. Start NO audits/fixture runs/app launches.

## Rules
Never edit architecture/, register/, buildplan/, decisions-log.md, expected-results.json, or locked contracts.
No push/force/reset/rebase/amend; stage explicit paths. Tier-1 (spec/expected-results contradiction) stops the
item; Tier-2 report to lead same day.

## Report
`audit-work/reports/phase-11/WP-11-01-REPORT.md` (commit it): per-item file:line, commit hashes, new/changed
test inventory, the rule-registration hand-off note for WP-11-05, any seam discoveries. Ping the lead with
hashes + inventory when code-complete. Begin by reading your block + CODEMAP, then send the lead your plan.
