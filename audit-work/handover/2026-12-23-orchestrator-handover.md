# Historical hand-over: 2026-12-23 (wave-12-V3)

Superseded: use `buildplan/ROSTER.md` and `audit-work/coordination/00-QUEUE-INDEX.md` for current routing and state. Do not replay these recovery instructions.

Start here, no chat history. Orchestrator `alibaba / qwen4-max` (~2,000 credits, ~2.5 h left at 12:07). **NO fallback coordinator** — when credits run out the OWNER continues from this hand-over + the brief queue **`audit-work/coordination/00-QUEUE-INDEX.md`**, starting LongCat sessions one brief at a time. **`buildplan/ROSTER.md` (changed 12:10) wins over this file.** **Tencent is USED UP — never dispatch to any `tencent` model.** Replaces `2026-12-14-orchestrator-handover.md` for state; its "Known traps" still apply.

**Budget: Alibaba credits nearly finished; plan ends 2026-12-28.** Work from this page + subagent summaries. No building/testing/gates/diff-review/long reads in the lead session. Every dispatch passes explicit provider/model. **SubQ/Savant NOT used.** Cap **3** builders; run together only when files don't overlap; contract changes serialized. Temporary line-up to use expiring plans; **review 2026-12-28** (ask owner for next line-up before any new workpiece on/after that date; until answered only continue open jobs on active plans). LongCat+Alibaba end 2026-12-28; Tencent 2027-01-01. Don't rush/close early.

**Standing checkpoint rule (owner 2026-12-23): checkpoint a builder's work as soon as it returns OR is interrupted, before anything else.**

**General builder rule (D-072): if the real fault is outside your files, STOP and report it (exact file:line); do NOT cover it with interface wording.**

## ROUTING — owner instruction 12:10 (Tencent finished)

Tencent is used up (expected); every tencent dispatch AUTH-403s. **LongCat (`longcat / LongCat-2.5-Preview`) does ALL scouting and building, cap 3 sessions (scouts included); never leave it idle — skip to the next job if one is blocked.** Astra (`chatgpt / gpt-6.3-astra`, high) reviews; stand-in none (finished work waits in Awaiting); tie-breaker = owner. **No fallback coordinator** — owner continues from the brief queue. **Held for January:** WP-12-16 (all wiring/mounting/walker) and WP-12-13 sandbox SECURITY. LongCat may do WP-12-13 discovery + contract parts. **Partial sandbox edits in `2b0ae0b` are unfinished and UNSAFE to rely on.**

**FIRST PRIORITY / deliverable: the brief queue in `audit-work/coordination/`** (`00-QUEUE-INDEX.md` + numbered prompt-16…25), each a complete autonomous LongCat brief (exact files, confirmed facts file:line, build steps, test commands, finish check, stop rule). Written: 16 re-lock, 17 wp14-finish, 18 wp12-coverage, 19 wp13-discovery-contract, 20 corrective-export, 21 corrective-evaluator-template. Pending scout facts: 22 corrective-segment, 23 corrective-typedfilter, 24 wp10-parts, 25 frontend-failures. CR-035/036 items join once owner approves. Running order + parallelism in the index.

In flight: **Job 1 re-lock COMMITTED `7093edb`** (20/20, 124/96/0; per-file rule-6 justification confirmed → D-071 explanation PROVEN; CR-033 committed). Jobs 2 (wp14-finish) + 3 (wp12-coverage) dispatched (parallel, non-overlapping). scout-frontend-corrective running → jobs 22/23/25. CR-035/036 drafted, presented to owner for approval (INDEX rows + draft commits pending). Job 9 (Archive UI) ready, waits a slot. WP-12-14 G9 `853c029`, IPC `13de270`; items 2/3 done, G7/G8 + gate = job 2.

## OWNER RULINGS — recorded as D-070 + D-071 (decisions-log.md)

