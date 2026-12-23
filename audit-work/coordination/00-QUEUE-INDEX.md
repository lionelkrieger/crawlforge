# CrawlForge live desk — 2026-12-23

Use `buildplan/ROSTER.md` for roles and `AGENTS.md` for contributor credit. Numbered prompts are background, not authority to launch, commit or edit. Workpiece status lives in the phase YAML. No new closures.

## Current assignments / returns

**Startup risk:** [retention safety gate](wp12-10-retention-safety.md). No host launches with existing profiles. Default age sweep can target whole audits before any scheduled run; do not unblock by dropping preferences.

- WP-12-14 G7/G8: recovered `2031e7c`, **changes requested**. Prompt 17 line 7 grants the paths, not a waiver. Do NOT follow line 13: duplicate managed hook and native first-chance capture. See `audit-work/reviews/2026-12-23-wp-12-14-recovery.md`. Compiler repair preserved in `e0af7f8` (builder isolated run: 3 pass, 1 invalid content FK seed). Quarantined in `5fac6ed`; verified zero committed app diff vs parent of recovery. Rebuild before any host run. Full gate outstanding.
- WP-12-10 repository tests: cf-context-seed stopped by owner, do not restart. 72a3f04 scopes project link to rich archive fixture. e66d671 covers stale client loads/saves. Coordinator and reviewer: repository 149 passed, 1 MySQL skipped; settings 25 passed. Reviewer reported no blocker before usage limit interrupted final sign-off. Slot released; finish review, no waiver.
- WP-12-14 prompt 37: 205a84d passed independent review after rework. Invalid display rows now warn, not transport-wide validation. Separate leads, NOT grants: recovery-service:145–176 expects purged rather than DiagnosticsController:69–70 purgedCount; check unintended second purge on disposable storage only. Verify post-ready exits actually open recovery before claiming UI-24.
- WP-12-10 O3: `261318a` → `f3109b9` unmounted archive component. Coordinator settings 18/18 + Vite build passed. Fresh Astra archive-recheck approved via message before usage-limit termination (14/14, stub transport, real client); all four earlier findings addressed. UI surface map:308 binds CAP-L-X02 to **UI-07**, not UI-21 regardless of source folder. WP-12-16: provide import even without an existing project, refresh shell projects/audits after commit even across navigation, offer to open returned ID. Require Electron UI-07 saved ZIP → import → distinct usable project, counts/content intact, original unchanged, cancel/failure + empty nonGet. Existing history walker is insufficient.
- WP-12-12 D-072: `00be1ae` + `4c0e3bd` Astra **changes requested**. Counts correct on inspection; Vitest 14/14. AnalyticsController:147–225 loads all DTOs per window: indexed aggregate required. Tags:93–105 still cap detections before filter; test second vendor and late-only ID after 10k detections. ContainerInventory:199–207 full-width percentage risks clipping count/badge; verify geometry in browser, not just DOM text. Review fixes together. Mount → 16.
- Flash historical test `7093edb`: found both population and cap defects; mistaken 3/3 example. Live scout correctly identified AuditViews:569 vs 585,671–681. Supervised flash-detection-test + Astra assertions: SDK 10.0.404 cf-astra-coverage AnalyticsGeoRouteTests 11 passed, 1 failed exactly at :199 (3 expected, 1 actual after 10,002 detections; both coverage ratios passed; downstream filters not reached). Keep red test with repair, credit both authors. Flash useful for supervised probes, not unsupervised production. Separate §14.5 drift (04/06:132–133): inventory vs tags; vendor filters and inventory pagination missing from AnalyticsController and typed query. Do not silently rename tags or expand D-072; reconcile separately.

## Ready work / prerequisites

