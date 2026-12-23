# CrawlForge builder roster

Single current source of routing truth (D-068, 2026-12-15). Roster changes are owner
instructions applied by the orchestrator to this file, each with a one-line change-log
entry; they no longer need a D-number. Dated routing history:
`buildplan/history/ROUTING-HISTORY.md`.

## Temporary line-up: 2026-12-23 until reviewed on 2026-12-28

The models, assignments and builder cap below are temporary. They exist to use the Tencent, LongCat and Alibaba plans before they expire, and are not the standing line-up for finishing CrawlForge in January.

- **Review date: 2026-12-28.** On or after that date the coordinator asks the owner for the next line-up before starting any new workpiece. Until he answers, it may only continue open jobs, on models whose plan is still active.
- **Tencent is used up (2026-12-23, about 12:10).** Do not dispatch to any `tencent` model. LongCat and Alibaba end on 2026-12-28. Main aim now: useful LongCat work until then.
- Everything in this file is open in January: models, roles, flow and cap. The owner sets the new system from the plans he has then. Until he does, the current flow and the rule that nobody reviews or builds from their own scouting session stay in force.
- Do not rush or close a workpiece early to meet these dates.

## Roles

| Role | Current model | Scope |
|---|---|---|
| Orchestrator (coordinator) | `alibaba / qwen4-max` | Dispatches a scout, analyses what it returns, writes the brief, assigns the builder, sends finished work to the reviewer, records the result. Sole ledger writer. Does not build, fix, run gates, review diffs or read long files in its own session. Runs until its Alibaba credits run out or the plan ends on 2026-12-28. First priority while credits last: keep a queue of complete, approved LongCat briefs in `audit-work/coordination/`, so building can go on without a coordinator. |
| Scout | `longcat / LongCat-2.5-Preview` | Read-only subagent, one per task, before any assignment. Returns a one-page lay of the land: what exists (file:line), what is missing, what the spec requires, open hand-offs and decisions, what is unconfirmed (§5.1 item 6 a-b). The session that scouted a workpiece never builds it. |
| Builder | `longcat / LongCat-2.5-Preview` | All building in this period. One small outcome per session, with exact files, confirmed facts, a finish check and a stop rule in the brief. LongCat loses its way in broad or vague jobs, so split them. |
| Builder, complex tier | None available | Held for January: the WP-12-13 sandbox security work and WP-12-16. |
| Wiring builder | None available (WP-12-16 held for January) | Only after WP-12-10, 12, 13, 14 and the corrective workpiece are done. |
| Gate runner | No fixed model recorded | A dispatched subagent runs gates/tests and reports a summary plus evidence paths; the orchestrator signs off on the summary. |
| Reviewer | `chatgpt / gpt-6.3-astra`, high effort | Reviews every finished workpiece once, in its own session: spec, diff, tests, writes outside `owned_paths`, and whether a user can reach the result. After a fix it checks only the fix. Covers all reviews §5.3 and §10.5 ask for. Never builds or orchestrates. |
| Stand-in reviewer | None available | When Astra reaches its usage limit, finished work waits in "Awaiting Astra review". |
| Tie-breaker | Owner | When Astra and a builder disagree. |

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

- Orchestrator: no model takes over when the Alibaba credits run out. The owner continues from the hand-over and the brief queue, starting LongCat sessions one brief at a time.
- Builder and scout: none. When LongCat ends, building stops until the January line-up.

## Parallelism

- **Current cap: 3 concurrent LongCat sessions** (temporary), scouts included. Run builders together only when their files do not overlap; contract changes stay serialized. `index.yaml` `max_parallel_agents` (8 for phase-12) remains a plan ceiling, not a target.

## V3 / V3W assignments

| WP | Work | Builder | Review |
|---|---|---|---|
| WP-12-10 | Schedules, clients, retention, archive, settings surfaces | LongCat | Astra |
| WP-12-12 | MarTech & Analytics Explorer | LongCat | Astra |
| WP-12-13 | Plugin system activation (security-sensitive) | LongCat for discovery and contract parts only; sandbox security held for January | Astra |
| WP-12-14 | Hub events, metrics, shell windows, recovery, diagnostics | LongCat | Astra |
| WP-12-16 | Slice V3 wiring + flow-4 phase gate (V3W) | Held for January | Astra |

LongCat order: finish WP-12-14; contract re-lock; WP-12-12 coverage fix; WP-12-10; the corrective items that need no new contract; WP-12-13 discovery and contract parts; the frontend-failures workpiece. Skip ahead whenever the next job is blocked, so LongCat is never idle. Items needing CR-035 or CR-036 join once the owner approves them. The phase-13 early-track registration-only step (D-067(k)) is still open.

## Plan limits

- Tencent Token Plan: used up on 2026-12-23.
- LongCat pack expires 2026-12-28. Alibaba plan ends 2026-12-28; about 2,000 credits were left at 12:07 on 2026-12-23.
- Every model named here must be on `allowedModels` in the harness profile (`~/.dsh/profiles/desktop/cordis.patch.yml`).

## Change log

- 2026-12-23 12:10 (owner): Tencent used up. LongCat scouts and builds everything it can; Astra reviews; Qwen coordinates until his credits end and leaves a brief queue. WP-12-16 and the WP-12-13 sandbox security work held for January.
- 2026-12-23 (owner, latest): temporary line-up to use expiring plans, review due 2026-12-28. Savant removed; WP-12-10 and WP-12-16 to `minimax-m4`, WP-12-13 to `kimi-k3.1-pro`; builder cap raised to 3 (was 2, D-051).
- 2026-12-23 (owner, later the same day): coordinator flow set to scout, assign, build, review. `gpt-6.3-astra` becomes the reviewer for every workpiece; the coordinator no longer reviews diffs; `glm-5.4` becomes stand-in reviewer. Supersedes the reviewer roles in the entry below.
- 2026-12-23 (owner): hy4 dropped from every role for accuracy; `glm-5.4` becomes second reviewer, `minimax-m4` joins the builders and takes WP-12-12, `kimi-k3.1-pro` becomes backup orchestrator and tie-breaker; the Kimi exclusion (D-037) is lifted for `kimi-k3.1-pro`; `minimax-m3` and `deepseek-v4-pro-202606` leave the rota; Savant returns 2026-12-24. Harness config updated to match.
- 2026-12-15 (D-068): ROSTER.md becomes the single mutable routing source; entries supersede the routing prose in AGENT-INSTRUCTIONS.md §10.5 and the phase-12 YAML header (history: buildplan/history/ROUTING-HISTORY.md).
- 2026-12-14 (D-067): V3 line-up; orchestrator-only roles; Savant re-admitted for V3.
- 2026-12-13 (D-051): two concurrent builders.
- 2026-12-13 (D-045): LongCat primary standard-tier builder from 2026-12-14; Tencent models overflow/escalation only.
- 2026-12-12 (D-044): `subq / subq-savant-1.4` admitted to the standard tier.
