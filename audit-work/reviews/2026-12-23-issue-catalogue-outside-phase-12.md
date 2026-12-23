# CrawlForge issue catalogue: outside phase 12

| Field | Value |
|---|---|
| Date | 2026-12-23, 23:10 SAST |
| Code checked | Commit `82cee52` (later commits to `b44cdf5` changed coordination notes and reviews only) |
| Main sources | The 23 December audits of phases 8, 10 and 11 |
| Also read | Phase 11 gate and workpiece reports, phase 10 gate and report, decisions log, phase 12, 15 and 16 plans, saved test runs |
| Not covered | Phase 9 has no audit yet. Phases 13 to 16 appear only where these sources point to them. |
| Standing | An index for planning. It closes nothing, grants nothing and changes no plan or specification. |

Phase 12 issues stay in `2026-12-23-issue-catalogue.md`. An issue appears in full in one file only; the other file points to it.

**Severity.** S1: can lose data or give wrong results. S2: a promised feature cannot be used. S3: works in part, or misleads. S4: tests, records and tidying.

**Status.** Confirmed: read in the code, plan or saved evidence for this file. Reported: stated in a report and not re-read. Nothing here was tested by running the app.

## The overall picture

Phases 8, 10 and 11 are in good shape. The audits found their main features connected, and their focused tests pass. Most of what remains is old proof, or small items carried forward without an owner.

**Two items matter more than the audits suggest.** The phase 10 audit calls the proxy unused code, but the user-facing effect is a proxy setting that crawls ignore (P10-09). The phase 11 audit describes the failing firewall test as an outdated expectation. The code shows a real gap behind it: when a site answers with a block page and a success code, the crawl stops early and nothing tells the user that pages were skipped (P10-01).

## Outstanding issues

