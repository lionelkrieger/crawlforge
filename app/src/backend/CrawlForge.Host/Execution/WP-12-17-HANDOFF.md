# WP-12-17 Handoff — Slice V1 Wiring (checkpoint)

Workpiece: WP-12-17 — Slice V1 Wiring: Performance/Accessibility/Security/Robots
Registration, Crawl-Input Surface Mounting (wave-12-V1W).
Date: 2026-12-13. Status: **checkpoint — wiring landed and verified by build +
regression suites; the slice-gate fixture walks are NOT run.**

This is a Savant-sunset checkpoint per D-045: it records exactly what is done and
what remains so LongCat can finish the wave without re-deriving context.

## 1. What landed

### Backend registration (`Host\Composition\EngineServicesModule.cs`, `Audit\Pipeline\RuleDefinition.cs`)

- `SecurityRuleAnalyzer` joins the per-URL rule host through `AnalyzerRuleAdapter`.
- `PerformanceRuleAnalyzer` joins the rule host directly (`IAuditRuleAnalyzer`).
- `SecuritySiteAnalyzer` is a resolvable singleton over `IReadRepository<UrlRecordDto>`.
- `PerformanceAnalysisPipeline` + `LabRenderingProbe` (`ILabVitalsProbe`) +
  `LabVitalsSampleCache` are registered; the cache is shared with the host adapter.
- `AuditRuleCatalog` now seeds: the 8 `security.*` keys (priorities per the
  WP-12-03 handoff §4.2; the two D-046-dormant keys included), all 13
  `performance.*` producer keys, and `indexability.robots-unreachable`
  (lead finding F5: Error, priority 95).

### Engine (`Host\Execution\AuditExecutionEngine.cs`)

- **Robots (§4.4.1):** the crawl loop now uses `RobotsCache.GetOutcomeAsync` +
  `RobotsPolicyReader` + `RobotsUnreachableDecision`; skip-host stops fetching
  the host; crawl-and-flag evaluates last-good rules. The last-good store
  (`ContentStoreRobotsLastGoodStore`) is injected into the `RobotsCache`. A
  Critical `indexability.robots-unreachable` finding is emitted once per
  authority against the materialized `/robots.txt` url_record.
- **Sitemap fallback (§5.5):** `SitemapIngestionRequest` now carries
  `ConfiguredSitemapSeeds` (UI-04 `sitemapSeeds` member) and `RobotsByHost`
  (resolved per authority, last-good included).
- **Security site pass:** `SecuritySiteAnalyzer.AnalyzeSiteAsync(auditId)` runs
  once per audit in `RunSitePassesAsync` and emits through `FindingEmitter`.
- **Performance metrics (CAP-C-082):** `IPerformanceAnalysisPipeline` runs per
  analyzed page and its `metric_summaries` contributions are persisted (same
  singleton/cache as the rule host, so no double lab measurement).
- **TLS (§5.4, WP-12-A2):** the crawl transport is
  `CrawlTargetTransportFactory.CreateWithTlsCapture` with a per-audit
  `TlsOutcomeRecorder`; `HttpFetcher` gets the recorder. `TlsOutcomeJson` is
  persisted on the success row and on `FetchFailureKind.Tls` failure rows.

### Frontend

- `surfaces\specialist\index.ts` created (barrel); Accessibility and
  Performance surfaces mounted as UI-16 panes in `shell\AuditViews.tsx`.
- UI-13 `UrlDetailPanel` renders the additive `tlsOutcome` section.
- `audits.start` call sites (`shell\ProjectViews.tsx`, `shell\HubDashboard.tsx`)
  route through `buildAuditStartRequest` (WP-12-20 §2.1).

## 2. Verification run

- `dotnet build CrawlForge.sln -c Debug` (SDK 10.0.404): 0 warnings / 0 errors.
- `CrawlForge.Crawler.Tests`: 1232 passed / 0 failed.
- `CrawlForge.Audit.Tests`: 1038 passed / 0 failed.
- `CrawlForge.Host.Tests`: 46 passed / 0 failed.
- Frontend `npm run typecheck` and `npm run build`: pass.
- Frontend vitest (urls, shell, project, report, accessibility, performance):
  349 passed / 0 failed (29 files).
- Governance analyzer `--fail-on-violation`: PASS (819 files, 0 violations).
- `check_buildplan.py` / `check_traceability.py`: PASS.
- D-039 WiringGate (inventory regenerated + `Category=WiringGate`): 4/4 pass.
  Baseline handled per D-039: the six now-wired `CrawlForge.Audit.Performance.*`
  entries were DELETED; three remaining gaps were accepted with documented
  reasons (`SecurityFindingPersistence` pending deletion, `WafSpecialistSurface`
  mounts at wave-12-V2W, `RobotsArtifactWriter` blocked on the robots body).
- `CrawlForge.Tests.Governance` (full): 56 passed / 0 failed.

## 3. What remains (for LongCat)

1. **Slice-gate fixture walks (the `done_when` proof).** Not run here:
   `run_fixture_acceptance.py --surfaces UI-04,UI-12,UI-13,UI-16`,
   `--mode http --traps robots-blocked,orphan`, the dedicated `--robots-503`
   run, and the `--tls` mixed-content run (needs cert/key material). These need
   the running app + UI walker environment.
2. **`RunWithoutRobotsRules` snapshot marker.** The wire projection exists
   (`AuditWireMapper`), but the engine does not yet write
   `AuditSnapshotDocument.RunWithoutRobotsRules` when the decision runs without
   robots rules.
3. **Robots artifact persistence.** `RobotsArtifactWriter.PersistAsync` needs the
   raw robots body, which `RobotsFetchOutcome` does not carry; `RobotsCache`
   (WP-12-19-owned, outside WP-12-17 paths) would have to expose/persist it.
4. **Cookie adapter.** `AuditCookieJar.SecurityObservations` →
   `SecurityRuleAnalyzer.AnalyzeCookiesAsync`. The jar lives in the crawl phase;
   observations must be carried into the analyze phase (per-run state).
5. **Accessibility rendered-style supply + rule-set configuration path**
   (`AccessibilityAnalyzerOptions.FromRuleSetConfig` from the UI-04 tab). The
   analyzer degrades honestly without them (requires-rendering notices).
6. **Delete `SecurityFindingPersistence` + its tests** (lead ruling). It lives in
   `Audit\Security`, outside WP-12-17's owned paths; currently accepted in the
   wiring baseline with that reason.
7. **Browser-UA diagnostic probe** (WP-12-19 handoff §6) and the `__probe*.txt`
   cleanup in `tests\CrawlForge.Crawler.Tests\Politeness\`.

## 4. Owned-path note

`surfaces\explorers\urls\UrlDetailPanel.tsx` and the two `shell\` call sites are
not listed verbatim in WP-12-17's `owned_paths`, but the WP-12-A2 §3.4 handoff
explicitly assigns the UI-13 mount to WP-12-17, and `frontend_shell` is a
WP-12-17-owned shared seam for wave-12-V1W. The orchestrator should confirm the
ledger paths.
