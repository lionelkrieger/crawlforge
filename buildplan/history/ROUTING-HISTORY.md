# Routing history

Moved verbatim from `buildplan/AGENT-INSTRUCTIONS.md` §10.5 and from the phase-12 YAML header on 2026-12-15 (D-068) so that the manual and the YAML carry only current rules. Current routing: `buildplan/ROSTER.md`. Decisions: `audit-work/decisions-log.md`.

## From AGENT-INSTRUCTIONS.md §10.5 (manual v2.2, before the 2026-12-15 cleanup)

### 10.5 Builder model routing (D-037 as amended by D-042, D-043, D-044, D-045 and D-067, mandatory)

The orchestrator runs on `alibaba / qwen4-max` (D-037; D-043 keeps Qwen Max as orchestrator). Builders run on cheaper models chosen per workpiece, so that build volume does not consume the orchestrator's quota.

- **Never create builders with `spawn_teammate`.** It has no model parameter and every teammate inherits the orchestrator's model. Create every builder with the `subagent` tool and always pass `provider` and `model` explicitly. Only models on the harness `allowedModels` list may be used.
- **Standard tier** (well-specified surfaces, report views, tests, single-component work; the default for most workpieces): first choice `longcat / LongCat-2.5-Preview` (D-042; **primary standard-tier builder from 2026-12-14**, D-045). `subq / subq-savant-1.4` (Subquadratic SubQ API) joined the standard tier per D-044 (builder proof 2026-12-12: 4/4 workpieces, zero nudges) but is **not used after 2026-12-13** (D-045: its free preview ends and the owner will not move to paid use; see the Savant checkpoint rule below). From 2026-12-14 the Tencent models `tencent / mimo-v2.6-flash`, `tencent / deepseek/deepseek-flash` and `tencent / glm-5.3-flash` are **overflow and escalation only** (D-045). Overflow when Tencent quota is low: `alibaba / qwen3.8-flash`. Standard-tier builders never orchestrate, own wiring workpieces or review.
- **Exclusions (D-037 as amended by D-042):** Kimi K3, GLM-5.2, qwen3.8-max, the lapsed Xiaomi plan and direct DeepSeek routes remain excluded from builders. D-037's exclusion of LongCat is lifted by D-042: `longcat / LongCat-2.5-Preview` is a standard-tier builder only — never orchestrator, wiring owner or reviewer.
- **Complex tier** (tricky engine logic, cross-file work inside one layer, or a workpiece that failed review twice at standard tier): `tencent / hy4`, `tencent / minimax-m3` or `alibaba / qwen3.7-plus`. `tencent / deepseek-v4-pro-202606` only between 16:00 and 02:00 SAST (off-peak rates).
- **Orchestrator tier** (`qwen4-max`): serial wiring workpieces, integration across layers, phase gates, and any workpiece that failed review twice at complex tier.
- **Review:** the orchestrator reviews every builder diff. Wiring workpieces and any workpiece that failed review once also get an independent second review from a `subagent` on `tencent / hy4`.
- **Escalation:** every workpiece starts at the lowest tier that fits it and moves up one tier after two failed reviews. Escalation is recorded in the workpiece report.
- **Slice V1 bake-off (D-045 amends D-042/D-043/D-044):** the bake-off is **Savant vs LongCat**. **On 2026-12-13 only:** `subq / subq-savant-1.4` builds **WP-12-19 and WP-12-20**; `longcat / LongCat-2.5-Preview` builds **WP-12-01, WP-12-02 and WP-12-03** (WP-12-02 dispatches after WP-12-01 completes — its plan dependency). All builders run as `subagent`s with explicit provider/model under the `alibaba / qwen4-max` orchestrator, which reviews every diff per D-037; `tencent / hy4` stays second reviewer where this section requires it. **Savant checkpoint (D-045):** any Savant workpiece not completed by **23:00 SAST on 2026-12-13** stops at a clean, committed checkpoint and is handed to LongCat with a written hand-off note of what is done and what remains; `subq-savant-1.4` is not used after 2026-12-13. **From 2026-12-14** LongCat is the primary standard-tier builder and the Tencent models are overflow and escalation only. LongCat bills through its own prepaid token pack (D-044 (3): about 45.6M tokens remaining, expiring 2026-12-28), not the Alibaba/Tencent plans; Alibaba and Tencent quota is kept for orchestration and review. All V1 build workpieces start at standard tier for the bake-off; the escalation rule above is the safety net and complex-tier assignment follows this section unchanged. WP-12-17 (V1 wiring) stays orchestrator-tier. Review finding F7 (re-check mimo's `/models` listing before WP-12-01) lapses: WP-12-01 moves to LongCat (D-045 (5)).
- **Recording:** each workpiece report states the provider/model of every builder and reviewer used, the number of review rounds, and the tier it finished at, so cost per tier can be compared. Every slice-V1 workpiece report additionally records tokens or credits used and wall time (D-042, kept by D-043).
- **V1 gate report (D-042, kept by D-043):** at the wave-12-V1W gate, before any V2 dispatch, the orchestrator reports to the owner a per-model cost and review-round table for V1, Alibaba and Tencent plan usage so far this month, and an estimate for V2 on the measured rates. The owner then confirms the V2 roster and whether V2 runs this month.
- **Off-peak billing (D-043):** when Tencent-hosted builders run (overflow/escalation from 2026-12-14, D-045), schedule builds insofar as the harness allows in off-peak Tencent billing windows: weekends all day; weekdays outside 09:00–12:00 and 14:00–18:00 Beijing time. The 2026-12-13 V1 roster (D-045) runs on LongCat and Savant, not Tencent.
- All other rules in this manual (owned_paths, CF_AGENT_ID isolation, §5 state machine, §12 proof rules) apply unchanged to builders on every tier.
- **Wave-12-V3 onward (D-067, owner 2026-12-14; amends D-044/D-045):**
  - **Roles.** `alibaba / qwen4-max` orchestrates only: decides, approves briefs, dispatches, signs off gates from subagent summaries, and is the sole ledger writer. It does **no building, fixing or gate-running in its own session**; the rule against lead takeovers stands and is enforced.
  - **Brief preparation (amends D-044).** Before every dispatch a `subq / subq-savant-1.4` subagent performs §5.1 item 6 steps a and b **read-only** and returns a draft brief. The subagent that prepared a workpiece's brief **never builds it**; the builder is always a fresh subagent working only from the approved brief.
  - **Builders.** WP-12-10 and WP-12-13 on fresh Savant builders; WP-12-12 and WP-12-14 on `longcat / LongCat-2.5-Preview`. Two builders at a time; dispatch WP-12-10 and WP-12-12 first. This re-admits Savant for V3, superseding D-045's "not used after 2026-12-13".
  - **Wiring (amends the orchestrator-tier wiring rule).** WP-12-16 is built by a fresh Savant builder; the orchestrator reviews and `tencent / hy4` gives the second review.
  - **Gate and test runs** are executed by a subagent that reports a summary with the evidence paths; the orchestrator signs off on the summary.
  - **Second review (`tencent / hy4`):** wiring, security-sensitive work (WP-12-13 plugin sandbox), and any workpiece that fails review once.
  - **Fallbacks.** If Savant returns billing, quota or auth errors, `tencent / hy4` takes over brief preparation and wiring; if the Alibaba plan runs out, `tencent / hy4` orchestrates from the hand-over file.
  - **Session rhythm.** The orchestrator writes a hand-over file at the end of every wave and every working day; the next session starts from it with no chat history.
  - **D-066 product truth** (§5.3) governs every close. A new small standard-tier workpiece for the pre-existing frontend full-suite failures (vocabulary catalog count 70-vs-78; explorers sort-whitelist guard) is dispatched during V3 and must first establish whether the count gap is a product gap or a test defect. The phase-13 early track (D-067 (k)) runs during the V3 build wave.

## From the phase-12 YAML header (2026-12-14)

# D-045 (2026-12-13, amends D-043/D-044): wave-12-V1 roster for 2026-12-13 only —
# subq / subq-savant-1.4 builds WP-12-19 and WP-12-20; longcat / LongCat-2.5-Preview
# builds WP-12-01, WP-12-02 and WP-12-03 (WP-12-02 dispatches after WP-12-01 completes,
# its plan dependency). All builders are subagents with explicit provider/model under
# the alibaba / qwen4-max orchestrator (D-037 review of every diff; tencent / hy4 second
# reviewer where §10.5 requires it). Savant is not used after 2026-12-13: any Savant
# workpiece not completed by 23:00 SAST on 2026-12-13 stops at a clean, committed
# checkpoint and hands off to LongCat with a written hand-off note (what is done, what
# remains). From 2026-12-14 LongCat is the primary standard-tier builder; the Tencent
# models are overflow and escalation only. Bake-off: Savant vs LongCat with the D-042
# recording fields per workpiece. assigned_agent below records the cf-wp-12-xx builder
# identity per workpiece (model routing in this comment and AGENT-INSTRUCTIONS §10.5).
