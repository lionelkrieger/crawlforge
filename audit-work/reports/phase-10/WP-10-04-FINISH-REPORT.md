# WP-10-04 Finish Report — phase-10 serial wiring

- **Workpiece:** WP-10-04 (finish) + serialized WP-10-A3 (D-027, owner-approved option A)
- **Builder:** cf-wp-10-04 · **Lead:** lead (runs all build/test/harness/live proof)
- **Brief:** `audit-work/coordination/prompt-03-wp-10-04-finish.md`
- **Date:** 2026-11-27
- **Pre-work HEAD:** `ba24cca` · **Division of labour:** builder code-completes via file tools and commits per item; lead runs every compile/test/typecheck/harness/live-audit proof and returns errors verbatim. Builder starts no audits (collision avoidance).

---

## 1. Commit ledger (builder)

| Hash | Item | Scope |
|---|---|---|
| `8665fd6` | A3 wire | `BeaconPatternWire` + `ConsentSettingsWire.beaconPatterns`; mapper serialize/deserialize; frontend mirror; parity + additive-policy facts |
| `38574be` | compile fix + D1 tests | 3 missing `using`s; `ConsentModeCrossLayerTests` |
| `0be6c01` | D2 | render-budget headroom + factory logger |
| `862907d` | D1 + D3 | `CapturedRequests` wiring + analyzer DI/engine call + custom-beacon extension; `canonical_target_url` fix |
| `6d73654` | compile fix | consent cross-layer test API (`RenderMode.Always`, `IReAuditExecutionPort`) |
| `475097c` | A2a | ConsoleLog persistence + browser identity (audit pre-flight + URL stamp) |
| `a8c9a7c` | A3 conformance fix | test payloads `seeds`→`startUrls` (test-only) |
| `04d870b` | A2b | `RenderedArtifactLoader` mount + browser-identity line in URL detail |
| `9264b1c` | S1 | adaptive `js-only-link` not_testable gate (D-024) + self-test |
| `30ae63e` | harness beacon | `CONSENT_BEACON_SETTINGS` through real consent write path |
| `07ed7e8` | CODEMAP | close gaps #28/#29/#33 + finish-pass table |
| *(this report)* | report | `WP-10-04-FINISH-REPORT.md` |

Lead commits referenced: `fd39115` (capabilities YAML + index), `ca27ac5` (harness), `d8dbf45` (A3 contract re-lock, check_buildplan PASS).

---

## 2. Per-item changes (file:line)

### D1 — consent wiring (`CapturedRequests` + analyzer invocation)
- `app/src/backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs`
  - `:113` field `private readonly IConsentModeAnalyzer _consentMode;` · `:221` ctor assignment.
  - `:2951` `BuildStoredContextAsync` reads the stored NetworkWaterfall artifact → `capturedRequests = BuildCapturedRequests(waterfallMemory.ToArray());` assigned to `PageAuditContext.CapturedRequests`.
  - `:2968` `BuildCapturedRequests(byte[] waterfallJson)` — deserializes `RenderedNetworkEntry[]`, maps to `ProxyCapturedRequest`.
  - `:3007` `TryDeriveCapturedAt(string? timingJson)` — derives capture time from CDP `requestTime`/`receiveHeadersEnd`.
  - `:2349` `AnalyzeOnePageAsync` invokes `var consent = await _consentMode.AnalyzeAsync(context, ct);` (failure-isolated), emits findings + `MarTechMetricContributions.FromConsent` metrics.
- `app/src/backend/CrawlForge.Host/Composition/EngineServicesModule.cs:524` — `services.AddSingleton<IConsentModeAnalyzer>(...)`.
- `app/src/backend/CrawlForge.Intelligence/MarTech/ConsentModeAnalyzer.cs`
  - `:73` analytics-hit predicate now `|| IsCustomBeaconNetworkHit(request.Url, options)`.
  - `:153` `IsCustomBeaconNetworkHit` — matches configured `options.CustomBeacons` with `Target == "network"` under `PatternTimeoutMs` regex. **D-026 approved minimal edit only**; vendor list / `TagInventoryDetector` / `MarTechAuditor` untouched; no generic `/collect` hardcoding.
- All analysis flows through `BuildStoredContextAsync`, so live AND offline (`ReAuditAsync(id, refresh:false)`) analysis see captured requests.

### D2 — render budget + logger (root cause below)
- `app/src/backend/CrawlForge.Crawler/Capture/CaptureModeCoordinator.cs`
  - `:47` `private const int RenderBudgetHeadroomSeconds = 10;`
  - `:180` `TimeoutSeconds: Math.Max(1, _settings.RenderWaitHardCapMs / 1000) + RenderBudgetHeadroomSeconds`.