| ID | Sev | Issue | Evidence | Status | Home |
|---|---|---|---|---|---|
| P08-01 | S4 | The phase gate script runs only in PowerShell 7. The older PowerShell 5.1 that comes with Windows cannot read it. State the requirement at the top of the script, or save it in a form both can read. | `app/tools/gates/run-phase-gates.ps1` | Reported; the script has special characters and no encoding mark, which fits the cause given | None |
| P08-02 | S4 | One contract test file is not in the project the plan names. `WireShapeContractTests` is in `Host.Tests`, not `Contracts.Tests`. | `app/tests/CrawlForge.Host.Tests/Contracts/` | Confirmed | Record note only |
| P10-01 | S1 | **A crawl cut short by a firewall is shown as completed, with no message that pages were skipped.** This happens when the site answers with a block or captcha page but a success code (200). The crawler then stops visiting that site, drops the remaining addresses without a record, and writes the stop only to the technical log. A plain 403 or 429 does not stop the crawl; those pages are recorded as errors. The user does get a warning on the page that was blocked. The site-wide alert needs 20 pages, so an early block can prevent it from appearing. | `AuditExecutionEngine.cs:1296-1299, 1608-1615, 3109`; success-code rule `WafChallengeEvaluator.cs:209-211`; `WafBlockRateDiagnostic.cs:56-83`; spec 03/02 §2.4.5; D-021 | Confirmed in code; not run | None. **Decision 1** |
| P10-02 | S4 | The full-app firewall test has failed since phase 10. It expects 19 blocked pages, but the crawler now stops after the first hard block. It was sent to WP-10-05, which is marked completed, so nobody owns it. Settle P10-01 before changing the test. | `WafDetectionE2ETests.cs:191-230`; phase 10 gate §5; phase 11 gate §5 | Cause confirmed; failure last recorded 2 December | None. With P10-01 |
| P10-03 | S3 | **Audit comparison does not warn when the browser version changed**, although the specification requires it. The version is already saved with each audit. Phase 10 passed this to phase 12, but the phase 12 plan does not mention it. | Spec 03/03 §5.6.3; phase 10 gate §6; no reference in `surfaces/comparison` | Confirmed | None. **Decision 2** |
| P10-04 | S3 | The pinned Chrome version is not included, so rendered crawls use whatever Chrome or Edge is installed. Results can change when that browser updates, and the phase 10 results were produced this way. | `app/assets/browser/README.md`; `browser-pin.json`, all checksums empty; no browser files present | Confirmed | WP-16-01, unscheduled; O-006 covers the licence |
| P10-05 | S4 | Two firewall challenge names differ from the specification: `interstitial` and `botblock` instead of `js-interstitial` and `bot-block`. The names are locked, so correct the specification or approve a contract change. | Spec 03/02 §2.2; `vocabulary.ts:107-108` | Confirmed | None |
| P10-06 | S4 | Two separate parts create connections to crawled sites. The phase 10 report asked for one. | `BoundaryHttpClients.cs:10`; `CrawlTargetTransportFactory.cs` | Confirmed; cleanup only | None |
| P10-07 | S4 | D-026, on how custom analytics patterns are recognised, was recorded as waiting for Lionel's confirmation. D-058 may cover it but does not name it. | Phase 10 gate §8; decisions log | Record confirmed | One-line confirmation |
| P10-08 | S3 | **The firewall details needed to get a crawler allowed are saved but not shown in the firewall report.** For a recognised block, CrawlForge saves the status code and every response header, including any reference number such as Cloudflare's Ray ID. The report's data feed looks for them under a different name, so it returns none. For a 403 or 429, the same details are saved with a "suspected" notice, but only when a known firewall sign is present. Otherwise little beyond the status code is certain to remain, and the error page itself is not kept. | Saved as `observedHeaders`: `WafChallengeEvaluator.cs:305`; read as `headers`: `AuditExplorerController.cs:887`, `AuditWireMapper.cs:204`; page storage rule `AuditExecutionEngine.cs:1642` | Confirmed in code; not run | None. With P10-01 |
| P10-09 | S2 | **The proxy setting does nothing.** A proxy can be saved, and Settings then says "Enabled", but crawls never read it. They connect directly, or through a proxy set in Windows if there is one. Anyone relying on it would crawl from their own IP address without knowing. The Settings screen also has no controls to enter one. The related traffic-capture feature is built but never started, so oversized images cannot be measured in plain HTTP crawls. C-31 in the phase 12 catalogue must be fixed before a proxy is connected. Hiding the setting conflicts with acceptance criterion 22, which requires crawls to use the configured proxy, and with the proxy item in WP-12-10's deliverables. | `SettingsController.cs:240-242, 419-436`, no crawl reader; `SettingsSurface.tsx:292-297`; `AuditExecutionEngine.cs:982-1025`; `HttpFetcher.cs:129`; spec 03/03 §5.9; CR-006 | Confirmed in code; not run | WP-12-24 (D-077), after retention; blocked pending approval and application of CR-037. No routing implementation. **Decision 5** |
| P10-10 | S4 | Criterion 52, adaptive rendering, was closed without its two planned tests, which could not run in that mode. Other findings were used instead. The gate record does not show the second half of the criterion, that manual overrides are respected. | Phase 10 gate §2; acceptance criteria item 52 | Confirmed in the record | Phase 15, WP-15-02, already retests it |
| P10-11 | S4 | Phase 10 dates do not match its stated order. WP-10-A2 finished four days before WP-10-03, which it depends on, and WP-10-04 started before three of its prerequisites were finished. | Phase 10 plan, `started_at`, `completed_at` and `depends_on_workpieces` | Confirmed | Record note only |
| P10-12 | S4 | The single-page analyzer opens from Tools. The specification puts it on the main toolbar as "Analyze a page". | Surface map UI-18; `ToolsWorkspace.tsx:50` | Confirmed | None |
| P10-13 | S4 | One browser test passes only on a computer that has Chrome or Edge, and no test checks that the pinned browser is included. | `BrowserProvisioningConformanceTests.cs:136, 193` | Reported | With P10-04 |
| P11-02 | S3 | **The full phase 11 test has not run since 2 December**, and shared code and the test site have changed since. Every saved run after that date used HTTP mode or only opened screens. The phase 12 gate repeats just one of its 11 cases, `consent-banner`, so the other ten would wait until phase 15. | `results/20261202T051745Z`; phase 12 gate commands; phase 15 gate commands | Confirmed | None. **Decision 4** |
| P11-03 | S3 | The screen walk checks that the phase 11 tabs exist. It has no check for the two phase 11 report panels: controls that cannot be crawled, and site-type issues. | `ui_walker.py:51, 62-64`; `AuditViews.tsx:654, 696` | Confirmed | With E-02 in the phase 12 catalogue |
| P11-04 | S4 | A refused live connection still counts as a live feed until it closes. A page that keeps changing could therefore be captured slightly early. | `NetworkWaterfallRecorder.cs:434-449, 529`; `CdpPageSession.cs:296-304` | Confirmed in code; effect not tested | None |
| P11-05 | S4 | The traceability check rewrites its file every time it runs. On Windows this changes every line ending and creates a large false change. | `check_traceability.py:68` | Confirmed | None; one-line fix |
| P11-06 | S4 | Three live-connection test details need correcting: wrong field labels, extra timing fields, and no test for a missing page. | Phase 11 gate §6 item 1 | Reported | None |
| P11-07 | S4 | Timing-sensitive tests fail when the heavy test groups run at the same time. Three did so at the phase 11 gate and passed alone. | Phase 11 gate §5 and §6 item 5 | Reported | With E-17 in the phase 12 catalogue |
| P13-01 | S3 | WP-13-01 and WP-13-02 were built early and tested, but the work sits on a separate branch. The plan still shows both as pending. The longer it waits, the harder it will be to combine. | Branch `track/phase-13-early`, `22c114f`, 14 December | Confirmed not merged | Phase 13 |

