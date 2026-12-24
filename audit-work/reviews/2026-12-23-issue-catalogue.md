# CrawlForge issue catalogue

| Field | Value |
|---|---|
| Date | 2026-12-23, evening |
| Code checked | Commit `82cee52` |
| Sources | All 16 files in `audit-work/reviews/`, plus the pre-V3 reports, live desk, CR-035/036 and WP-12-10/12 check notes |
| Method | Duplicates merged. The December 23 reviews and the V2-to-V2W review were read in full; the four older reviews were read for findings and open items. Claims read against the source where marked. No app launch, build or test run. |
| Revised | 20:17 SAST, after independent checks and a live run of the connection check. Late evening: A-16, C-35 and decision 10 added at Lionel's request. |
| Companion | Issues outside phase 12 are in `2026-12-23-issue-catalogue-outside-phase-12.md`. The phase 8, 9, 10 and 11 audits were matched there on 23 December. |
| Standing | An index for planning. It closes nothing, grants nothing and changes no plan or specification. |

## How to read this

**Severity.** S1: can lose data or give wrong results. S2: a promised feature cannot be used. S3: works in part, or misleads. S4: tests, records and tidying.

**Status.**
- **Confirmed**: read in the code at `82cee52` for this catalogue. This proves what the code says; nobody has watched it fail in the running app.
- **Reported**: stated by a review with evidence, not re-read here.
- **Disputed**: reviews disagree, or the evidence is incomplete.
- **Under way**: an agent has uncommitted or returned work on it.

**Sources.** V0V1 = `wave-12-V0-V1-audit`; V1A = `V1A-V1W-review`; V2a = `V2-wp-04-07-review`; V2b = `wp-12-08-09-11-15-review`; A3 = `wp-12-a3-review`; A4 = `V2A4-wp-12-a4-review`; V2W = `V2W-wp-12-18-review`; AST = `wp-12-18-independent-review`; V3 = `V3-review`; M12 = `wp-12-12-review`; R14 = `wp-12-14-recovery`; DEC14 = `2026-12-14 V2-to-V2W`; AI = `2026-12-03 AI discoverability`; AH = `2026-12-15 harness`; GOV = `2026-12-15 governance`; A1 = `2026-12-13 wp-12-a1 retrospective` (its follow-ups survive here as B-21 and C-28); PRE = `audit-work/reports/pre-v3/`; DESK = coordination notes; EXP = Claude's code reading of the page text export, 23 December, 22:55 SAST, from the working files.

**Where section A comes from.** Only A-04, A-05, A-06, A-08 and A-15 come purely from the December reviews. The retention items A-01 to A-03 come from the live desk and were then read in the code. They rank first because of their effect, not because a review ranked them.

**Where the other sections come from.** Sections B and E2 cite a review in every row. Outside section A, four rows rest on coordination notes alone: C-19, C-20, C-22 and C-23. Three more cite a review as well as the desk: B-07, C-24 and C-25. D-05 rests on the hand-over and the live desk, which is why the note under section D names only the other five. E-08 is a live-desk claim and E-01 is this catalogue's own check. None of these was ranked by a review.

## The overall picture

1. **Most faults are the same fault.** The engine or screen was built and tested, then never connected. Twelve screen components have no place in the running app, and at least ten backend parts are never called.
2. **The tests did not catch it because they check the built part, not the connection.** Several supply their own input.
3. **The most serious items are few:** automatic deletion of audits (A-01 to A-03), certificate problems that are never reported (A-04), and wrong or missing results in segments, dictionary, exports and suppressions (A-05 to A-08).
4. **The corrective workpiece approved in D-070 is not in the build plan.** Neither WP-12-21 nor WP-12-22 appears in the phase file or index, and WP-12-16 does not list it as a prerequisite. Eight approved fixes therefore have briefs but no registered home (E-01).

---

## A. Data loss and wrong results