- D-070 corrective items (prompts 20–23) and frontend failures (25): check proposed IDs WP-12-22/21 against ledger and register before builder dispatch. WP-12-13 discovery/contract only (19); do not trust partial sandbox `2b0ae0b`.
- Lionel approved **CR-035 at 47db34a** and **CR-036** for implementation Dec 23. Applied to master in f1f9a77 and 78ec943 (D-073/074). No automatic contract grant or acceptance. WP-12-10 schedule/retention contract gaps need investigation. CR-033 re-lock done; don't repeat it.
- January: sandbox security and WP-12-16 integration after prerequisites incl corrective. See historical Dec 23 handover for other deferred issues. Review lineup December 28.

## Approved reserve — December 23

Lionel can start a fresh LongCat session during an Astra limit: **“Read AGENTS.md and the approved reserve in audit-work/coordination/00-QUEUE-INDEX.md. I assign you prompt NN only, subject to its preflight. Return results here. No Git writes.”** Confirm no other assignment on the same workpiece or slot first. Hand back the session name and outcome; never replay a used brief. No unattended launch. Coordinator: replace each assigned brief to keep three ready, record §5.1 checks at dispatch, and stop for the Dec 28 lineup review.

| Ready | Session / slot | Independent result |
|---|---|---|
| [26](prompt-26-visit-labels.md) **returned** | 2.5 cf-wp-12-12-labels / review-selector-dec | f7b5707 approved by fresh Astra for selector only; reviewer and coordinator 28/28 MarTech, builder Vite passed with separate existing plugin type error on typecheck. Not mounted. Reset on audit + URL change even for matching tokens, reject stale loads; derive all evidence from one visit. Missing timeline contract, conformance, real keyboard and UI-16 fixture #47 remain. |
| [27](prompt-27-directory-keys.md) **returned** | 2.5 cf-wp-12-12-keys / backend | 469f79f; 32 focused directory-key cases. Independent review approved helper only. Not connected to indexed projection. |
| [28](prompt-28-sequence.md) **returned** | 2.5 cf-wp-12-12-sequence / backend | 24408ed; independent Astra approved pure comparison only. 428b721 pins ordered literals and absent platform timing. Coordinator cf-astra-martech-pins 104/104 MarTech including 27. No first-hit selection proof. |
| [29](prompt-29-recompute-scout.md) **returned** | flash-recompute-map / read only | [Atomicity checks](cr036-recompute-checks.md); no build grant |
| [30](prompt-30-coverage-cell.md) **returned** | 2.5 cf-wp-12-12-cell / frontend released | 78991a4; coordinator 136 shell + MarTech tests and Vite passed with React warnings. Geometry and linked API review outstanding. |
| [31](prompt-31-schedule-scout.md) **returned** | flash-schedules / read only | [Schedule findings and gates](wp12-10-schedule-checks.md) |
| [32](prompt-32-retention-scout.md) **returned** | flash-retention-map / read only | FK risk, not reproduced: SchemaCatalog.Baseline:347 vs RetentionPruner:106–108. Do not broaden URL suppressions by nulling IDs or delete them by guess. Per-project bytes not demonstrated. |
| [33](prompt-33-consent-source.md) **returned** | flash-consent-source / read only | Timing sources disagree; see below. Not sufficient to invoke comparator. |
| [34](prompt-34-recovery-types.md) **returned** | flash-recovery-types / read only | DiagnosticArtifact has fileName, id and minidump, not local path or crash-dump. Preserve IPC handling; never fabricate paths. |
| [35](prompt-35-preview-isolation.md) **returned** | flash-preview-isolation / read only | Scout reports editorPanels:1000–1007 missing callback; ExtractionConfigPanel:460–540 needs stale-result and validity guards. Verify both hosts and scoped credentials before grants. |
| [36](prompt-36-clients.md) **transport failure** | flash-client-links / read only | No result; replace with independent review of client flow |
| [37](prompt-37-recovery-artifacts.md) **reviewed** | 2.5 cf-recovery-artifacts / released | 205a84d Astra 21/21 focused, coordinator 133/133 shell + Vite passed; plugin type error remains. Mock transport only. |
| [38](prompt-38-retention-regression.md) **returned** | 2.5 cf-retention-proof / released | 9 controls pass, both suppression cases red; reproduction only, numeric identity assertion not accepted |
| [39](prompt-39-scheduler-default.md) **returned** | 2.5 cf-scheduler-default | 18 pass, both new tests red: old inside ten lost, eleventh recent retained. Keep uncommitted until repaired. |
| [40](prompt-40-sweep-isolation.md) **returned** | 2.5 cf-sweep-isolation / backend released | A-02 reproduced twice: indexed file missing at :116; genuine orphan control passed. Red test uncommitted until repair. |
| [41](prompt-41-indexed-coverage.md) **returned** | Flash flash-coverage-index / released | No existing container projection identified; provider parity and scale proof still open |
| [42](prompt-42-dictionary-language.md) | Flash flash-dictionary-language / read only | Find where language identity is lost, including refresh and fallback |
| [43](prompt-43-content-publication.md) **returned** | 2.5 cf-publication-design | Root exclusion proposal not released. Flash flash-root-boundary checking process and database sharing plus export lifetime, static only. |
| [44](prompt-44-retention-lifecycle.md) **returned** | Flash flash-retention-lifecycle | Age housekeeping coupled to audit age. Do not change the locked count floor to a cap. |
| [45](prompt-45-recovery-purge.md) | Flash / read only | Trace double-purge risk and producer/consumer obligations, never invoke purge |
| [46](prompt-46-linked-retention.md) **assigned** | 2.5 cf-linked-retention / backend | Isolate linked run cleanup from surviving audit history, new test only |
| [47](prompt-47-maintenance-contract.md) | 2.5 / read only | Compare explicit maintenance boundary against locked contract, no changes |

