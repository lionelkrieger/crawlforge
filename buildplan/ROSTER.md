# CrawlForge builder roster

Single current source of routing truth (D-068, 2026-12-15). Roster changes are owner
instructions applied by the orchestrator to this file, each with a one-line change-log
entry; they no longer need a D-number. Dated routing history:
`buildplan/history/ROUTING-HISTORY.md`.

## Roles

| Role | Current model | Scope |
|---|---|---|
| Orchestrator | `alibaba / qwen4-max` | Orchestrates only: decides, approves briefs, dispatches, signs off gates from subagent summaries, sole ledger writer. No building, fixing or gate-running in its own session (D-067). |
| Brief preparer | `subq / subq-savant-1.4` | Read-only subagent; performs §5.1 item 6 steps a-b and returns a draft brief. Never builds the workpiece it prepared. |
| Builder, standard tier | `longcat / LongCat-2.5-Preview`; `subq / subq-savant-1.4` admitted; `tencent / mimo-v2.6-flash`, `tencent / deepseek/deepseek-flash`, `tencent / glm-5.3-flash` overflow/escalation; overflow `alibaba / qwen3.8-flash` | Well-specified surfaces, report views, tests, single-component work. |
| Builder, complex tier | `tencent / hy4`, `tencent / minimax-m3`, `alibaba / qwen3.7-plus`; `tencent / deepseek-v4-pro-202606` only 16:00-02:00 SAST (off-peak) | Tricky engine logic, cross-file work in one layer, or a workpiece that failed review twice at standard tier. |
| Builder, orchestrator tier | `alibaba / qwen4-max` | Orchestration and review only; never a build assignment under the D-067 orchestrator-only rule. |
| Wiring builder | `subq / subq-savant-1.4` (WP-12-16) | Fresh Savant builder; orchestrator reviews, `tencent / hy4` second review. |
| Gate runner | No fixed model recorded | A dispatched subagent runs gates/tests and reports a summary plus evidence paths; the orchestrator signs off on the summary. |
| Second reviewer | `tencent / hy4` | Wiring, security-sensitive work (WP-12-13 plugin sandbox), and any workpiece that failed review once. |

Builders are created only with the `subagent` tool and an explicit provider/model
(never `spawn_teammate`). Excluded from builders: Kimi K3, GLM-5.2, qwen3.8-max, the
lapsed Xiaomi plan and direct DeepSeek routes. Tencent-hosted builds are scheduled in
off-peak billing windows where the harness allows (D-043).

## Fallbacks

- Orchestrator: if the Alibaba plan runs out, `tencent / hy4` orchestrates from the hand-over file.
- Brief preparer: `tencent / hy4` if Savant returns billing, quota or auth errors.
- Wiring builder: `tencent / hy4`.
- Standard-tier overflow: Tencent flash models, then `alibaba / qwen3.8-flash` when Tencent quota is low.

## Parallelism

- **Current cap: 2 concurrent builders.** `index.yaml` `max_parallel_agents` (8 for phase-12) remains a plan ceiling, not a target.

## V3 / V3W assignments

| WP | Work | Builder | Review |
|---|---|---|---|
| WP-12-10 | Schedules, clients, retention, archive, settings surfaces | fresh Savant | orchestrator |
| WP-12-12 | MarTech & Analytics Explorer | LongCat | orchestrator |
| WP-12-13 | Plugin system activation (security-sensitive) | fresh Savant | orchestrator + hy4 |
| WP-12-14 | Hub events, metrics, shell windows, recovery, diagnostics | LongCat | orchestrator |
| WP-12-16 | Slice V3 wiring + flow-4 phase gate (V3W) | fresh Savant | orchestrator + hy4 |

Dispatch order: WP-12-10 + WP-12-12 first (two at a time), then WP-12-13 + WP-12-14 as slots free; WP-12-16 after all four. Also during V3: the new small standard-tier frontend-failures workpiece (ID/scope assigned at dispatch, D-067(j)) and the phase-13 early-track registration-only step (D-067(k)).

## Change log

- 2026-12-15 (D-068): ROSTER.md becomes the single mutable routing source; entries supersede the routing prose in AGENT-INSTRUCTIONS.md §10.5 and the phase-12 YAML header (history: buildplan/history/ROUTING-HISTORY.md).
- 2026-12-14 (D-067): V3 line-up; orchestrator-only roles; Savant re-admitted for V3.
- 2026-12-13 (D-051): two concurrent builders.
- 2026-12-13 (D-045): LongCat primary standard-tier builder from 2026-12-14; Tencent models overflow/escalation only.
- 2026-12-12 (D-044): `subq / subq-savant-1.4` admitted to the standard tier.