| ID | Sev | What goes wrong for the user | Evidence | Status | Source | Home |
|---|---|---|---|---|---|---|
| A-01 | S1 | **Audits older than 90 days are deleted automatically, even with no schedule set up.** The specification says keep the last ten. The daily cleanup starts with the app and passes only an age limit. Commit history starts 17 November, so audits made since then reach the limit from 15 February 2027; older or imported audits could reach it sooner. **The repair would start new deletions:** keeping only the last ten removes every older audit in a project, however recent, at the next app start. A project with 50 audits would lose 40. **Lionel decided on 24 December to keep all audits, so the repair must not start this deletion;** see decision 1 and the M4 design, `audit-work/reports/2026-12-24-m4-retention-repair-design.md`, sections 4 and 10. | `ScheduledAuditService.cs:496-507`; `SchedulingOptions.cs:27`; `RetentionPruner.cs:161-200`; spec 02/03 §9.5 | **Reproduced in a disposable test, 23 December** (`b44cdf5`): a 91-day-old audit was deleted when its project had only two, and all eleven recent audits were kept instead of ten | DESK | WP-12-10; **Lionel approved fixing now, 23 December** |
| A-02 | S1 | **The daily cleanup can delete page content saved by a crawl running at the same moment.** It lists the files in use, then deletes any file not on that list, including ones saved in between. | `RetentionPruner.cs:224-252` | Confirmed as a code path; not reproduced | DESK | WP-12-10, prompt 40 ready |
| A-03 | S1 | **Cleanup is expected to fail when a suppression points at a page in an audit being removed**, and the failure is swallowed silently. **Fix A-01 first:** repairing this alone could release the age deletion. | `SchemaCatalog.Baseline.cs:347`; `RetentionPruner.cs:94-114`; `ScheduledAuditService.cs:513-516` | Swallowed error confirmed; database failure not reproduced | DESK | WP-12-10, prompt 38 |
| A-04 | S1 | **Expired, invalid or old-TLS certificates never produce an issue.** A failed page is skipped before the certificate check, which runs only on pages that loaded. The facts do show in URL detail. | `AuditExecutionEngine.cs:2091-2094, 2850` | Confirmed | V1A | None |
| A-05 | S1 | **A certificate failure after a redirect is recorded against the wrong address**, or not recorded. | `AuditExecutionEngine.cs:1461-1463` | Confirmed | V1A, V0V1 | None |
| A-06 | S1 | **Path-depth segments give two different answers.** The count uses folders in the address; the table uses clicks from the start page. | `UrlExplorer.tsx:77-84`; `segmentMatcher.ts:61`; `SegmentCandidateFactory.cs:24-31` | Confirmed in the client; server side reported | A4 | None; small client fix |
| A-07 | S1 | **A word accepted in one language is accepted in every language**, hiding real spelling errors. | `UserDictionaryLiveSync.cs:35-40`; traced in `audit-work/reports/2026-12-24-kimi-dictionary-language.md` | Confirmed | DESK, Kimi trace | WP-12-10, needs grants |
| A-08 | S1 | **Export loses configured extraction rules when a definition also has searches or snippets.** Types and order are lost; names already observed are partly recovered. | `ExportDatasetReader.cs:675-682`; `extractionPayload.ts:435-444` | Confirmed | V2a, V2W, AST, DEC14 | Corrective, prompt 20 |
| A-09 | S1 | **A suppression by URL pattern does not work.** The pattern is compared with the rule name, not the address. | `SuppressionsController.cs:62`; `SuppressionMatcher.cs:44-46` | Confirmed | DESK | None |
| A-10 | S1 | **A page-level suppression may not carry to the next audit**, because each audit gives the page a new ID. | `SuppressionMatcher.cs:43` | Disputed: ID matching confirmed, carry-over not tested | DESK | WP-12-10 investigation |
| A-11 | S1 | **An interrupted score recalculation can leave issue flags updated and scores old.** | `ScoringRecomputeCoordinator.cs:62-66, 131-143` | Confirmed | CR-036, DESK | CR-036 approved, not built |
| A-12 | S1 | **Tag inventory and consent totals stop at the first 10,000 detections**, applied before the container filter. | `AnalyticsController.cs:94-109` | Confirmed; failing test exists | DESK, M12 | WP-12-12 |
| A-13 | S1 | **MCP audit summaries can omit site-level metrics** on larger audits, because page-level rows fill the first 200. | `McpResourceSurface.cs:223` | Unscoped read confirmed; effect reported | PRE | Proposed for WP-13-02 |
| A-14 | S2 | **Full response headers are thrown away.** Only seven are kept, and the rest cannot be recovered for audits already run. | `AuditPipeline.cs:293-312` | Reported 3 Dec; no later decision or change found | AI (CA-1) | **Owner decision** |
| A-15 | S3 | Links with no recorded page zone are scored as main content, the highest weight. | `WeightedLinkEquityCalculator.cs:158`; `LinkGraphEnrichmentPass.cs:163, 189` | Confirmed; three readers, see corrections | V2a | None |
| A-16 | S1 | **Page text loses its word order wherever a sentence contains a link, bold text or another inline element.** The parser joins an element's own text into one string, and readers then add the inline parts at the end. `Read our <a>guide</a> before <b>you</b> book.` comes out with "guide" and "you" after "book.", and plain text can run words together. This affects the text and Markdown page exports. The same pattern feeds readability, duplicate checks, n-grams, headings and scoped main content. The export tests check that the pieces exist, not their order. | `AngleSharpDomParser.cs:55`; `VisibleTextExtractor.cs:118-120`; `HtmlMarkdownConverter.cs:235`; `ZoneTextExtractor.cs:213`; `ContentScopeResolver.cs:341-343`; `ElementInventoryExtractor.cs:152, 171`; tests `PageContentWriterTests.cs` | Confirmed in code; not run. Effect on each analysis not measured | EXP | None. `DomNode` is a locked contract, so a fix there needs a change request |
| A-17 | S1 | **Correct British and South African spelling is reported as wrong.** Only a US English dictionary is included, and pages marked `en-ZA` or `en-GB` are checked against it. Words such as "colour", "organise" and "centre" are not in it. Pages in other languages are checked against US English too, so most of their words would be flagged. The specification asks for a dictionary per language. | `app/assets/dictionaries` (`en_US` only); `HunspellSpellingChecker.cs:118-121, 134-160`; spec 04/02 §7.8 | Confirmed in code and dictionary file, 24 December; not run | Found while checking the Kimi trace | None; belongs with A-07. New dictionaries need a licence check. |

## B. Built but not connected to the app

### B1. Screens the user cannot open

No production mount exists for any of these at `82cee52`.

