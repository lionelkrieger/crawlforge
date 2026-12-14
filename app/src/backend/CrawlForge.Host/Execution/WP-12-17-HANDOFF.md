# WP-12-17 Handoff — Slice V1 Wiring

Workpiece: WP-12-17 — Slice V1 Wiring: Performance/Accessibility/Security/Robots
Registration, Crawl-Input Surface Mounting (wave-12-V1W).
Date: 2026-12-13. Status: **completed** — `done_when` proven by the fixture
harness at the V1W gate (see §2); the follow-up wiring notes in §3 are for the
later slices / the WP-12-03 reopen, not blockers for this slice gate.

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
- **Slice smoke (V1W gate, real app + fixture + CDP UI walker, built frontend):**
  - `--mode http --traps robots-blocked,orphan --surfaces UI-04,UI-12,UI-13,UI-16`:
    UI walker `{'reachable_and_functional': 4}`, acceptance
    `{'pass': 2, 'fail': 0}`, `nonGet == []`, EXIT 0.
  - `--traps robots-duplicate-group`: pass 1 / fail 0, `nonGet == []`, EXIT 0.
  - `--traps robots-503-control --robots-503`: pass 1 / fail 0, `nonGet == []`,
    EXIT 0 (robots reset to 200 at exit). This control proves the Critical
    unreachable finding, the last-good/run-without state, the sitemap fallback
    and the safety assertion end to end.
  - The `--tls` mixed-content run was NOT executed: the repo has no TLS
    cert/key material for the fixture and only a certificate (no private key)
    can be exported in this environment.

## 3. Follow-up wiring notes (for later slices / the WP-12-03 reopen)

1. **`RunWithoutRobotsRules` snapshot marker.** The wire projection exists
   (`AuditWireMapper`), but the engine does not yet write
   `AuditSnapshotDocument.RunWithoutRobotsRules` when the decision runs without
   robots rules.
2. **Robots artifact persistence.** `RobotsArtifactWriter.PersistAsync` needs the
   raw robots body, which `RobotsFetchOutcome` does not carry; `RobotsCache`
   (WP-12-19-owned, outside WP-12-17 paths) would have to expose/persist it.
3. **Cookie adapter.** `AuditCookieJar.SecurityObservations` →
   `SecurityRuleAnalyzer.AnalyzeCookiesAsync`. The jar lives in the crawl phase;
   observations must be carried into the analyze phase (per-run state).
4. **Accessibility rendered-style supply + rule-set configuration path**
   (`AccessibilityAnalyzerOptions.FromRuleSetConfig` from the UI-04 tab). The
   analyzer degrades honestly without them (requires-rendering notices).
5. **Delete `SecurityFindingPersistence` + its tests** (lead ruling). It lives in
   `Audit\Security`, outside WP-12-17's owned paths; currently accepted in the
   wiring baseline with that reason.
6. **TLS fixture run** once cert/key material is available.
7. **Browser-UA diagnostic probe** (WP-12-19 handoff §6).

## 4. Owned-path note

`surfaces\explorers\urls\UrlDetailPanel.tsx` and the two `shell\` call sites are
not listed verbatim in WP-12-17's `owned_paths`, but the WP-12-A2 §3.4 handoff
explicitly assigns the UI-13 mount to WP-12-17, and `frontend_shell` is a
WP-12-17-owned shared seam for wave-12-V1W. The orchestrator should confirm the
ledger paths.

## 5. D-050 corrective (R2-1/R2-2, lead-built, owner-authorized 2026-12-13)

hy4's second review returned CHANGES-REQUESTED (R2-1/R2-2 major). The owner
authorized a narrow lead-built corrective (D-050). WP-12-17 was reopened to
`in_progress`; it re-closes only when the corrective gate AND hy4's re-review
pass.

### R2-1 — list-bounded start wire consumed end to end (CAP-A-X05)

- **Engine read** (`AuditExecutionEngine.cs`): new private
  `ReadListBoundedMarkerAsync(auditId, ct)` reads
  `AuditSnapshotDocument.ListBounded` from the audit's
  `configuration_snapshot_json` (absent/malformed/false → list-only baseline).
  The list-mode block now selects `Mode: listBounded ? ListBounded : ListOnly`
  and passes `allowDiscovery: listBounded` to both `IngestAsync` and
  `ResolvePolicyAsync` (previously hardcoded `ListOnly` / `allowDiscovery:false`).
- **Race-free persist**: `IListAuditStartPort.StartListAuditAsync` gains an
  additive optional `bool listBounded = false`; `StartCoreAsync` writes the
  marker into the START-TIME snapshot before `Task.Run(RunAuditAsync)` so the
  engine never observes a missing marker. `AuditsController` passes
  `request.ListBounded == true`. The post-start snapshot rewrite stays
  (idempotent). Test double `FakeAuditExecutionService` updated to match.
- **Frontend live-form lift**: `ConfigurationsList.tsx` gains an optional
  `onStartAudit(configurationId, listMode)` prop and a "Save & start audit"
  editor affordance that saves then starts with the LIVE `ListModeFormValue`
  (list-mode start errors block the start). `shell/ProjectViews.tsx`
  `ConfigurationsView` supplies the callback, building the start wire via
  `buildAuditStartRequest(configurationId, listMode)` and opening the audit.
  The hub/overview quick-start call sites keep `DEFAULT_LIST_MODE` (baseline).
- **Corrective tests** (`Host.Tests/Wp1217CorrectiveTests.cs`): the marker read
  resolves true/false/absent/malformed; the start port persists the marker into
  the start-time snapshot and a list-bounded audit crawls only on-list seeds
  while recording off-list link edges (discovery enabled). Both pass.

### R2-2 — skip-host blocks ALL host fetches, including the sitemap phase

- New `Host/Execution/SkipHostSitemapFetchGuard.cs` (delegating `IHttpFetcher`):
  refuses every fetch to a host the strict skip-host policy blocked
  (`RobotsUnreachableDecision.MayCrawl == false`), throwing
  `FetchFailureKind.RobotsBlocked` (a diagnostic, never an outbound request).
- The sitemap block collects `blockedHosts` alongside `robotsByHost` and wraps
  the sitemap ingestor's fetcher with the guard when any host is blocked. This
  closes the default `/sitemap.xml` + `/sitemap_index.xml` probes, configured
  seeds and sitemap-document expansion against a blocked host until robots.txt
  recovers. The crawl loop already stopped page fetches; the robots-cache
  recovery probe is unaffected (separate fetcher).

### Ledger / ownership

- `owned_paths` gains `shell/ProjectViews.tsx` and
  `surfaces/project/ConfigurationsList.tsx` (D-050/R2-1 corrective grant,
  recorded in the phase YAML). R2-3 (UrlDetailPanel seam) was corrected earlier.
- R2-4..R2-7 remain tracked follow-ups (§3 + the final report §8), non-blocking.

### Corrective gate

`tests/fixture-acceptance/run_wp1217_corrective_gate.py` (real app + fixture):
skip-host control (robots 503 → fetched == 0, sitemap phase blocked, Critical
robots-unreachable finding, `nonGet == []`), a list-bounded run (only on-list
seeds crawled, off-list link edges recorded, `nonGet == []`) and a list-only
contrast. Result recorded in the final report §8a and `results/wp1217-*/`.