**Moved to the phase 12 catalogue on 23 December:** P11-01 (click depth) and P11-08 (missed clicks) are now C-36 there, because phase 12 is where the repair is proposed. Their old numbers will not be reused.

## Phase 11 audit findings, matched

| Audit finding | Where it now lives | Note |
|---|---|---|
| 1. Contract tests fail | **Phase 12 catalogue:** E-11, E-12, E-14 | Same failures and same causes. Not listed again here. The audit says the two version tests expect 8 and 9; the code shows both expect 9. |
| 2. Full test is from 2 December | **P11-02** | New |
| 3. Screen checks are shallow | **P11-03**, with E-02 | The general fault was known; the two missing panels are new. |
| 4. Test command does not work | **Phase 12 catalogue:** E-18 | Wider than phase 12: eight commands use it across phases 9 to 12. |
| 5a. Firewall test still failing | **P10-01 and P10-02** | More serious than the audit says |
| 5b. Live-page settling time is not measured in each run | **Accepted**, below | Lionel approved this in D-038. |
| 5c. Refused live connection | **P11-04** | New |
| 5d. Traceability line endings | **P11-05** | New |
| 6. Good process | No action | |

**Found in the older reports and not in the audit:** P10-03 to P10-07, P11-06 and P11-07, plus P11-01, now C-36. P10-08 comes from reading the code, and P13-01 from the repository.

## Phase 10 audit findings, matched

| Audit finding | Where it now lives | Note |
|---|---|---|
| 2.1 Proxy never connected | **P10-09** | New. The audit covers the unused code; the ignored setting was found while checking it. |
| 2.2 One waiver hides other unused parts | **Phase 12 catalogue:** E-06 | Confirmed. There are three proxy waivers, not one, and the three hidden parts are still missed. |
| 2.3 Pinned browser not included | **P10-04** | Already listed; the empty checksums are new. |
| 2.4 Criterion 52 | **P10-10** | New |
| 2.5 Browser-version warning dropped | **P10-03** | Already listed |
| 2.6 Test command does not work | **Phase 12 catalogue:** E-18 | Already counted there |
| 2.7 Dates and order | **P10-11** | New |
| 2.8 Screen lists do not match | **P10-12** | The analyzer location is new. Correct the workpiece's screen list at the same time. |
| 2.9 Undeclared contract member, and 2.10 missing WP-10-A3 report | Record notes | Add one line to each workpiece record. No product effect. |
| 2.11 Test depends on this computer | **P10-13** | New |
| 3. Commit `58af2be` has no workpiece ID | Record note | Do not rewrite history. |
| 3. CR-035 says "applied" but parts are missing | **Phase 12 catalogue:** C-18 | "Applied" here means the approved text went into the specification (D-073), not that the feature is built. |
| 4. Firewall test was corrected | **Not accepted; P10-02 stays open** | The test file has not changed since 18 November, and the same test failed at the phase 11 gate on 2 December. |