- `app/src/backend/CrawlForge.Host/Composition/EngineServicesModule.cs:109-120` — factory now passes `logger: p.GetRequiredService<ILogger<CaptureModeCoordinatorFactory>>()` so render failures log "keeping raw capture".

### D3 — sitemap correlation column
- `app/src/backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:1840-1851` — `LoadCanonicalTargetsAsync` queries the real `link_edges.canonical_target_url` column (was the non-existent `target_canonical_url`); `:1718` call site unchanged.

### A2a — ConsoleLog persistence + browser identity
- `app/src/backend/CrawlForge.Crawler/Capture/CaptureModeCoordinator.cs`
  - `:370-376` `PersistRenderedArtifactsAsync` writes a `ContentArtifactKind.ConsoleLog` artifact when `ConsoleMessages.Count > 0` (JsonOptions = Web).
  - `:69` lazy `_resolvedBrowser`; `:422-438` `ResolveBrowserIdentity()` → `BrowserProvisioning.TryResolve()` once per audit.
  - `:383-402` `StampCaptureSourceAsync` stamps `RenderBrowserProduct/Version` for Rendered/Both captures.
- `app/src/backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:726,842` — `CrawlPhaseAsync` pre-flight stamps the audit row `RenderBrowserProduct = browser.Product` / `RenderBrowserVersion` from the resolved browser (concrete `HeadlessRenderingPool` only).

### A2b — artifact loader mount + browser identity UI
- `app/src/frontend/src/surfaces/explorers/urls/UrlDetailPanel.tsx`
  - `:137-140` `loadArtifacts = useMemo<RenderedArtifactLoader | undefined>` bound to `renderedClient.request('audits.getUrlArtifacts', { params: { id, urlId }, signal })`, returning `envelope.data` (null on error/absent → honest empty viewers).
  - `:459` browser-identity line `data-testid="url-detail-render-browser"` ("Rendered with {product} {version}") when `detail.renderBrowser` present.
  - `:464` `<RenderedTab ... loadArtifacts={loadArtifacts} />`.
- Binds the **existing** additive route `audits.getUrlArtifacts` (WP-10-A2/D-023); `UrlArtifactsResponse` is structurally assignable to `RenderedUrlArtifacts`. **No contract change** (contracts re-locked after A3).

### A3 — additive beacon write wire (D-027)
- `app/src/backend/CrawlForge.Api/Controllers/ProjectWireContracts.cs:61` `public sealed record BeaconPatternWire(string Name, string Pattern, string Target);` · `:73` `ConsentSettingsWire(..., IReadOnlyList<BeaconPatternWire>? BeaconPatterns = null)`.
- `app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs`
  - `:258` `ToConsent` passes `DeserializeBeaconPatterns(beaconPatternsJson)`.
  - `:266` `SerializeBeaconPatterns` (camelCase `{name,pattern,target}`, empty→`"[]"`); `:277` `DeserializeBeaconPatterns` (null→null, present→list, malformed→`[]`).
  - `:405` (ProjectDto overload) and `:464` (CrawlConfigurationDto overload) `ApplyExtensions`: `beaconPatternsJson = consent.BeaconPatterns is not null ? SerializeBeaconPatterns(...) : consent.BeaconDetectionEnabled ? stored ?? "[]" : null`.
- `app/src/frontend/src/contracts/api/projects.ts` — `BeaconPattern {name,pattern,target}` + `ConsentSettings.beaconPatterns?: readonly BeaconPattern[] | null`.
- **Additive only:** no schema migration (reuses existing `BeaconPatternsJson` column), no rename/renumber, no UI form. Absent member preserves stored content; bool semantics unchanged.

### S1 — adaptive js-only-link gate (D-024, harness-only)
- `app/tests/fixture-acceptance/harness/verdicts.py:703-710` — `evaluate_trap` gates `js-only-link` as `not_testable` in adaptive mode, citing D-024 (S1): adaptive renders a sample per URL-path-pattern group and switches only on material change (03/03 §5.6.1), so it cannot guarantee a rendered capture of `/pages/js-link.html`. JS mode proves criterion #50. **No product change.**

### Harness beacon config (D-024 S2 / D-027)
- `app/tests/fixture-acceptance/harness/audits.py` — `CONSENT_BEACON_SETTINGS` (`consentModeV2Enabled`, `beaconDetectionEnabled`, `beaconPatterns:[{name:"fixture-tag", pattern:r"/collect\?ev=page_view", target:"network"}]`); `create_configuration` gains an optional `consent` dict written through the real config wire.
- `app/tests/fixture-acceptance/run_fixture_acceptance.py` — UI-started js/dual/adaptive capture config sets consent via REST subset PUT (+ read-back evidence); REST bulk js config passes `consent=CONSENT_BEACON_SETTINGS`. **`expected-results.json` untouched.**

