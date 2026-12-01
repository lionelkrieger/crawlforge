# Prompt 10 — WP-11-05: Phase-11 Serial Wiring & Flow-3 Gate (wave 11C, runs alone)

**To:** builder `cf-wp-11-a1` (REUSED — you built A1/A2 + WP-11-03) · **From:** lead · **Date:** 2026-12-01
**Workpiece block (authoritative):** `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml` → WP-11-05
**Authority:** D-028 (R6 engine call site, R12 11-trap gate), D-030/D-031/D-032/D-033 · AGENT-INSTRUCTIONS §4/§5/§12.4

You are reused because you know the locked carriers + consent dispatch. This is the INTEGRATION workpiece:
make the wave-11A/11B producers reachable end-to-end. The components are built and proven; you WIRE them.

## Read first (the hand-offs are your spec)
1. `buildplan/AGENT-INSTRUCTIONS.md` (§4, §5, §10.2, §12.4) + your WP-11-05 block.
2. `audit-work/decisions-log.md` D-028/D-030/D-031/D-032/D-033.
3. **WP-11-01-REPORT.md §4** (registration: DI singleton + AuditRuleHost adapter + the 4 exact AuditRuleCatalog
   Seed lines + NavigationInventory merge) **and §5** (D-031 D1/D2/D3).
4. **WP-11-02-REPORT.md** (click-discovery dispatch: ClickDiscoveryScope.Begin around the existing capture call
   at AuditExecutionEngine.cs:~1486; config parse ~792; result.DiscoveredRoutes → frontier DiscoverySource.Click;
   per-audit dedup lifetime; inventory already persisted by the engine).
5. **WP-11-03-REPORT.md** (consent dispatch: ConsentStatePlan.Assignments → ApplyConsentStateAsync → stored
   waterfall → ToCapturedRequests → single ConsentModeAnalyzer → ConsentStateComparison rows).
6. **app/src/frontend/src/surfaces/sitetypes/WP-11-04-HANDOFF.md** (UI-12/16 mounting; testid catalog).
7. `app/CODEMAP.md` (composition root, execution path, mounting) + spec 07/03 §2 (fixture) + 03/03 §5.6.4.

## Scope (wire, don't rebuild)
A. Register SiteTypeRuleAnalyzer (DI + adapter + catalog Seed, WP-11-01 §4). Merge postback + click
   NavigationInventory rows per-URL into the NavigationInventory artifact (read route already exists, A1).
B. Click-discovery dispatch at the engine call site (WP-11-02 hand-off). No Crawler/Capture edit.
C. Consent multi-state dispatch (WP-11-03 hand-off); single ConsentModeAnalyzer producer preserved; content
   analysis uses the none-state render.
D. D-031 hash-route capture: additive CanonicalizationOptions.PreserveHashRouteFragments (keep #/ #! only) +
   engine reads behavior.hashRouteMode + distinct frontier fragment keys (fetch/render still resolves the base
   document). Fed by HashRouteDetector.DetectRoutes. If the frontier needs an edit beyond canonicalization,
   report (Tier-2) for routing.
E. D-031 client-redirect: engine consumes PageCapture.FinalUrl → target URL row + redirect-chain hop w/ timing.
F. D-031 through-real-REST SiteTypeFindingConformanceTests + HashRouteCaptureConformanceTests.
G. Mount NavigationInventoryPanel (UI-12) + SiteTypeFindingsPanel (UI-16) in App/store/shell, standalone, NO
   ExplorerId change (WP-11-04 hand-off).

## Do NOT
- Replace/re-edit the wait rule: the D-030 DOM-streaming exemption ALREADY landed (WP-11-02). RenderWaitRule.cs
  and CdpPageSession.cs are NOT yours.
- Edit locked contracts, the wave-11A/11B producers, architecture/, register/, buildplan/, expected-results.json.
- Run audits/fixture/app launches — the LEAD runs the phase-gate UI-started js audit (authoritative 11-trap list
  per D-028 R12, NOT the block's stale 9-trap verification_commands). You wire; I prove.

## Division of labour
You code+commit per item (prefix `WP-11-05:`); the LEAD runs every build/test/typecheck and the fixture gate.
Confined session: if a spawned command is denied, send the lead what to run. Errors returned verbatim.

## Report
`audit-work/reports/phase-11/WP-11-05-REPORT.md` (commit it): per-item file:line, hashes, test inventory,
registration/dispatch/mounting evidence, discoveries. Ping hashes + inventory when code-complete; I then run the
full solution build + conformance + the phase-11 fixture gate (criteria #53/#54, nonGet==[]). Begin by reading the
four hand-offs + CODEMAP, then send me your wiring plan. Go.