## Phase 8 audit findings, matched

| Audit finding | Where it now lives | Note |
|---|---|---|
| 1. Conformance checks fail | **Phase 12 catalogue:** E-12 and E-14 | Already listed. As with phase 11, the audit says the version tests expect 8 and 9; both expect 9. |
| 2. Contract count fails | **Phase 12 catalogue:** E-11 | Already listed |
| 3. Screen checks are shallow | **Phase 12 catalogue:** E-02 | Already listed |
| 4. Needs PowerShell 7 | **P08-01** | New |
| 5. Test in a different project | **P08-02** | New |
| 6. One setup failure shows as mass failure | **Phase 12 catalogue:** E-14 | Filed with the conformance failures; the exact five are now listed there. |
| 7. Firewall test still failing | **P10-02** | Already listed. This audit agrees it is still open, unlike the phase 10 audit. |

## In the phase 12 catalogue, but owned by another phase

These keep their existing IDs. They are not repeated above.

| ID | Issue | Belongs to |
|---|---|---|
| A-13 | MCP audit summaries can omit site-level figures | Phase 13, WP-13-02. Check the P13-01 branch first. |
| E-18 | Test command that does not work | Plans for phases 9 to 12 |
| E-24 | Licence audit, O-006 | Before the first public release |
| F-07 | AI search appearance, AI referrals and Bing | Phase 14 |
| C-27 | Version number shown as 0.0.1 | Phase 16, packaging |

## Settled: do not reopen

| Item | Why |
|---|---|
| Settling time for live pages is proven by a separate test, not measured in each run | Approved by Lionel in D-038 |
| Most site-type checks are always on, with no switch | Ruled in D-033 |
| GitHub repository decision | The project has a GitHub remote. |
| Addresses with `#` routes, live-page settling and click discovery | Fixed during phase 11; passed on 2 December. P11-02 asks only for a fresh run. |

## Decisions needed from Lionel

| # | Decision | Items | Recommendation |
|---|---|---|---|
| 1 | What should the user see when a site blocks the crawler? | P10-01, P10-02 | Keep stopping at the block. Mark the audit clearly as cut short, name the site and show how many known pages were not visited. Raise the site-wide alert even below 20 pages. This needs a specification change. |
| 2 | Where does the browser-version warning go? | P10-03 | Build it with the host-matching repair, C-04, because both change the comparison screen. |
| 3 | Moved: click depth is now decision 11 in the phase 12 catalogue. | C-36 | |
| 4 | Repeat the phase 11 test at the phase 12 gate? | P11-02 | Yes. Waiting until phase 15 would make any fault harder to trace. |
| 5 | Connect the proxy, or withdraw it for this release? | P10-09 | **Approved by Lionel, 23 December: hide it for this release.** Hide the setting and say it is not available. Connect it later only if you need to crawl through a proxy. The specification lists it as optional for users, so withdrawing it needs a specification change. |

## Suggested order

1. Decide P10-01, then correct its test, P10-02.
2. Add the phase 11 test to the phase 12 gate, P11-02, and check the two panels at the same time, P11-03.
3. Give P10-03 a home before WP-12-16 starts.
4. Hide the proxy setting or label it as not working, P10-09, so nobody relies on it.
5. Compare the P13-01 branch with current code before phase 13 work begins.
6. Leave the remaining S4 items for a quiet period.