- **CR-034 APPROVED** with mods: (a) Search performance is **phase-14** (CAP-H-181/182, CAP-C-081): walker opens/proves the other **18** UI-16 surfaces, reports Search performance "not yet delivered, phase 14", NEVER a pass; phase 14 adds it. (b) **Templates = new build, AFTER the corrective workpiece's template fix.** (c) §8.1 rule-test Run button **moved to the corrective workpiece**. CR-034.md updated to approved (uncommitted).
- **Annex:** INCLUDE NgramTopicalPanel + AnalyticsCoveragePanel; EXCLUDE ExplorerHost + QueryBuilderPanel from 16 (corrective WP may use QueryBuilderPanel for the Issues filter).
- **Corrective workpiece (D-070):** the 6 product defects + moved rule-test Run button → ONE workpiece, completed **before** WP-12-16; **16 now depends on it**. Split into small builder sessions, NO overlapping files: LongCat single-layer, minimax-m4 cross backend/API/UI. Saved segments: corrective makes each report surface ACCEPT the segment; 16 connects it in the shell. Preview route + real score recompute need new API contracts → **one CR (CR-036)**, owner approval before building.
- **CR-035 authorized for drafting** (owner approval before building): consent timeline (persist ConsentStateJson + capture-time source; consentTimeline wire), directory-coverage aggregate route/member, tag placement on AnalyticsTagWire, **+ §14.6 settings**: custom beacon patterns form, primary container override, dataLayer JSON schema.
- **CR-033 APPROVED** (CR-033.md updated; commit with the re-lock when green).
- **Re-lock rule 6:** brief allowed one file; before committing the four-capture re-lock, LIST what changed in EACH file and WHY; commit ONLY if every difference is explained by approved work; else revert + report.
- **WP-12-16** starts after WP-12-10/12/13/14 **and the corrective workpiece** are done; January completion fine. Builder minimax-m4 (fallback kimi).
- **D-072 (WP-12-12 coverage):** `b1f76f6` UI change is a workaround, not a fix. AFTER re-lock committed → minimax-m4 narrow grant (`AnalyticsController.cs` + focused API tests): coverage route counts only distinct detected URLs that are indexable (same pages both numbers); remove 10k-cap effect on counts or report why not; response shape unchanged; test indexable+noindex tag and >10k-URL audit. Then simplify Coverage column to percentage + "X of Y indexable pages" (remove "API-reported"/disclaimer/badge; keep "No indexable pages"/multi-vendor/filter-miss). Both parts → Astra together. CR-035 directory coverage counts pages the same way. Brief: `coordination/prompt-15-minimax-wp-12-12-coverage.md`.

## Done

- Ledger: WP-12-10/12/13/14 `in_progress` (13 un-blocked; main.ts wiring stays with 16, close only when proven). index counts 14/4/0/52/0. Nothing closed. Claims: 12-12 minimax, 12-14 LongCat (started 2026-12-23).
- D-069 (V2 mounts→16), D-070, D-071 recorded.
- Checkpoints: `f08d5f3` pre-V3/coordination/ledger; `cae3039` WP-12-10; `296a8b5` WP-12-12; `8d16797` WP-12-13; `6496dbb` WP-12-14; `711ee15` WP-12-12 container inventory. HEAD `4931f28`. Added `8987f04` WP-12-14 checkpoint (unverified, report pending) + `4931f28` D-070/D-071 records/CR-034 approval/reviews. Fixture `results/` (11 folders) left untracked.
- V2 wiring review (Astra) CHANGES-REQUESTED; **key SOUND**; extras all 10 scout-confirmed (`coordination/2026-12-23-astra-extras-confirmed.md`); folded into CR-034 §8 / corrective WP.
- **WP-12-12 built scope APPROVED** by Astra (container inventory; fix `b1f76f6`, addendum `b9779f2`). BUT owner D-072: the coverage UI change is a workaround — source fix pending (minimax after re-lock; prompt-15), then frontend simplification, both → Astra together (new Awaiting entry on return). Workpiece stays `in_progress`: coverage source fix + timeline/directory views pending **CR-035**, mount pending WP-12-16.

## Interruption recovery (~11:4x session dropped; verify disk before repeating)