| ID | Sev | Missing from the app | Component | Status | Source | Home |
|---|---|---|---|---|---|---|
| B-01 | S2 | Relationship graph, URL taxonomy, content sections, health trend (UI-14) | `VisualizationWorkbench` | Confirmed | V2b, V2W, AST | WP-12-16 (D-069) |
| B-02 | S2 | AI search readiness (UI-16) | `GeoReadinessSurface` | Confirmed | V2b, V2W, AST | WP-12-16 (D-069) |
| B-03 | S2 | Custom extraction, custom search and snippet results (UI-16) | Three result components | Confirmed | V2a, AST | WP-12-16 (D-069) |
| B-04 | S2 | Templates report. The screen does not exist and needs building. | None | Reported | DEC14, AST | New build after the template fix (D-070) |
| B-05 | S2 | Schedules (UI-09) | `SchedulesSurface` | Confirmed | V3 | WP-12-16 |
| B-06 | S2 | Clients and project client settings (UI-08) | `ClientsSurface`, `ProjectClientContextSurface` | Confirmed | V3 | WP-12-16 |
| B-07 | S2 | Project archive and import (belongs in UI-07) | `ArchiveSection` | Confirmed | V3, DESK | WP-12-16 |
| B-08 | S2 | User dictionary (UI-21) | `UserDictionarySection` | Confirmed | V3 | WP-12-16 |
| B-09 | S2 | Analytics and tagging | `AnalyticsTaggingSurface` | Confirmed; the report shows an older panel | V3, M12 | WP-12-16 |
| B-10 | S2 | Plugins (UI-22), including the whole plugin runtime | `PluginManagementSurface`, `PluginSystem` | Confirmed | V3 | WP-12-16, after section D |
| B-11 | S2 | Separate report, visualization, analyzer, tools and settings windows. Nothing opens them. | `window-catalog.ts`; `startup-orchestrator.ts:59-107` | Confirmed | V3 | **Owner decision** |

B-05 to B-10 were always due to be mounted by WP-12-16. They are unfinished work, not regressions. B-01 to B-03 belong to workpieces already marked completed.

### B2. Backend parts that nothing calls

| ID | Sev | Effect for the user | Evidence | Status | Source | Home |
|---|---|---|---|---|---|---|
| B-12 | S2 | Custom issue rules never run. The rule list is empty, there is no editor and nowhere to save them. | `EngineServicesModule.cs:259-273, 507-510` | Confirmed | V2a, V2W, AST | Corrective, prompt 21; saving and editor have no home |
| B-13 | S2 | The combined priority score is never calculated. Importance and effort do work. | `FindingPriorityScorer`, registered only | Confirmed | V2a, V2W | **Owner decision** |
| B-14 | S2 | "Test this rule" is disabled: no route and no button connection. | `CustomRulePreview.cs:22`; `ExtractionConfigPanel.tsx:535` | Confirmed | V2a, V2W, AST | CR-036 approved, not built |
| B-15 | S2 | The crawl never fetches `llms.txt` by itself. The manual tool works. | `LlmsProbePlanner`, no caller | Confirmed | V2b, V2W | None |
| B-16 | S2 | Insecure-cookie issues never appear. | `SecurityRuleAnalyzer.cs:282`; `AuditCookieJar.cs:294` | Confirmed | V1A | None |
| B-17 | S2 | Colour contrast is never measured from the rendered page. The checker is created once with fixed options, so it cannot receive each page's styles without a design change. | `EngineServicesModule.cs:235-241`; nothing creates `RenderedStyleSnapshot` | Confirmed | V1A | **Design decision** with B-18 |
| B-18 | S2 | Accessibility rules cannot be configured one by one, for the same reason: options are fixed at startup, not per audit. | `EngineServicesModule.cs:235-241`; `FromRuleSetConfig`, no caller | Confirmed | V1A | **Design decision** |
| B-19 | S2 | A local embedding service can be saved and tested, but analysis always uses the bundled model. | `EngineServicesModule.cs:530` | Confirmed | V2a | None |
| B-20 | S2 | If the bundled model is missing, the promised friendly message cannot appear; the component fails while being created. | `BundledOnnxEmbeddingProvider.cs:57-61` | Confirmed | V2a | None |
| B-21 | S3 | Audit detail never says that a site was crawled without its robots rules. | `AuditWireMapper.cs:151`; no writer | Confirmed | V0V1, V1A | None |
| B-22 | S3 | Semantic analysis runs only when started by hand, never after a crawl. | No reference in `Host/Execution` | Confirmed; check whether automatic running is required | DEC14 | None |
| B-23 | S3 | The history and change-detection readers have no caller. The screens rebuild the data with many requests. | `AuditHistoryReader`, `AuditChangeDetectionReader` | Confirmed | V2b, V2W | Connect or delete |
| B-24 | S3 | Templates are guessed from addresses, not page structure. | `DomStructureSignatureBuilder`, no caller | Confirmed | V2a, AST | Corrective, prompt 21 |
| B-25 | S3 | A crash inside native code leaves no crash file, because the handler is never installed. | `MinidumpCrashHandler.cs:33, 87`; no caller | Confirmed | V3 | WP-12-14 redesign |
| B-26 | S3 | Once installed, that handler would spend its single capture on the first harmless exception. **Fix with B-25.** | `MinidumpCrashHandler.cs:213-231` | Reported by two reviews | V3, R14 | WP-12-14 redesign |
| B-27 | S3 | Template reports have no performance figures. The calculation exists, but the site pass only groups issues. | `TemplateAggregator.cs:206`; `TemplateSiteAnalyzer.cs:89` | Confirmed | AST | With B-24 |

