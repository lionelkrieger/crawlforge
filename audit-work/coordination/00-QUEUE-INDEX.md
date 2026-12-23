# LongCat brief queue — running order (owner continues from here; no coordinator)

Tencent is used up — **never dispatch to any `tencent` model**. All scouting/building: `longcat / LongCat-2.5-Preview`. Reviewer: `chatgpt / gpt-6.3-astra` (high). Cap **3 concurrent LongCat sessions** (scouts included). Run builders together only when files do not overlap; **contract changes stay serialized**. Skip ahead whenever the next job is blocked — never leave LongCat idle. Nobody builds from their own scouting session. Each brief = one small outcome with exact files, confirmed facts, build steps, test commands, finish check, stop rule. **Assume no coordinator is available to answer questions.**

## Global rules (every brief)
- Read `AGENTS.md` first. PowerShell, not Git Bash. From `app`, `dotnet --version` must be 10.0.x — never the .NET 11 preview, never change `global.json`.
- **D-072:** if the real fault is outside your granted files, STOP and report it (exact file:line); never cover it with interface wording.
- Write ONLY the files the brief grants. No commits unless the brief says so; when committing: subject starts with the WP/CR ID, only your files, trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`, no push, no `npm install`.
- Unique `CF_AGENT_ID` per session. Before any suite that starts `LiveBackendFixture`, check port 47312 (`netstat -ano | findstr ":47312"`); if busy wait 60 s, retry ≤10×. Never set `CF_UPDATE_SNAPSHOTS` except the sanctioned re-lock. Never two conformance runs at once.
- Leave a progress note at each working step: `audit-work/progress/<job>-progress.md`.
- Report ≤200 words: outcome, test exit codes + evidence paths, commit hash (if any), blockers (file:line). Finished work goes to Astra; the owner records approvals in the hand-over "Awaiting Astra review" list.

## Running order + parallelism
| # | Brief | Outcome | Depends on | Run together with |
|---|---|---|---|---|
| 1 | prompt-16-relock.md | Commit verified 4-capture re-lock + CR-033 | IPC tests pass (done, `13de270`) | alone (contract serialized) |
| 2 | prompt-17-wp14-finish.md | WP-12-14 G7/G8 metrics + crash-hook wiring + full gate | 1 committed | 3 (different files) |
| 3 | prompt-18-wp12-coverage.md | WP-12-12 coverage source fix + UI simplify | 1 committed | 2 |
| 4 | prompt-19-wp13-discovery-contract.md | WP-12-13 discovery determinism + §6.4 contract + conformance tests (NO sandbox security) | — | 2/3 if files don't overlap |
| 5 | prompt-20-corrective-export.md | Corrective: mixed-definition export deserialization | — | 2/3/4 (different files) |
| 6 | prompt-21-corrective-evaluator-template.md | Corrective: custom issue evaluator registration + template fingerprint fix | — | 2/3/4/5 |
| 7 | prompt-22-corrective-segment.md | WP-12-22 corrective: report surfaces ACCEPT saved segment (16 connects shell; excludes IssueExplorer) | — | 8 (different files) |
| 8 | prompt-23-corrective-typedfilter.md | WP-12-22 corrective: IssueExplorer typed-filter entry + segment accept | — | 7 |
| 9 | prompt-24-wp10-archive-ui.md | WP-12-10 O3 Archive settings UI (pure UI). O1 schedule-wire + O2 retention need a new CR; O5 mounts held Jan | 1 committed | 2/3 |
| 10 | prompt-25-frontend-failures.md | WP-12-21 frontend-failures (test-only: queryBuilder determinism + sort-whitelist ratchet) | — | 2/3/9 |

**All ten briefs are written.** Corrective workpiece ID = WP-12-22 (D-070; items 4/5/6/8 now; preview/recompute/rule-test await CR-036). frontend-failures ID = WP-12-21. Jobs 4/5/6 (wp13-discovery, corrective-export, corrective-evaluator-template) are ready to dispatch when slots free.

**Held for January:** WP-12-16 (all wiring/mounting/walker) and WP-12-13 sandbox SECURITY (hook ACK/quarantine, integrity re-consent, immediate revocation, network-grant restriction, frame source check). The partial sandbox edits in commit `2b0ae0b` are **unfinished and UNSAFE to rely on** — re-verify or redo, never trust them.
**Join once owner approves:** CR-035 items (WP-12-12 consent timeline + directory treemap + §14.6 settings) and CR-036 items (corrective preview route, real recompute, rule-test Run button). CR-035/036 drafts are being written (draft-contract-crs-3); bring them to the owner for approval.
**Reviewer queue:** send each finished job to Astra; if reviews queue up, keep building. Stand-in: none — finished work waits in "Awaiting Astra review".

## Status anchors (HEAD at queue creation)
`13de270` WP-12-14 IPC tests 14/14; `2b0ae0b` WP-12-13 partial sandbox (UNSAFE); `853c029` WP-12-14 G9; `b9779f2` WP-12-12 Astra approval; `b1f76f6` WP-12-12 UI workaround (superseded by job 3); `4931f28` D-070/071 records; CR-033 approved/uncommitted (job 1 commits it); CR-034 approved/committed.