- **build-wp12-14 (LongCat)** — work LANDED on disk, comprehensive (HubEventMetricRecorder.cs, SemanticJobProgressRelay fix + SemanticJobProgressRelayTests, MinidumpCrashHandler/NativeMethods + NativeFaultHandlerTests, recursive recovery-service, RecoveryView.tsx UI-24, CommandPalette/CompactAction, windowedCache≤20, main.ts CSP, bridge IPC, App.tsx recovery route; grants G1–G6 used). **Report RECOVERED (`reports/builder-returns/WP-12-14-2026-12-23.md`); checkpointed `8987f04`.** Items 2/3 done, scoped tests exit 0 (Host 69/69, Security 95/95, electron tsc, frontend build, vitest 14/14+16/16); full phase gate NOT run. Items 1/4 have 4 ungranted wiring gaps → **grants G7–G9 issued** (G7 SqlRepository.cs + CompressedContentStore.cs for db_operation_duration_seconds/content_store_bytes; G8 CrawlForgeBackend.cs:152-163 call InstallCrashHooks; G9 preload.ts:39-56 + main.ts:380-383 recovery IPC handlers **+ payload-inventory.json (add the 2 recovery channels; IpcCatalog test must pass)**). Builder finishing with contention guard: electron G9 first, backend G7/G8 only after "backend free" (re-lock committed). Then full gate → checkpoint → Astra → LongCat frontend-failures. Stray .tmpdir already gone.
- **build-wp12-12 fix** — Astra CHANGES-REQUESTED (3 UI findings below); fix message lost (martech files clean). Agent inactive → WAKE with fix instructions.
- **scout-wp13 (kimi)** — report RECOVERED. **build-wp13 DISPATCHED** (kimi NEW session, 3rd builder slot). Remaining within owned_paths: security/lifecycle (hook ACK/timeouts + 3-failure quarantine, integrity re-consent, immediate revocation via host/frame rebuild, grantNetwork manifest-ref restriction, frame event.source===parent); discovery determinism (scanner sort, prefilter spec ids/semver/description/engine); §6.4 contract (app.getInfo/api.get/hub.subscribe/storage/log, dashboard-summary completion payload, onLoad before tab-strip); PluginLifecycleConformanceTests + real producer→consumer. main.ts/preload/store/App.tsx/shell stay with 16; not closed until 16 proves wiring. Builder checkpoints own work + progress notes.
- **contract-relock (minimax)** — run D (quiet window): four captures VERIFIED CLEAN, per-file rule-6 justification confirmed (48 ins/4 del, all WP-12-12 §14.2 dataLayer notice; +131 notice/analyticstagging counts). Live suite green incl. full 138-row main-audit-urls crawl; sweep 124/96/0. BUT sole failure `PayloadInventoryTests.IpcCatalog_MatchesFrozenBridgeAndPreload` (expected 9, actual 11): checkpoint `8987f04` added crawlforge:open-directory + crawlforge:recovery-report to bridge.ts without updating `inventory/payload-inventory.json`. Reverted per rule; CR-033+INDEX uncommitted. **Re-run after build-wp12-14 completes G9 + inventory update** (extended grant), then commit 4 captures + CR-033 + INDEX. Evidence: `%TEMP%\cf-relock-evidence-runD-20261223-120010`, `cf-relock-runD.log`.
- **draft-contract-crs + scout-corrective** — DIED (unavailable). RE-DISPATCHED fresh (minimax CRs; kimi corrective scout). CR-035.md/CR-036.md do NOT exist yet.

## WP-12-12 — Astra CHANGES-REQUESTED (review: reviews/2026-12-23-wp-12-12-review.md)

Built scope = container inventory (711ee15). 3 UI/test fixes within martech owned_paths: (1 HIGH) coverage cell ContainerInventory.tsx:193-203 claims "X of Y indexable pages" but AnalyticsController.cs:133-155 counts detected vs indexable over separate capped inputs (false 100%/"2 of 1") — qualify, separate counts, disclose, flag contradictions; (2 MED) vendor join :114-125 drops all but alphabetically-first vendor — keep all; (3 MED) filter miss :284-286 claims whole audit empty — distinguish no-match vs empty. Blocked views (timeline/directory) stay omitted pending **CR-035**. Omission justified. Fix → Astra checks fix only.