## C. Reachable, but incomplete or misleading

| ID | Sev | What the user sees | Evidence | Status | Source | Home |
|---|---|---|---|---|---|---|
| C-01 | S2 | A chosen segment filters only the URLs report, yet the page says rows are filtered on every report. Filtering also covers only rows already loaded. | `AuditViews.tsx:431, 569` | Confirmed | V2a, AST | Corrective, prompt 22, then WP-12-16. The brief only makes screens accept the segment, so real filtering still needs an owner. |
| C-02 | S2 | URLs shows no columns for extracted data. | `AuditViews.tsx:564-570` | Confirmed | V2a, AST | WP-12-16 |
| C-03 | S2 | "Recompute" only reloads the stored scores. | `contentViews.tsx:373-382` | Confirmed | AST | CR-036 approved, not built |
| C-04 | S2 | Staging and live hosts cannot be matched in a comparison; the request always turns matching off. | `comparisonData.ts:167` | Confirmed | V2b, V2W, AST | None |
| C-05 | S2 | Issues has no typed filter for importance and effort, although sorting works. | `IssueExplorer.tsx:355-420` | Reported, then confirmed by a scout | AST | Corrective, prompt 23 |
| C-06 | S3 | Analysis category tick boxes affect scoring but do not stop those checks running. A filter exists and is not switched on. | `AuditRuleHost.cs:73`; `EngineServicesModule.cs:259-274` | Confirmed; check the intended behaviour | V1A | None |
| C-07 | S3 | Content reports use a separate address-text filter instead of saved segments. N-grams and Technology ignore even that. | `SpecialistContentHub.tsx:43-46`; `contentViews.tsx:198, 340` | Reported | V2b, AST | None |
| C-08 | S3 | A segment can claim to come from a saved query while using different rules. | `SegmentsController.cs:142-147, 205, 321` | Reported | A4 | **Owner decision** |
| C-09 | S3 | The client segment filter has no time limit on complex patterns and could freeze the screen. It also reads some depth values differently. | `segmentMatcher.ts:117-135` | Reported | A4 | None |
| C-10 | S3 | Content scope, several thresholds and link weights are disabled in the project editor. | `editorPanels.tsx:607-621, 982-1027` | Reported | AST | None |
| C-11 | S3 | Finder selections become local drafts; they do not reach the project editor. | `RenderTesterTool.tsx:71-74` | Reported | V2a, AST | None |
| C-12 | S3 | Issues cannot be grouped by template. | `IssueExplorer.tsx:156-166` | Reported | AST | With B-04 |
| C-13 | S3 | The suppressed list starts empty each session; the redirect matrix has no click-through. | `contentViews.tsx:407-505, 559-585` | Reported | AST | None |
| C-14 | S3 | Offline content comparison is off by default, and stored pages cannot be re-extracted from the screen. | `comparisonData.ts:253-261` | Reported | AST | None |
| C-15 | S3 | Very large audits may use excessive memory. Several screens load whole datasets, with limits above the 500,000-page target. | `MAX_PAGES = 5000` in six screen loaders | Limits confirmed; memory not measured | V2b | None |
| C-16 | S3 | Cannibalization and gap lists stop at 500 without saying so. | `contentData.ts:146-147` | Reported | V2b | None |
| C-17 | S3 | Performance samples are never cleared, so memory grows while the app stays open. | `LabVitalsSampleCache.cs:57`, no caller | Confirmed | V0V1, V1A | None |
| C-18 | S3 | Consent timeline, directory coverage, tag placement and three analytics settings are missing. | `ContainerInventory.tsx:136`; CR-035 | Reported; first timing and directory pieces committed | M12, V3 | WP-12-12, CR-035 approved |
| C-19 | S3 | Coverage counts are fixed, but the route reads every page and detection for each request, too slow for large audits. | `AnalyticsController.cs:147-151, 205-229` | Confirmed | DESK | WP-12-12 |
| C-20 | S3 | The coverage cell may clip its count or badge. | `ContainerInventory.tsx:199-207` | Reported; needs a visual check | DESK | WP-12-12, prompt 30 |
| C-21 | S3 | There is no retention editor or per-project storage figure. | `CompressedContentStore.cs:270`, no caller | Missing caller confirmed | V3 | WP-12-10 |
| C-22 | S3 | Schedule limits have no control, and completion actions report empty results. | `SchedulesController.cs:315-323` | Reported | DESK | WP-12-10 |
| C-23 | S3 | Renaming a schedule recalculates its next run, which may shift or skip it. | `SchedulesController.cs:217-225` | Reported; effect not tested | DESK | WP-12-10 |
| C-24 | S3 | MCP calls the schedule rule by a different name from the rest of the app. | `McpResourceSurface.cs:212-217` | Disputed in scope only: V3 calls the rename complete on MCP, but the files it cites are the module and tools (`McpModule.cs:49`, `McpToolSurface.cs:23, 36`). DESK found the old field in the schedule resource, which V3 did not cite | DESK, V3 | WP-12-10, needs grants |
| C-25 | S3 | Recovery-screen files may be shown wrongly when the local report is unavailable. | `RecoveryView.tsx:93` | Under way (prompt 37, uncommitted) | V0V1, DESK | WP-12-14 |
| C-26 | S3 | Two of 15 runtime metrics are never recorded: database timing and storage size. | `MetricFamilyCatalog.cs:29, 32` | Confirmed | V3 | WP-12-14 redesign |
| C-27 | S4 | The app may report version 0.0.1 unless packaging sets the number. | `Directory.Build.props:15` | Reported | V3 | Check at packaging |
| C-28 | S4 | Robots policy is applied to crawl decisions but not passed into the robots cache. | `AuditExecutionEngine.cs:1002-1006` | Reported | V0V1 | None |
| C-29 | S4 | "Trivial" effort is saved as blank. | `FindingPriorityMapping.cs:16-23` | Reported | A3 | None |
| C-30 | S4 | Broken-link and orphan issues are created outside the normal route, so they may lack importance and effort. | `BrokenLinkAnalyzer.cs:181, 261`; `OrphanFindingAnalyzer.cs:123` | Separate route confirmed; effect not tested | DEC14 | None |
| C-31 | S4 | An HTTPS crawl through an HTTP proxy would fail if proxies were connected; they are not today. | `CrawlTargetTransportFactory.cs:49-104` | Reported, inactive | V1A | Before proxy support |
| C-32 | S4 | Robots file text and the browser-identity comparison check are not saved or built. | WP-12-17 hand-off §3.2; WP-12-19 §6 | Reported | V1A | None |
| C-33 | S4 | N-gram cluster evidence could not be found on the API. | V2W finding 10 | Disputed: Astra says clusters are mapped at `NgramsController.cs:137-142` | V2W, AST | Quick check |
| C-34 | S4 | The segments API creates its own store instead of using the shared one. Harmless today, but the two could drift apart. | `SegmentsController.cs:51`; `EngineServicesModule.cs:498-502` | Confirmed | V2a | None |
| C-35 | S3 | Page text and Markdown exports include the menus, header and footer of every page. The specification asks for full-page export, so this is as specified, but it adds repeated text when the export is used for content work. Main-content detection exists and the export does not use it. | `PageContentExportWriter.cs:157, 162`; `HtmlMarkdownConverter.cs:19-30`; spec 06/02 §8.4 | Confirmed | EXP | **Owner decision** |
| C-36 | S3 | **Click discovery can miss pages on real JavaScript sites.** It lists the visible controls once, then clicks them in page order. It does not wait after a click, so a page that changes a moment later can be missed. It does not go back after the page changes, so later clicks may find nothing or hit the wrong control. Controls that appear only after a menu opens are never listed, and the click-depth setting is never read, so depth is always one. The 5-second limit is also too short once waiting and going back are added. Loading, capturing and clicking share one limit of about 30 seconds (`CaptureModeCoordinator.cs:47, 180`; `HeadlessRenderingPool.cs:222`), so a longer click time inside it could lose the whole captured page. The test site hides this because its menu stays in place and changes at once. | `ClickDiscoveryEngine.cs`, `RunAsync`; `ClickDiscoveryDomScripts.cs`; `ClickDiscoverySettings.cs:31, 81`; `fixture-site/pages.mjs:222-236`; spec 03/03 §5.6.4 | Confirmed in code; not run on a live site | Code reading, 23 December; was P11-08 and P11-01 | **Approved by Lionel, 23 December:** small phase 12 repair, after retention and before the final phase 12 test. Registered as WP-12-23 (D-076), with WP-12-A5 for the two settings. Choosing what to click first is separate: O-008, January. |
| C-37 | S3 | **"Purge diagnostics" on the recovery screen can delete twice, and more than intended.** When the backend is running, it deletes its own list of files, but the screen looks for the count under the wrong name (`purged`, not `purgedCount`). It then deletes everything in the logs, diagnostics and crash-dump folders as well. There is no confirmation, and the user sees a normal success message. Projects and crawl data are not in those folders. The existing test uses the same wrong name, so it passes. | `recovery-service.ts:141-178`; `DiagnosticsController.cs:17, 69-70`; `RecoveryView.tsx:202-214, 261-270`; trace in `audit-work/reports/2026-12-24-deepseek-recovery-purge.md` | Confirmed in code, 24 December; not run | DeepSeek trace | WP-12-14, prompt 45 |
| C-38 | S4 | Page content saves that are cancelled or fail leave temporary files behind, and nothing removes them. They slowly use up disk space. | `CompressedContentStore.cs:284-312`; the cleanup looks only in `sha256`, `:191-205` | Confirmed in code, 24 December; not run | M4 retention design, B10 | WP-12-10, with A-02 |