### Dispatch check — 46

- Roster D-068, D-075, phase-12 WP-12-10 Scheduling test grant :1383, history 100cc1d. 39 dirty and frozen; use a new file only. Backend slot free, 26 in frontend review, 43 and 44 returned. No host. Existing ScheduledAuditServiceTests:381–410 checks linked history but not its audit. RetentionPruner:117–129 handles detached rows only. Prove the distinction with a disposable database. No new policy or production changes.

### Dispatch check — 43

- D-075 and roster, grant 9d89979, history 5fac6ed/2031e7c/cae3039. Frozen reds 38/39/40, no production dirt. No build slot or edits. Check publication :49–65, replacement :110–116, import :237–257 and sweep :224–252 together. Require lock order and real process scope; no A-03 change.

### Dispatch check — 44

- D-075, 9d89979, roster and WP-12-10; 100cc1d last code history for pruner and scheduler fixture. Prompt 39 red tests frozen; 38 isolated backend proof. Static only. RetentionPruner:117–129 housekeeping depends on OlderThan; :162–198 combines age and count differently from count alone. Check callers before choosing any policy boundary. No production release.

### Dispatch check — 26

- Roster D-068, D-073, WP-12-12 grants :1484,1486 at 205a84d. 78991a4, 4c0e3bd, b1f76f6; clean MarTech folders and both new paths absent. 41 read-only; 37 released.
- AnalyticsTaggingSurface:158–199 has no selected visit. Derive labels from recorded outcomes per CR-035, not from commands. Prove keyboard selection, missing state, no stale success. No route, DTO, parent, shared or plugin edits. Stop at source ambiguity.

### Dispatch checks — 38, 37 rework and 41

- 78991a4, roster, index and WP-12-10/14 current grants; no changed plan since reread. 72a3f04 fixture checkpoint green. Prompt 38 clean-tree exception ONLY for frozen untracked prompt 40 test (excluded by filter). Prompt 37 resume only the two returned edits. O-008 unrelated. No host.
- SchemaCatalog.Baseline:347 vs RetentionPruner:106–108; verify rollback for active and reversed links, not a fix. RecoveryView:136–146 can turn malformed HTTP success into empty. 41 traces AnalyticsController:93–105 and :147–225; no edits.
- 38 stop at reproduction; 37 test invalid payload distinct from [] and offline, recheck producer mapping. No purge/restart work. Independent first-hit review static only until backend released. Stop outside grants.