### CODEMAP
- `app/CODEMAP.md` — gaps #28/#29/#33 marked CLOSED; WP-10-04 finish-pass resolution table added.

---

## 3. D2 named root cause

The coordinator set `RenderRequest.TimeoutSeconds = RenderWaitHardCapMs / 1000` (20s), but `HeadlessRenderingPool` applies that budget to the **whole** render — cold browser launch included. `/live/odds.html` mutates its DOM every 300ms, never reaching the 500ms network/DOM quiet window (§5.6.2 CR-009), so the wait **always** runs to the 20s hard cap; total render time (launch + 20s wait) then exceeds the 20s budget → `Timeout` → the page silently falls back to **raw** capture. Without a logger in the composed factory, the failure was invisible.

**Fix:** `RenderBudgetHeadroomSeconds = 10` gives the whole-render budget headroom over the wait cap (`TimeoutSeconds = hardcap/1000 + 10`), and the factory now receives `ILogger<CaptureModeCoordinatorFactory>` so any render failure logs "keeping raw capture". The wait rule itself (500ms quiet / 20s cap) is unchanged.

---

## 4. Test inventory (new / changed)

### CrawlForge.Host.Tests
- `ConsentModeCrossLayerTests.VendorMarkedHit_BeforeConsent_RaisesConsentModeMissing_ThroughRealAnalysis`
- `ConsentModeCrossLayerTests.ConfiguredCustomBeaconHit_BeforeConsent_RaisesConsentModeMissing_ThroughRealAnalysis`
  - Both: real `NetworkWaterfallArtifactWriter` producer → `IReAuditExecutionPort.ReAuditAsync(source.Id, refresh:false)` → assert `analytics.consent-mode-missing` finding + `consent-compliance` metric == 0.
- `CaptureRenderFailureLoggingTests.ComposedFactory_LogsRenderFailure_KeepingRawCapture`
- `SitemapCorrelationWiringTests.FullAudit_CorrelatesSitemap_WithoutColumnWarning_AndLoadsCanonicalTargets` (D3, real migrated DB)

### CrawlForge.Crawler.Tests
- `CaptureModes/RenderBudgetHeadroomTests.RenderBudget_ExceedsWaitHardCap_ByHeadroom`
- `CaptureModes/RenderBudgetHeadroomTests.RenderExceedingEvenHeadroomBudget_IsStillIsolatedToRaw`
- `CaptureModes/ConsoleLogAndBrowserIdentityTests.RenderedCapture_PersistsConsoleLogArtifact_WithCapturedMessages`
- `CaptureModes/ConsoleLogAndBrowserIdentityTests.SilentPage_WritesNoConsoleLogArtifact`
- `CaptureModes/ConsoleLogAndBrowserIdentityTests.RenderedCapture_StampsBrowserIdentity_MatchingTheLocalResolver`

### CrawlForge.Contracts.Tests
- `FrontendMirrorParityTests.ConsentSettingsWireShapeCarriesTheAdditiveBeaconPatterns`
- `AdditivePolicyTests.BeaconPatternContentReusesTheExistingConfigurationColumn`

### CrawlForge.ContractConformance.Tests
- `ConsentBeaconWireConformanceTests.ConfigurationCreate_PersistsBeaconPatternContent_RoundTripsThroughRealRoute`
- `ConsentBeaconWireConformanceTests.ConfigurationUpdate_ReplacesContent_AndAbsentMemberPreservesStored`
- `ConsentBeaconWireConformanceTests.ProjectUpdate_PersistsBeaconPatternContent_RoundTripsThroughRealRoute`
- `inventory/payload-inventory.json` — 3 coverage refs added (configurations.create/update, projects.update).

### Frontend tests
- `tests/frontend/urls/urlDetailArtifacts.test.tsx` (3 cases): artifacts route called + viewers bound; browser identity shown; identity omitted for non-rendered URL.

### Harness self-tests
- `tests/test_verdict_logic.py::VerdictLogicTests::test_js_only_link_not_testable_in_adaptive`

---

## 5. Commands, exit codes, counts

### Builder-run (this session)
- Every `git add`/`git commit` above: **exit 0** (git writes succeed under the sandbox).
- Python self-test attempt (`python -B -m unittest ...`): **not run** — child-process stdout capture is blocked by the sandbox named-pipe boundary (`Access to the path '\\.\pipe\LOCAL\dotnet_...' is denied`). Harness self-tests are run by the lead.