## D. Plugins: repair before mounting

| ID | Sev | Problem | Evidence | Status | Home |
|---|---|---|---|---|---|
| D-01 | S2 | The same plugin has two identities, so it can appear twice; enable, disable, permission and remove calls fail for locally registered plugins. | `pluginRegistry.ts:119-143, 209, 479`; `PluginsController.cs:53, 163` | Confirmed in code | WP-12-13 |
| D-02 | S1 | **Plugins found by the backend are marked trusted without asking**, skip the strict checks and assume the file is `index.js`. | `pluginRegistry.ts:125-140` | Confirmed; not live, because B-10 is unmounted | January security work |
| D-03 | S2 | Three parts look for plugins in different places, and the desktop scanner discards its result. | `PluginsController.cs:36`; `plugin-scanner.ts:104-109`; `main.ts:313` | First location confirmed; rest reported | **Design decision** |
| D-04 | S2 | The screen has no way to read a plugin's files. | `pluginSystem.ts:25-27`; `preload/bridge.ts:79-91` | Reported | With D-03 |
| D-05 | S1 | Partial sandbox edits in `2b0ae0b` are unfinished and unsafe to rely on. Timeouts, quarantine, renewed consent, revocation, network limits and frame checks remain. | Hand-over; live desk | Reported | Held for January |
| D-06 | S2 | The backend accepts a plugin with only a name and version. It does not check the ID, the version format or the entry path. The desktop scanner does check them, but its result is discarded. | `PluginsController.cs:227-265`; `plugin-scanner.ts:201-247` | Confirmed; not live | WP-12-13, with D-02 |