### Dispatch checks — 40 and 30

- Index and phase WP-12-10/12 reread at 9f15662. 72a3f04 repository prerequisites clean; sweep test absent. 4c0e3bd, b1f76f6, 711ee15 cell paths clean. D-072/073, catalogue A-01/02/12, coverage review and retention gate apply. No live host.
- 40: RetentionPruner:229–251 snapshots before enumeration; CompressedContentStore:49–65 publishes before indexing. 30: ContainerInventory:195–209 potential clipping per independent review, not measured. No API changes.
- 40 prove surviving file readability under deterministic interleave; stop on reproduction. 30 verify geometry constraints first, test large counts; no visual acceptance from DOM. Stop outside scope. Recovery review static only while slots occupied.

### Dispatch check — 39

- WP-12-10 scheduling tests phase:1341, roster and 82cee52; clean scheduling paths since 100cc1d. Independent client review reruns repository only, no shared source. Hold backend execution until release.
- Scout confirmed ScheduledAuditService:231,506 and RetentionPruner:197–198. 02/03 §9.5 requires last ten, not a minimum combined with age. Existing ScheduledAuditServiceTests:408–409 checks runs, not audits.
- Temporary real service + SQLite: one old within ten must survive, eleventh recent outside ten must go. Stop after reproduction. No scheduler or policy changes. Independent first-hit review queued for backend slot.

### Dispatch check — 37 and independent reviews

- Roster, phase WP-12-14, 4a7be95 test grants validated, RecoveryView clean since 8987f04. DiagnosticsController:46–54 vs RecoveryView:93,227–243. Check IPC precedence, pathless REST display; stop at wire change or shared cause. No plugin changes.
- 72a3f04 verified SDK 10.0.404 cf-astra-archive-link; client results above. 5dbd780 first-hit tests approved as test-only: independent Astra 5/5 focused, coordinator cf-astra-martech-verify SDK 10.0.404 109/109 MarTech. Follow up with a valid non-network target instead of `dom` (:178), platform timestamps out of order and saved configuration. No capture-clock, visit isolation or fixture proof.
- **Data-loss risk; no live scheduler:** EngineServicesModule:655–682 → SchedulingOptions:27 → ScheduledAuditService:506 applies global 90-day OlderThan → RetentionPruner:147–198 selects whole audits without last-ten protection (02/03:20–21). Reproduce separately on disposable data; do not simply unblock FK deletes. No project-data changes.

### Dispatch check — 36

- Roster and WP-12-10 at 4a7be95. Read production only; concurrent client test changes are not proof. No builds or edits.
- ClientsSurface:145–247 component boundary vs project-level persistence: verify transitions, reload, isolation and actual UI-08 reachability. Stop on missing authority.
- Prior scout returned static evidence: SuppressionsController:61 passes URL pattern into FindingScope, SuppressionMatcher:44–46 compares URL IDs and compares scope to rule key. Test two audits with distinct IDs, active and reversed, plus separate pattern case before any fix. Prune risk only when an affected URL is selected, not necessarily every prune. No production grant.

### Dispatch check — first-hit tests and suppression trace

- Roster, D-073 and phase WP-12-12 at 0ca18be. Fresh Astra approved 469f79f and 428b721 linked to 24408ed, independent SDK 10.0.404 MarTech 104/104. Backend released; MarTech tree clean. No production timeline integration.
- 2.5 cf-first-hit, backend, new MarTech/FirstAnalyticsHitTests.cs only: ConsentModeAnalyzer:71–87 vs 131–137 selects from all recognized hits before marker filtering. Require real analyzer with custom and built-in hits, negative controls, no legacy verdict lock. Stop at source issue.
- Flash read-only suppression trace: 04/01:113 across audits vs SuppressionMatcher:44, FindingSuppressionService:110. Check remapping, inactive rows, rollback and observability, no implementation. No deleting or broadening preferences.

