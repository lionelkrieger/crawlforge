# Pre-V3 governance and lean-context pass

| Field | Value |
|---|---|
| Date | 2026-12-15 |
| Owner decision | D-068 (Lionel, 2026-12-15) |
| Scope | Documentation-only subset of the first pre-V3 pass ("governance and lean context") |
| Executed by | DSH session (`lead`), not a Claude Code session |
| Not touched | `app/` source, any product requirement, acceptance criterion or `done_when` |
| Checks | `check_buildplan.py` PASS (exit 0); `check_traceability.py` PASS (exit 0) |

D-068 sets up a pre-V3 pre-phase in three passes run by Claude Code sessions outside DSH. This session performed only
the documentation part of pass 1 (G-01..G-08, G-10, G-11 and AH-01, AH-04, AH-26). The remaining items are left for the
later passes; nothing here changes a requirement's meaning.

## Commits

| Commit | Contents |
|---|---|
| `7fceda8` | D-068 recorded in `audit-work/decisions-log.md`, alone |
| `4726fc2` | `AGENT-INSTRUCTIONS.md` v2.3, `ROSTER.md`, the two history files, phase-12 YAML header |
| `94d2ab2` | Lean context: `AGENTS.md`, `CLAUDE.md` shim, `BUILDER-BRIEF.md` |
| `d678c55` | Hand-over single-sourcing (roster pointer, README, O-007) |
| `b841b31` | `.gitignore`: vendored `node_modules` trees under `audit-work/` |
| this commit | This report and the two review documents as inputs |

## Governance review items (G-01 to G-12)

| Item | What changed and where |
|---|---|
| G-01 | Done. The amendment-record cell was moved verbatim to `buildplan/history/AGENT-INSTRUCTIONS-amendments.md` (verified byte-for-byte equal to the old cell); the manual is v2.3 and its control row now points to that file and the decisions log. |
| G-02 | Done. `AGENT-INSTRUCTIONS.md` §10.5 now states one current rule per topic: the D-045 "Savant not used after 2026-12-13" statement is gone (D-067 re-admits Savant), and the orchestrator tier is orchestration/review only, with no building, fixing or gate-running in its own session. The superseded prose is preserved verbatim in `buildplan/history/ROUTING-HISTORY.md`. |
| G-03 | Done. `buildplan/ROSTER.md` (55 lines) is the single mutable roster: roles, current models, fallbacks, parallelism cap 2, V3/V3W assignments and a change log. §10.5 points to it. D-068 makes roster changes owner instructions applied to that file, no D-number. |
| G-04 | Done. `buildplan/history/ROUTING-HISTORY.md` holds the old §10.5 body and the phase-12 YAML header routing block, both verbatim (checked programmatically). The YAML header now points to `ROSTER.md`; the 2026-12-14 hand-over points there too. `index.yaml` `max_parallel_agents` is documented in ROSTER as a ceiling. |
| G-05 | Done. Both "CR-001…CR-018 applied" statements now point to `architecture/changes/INDEX.md` (§1, line 39; §3 item 5, line 151). |
| G-06 | Done. §5.3 item 4 requires the close report to name each `done_when` clause and the evidence that proves it (file path or result folder), and forbids dismissing a clause as "not a criterion". |
| G-07 | Done. The §5.5 slice-gate procedure now explicitly closes every acceptance criterion whose surface the slice gate proved (as §8 allows), recording the criterion IDs in the gate report and on the ledger rows. |
| G-08 | Done. The §10.5 recording rule keeps provider/model, review rounds, finish tier and wall time; the token/credit fields are removed; plan usage is reported at wave gates from the owner's plan dashboards. The old V1 cost-table bullet is in history. |
| G-09 | No change. The review itself recommended keeping these gate commands (consider caching only); not part of this pass. |
| G-10 | Done. §10.5 names `audit-work/handover/` as the one canonical hand-over location and requires open owner items to be logged in the decisions log. `audit-work/handover/README.md` points to the historical hand-over left in `audit-work/coordination/`; no hand-over files exist under `app/`. O-007 logs the open D-066(a) item. |
| G-11 | Done as far as the repository allows. Root `.gitignore` now names the two vendored trees and the `AGENTS.md` excluded-folders line names them. They were already untracked and locally ignored, so `git rm -r --cached` had nothing to remove (see "Stopped / deviations"). |
| G-12 | Not in D-068's G-01..G-11 scope. No manual change; `ROSTER.md` records the brief preparer (Savant, fallback hy4) and the D-067 text is preserved in history. |