Source for D-01 to D-04 and D-06: V3. **B-10 must not be mounted before D-01, D-02, D-05 and D-06 are resolved.**

## E. Tests, gates and records

### E1. Things that hide product faults

| ID | Sev | Problem | Evidence | Status | Source |
|---|---|---|---|---|---|
| E-01 | S2 | **The D-070 corrective workpiece is not registered**, and WP-12-16 does not depend on it. | No WP-12-21/22 in phase files or index; phase 12 `depends_on_workpieces` for WP-12-16 | Confirmed | This check |
| E-02 | S2 | The screen walk accepts a menu label or any one of 19 markers as proof. Issue rows and firewall rows are not required. | `ui_walker.py:479-526` | Reported by three reviews and the phase 8 audit | AST, V2W, V2b, phase 8 audit |
| E-03 | S3 | The metrics and live-event tests create their own input, so they cannot notice a missing producer. | `MetricsFamilyConformanceTests.cs:50-108`; `HubEventCoverageConformanceTests.cs:84-113` | Reported | V3 |
| E-04 | S3 | The segment test sets click depth equal to folder depth, hiding A-06. Its "real consumer" check only reads source text. | `SegmentWireConformanceTests.cs:69-85, 360` | Reported | A4 |
| E-05 | S3 | No test site has certificate files, and the existing HTTPS test covers mixed content, so A-04 would still pass. | `fixture-site/` contents; `run_fixture_acceptance.py:1136` | Confirmed | V1A |
| E-06 | S3 | The connection check caught eight faults listed here that were then accepted as exceptions, some for wrong reasons (B-01, B-02). It also has two blind spots. It skips parts registered through a factory without a stated type, which hides four: `CustomRuleHost`, `AuditHistoryReader`, `AuditChangeDetectionReader` and `OfflinePageContextBuilder`. It also passes any screen whose file is reachable, which hides the three result screens in B-03. A waiver can also hide other unused parts: `ProxyRouteResolver`, `TcpOutboundConnector` and `UpstreamProxyParser` are used only by the waived, unused `LoopbackInterceptingProxy`, so they are never reported. The check should treat a part as unused when everything that uses it is unused. | `WiringRules.cs:309` and its registration rule; `wiring-baseline.json` | Confirmed in code; live run by M4 found nothing for all seven | AST, M4 live run |
| E-07 | S3 | Seven named contract tests do not exist: Schedule, ClientContext, ArchiveRoundTrip, MarTech, PluginLifecycle, Flow4SliceV2SurfaceReachability, CrawlInputSurfaceWire. | Name search across `app/tests` | Confirmed | V3, V2W |
| E-08 | S3 | The full phase-12 gate has never been run. | Live desk; hand-over | Reported | DESK |
| E-09 | S3 | The semantic test uses prepared data, so the shipped model is not proven. The model is also absent from a fresh clone. | `.gitignore:21` | Reported | V2a |
| E-10 | S4 | The importance and effort fields have no MCP contract test. | `McpResourceSurface.cs:246-254` | Reported | A3 |
| E-26 | S4 | The saved V2 test run stopped at its 180-second limit with 122 pages, against 139 in the run before. It is weaker proof than a completed crawl. | `results/20261214T210107Z` | Reported | V2W |

### E2. Checks that currently fail