### Lead-run proof (reported verbatim by lead)
- **Compile-check round 1:** 3 × CS0246 (missing usings) → fixed `38574be`.
- **Compile-check round 2:** CS0117 `RenderMode.Full` (enum is None/Auto/Always) + CS1061 `IAuditExecutionService.ReAuditAsync` (lives on `IReAuditExecutionPort`) → fixed `6d73654`.
- **ContractConformance round (pre-fix):** build GREEN; Contracts.Tests 71/71 GREEN; ContractConformance 115 passed / 8 skipped / **2 FAILED** — test payload bug (`seeds` vs required `startUrls`) → fixed `a8c9a7c` (test-only).
- **A3 verification (lead, post-fix):** solution build **0 warnings / 0 errors**; Contracts.Tests **71/71**; ContractConformance **117 passed / 8 skipped / 0 failed** (all 3 ConsentBeaconWire facts green); frontend typecheck + build **green**. Ledger: A3 completed, contracts **RE-LOCKED** (`d8dbf45`, check_buildplan PASS).

### Pending lead canonical proof pass (after this report)
Solution build 0/0; full solution tests (incl. new Host cross-layer + Scale suite); frontend typecheck/tests/build; Electron typecheck; governance analyzer; both checkers; harness self-tests; live UI-started js + dual fixture audits (consent finding via fixture beacon, `/live/odds.html` rendered-or-logged, no sitemap warning, late-meta DOM/screenshot/console/waterfall + browser identity, `nonGet==[]`).

---

## 6. Live evidence

- Lead's live **js** audit proved the audit-level browser identity pre-flight fires for a concrete `HeadlessRenderingPool` (real browser) — not provable by fake-pool unit tests.
- URL-level browser identity proven by `ConsoleLogAndBrowserIdentityTests` relative to `BrowserProvisioning.TryResolve()`.
- Live consent-banner finding (`analytics.consent-mode-missing`) via the fixture beacon is exercised by the lead's canonical live pass (harness beacon config `30ae63e` enables it through the real write path).

---

## 7. Deferrals

- **A2c — audit-comparison browser-version-change flag (§5.6.3): DEFERRED to phase 12 (D-023 follow-up).** A meaningful flag requires an additive member on the comparison wire + frontend mirror — a locked-contract amendment beyond WP-10-04's additive scope once A3 re-locked the contracts. `AuditComparisonResult` lives in `CrawlForge.Audit/Scoring/ComparisonModels.cs:66` (not Contracts), but its wire/frontend mirror is locked, and a backend-only flag would not be reachable through its bound UI path (CLAUDE.md definition of done). Audit-level browser identity is already persisted (A2a) and exposed on the audit detail/summary wire, so the future flag needs no new storage. Lead confirmed deferral is acceptable.

---

## 8. Spec questions / notes

- No new spec contradictions found. D-024 (S1/S2), D-026, D-027 applied as ruled; `decisions-log.md`, `architecture/`, register, buildplan, `SOURCE-OF-TRUTH-LOOP.md`, `expected-results.json` **not edited** by builder.
- D-026 boundary respected: only the approved minimal `ConsentModeAnalyzer.cs` custom-beacon edit; vendor marker list, `TagInventoryDetector`, `MarTechAuditor` untouched; no generic `/collect` hardcoding; both vendor-marked AND custom-beacon cross-layer tests retained.

---

## 9. Tree hygiene / pre-existing issues

- **`captured/*.json` (ContractConformance goldens, regenerated by lead's runs): left UNSTAGED.** Review: `trap-noindex-url-detail.json` / `trap-noindex-findings.json` / `trap-noindex-summary.json` carry **meaningful** new evidence from this work — `sitemap.non-indexable` (D3) and `analytics.requires-rendering` consent-timeline notices (D1; new `analyticstagging` category, notice count 744→874). `hub-*.json`, `main-audit-detail.json`, `offline-reaudit-detail.json`, `mcp-*.json` carry **only non-deterministic timing/batching drift** (timestamps, elapsedSeconds, throughput, throttle adjustmentCount, batch boundaries). Builder did not commit these regenerated artifacts (avoids partial/inconsistent golden commits of evidence the lead generated); flagging the meaningful trap-noindex goldens for the lead to commit at the gate with full consistency. Conformance shapes are consistent (suite passed).
- **`app/tools/network-audit/evidence/*` + `architecture/TRACEABILITY.md`: left UNSTAGED** (boundary-harness/checker output; restored at the gate). `architecture/` not committed.
- **`audit-work/reports/phase-10/d3-build.log` (untracked):** build log — kept on disk, not committed (report convention).
- **`audit-work/coordination/` (untracked):** handover/prompts — left for lead housekeeping.
- **Pre-existing issues (not introduced here):** `WafDetectionReportingE2ETests` baseline; `queryBuilder.test.tsx` flake; `scroll.benchmark` `CF_BENCH_HOST_DLL`. Recorded for the lead; unchanged by this work.
- Safety: only "Fixture harness …" projects touched; "Airpower" never modified; no audits started by builder.