## Next, in order

1. Recover agents (above). Confirm 12-14 complete → checkpoint commit → Astra.
2. contract-relock quiet-window re-run: re-apply 4 candidates from `%TEMP%\cf-relock-candidate-20261223-112510`; **rule 6 per-file diff justification**; final normal pass green (exit 0, 20/20, 124/96/0); retry ≤5× on contention-truncated crawl (main-audit-urls.json row count < baseline = D-065 flake, NEVER relax); genuine delta → revert. Commit 4 captures + CR-033 + INDEX only when green.
3. After re-lock committed: scout WP-12-10 (kimi) → build minimax NEW session today; its contract changes AFTER re-lock.
4. WP-12-13: scout report → brief → kimi builder, own owned_paths only; main.ts stays with 16; not closed until 16 proves wiring.
5. Corrective WP: scout plan (ID/scope/sessions/grants) → owner confirms ID/scope; CR-036 (preview+recompute) → owner approval; items not needing CR-036 start when slots free (cap 3). Template fix (item 5) gates Templates.
6. CR-035 → owner approval → then build 12-12's blocked views (minimax) → Astra.
7. frontend-failures (D-067(j)): LongCat after 12-14 done; assign ID/scope at dispatch (scout first; likely D-065 Tier-2 frontend full-suite failures).
8. WP-12-16: apply CR-034 §7 plan edits (owned_paths additions, dependency on corrective WP, walker 18+phase-14 note) once corrective ID assigned; add CR-034 INDEX row AFTER CR-033 commit; build minimax only after 10/12/13/14+corrective done. January OK.
9. Every NEW builder: progress note each working step (`audit-work/progress/<WP>-progress.md`) + checkpoint commit per workpiece (own work, WP ID first, Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>). In-flight builders told no commits → coordinator arranges checkpoints.
10. Update this file before credits run out.

## Awaiting Astra review (add on builder return; remove ONLY on Astra approval)

| Workpiece | Checkpoint commit | Builder report | Astra review | Status |
|---|---|---|---|---|
| WP-12-12 coverage source fix + UI simplify (both parts) | `4c0e3bd` | `reports/phase-12/WP-12-12-REPORT.md` + `progress/wp12-coverage-progress.md` | pending — Astra usage limit | done; review waits |
| WP-12-14 (items 2/3 + G9 done; G7/G8 + gate running) | `8987f04`/`853c029`/`13de270` | `reports/builder-returns/WP-12-14-2026-12-23.md` | pending | job 2 finishing → Astra |

**Astra hit its subscription usage limit (`subscription_sharing_usage_limit_exceeded`, review-wp12-coverage failed); no stand-in reviewer (glm-5.4 is Tencent, down). Finished work waits here; retry Astra when usage recovers. Keep building on LongCat meanwhile.**

## Waiting for the owner

- **CR-035 approval** (before building 12-12's blocked views + §14.6 settings).
- **CR-036 approval** (preview route + real recompute; before corrective WP builds those items).
- **Corrective workpiece ID/scope** confirmation (scout planning; D-070 rules recorded).
- Independent-review waiver scope (not in decisions log; until ruled every workpiece gets Astra).
- O-007 retroactive ui_04 walker review (names hy4, dropped).
- Phase-13 early track (`22c114f`) unmerged; D-067(k) registration step open.
- MCP metrics defect (`reports/pre-v3/audit-metric-scope-and-pagination.md`) proposed WP-13-02; nothing fixed.
- **2026-12-28 line-up review.**

## Ports/guards

47311 fixture; **47312 conformance LiveBackendFixture — check before any conformance suite, never two at once**; 9222/9223 CDP; backend via loopback handshake. Unique CF_AGENT_ID; never CF_UPDATE_SNAPSHOTS except sanctioned reviewed re-lock. Stop stale processes first. .NET 10.0.x from `app` (never 11 preview). PowerShell not Git Bash. Reviewer Astra high; stand-in glm-5.4 only at Astra limit, never 12-13/12-16/harness/walker/verdict.