### Dispatch check — 35 and test-only grant

- Roster, D-070/074 and queue at 428b721: 34 returned. 35 traces draft vs saved evaluator, no edits. Stop on missing authority. Review of 27 and 28 correction holds backend run slot.
- WP-12-10 client/archives phase:1323–1356; three repository test paths only added to ownership, check_buildplan PASS no overlaps. History 100cc1d, interrupted changes only in two harness files. No production grant.
- After clients and backend slots release, coordinator to add the project association only to ProjectArchiveTests:276–285; run whole repository suite, check CRUD, archive and provider coverage. Do not restart stopped builder or weaken expectations.

### Dispatch check — 34 and consent scout return

- Roster, queue and WP-12-14 quarantine through 1815378: investigate TS2352 at RecoveryView:93 only. No implementation, host run or plugin work.
- Compare producer/consumer and quarantine diff. Stop on unavailable source. Report missing evidence, not a cast workaround.
- 33: AuditExecutionEngine:3657,3686–3695 derives timing with a header delay, not request-send ordering. Verify recorder source and ConsentStateProvenance:152–184 before use. Contrary to the broad scout claim, state names **are** present in metric dimensions via :2001,2015–2022; same-visit timestamps and failed vs unknown actions are not thereby proven. Baseline artifacts restored at :2025–2028. Require navigation isolation, completeness/truncation signals, independent custom `/collect` recognition and platform evidence. No platform observation means insufficient, not an invented event.

### WP-12-10 — clients dispatch and dictionary escalation

- Rechecked phase:1335–1347, roster, settings tree clean and clients history cae3039. Dictionary independent review PASS 0d6c691 (22/22 rerun); slot released to cf-wp10-clients, only settings/clientsSurface.test.tsx.
- ClientsSurface:145–247 keys editor by project and saves overrides; two existing tests do not switch projects. Verify stale A cannot affect B, detach via B with null client id, distinguish inherited vs explicit empty. Stop on production fault. Settings Vitest + build; no mount claim.
- **D-066/D-072 source defect, not a frontend fix:** 04/02 §7.8:20–21 requires per-language accepted words. UserDictionaryLiveSync:37–39 drops language, ContentQualityAnalyzer:129–131 supplies one collection, HunspellSpellingChecker:64–90 skips any match. Static evidence; independent review and coordinator agree. Obtain Host/Execution + ContentQuality and associated test grants before repair. Prove the token is initially flagged in both supported languages, suppress only in A, preserve B, restart and remove to restore A. Include preferred-language fallback. No product decision to make accepted words global. UI-21 and fixture proof remain open.

### Dispatch check — 33 and dictionary review

- D-073, phase:1442–1481 and 24408ed approved comparator only. Scout 32 returned. 33 has no build or edit slot.
- Legacy ConsentModeAnalyzer:131–140 cannot prove first independent event selection. Locate same-visit provenance and clock limits before integration. Stop at missing evidence.
- WP-12-10 dictionary return 0d6c691: 22 settings tests and Vite pass reported, both response orders. Independent review owns settings rerun. Builder reports separate typecheck failures pluginManager:131 (January hold) and RecoveryView:93; no production changes.

### Dispatch check — 32

- Roster, queue and phase:1345 at 4d4bf08: 29 returned, WP-12-10 writer restricted to dictionary tests, WP-12-16 mounting held.
- Trace UI-07 per-project totals; 29 also questioned URL-scoped suppression references during RetentionPruner deletes. Hypothesis only.
- Verify actual FK migrations and isolation boundaries statically. Stop before execution or edits; report missing contracts rather than designing a cleanup policy.

### Dispatch check — 27 and independent review of 28