| ID | Sev | Failure | Cause and fix | Status | Source |
|---|---|---|---|---|---|
| E-11 | S4 | Contract count: expects 40, finds 42 | Client storage added two types in v10. Update or derive the count (`ContractSurfaceTests.cs:194-195`). | Assertion confirmed; result reported | V0V1, V1A, A3 |
| E-12 | S4 | Two database-version tests expect exactly 9 | Version is now 10. Use "at least" (`FindingPriorityConformanceTests.cs:220`, `TlsOutcomeConformanceTests.cs:199`). | Assertions confirmed | V0V1, A3 |
| E-13 | S4 | Sitemap test expects 9 addresses, finds 11 | Two firewall pages were added to the test site. | Reported | V0V1 |
| E-14 | S4 | API conformance suite: 5 fail, 153 pass, 6 skipped | Two are the version tests in E-12. Three are outdated saved MCP responses: URL detail, high-severity findings and the high-severity triage prompt. Review what changed in those three before accepting new ones. Two separate runs showed 141 and 142 failures because the shared test setup failed once and took every dependent test with it. The 141 did not repeat. The 142 was a saved-response mismatch during setup, seen in V1A. **One setup failure looks like mass breakage, so check the setup first.** | Reported; the five were stable on a repeat run | V0V1, V1A, phase 8 audit |
| E-15 | S3 | Connection check: 1 pass, 3 fail | Nine new findings, two outdated exceptions (`ProjectArchiveService`, `DataLayerInspector`) and an outdated code map. New: `ConsentSequencing`, `PluginSystem`, `ClientsSurface`, `ProjectClientContextSurface`, `AnalyticsTaggingSurface`, `ContainerInventory`, `SchedulesSurface`, `ArchiveSection`, `UserDictionarySection`. **Do not accept the nine as exceptions.** They are real unfinished work and should clear when connected. | M4 live run, 23 December; V2W had recorded fewer | V2W, M4 live run |
| E-16 | S4 | Frontend type check: 2 errors | `pluginManager.ts:131` (January hold), `RecoveryView.tsx:93` (C-25). | Reported | V0V1 |
| E-17 | S4 | Query-builder and project tests fail intermittently under load | Prompt 25 is ready. | Reported | V0V1 |
| E-18 | S4 | `npm run test -- --run` from `app` fails, yet several plans use it | Correct the commands. Eight plan commands use it: three in phase 9, one each in 10 and 11, three in 12. | Reported; count confirmed | V0V1, V2b, phase 11 audit |

### E3. Records that need correcting

| ID | Sev | Record | Correction | Status |
|---|---|---|---|---|
| E-19 | S4 | WP-12-10 plan note says schedule wiring has not started | Scheduling runs, and the web API and screen use the new rule name. C-22 to C-24 remain. | Note confirmed outdated |
| E-20 | S4 | WP-12-14 plan note says `2031e7c` awaits proof | It was withdrawn in `5fac6ed`. The live desk is right. | Confirmed |
| E-21 | S4 | WP-12-12 plan note says a four-view screen exists and visuals have not started | Recount after CR-035 work returns. | Reported |
| E-22 | S4 | Completed WP-12-A2, 05, 07, 09, 11, 15, 17 and 18 claim features listed here as missing | Link each claim to its catalogue ID instead of silently reopening. WP-12-A3 is separate: its features are present and only its closing proof is in question (E-28). | Reported by several reviews |
| E-23 | S4 | Live-event count is 19 in the plan and test, 20 in the frontend | `export-progress` is the extra event. **Owner or specification ruling.** | Test and frontend confirmed |
| E-24 | S4 | O-006 licence audit; O-007 late review of one walker change | Both remain open. | Confirmed in the decisions log |
| E-27 | S4 | WP-12-A2 hand-off says redirect, retry and proxy behaviour did not change | Cookie handling also moved to `CookieJarFetchHook` when the connection code was replaced. V1A judged this harmless. Add it to the record. | Reported |
| E-28 | S4 | WP-12-A3 completion includes the orchestrator re-locking contracts | Code cannot prove that step. Cite the re-lock commit in the record. | Reported |

### E4. Tidying

- **E-25 (S4):** unused code to connect or remove: `OfflinePageContextBuilder` (registered, never called; the audit engine has its own stored-page loader), in-memory `SegmentStore`, `SegmentJson`, `TemplateJson`, `PrioritizationRuleKeys`, `BatchedLinkEdgeWriter`, `SecurityFindingPersistence`, `analyticsCoverageOption`. `BatchedLinkEdgeWriter` and `SecurityFindingPersistence` carry a trap: revived as they stand, they would drop newer fields. Sources: V1A, V2a, A4, AST, V3. Reported.

**Process notes, no fix needed:**

- WP-12-A3 changed `CrawlForge.Api/Controllers/` and `Audit/Pipeline/`, which are shared wiring folders. That was allowed because it ran alone. The same rule applies to any new contract change there: no other work in those folders at the same time. Source: A3.
- WP-12-15's chart code is tested in `tests/frontend/charts`, outside its listed test folder `tests/frontend/graphs`. Correct the listed paths if the workpiece is reopened. Source: V2b.

## F. Older open items

**AI discoverability review, 3 December.** Robots group merging and unreachable-robots handling were later delivered by the robots work. Apart from A-14, these questions have no recorded answer that I found:

- **F-01:** keep a separate user-agent record for each fetch?
- **F-02:** let users extend the AI bot list?
- **F-03:** report heading differences and record the source of each structured-data block?
- **F-04:** save the evidence behind each technology detection?
- **F-05:** allow manual page tags as well as rule-based segments?
- **F-06:** add a dated change log for each project?
- **F-07:** include AI search appearance, AI referrals and Bing in phase 14?
- **F-08:** keep more than ten full audits for long comparisons? **Answered by Lionel, 24 December: keep all of them** (decision 1). The data folder can be moved to another drive only through the `CRAWLFORGE_DATA_DIRECTORY` setting in Windows (`main.ts:170-180`); there is no control for it in the app.

**Deferred on 14 December (F-09):** richer comparison data, a score-trend producer (raised again by V2b on 23 December), a vector index and live MySQL similarity testing.

