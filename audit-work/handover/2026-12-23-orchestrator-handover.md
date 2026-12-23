# Orchestrator hand-over: 2026-12-23 (wave-12-V3) — updated ~11:55 local, owner rulings D-070/D-071 + interruption recovery

Start here, no chat history. Orchestrator `alibaba / qwen4-max`; when credits run out `tencent / kimi-k3.1-pro` takes over (change harness default model; scout fallback then `tencent / glm-5.4`). **`buildplan/ROSTER.md` wins over this file.** Replaces `2026-12-14-orchestrator-handover.md` for state; its "Known traps" still apply.

**Budget: Alibaba credits nearly finished; plan ends 2026-12-28.** Work from this page + subagent summaries. No building/testing/gates/diff-review/long reads in the lead session. Every dispatch passes explicit provider/model. **SubQ/Savant NOT used.** Cap **3** builders; run together only when files don't overlap; contract changes serialized. Temporary line-up to use expiring plans; **review 2026-12-28** (ask owner for next line-up before any new workpiece on/after that date; until answered only continue open jobs on active plans). LongCat+Alibaba end 2026-12-28; Tencent 2027-01-01. Don't rush/close early.

## OWNER RULINGS — recorded as D-070 + D-071 (decisions-log.md)

- **CR-034 APPROVED** with mods: (a) Search performance is **phase-14** (CAP-H-181/182, CAP-C-081): walker opens/proves the other **18** UI-16 surfaces, reports Search performance "not yet delivered, phase 14", NEVER a pass; phase 14 adds it. (b) **Templates = new build, AFTER the corrective workpiece's template fix.** (c) §8.1 rule-test Run button **moved to the corrective workpiece**. CR-034.md updated to approved (uncommitted).
- **Annex:** INCLUDE NgramTopicalPanel + AnalyticsCoveragePanel; EXCLUDE ExplorerHost + QueryBuilderPanel from 16 (corrective WP may use QueryBuilderPanel for the Issues filter).
- **Corrective workpiece (D-070):** the 6 product defects + moved rule-test Run button → ONE workpiece, completed **before** WP-12-16; **16 now depends on it**. Split into small builder sessions, NO overlapping files: LongCat single-layer, minimax-m4 cross backend/API/UI. Saved segments: corrective makes each report surface ACCEPT the segment; 16 connects it in the shell. Preview route + real score recompute need new API contracts → **one CR (CR-036)**, owner approval before building.
- **CR-035 authorized for drafting** (owner approval before building): consent timeline (persist ConsentStateJson + capture-time source; consentTimeline wire), directory-coverage aggregate route/member, tag placement on AnalyticsTagWire, **+ §14.6 settings**: custom beacon patterns form, primary container override, dataLayer JSON schema.
- **CR-033 APPROVED** (CR-033.md updated; commit with the re-lock when green).
- **Re-lock rule 6:** brief allowed one file; before committing the four-capture re-lock, LIST what changed in EACH file and WHY; commit ONLY if every difference is explained by approved work; else revert + report.
- **WP-12-16** starts after WP-12-10/12/13/14 **and the corrective workpiece** are done; January completion fine. Builder minimax-m4 (fallback kimi).

## Done

- Ledger: WP-12-10/12/13/14 `in_progress` (13 un-blocked; main.ts wiring stays with 16, close only when proven). index counts 14/4/0/52/0. Nothing closed. Claims: 12-12 minimax, 12-14 LongCat (started 2026-12-23).
- D-069 (V2 mounts→16), D-070, D-071 recorded.
- Checkpoints: `f08d5f3` pre-V3/coordination/ledger; `cae3039` WP-12-10; `296a8b5` WP-12-12; `8d16797` WP-12-13; `6496dbb` WP-12-14; `711ee15` WP-12-12 container inventory. HEAD `711ee15`. Fixture `results/` (11 folders) left untracked.
- V2 wiring review (Astra) CHANGES-REQUESTED; **key SOUND**; extras all 10 scout-confirmed (`coordination/2026-12-23-astra-extras-confirmed.md`); folded into CR-034 §8 / corrective WP.

## Interruption recovery (~11:4x session dropped; verify disk before repeating)

- **build-wp12-14 (LongCat)** — work LANDED on disk, comprehensive (HubEventMetricRecorder.cs, SemanticJobProgressRelay fix + SemanticJobProgressRelayTests, MinidumpCrashHandler/NativeMethods + NativeFaultHandlerTests, recursive recovery-service, RecoveryView.tsx UI-24, CommandPalette/CompactAction, windowedCache≤20, main.ts CSP, bridge IPC, App.tsx recovery route; grants G1–G6 used). **Report LOST, uncommitted.** Agent inactive → WAKE to re-send report + confirm completion (no new backend edits unless a priority item is genuinely unfinished). Then checkpoint commit (exclude stray `app/tests/CrawlForge.Host.Tests/.HubEventMetricConformanceTests.cs.*.tmpdir/`), Astra review, then LongCat → frontend-failures.
- **build-wp12-12 fix** — Astra CHANGES-REQUESTED (3 UI findings below); fix message lost (martech files clean). Agent inactive → WAKE with fix instructions.
- **scout-wp13 (kimi)** — report LOST. Inactive → WAKE to re-send one-page report. Then brief → build-wp13 on kimi NEW session.
- **contract-relock (minimax)** — reverted clean; CR-033 approved+uncommitted. Backend sources now stable (12-14 done editing) → quiet window available. Inactive → WAKE to re-run with rule 6 + retry-on-truncation.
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
| WP-12-12 (partial: container inventory; 2 views blocked on CR-035) | `711ee15` | `reports/phase-12/WP-12-12-REPORT.md` | `reviews/2026-12-23-wp-12-12-review.md` | CHANGES-REQUESTED — fix dispatched (minimax); entry stays |
| WP-12-14 (work on disk, report lost) | pending | lost — recovering | pending | confirm completion → commit → Astra |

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
