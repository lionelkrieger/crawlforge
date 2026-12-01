# Prompt 08 — WP-11-03: Wait-Rule Re-verify & Consent-State Rendering (wave 11A)

**To:** builder `cf-wp-11-a1` (REUSED — you built the WP-11-A1/A2 carriers) · **From:** lead · **Date:** 2026-12-01
**Workpiece block (authoritative):** `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml` → WP-11-03
**Authority:** D-028 (R8 consent ownership, R9 re-verify, R12 provenance), D-029 · AGENT-INSTRUCTIONS §4/§5/§12.4

You are reused for this workpiece because you just built the `consentStates` carrier (WP-11-A2, schema v7).
Your agent id stays `cf-wp-11-a1`; the ledger records `assigned_agent: cf-wp-11-a1` on WP-11-03.

## Mission
Two parts:
1. Wait rule — RE-VERIFICATION only (D-028 R9). Phase 10 already excludes long-lived websocket/SSE from the
   quiet-network test (RenderWaitRule + NetworkWaterfallRecorder) with the D2 render-failure logger. Re-verify
   `/live/odds.html` settles without hitting the cap. Do NOT build a second wait rule.
2. Consent-state rendering — NEW (§14.2.1). Apply configured consent states (none/accepted/rejected) + platform
   selectors + ~20-URL sampling before capture; per-state comparison. Use the `consentStates` carrier you built
   (WP-11-A2, LOCKED). dataLayer + Consent Mode v2 (gcs/gcd) capture feeds the MarTech auditor.

## Read first
1. `buildplan/AGENT-INSTRUCTIONS.md` (§4, §5, §10.2, §12.4).
2. Your WP-11-03 block (deliverables, owned_paths, contract_tests, done_when).
3. `audit-work/decisions-log.md` D-028 (R8/R9/R12), D-029, D-026, D-024(S2).
4. Spec: `architecture/03-crawl-engine/03-rendering-and-proxy-routing.md` §5.6.1;
   `architecture/04-audit-and-analysis-engine/06-ai-geo-and-martech-auditing.md` §14.2.1.
5. Your own WP-11-A2 report (consentStates semantics) + the phase-10 `ConsentModeAnalyzer` (the SINGLE
   tag-before-consent producer) + `RenderWaitRule`/`NetworkWaterfallRecorder`.

## Ownership boundaries — critical
- Consent tag-before-consent (#50) is OWNED BY PHASE 10 and CLOSED. `ConsentModeAnalyzer` is the SINGLE finding
  producer. You add consent-STATE rendering (multi-state selection/sampling), NOT a second consent finding
  producer. Re-verify the consent-banner trap; do not duplicate the analyzer.
- Consent network provenance (D-028 R12): read the stored CDP `NetworkWaterfall` artifact (as D1 implemented),
  NOT a proxy capture.
- owned_paths: `CrawlForge.Crawler/Rendering/WaitRules/` + `Rendering/Consent/` + their tests.
- You HAND OFF the shared CDP files (`CdpPageSession.cs`/`CdpConnection.cs`) to WP-11-02 (D-028 R5). Do NOT
  edit them — WP-11-02 owns the rendering seam + safety gate this wave. If consent-state application needs a
  CDP hook you don't own, report to the lead (Tier-2) for routing to WP-11-02.
- Wave-11A peers: WP-11-01 (Audit/SiteTypes), WP-11-02 (Rendering/ClickDiscovery + CDP). Never edit their paths.

## Division of labour
You write code via file tools and commit per item (prefix `WP-11-03:`); the LEAD runs every build/test.
Confined session: if a spawned command is denied, send the lead what to run. The lead returns errors verbatim.
Start NO audits/fixture runs/app launches.

## Rules
Never edit architecture/, register/, buildplan/, decisions-log.md, expected-results.json, locked contracts.
No push/force/reset/rebase/amend; stage explicit paths. Tier-1 stops the item; Tier-2 report same day.

## Report
`audit-work/reports/phase-11/WP-11-03-REPORT.md` (commit it): per-item file:line, hashes, test inventory,
wait-rule re-verification evidence, consent-state design (single producer preserved), any CDP hand-off needs.
Ping the lead with hashes + inventory when code-complete. Begin by reading your block + the phase-10 consent
analyzer, then send the lead your plan.
