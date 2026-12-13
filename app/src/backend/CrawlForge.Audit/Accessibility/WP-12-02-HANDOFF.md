# WP-12-02 — Accessibility & Specialist Surfaces handoff (lead takeover close)

| Field | Value |
|---|---|
| Workpiece | WP-12-02 — Accessibility Engine Completion & Accessibility/Performance/Mobile Specialist Surfaces |
| Builder lineage | cf-wp-12-02 #1 (dd1d2958) died productive ~12:44Z (backend + 3 test files, no frontend, 3 `ApiEnumConverter` compile errors); #2 (f0b829da) fixed the enum errors (`Contracts.EnumWireNames` house pattern) and landed both frontend surfaces + frontend tests, then died with no closing report; **lead takeover** completed review, verification and close — no implementation changes were needed |
| Model / tier | `longcat / LongCat-2.5-Preview` — standard tier (D-045); close by orchestrator |
| Status | completed — implementation + tests + governance green; committed with this handoff |
| Owned paths | `Audit\Accessibility\`, `tests\CrawlForge.Audit.Tests\Accessibility\`, `surfaces\specialist\accessibility\`, `surfaces\specialist\performance\`, `tests\frontend\accessibility\`, `tests\frontend\performance\` (Performance folder grant per the 19-Geo precedent, plan correction 2026-12-13) |

---

## 1. Scope delivered

**Engine (FS-CRAWL-001 §7.10).** Bundled rule set `AccessibilityRuleSet.Version = 1.1.0`,
23 rules in 9 families (images, aria, forms, structure, links, language, contrast,
names, mobile). New in this workpiece: `AccessibleNameRule`, `MobileFriendlinessRule`
(viewport / responsive / tap-target / font / content-fit), rendered-computed-style
`ColorContrastRule` (CAP-D1-103), `RenderedStyleSample` / `RenderedStyleSnapshot`
consumption shape. Machine-detectable vs human-assessment distinction
(`MachineDetectable` + `HumanAssessment` on every descriptor; heuristic rules:
landmark-unique, generic link text, mobile-responsive). Render-dependent rules emit
a Notice when rendering is off. Per-rule enablement + severity mapping through
`AccessibilityAnalyzerOptions` (incl. `FromRuleSetConfig(json)`).

**Rule-set configuration & versioning (CAP-D1-X01).**
`AccessibilityRuleSetConfig` DTO + `AccessibilityRuleSetConfigSerializer`
(`Baseline` / `Serialize` / `Deserialize` / `ToOptions`): camelCase JSON document,
forward-compatible merge (unknown keys ignored, missing rules fall back to baseline),
local-only — never fetched.

**UI-16 Accessibility surface.** `AccessibilitySurface` — violations with locator
(CSS + XPath tooltip) and remediation, by-rule aggregate chips, severity counts,
machine/human/render-dependent counts, §8.1 score impact, rule-set version badge,
row activation → `onOpenUrl` drill-down, accepted virtualized grid (≤50 DOM rows),
honest empty/offline/error states.

**UI-16 Performance surface.** `PerformanceSurface` — per-URL lab vitals
(LCP/INP/CLS/TTFB + FCP/TBT) with public CWV bands, budget-exceedance rows from
persisted findings, coverage/composition rollup. Consumes **WP-12-01's** persisted
findings and `metric_summaries` through LOCKED routes only: `audits.chartSeries`
(per metric key), `audits.listFindings?category=performance`, `audits.listUrls`.

## 2. Wiring needs for WP-12-17 (slice V1)

1. **Rule-host registration** — add `AccessibilityAnalyzer` to the injected
   `IAuditRuleAnalyzer` family (composition root → `AuditRuleHost`). The conformance
   suite reproduces the exact `AnalyzerRuleAdapter` delegate shape
   (`AccessibilityFindingConformanceTests.DelegateRuleAdapter`).
2. **Rendered-style supply** — contrast / tap-target / content-fit need
   `context.RenderedDocument` plus the `RenderedStyles` snapshot
   (`RenderedStyleSnapshot`, source `"rendered-computed-style"`). Without it the
   analyzer already degrades correctly (requires-rendering notices), so wiring is
   additive, never a blocker.
3. **Rule-set configuration path** — UI-04 configuration tab / audit configuration
   snapshot carries the `AccessibilityRuleSetConfig` JSON document; the engine side
   is `AccessibilityAnalyzerOptions.FromRuleSetConfig(json)` → analyzer options.
   Toggle behaviour is proven at engine level
   (`RuleSetToggles_ChangeResultsOnReRun`: disable removes the row, severity remap
   reaches the persisted wire).
4. **Specialist mounting seam** — the specialist root `index.ts` stays WP-12-17's.
   Both barrels export their surface component + pure logic; props are
   `{ api, auditId, onOpenUrl?, height? }`. Mount both into UI-16.
5. **Reopens proven at the gate** — WP-03-06 (missing-alt surface existence) and
   WP-06-03 (specialist surfaces unmounted).

## 3. Slice-gate proof steps (done_when — proven at wave-12-V1W, not by the builder)

1. UI-16 Accessibility lists the missing-alt violation on `/pages/images.html`
   with locator and remediation; the empty-alt decorative image produces no row
   (engine-proven in `MissingAltViolation_ReachesTheRealConsumer_WithLocatorAndRemediation`).
2. Performance surface shows fixture CWV (WP-12-01 `--lab` fixture run feeds
   `metric_summaries` + performance findings).
3. Rule-set toggles change results on re-run (engine-proven; UI toggle path rides
   wiring item 3 above).

## 4. Verification evidence (lead spot re-runs, SDK 10.0.404 from `E:\Crawlforge\app`)

| # | Command | Result |
|---|---|---|
| 1 | `dotnet test tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~Accessibility` | **98 passed / 0 failed** |
| 2 | `dotnet test tests\CrawlForge.Audit.Tests` (full regression) | **1038 passed / 0 failed** |
| 3 | `dotnet run --project tools\governance-analyzer -- --root E:\Crawlforge\app\src --fail-on-violation` | **817 files, 0 violations, PASS** |
| 4 | frontend `npm run typecheck` + `npm run build` | both pass |
| 5 | `npx vitest run tests/frontend/accessibility tests/frontend/performance` | **35 passed / 0 failed (4 files)** |
| 6 | `dotnet build CrawlForge.sln -c Debug` (from `app/`, pinned SDK) | 0 warnings / 0 errors |

Conformance is real-producer → real-consumer: real `AccessibilityAnalyzer` → real
`AuditRuleHost` → real `FindingEmitter` → locked generic repositories → real migrated
SQLite → the same read surface the REST explorer uses. Frontend wire conformance
consumes the ACTUAL engine `AccessibilityEvidence` documents projected the way
`AuditWireMapper.ProjectEvidence` projects them. No weakened assertions.

## 5. Observations (Tier 2 — outside owned paths, for the orchestrator)

1. **Grid benchmark harness stale host pin.** `tests/frontend/grid/bench/harness.ts`
   `resolveHostDll()` pins `Host\bin\cf-wp-00-03\Debug\net10.0\CrawlForge.Host.dll`
   (built **Nov 14**, before the WP-10-05 five-class WAF change). That binary crashes
   at startup on the current bundled asset (`Unknown challenge class
   'managed-challenge'`). With `CF_BENCH_HOST_DLL` pointed at a freshly built Host the
   benchmark passes **7/7**, including the criterion-#40 canonical 60fps hard gate.
   Current source is correct (`EnumWireNames.TryParse` resolves the hyphenated tokens).
   Recommend refreshing the harness pin (or rebuilding the agent-scoped binary) at the
   V1W gate; no product change needed.
2. **queryBuilder depth-cap test load flake.** `disables deeper grouping once the
   depth cap is reached` timed out (5s) under full-suite parallel load but passes
   **8/8** in isolation. Untouched by this workpiece.

## 6. Changed / added files

**Modified** (`Audit\Accessibility`): `AccessibilityAnalyzer.cs` (new rule passes,
per-rule materialization filter), `AccessibilityAnalyzerOptions.cs`
(`FromRuleSetConfig`, per-rule overrides), `AccessibilityRuleContext.cs`,
`AccessibilityRuleKeys.cs` (names + mobile keys), `AccessibilityRuleSet.cs` (v1.1.0,
23 descriptors), `AccessibilitySummary.cs`, `Rules/ColorContrastRule.cs` (rendered
computed styles). **Modified** (tests): `AccessibilityAnalyzerTests.cs`.
**Added** (`Audit\Accessibility`): `AccessibilityRuleSetConfig.cs`,
`RenderedStyleSample.cs`, `Rules/AccessibleNameRule.cs`,
`Rules/MobileFriendlinessRule.cs`.
**Added** (backend tests): `AccessibilityFindingConformanceTests.cs` (named contract
suite), `AccessibilityRuleCompletionTests.cs`, `AccessibilityRuleSetConfigTests.cs`
(named contract suite).
**Added** (frontend): `surfaces/specialist/accessibility/` (5 files),
`surfaces/specialist/performance/` (5 files).
**Added** (frontend tests): `tests/frontend/accessibility/` (3 files),
`tests/frontend/performance/` (3 files).