## Harness optimisation items named by D-068

| Item | What changed and where |
|---|---|
| AH-01 | Done. `AGENTS.md` is the canonical root map (59 lines, under 100) carrying the old `CLAUDE.md` content; `CLAUDE.md` is now `@AGENTS.md` plus the Claude session profiles (6 lines). No duplicated paragraphs. |
| AH-04 | Done. `AGENTS.md` carries the precedence sentence: for descriptive documents the existing code wins and the document is corrected; for `architecture/`, `buildplan/` and the register the specification wins and the code is fixed. |
| AH-13 | Not in this pass. D-068 assigns it to a later Claude Code pass (gates and deterministic judges). |
| AH-20 (part) | Not in this pass. The part assigned to the pre-V3 passes belongs to the later passes; no worktree change was made. |
| AH-22 | Not in this pass (later pass: CI invoking the existing gates). |
| AH-23 | Not in this pass (later pass: stale pinned Host DLL in the bench harness). |
| AH-24 | Not in this pass (later pass: non-deterministic conformance snapshots). |
| AH-25 | Not in this pass (later pass: brittle count baselines). |
| AH-26 | Done (documentation part). `buildplan/BUILDER-BRIEF.md` (109 lines) is the compact builder brief with section references and a "manual wins" header; §5.1 item 4 now puts it in the dispatch packet instead of the full manual. |

## Sizes before and after

| File | Before | After |
|---|---|---|
| `buildplan/AGENT-INSTRUCTIONS.md` | 407 lines / 61,935 bytes | 398 lines / 52,520 bytes |
| `buildplan/BUILDER-BRIEF.md` | absent | 109 lines / 11,917 bytes |
| `AGENTS.md` | absent | 59 lines / 5,940 bytes |
| `CLAUDE.md` | 57 lines / 5,223 bytes | 6 lines / 272 bytes |
| `buildplan/ROSTER.md` | absent | 55 lines / 4,148 bytes |
| `buildplan/history/ROUTING-HISTORY.md` | absent | 47 lines / 8,819 bytes |
| `buildplan/history/AGENT-INSTRUCTIONS-amendments.md` | absent | 5 lines / 6,518 bytes |

## Stopped / deviations

- **G-11 premise did not hold.** `git ls-files` shows no tracked `node_modules` anywhere in the repository; the two trees are already ignored by `audit-work/reports/runtime-probe-2/tools/.gitignore` and `audit-work/history/runtime-probe-1/.gitignore`. `git rm -r --cached` therefore had no pathspec to act on (`git ls-files --error-unmatch` fails). Explicit root `.gitignore` entries were added instead; the files stay on disk. No files were deleted.
- **Gate-runner model is not recorded anywhere.** D-067(e) says only that a dispatched subagent runs gates/tests and reports a summary plus evidence paths, so `ROSTER.md` states that honestly instead of inventing a model.
- **No V3 `assigned_agent` values exist in the phase-12 YAML.** All V3/V3W workpieces are `pending` and carry no `assigned_agent`, so there was nothing to reconcile against `ROSTER.md`; the field is written at dispatch from the roster.
- **Excluded-folders line is now in `AGENTS.md`.** STEP 5 named `CLAUDE.md`, but after AH-01 `CLAUDE.md` is a shim and `AGENTS.md` is canonical, so the line was updated there.
- **Commit grouping was extended.** Beyond the four named groups (decision; manual and roster; lean context; gitignore), two commits were added: hand-over single-sourcing (G-10) and this report.
- The two 2026-12-15 review documents were untracked inputs; they are committed with this report so its references resolve. The pre-existing untracked fixture-acceptance result folders under `app/` were left untouched.
