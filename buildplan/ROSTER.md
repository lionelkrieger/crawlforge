# CrawlForge builder roster

Single current source of routing truth (D-068, 2026-12-15). Roster changes are owner
instructions applied by the orchestrator to this file, each with a one-line change-log
entry; they no longer need a D-number. Dated routing history:
`buildplan/history/ROUTING-HISTORY.md`.

## Temporary line-up: 2026-12-23 until reviewed on 2026-12-28

The models, assignments and builder cap below are temporary. They exist to use the Tencent, LongCat and Alibaba plans before they expire, and are not the standing line-up for finishing CrawlForge in January.

- **Review date: 2026-12-28.** On or after that date the coordinator asks the owner for the next line-up before starting any new workpiece. Until he answers, it may only continue open jobs, on models whose plan is still active.
- LongCat and Alibaba end on 2026-12-28, Tencent on 2027-01-01. Do not dispatch to a plan after its end date.
- The flow (scout, assign, build, review) and the rule that nobody reviews or builds from their own scouting session stay in force after the review.
- Do not rush or close a workpiece early to meet these dates.

## Roles

| Role | Current model | Scope |
|---|---|---|
| Orchestrator (coordinator) | `alibaba / qwen4-max` | Dispatches a scout, analyses what it returns, writes the brief, assigns the builder, sends finished work to the reviewer, records the result. Sole ledger writer. Does not build, fix, run gates, review diffs or read long files in its own session. Runs until its Alibaba credits run out or the plan ends on 2026-12-28. |
| Scout | `tencent / kimi-k3.1-pro` | Read-only subagent, one per task, before any assignment. Returns a one-page lay of the land: what exists (file:line), what is missing, what the spec requires, open hand-offs and decisions, what is unconfirmed (§5.1 item 6 a-b). The session that scouted a workpiece never builds it. |
| Builder, standard tier | `tencent / minimax-m4`, `longcat / LongCat-2.5-Preview`; overflow `tencent / mimo-v2.6-flash`, `tencent / deepseek/deepseek-flash`, `tencent / glm-5.3-flash`, `alibaba / qwen3.8-flash` | Well-specified surfaces, report views, tests, single-component work. |
| Builder, complex tier | `tencent / minimax-m4`, `tencent / kimi-k3.1-pro`, `alibaba / qwen3.7-plus` | Tricky engine logic, cross-file work in one layer, or a workpiece that failed review twice at standard tier. |
| Wiring builder | `tencent / minimax-m4` (WP-12-16) | Only after WP-12-10, 12, 13 and 14 are done. |
| Gate runner | No fixed model recorded | A dispatched subagent runs gates/tests and reports a summary plus evidence paths; the orchestrator signs off on the summary. |
| Reviewer | `chatgpt / gpt-6.3-astra`, high effort | Reviews every finished workpiece once, in its own session: spec, diff, tests, writes outside `owned_paths`, and whether a user can reach the result. After a fix it checks only the fix. Covers all reviews §5.3 and §10.5 ask for. Never builds or orchestrates. |
| Stand-in reviewer | `tencent / glm-5.4` | Only when Astra has hit its usage limit, and never for WP-12-13, WP-12-16 or harness, walker and verdict changes: those wait for Astra. |
| Tie-breaker | `tencent / kimi-k3.1-pro` | Second opinion when the reviewer and a builder disagree, unless it scouted that workpiece. |

Builders are created only with the `subagent` tool and an explicit provider/model
(never `spawn_teammate`). Not used in this line-up: `subq / subq-savant-1.4` (owner). Not used in any role: `tencent / hy4` and `hy4-flash` (owner: not accurate enough).
Excluded from builders: GLM-5.2, qwen3.8-max, the
lapsed Xiaomi plan and direct DeepSeek routes. Tencent-hosted builds are scheduled in
off-peak billing windows where the harness allows (D-043).

## Flow for every task