- Phase:1442–1481, D-073, roster and MarTech history through 24408ed. 28 returned, no directory-key files in status. Hold 26/30 while 27 owns WP-12-12. Reviewer read-only, no shared builds.
- New scope CR-035 §2, independent of timing and current D-072 route defect. Verify normalized audited URL source, not HTML canonical. Review 24408ed separately against approved §1.
- Prove escaped segments and origin boundaries before any aggregation. Stop if producer loses precision or grant insufficient. No new persistence, contract or capture use.

### Dispatch check — 29 retry

- Roster and live desk at 8d2bb9e: 31 returned; both build slots reserved elsewhere. D-070/074 investigation only, no new workpiece or writes.
- ScoringRecomputeCoordinator:62–66,101–144 separates flags and score writes; first attempt supplied no evidence.
- Identify transaction escapes, provider differences and rollback tests. Stop before execution, unavailable sources or 30 minutes.

### WP-12-10 dispatch — dictionary and 31

- Rechecked phase:1289–1347, index:105, roster, open handoffs, D-070/073/074 and clean settings paths through 80a0432. Archive review returned; cf-wp10-dictionary has the frontend slot. No second writer for this workpiece.
- Only `app/tests/frontend/settings/userDictionarySection.test.tsx` (single test :6). UserDictionarySection:22–35,60–96 handles stale responses and last-page removal. Flash separately investigates schedule recurrence per phase:1347; no edits.
- Verify filtered paging after deletion, stale replies and failure feedback with real client, settings Vitest and Vite build. Report any production defect without expanding grant. No fixture or contract changes. Keep 26, 27 and 30 on hold until 28 releases WP-12-12 and relevant slots are free.

### Dispatch check — 28 only

- Rechecked phase:1442–1481, index:105, roster, D-072/073, open coverage handoff and Git through f3109b9 (MarTech history e8688b6); separate red API regression and repository fixture files are off limits. No other WP-12-12 writer. Hold 26/27 during assignment.
- New scope CR-035:43. ConsentModeAnalyzer:138–140 assigns ties to legacy consent-before-tags; do not reuse or alter it. This slice is only the timeline comparison.
- Can caller evidence be required without changing contracts? Require absent/tied/partial/incomparable/mixed-visit cases and MarTech tests; stop on missing prerequisites or need for outside edits. No capture or mount claim.

**Common packet for 26–28 (part of each brief).** Serial slices of the existing WP-12-12 claim, not three new workpieces. Read `buildplan/ROSTER.md`, `buildplan/BUILDER-BRIEF.md`, `buildplan/AGENT-INSTRUCTIONS.md` §§5–7, `buildplan/index.yaml`, the entire WP-12-12 entry in `buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml` (including its context, deliverables and verification), then those context files, CR-035 and §10.2. D-072 linked API/grid corrections remain open (above); do not build on them. Confirm `git status --short` and `git log -3 --oneline -- <granted paths>`; require new files absent, unchanged prerequisites, free slot and explicit assignment. If uncertain return a blocker, not edits. No parallel WP-12-12 writers. No shared contracts, schema, mounting, existing file edits, snapshots, installs, fixture runs, owner projects, ledger or Git writes. Return changed paths, exact commands/exits/counts, integration point and unknowns. Three failures of one check, 30 minutes without progress, conflicting evidence, ambiguity or outside fault → stop and report immediately at that threshold. No workaround. No self-approval. Focused proof only; full YAML commands, governance, linked fresh review, actual producer→consumer conformance and mounted fixture proof still required before closure.

Backend slot: from `app` set `$env:CF_AGENT_ID` to the exact assigned session name above before **every** dotnet command, require `dotnet --version` = 10.0.x. Run `dotnet test tests/CrawlForge.Intelligence.Tests --filter FullyQualifiedName~MarTech` and confirm new cases actually ran. Frontend slot: from `app/src/frontend` run `npx vitest run ../../tests/frontend/martech` then `npm run build`. No cross-slot builds.