**Agent tooling review, 15 December (F-10).** AH-01, 04, 13 and 22 to 26 are recorded as done, and AH-20 in part. AH-02, 03, 05 to 12, 14 to 19 and 21 have no completion record that I found. AH-05 (remove shared export files) and AH-15 (test the real desktop app) would directly help prevent section B.

**Governance review, 15 December:** G-01 to G-08, G-10 and G-11 are recorded as done; G-09 needed no change. G-12, who prepares briefs, was overtaken by the current line-up.

## Already fixed: do not reopen

| Item | Evidence |
|---|---|
| Coverage counted non-indexable pages and used capped lists | `4c0e3bd`; confirmed in code. A-12 and C-19 remain. |
| Shared container ID showed only one vendor; filter miss looked like an empty audit | `b1f76f6`; approved in M12 |
| Unsafe metrics and crash startup changes | Withdrawn in `5fac6ed` |
| Archive picker and stale messages | `f3109b9`; approved per the live desk |
| Segment addresses, typed importance and effort fields, sitemap seeds, list mode, unreachable robots | Verified in A4, A3, V0V1 and V1A |
| Dynamic URL and Finder controls exist as components | True, but C-02 and C-11 still stop their use |
| WP-12-08, 11 and 15 marking their own plan entries (D-056) | Sanctioned by Lionel in D-058. V2b still lists this as pending. |

## Corrections to the reviews

1. **V2a says nothing can store or show priority.** Too broad. Importance and effort are saved, sent and shown (A3); only the combined score is unused.
2. **V2a counts six places that treat an unknown link zone as main content.** I found three. `LinkStructureAnalyzer` keeps unknown as unknown.
3. **V2W lists dynamic URL columns as delivered.** The component supports them, but the app never supplies them.
4. **V0V1 and A3 blame `SavedViewDto` for the count of 42.** It dates from the November baseline. The additions are `ClientContextDto` and `ProjectClientContextDto`.
5. **A3 says WP-12-A4 added database version 10.** WP-12-10's client storage did.
6. **V1A says no category filter exists during analysis.** The filter exists; the app never switches it on. Even switched on, it would drop results after each check runs, not stop the check.

## Decisions needed from Lionel

| # | Decision | Items | Recommendation |
|---|---|---|---|
| 1 | Allow the retention fix now instead of waiting for January? | A-01 to A-03 | **Approved by Lionel, 23 December.** Fix A-01 and A-02 before A-03. **Changed by Lionel, 24 December:** keep all audits. No automatic deletion by age or by count; disk space is not a concern, and audits will be kept on his hard drive. This replaces "last ten" and differs from the default in 02/03 §9.5, so it needs a change record. A limit the user sets per project can still come later, with C-21. Astra still needs to record it and grant the files. |
| 2 | Register the corrective workpiece and make WP-12-16 depend on it? | E-01 | Yes. It carries out D-070. |
| 3 | Where do faults with no home go? | Every row marked "None" | Add the S1 and S2 items to the corrective work or a second small one; schedule the rest in January. |
| 4 | Keep all response headers from now on? | A-14 | Yes, if privacy and storage limits are defined. The loss is permanent for each audit run. |
| 5 | Build or withdraw the combined priority score? | B-13 | Withdraw for now; importance and effort already work. |
| 6 | Use one plugin finder and one plugin identity? | D-01, D-03, D-04 | Yes. Choose the design before more plugin work. |
| 7 | Keep the five separate windows? | B-11 | Remove them from this release unless you need them. |
| 8 | What should a segment based on a saved query do? | C-08 | Treat the query as a note of origin until live linking is built. |
| 9 | Change how accessibility checks are set up for each audit? | B-17, B-18 | Yes; one design change enables both. |
| 10 | Add a main-content-only option to the page text and Markdown exports? | C-35 | Yes, beside the full-page export. Fix A-16 first, because main-content text has the same word-order fault. |
| 11 | Register the click discovery repair in phase 12, with two clicks deep and about 30 seconds per page? | C-36 | **Approved by Lionel, 23 December.** Two clicks are needed to open a menu and choose an item. Both limits are already meant to be adjustable. The final phase 12 test should add a slow page and a menu that opens. |

## Suggested order

1. **Protect data:** A-01, A-02, then A-03. Until then, follow the live desk rule: do not start the host on an existing profile for investigation.
2. **Register the work:** E-01, then give every S1 and S2 item a home.
3. **Correct wrong results:** A-04 to A-12 and A-16, each with a test that fails first. Pair A-04 with E-05, and A-06 with E-04.
4. **Finish approved builds:** CR-035, CR-036 and the remaining corrective items.
5. **Restore trustworthy checks:** E-11 to E-14 and E-16 to E-18 in a quiet window, then close the blind spots in E-06 and strengthen E-02 and E-03 before WP-12-16. E-15 stays red until the screens are connected.
6. **Connect the screens:** WP-12-16, with plugins last.
7. **Run the full phase gate:** E-08.

## Limits

- Everything here comes from reading code and records. No current app run supports or disproves it.
- "Reported" rows need a quick check at dispatch, because agents were still working when this was written.
- "None" means I found no assigned workpiece in the documents read.
- Line numbers refer to `82cee52` and will move.