1. The coordinator dispatches a scout.
2. The coordinator analyses the scout report, writes the brief and assigns the builder.
3. The builder builds, verifies and reports.
4. The coordinator sends the finished workpiece to the reviewer.
5. Changes requested: back to the builder, then the reviewer checks the fix. Approved: the coordinator records it, commits, and moves on.

## Fallbacks

- Orchestrator: when the Alibaba credits run out, `tencent / kimi-k3.1-pro` orchestrates from the hand-over file. Change the harness default model at the same time.
- Scout: `tencent / glm-5.4` once Kimi is orchestrating.
- Wiring builder: `tencent / kimi-k3.1-pro`.
- Standard-tier overflow: Tencent flash models, then `alibaba / qwen3.8-flash` when Tencent quota is low.

## Parallelism

- **Current cap: 3 concurrent builders** (temporary). Run builders together only when their files do not overlap; contract changes stay serialized. `index.yaml` `max_parallel_agents` (8 for phase-12) remains a plan ceiling, not a target.

## V3 / V3W assignments

| WP | Work | Builder | Review |
|---|---|---|---|
| WP-12-10 | Schedules, clients, retention, archive, settings surfaces | `tencent / minimax-m4` | Astra |
| WP-12-12 | MarTech & Analytics Explorer | `tencent / minimax-m4` | Astra |
| WP-12-13 | Plugin system activation (security-sensitive) | `tencent / kimi-k3.1-pro` | Astra |
| WP-12-14 | Hub events, metrics, shell windows, recovery, diagnostics | LongCat | Astra |
| WP-12-16 | Slice V3 wiring + flow-4 phase gate (V3W) | `tencent / minimax-m4` | Astra |

Dispatch order: WP-12-12, WP-12-10 (separate M4 sessions) and WP-12-14 together; WP-12-13 as soon as a slot is free; WP-12-16 after all four. After WP-12-14, LongCat takes the small frontend-failures workpiece (ID/scope assigned at dispatch, D-067(j)). The phase-13 early-track registration-only step (D-067(k)) is still open.

## Plan limits

- Tencent Token Plan: 1,517 of 2,600 points used on 2026-12-23; expires 2027-01-01. Unused points are lost, so use them freely.
- LongCat pack expires 2026-12-28. Alibaba plan ends 2026-12-28.
- Every model named here must be on `allowedModels` in the harness profile (`~/.dsh/profiles/desktop/cordis.patch.yml`).

## Change log

- 2026-12-23 (owner, latest): temporary line-up to use expiring plans, review due 2026-12-28. Savant removed; WP-12-10 and WP-12-16 to `minimax-m4`, WP-12-13 to `kimi-k3.1-pro`; builder cap raised to 3 (was 2, D-051).
- 2026-12-23 (owner, later the same day): coordinator flow set to scout, assign, build, review. `gpt-6.3-astra` becomes the reviewer for every workpiece; the coordinator no longer reviews diffs; `glm-5.4` becomes stand-in reviewer. Supersedes the reviewer roles in the entry below.
- 2026-12-23 (owner): hy4 dropped from every role for accuracy; `glm-5.4` becomes second reviewer, `minimax-m4` joins the builders and takes WP-12-12, `kimi-k3.1-pro` becomes backup orchestrator and tie-breaker; the Kimi exclusion (D-037) is lifted for `kimi-k3.1-pro`; `minimax-m3` and `deepseek-v4-pro-202606` leave the rota; Savant returns 2026-12-24. Harness config updated to match.
- 2026-12-15 (D-068): ROSTER.md becomes the single mutable routing source; entries supersede the routing prose in AGENT-INSTRUCTIONS.md §10.5 and the phase-12 YAML header (history: buildplan/history/ROUTING-HISTORY.md).
- 2026-12-14 (D-067): V3 line-up; orchestrator-only roles; Savant re-admitted for V3.
- 2026-12-13 (D-051): two concurrent builders.
- 2026-12-13 (D-045): LongCat primary standard-tier builder from 2026-12-14; Tencent models overflow/escalation only.
- 2026-12-12 (D-044): `subq / subq-savant-1.4` admitted to the standard tier.
