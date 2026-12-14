# Orchestrator hand-over — 2026-12-14 (wave-12-V2W closed)

Next session: start here, **no chat history**. Orchestrator = `alibaba / qwen4-max`, orchestrates only (D-067). Routing: `buildplan/ROSTER.md` is the single current source (D-068); where this file and the roster differ, the roster wins. Hand-over location: `audit-work/handover/` (canonical).

## Where we are
- Phase-12 `in_progress`. V1 (WP-12-17) and V2 (WP-12-18 wiring + WP-12-05) **completed**. 18+05 re-closed on the corrected gate (D-065): audit 77, `results/20261214T210107Z`, 11/11 surfaces `reachable_and_functional`, `ui_entry.proven=true` via the UI Start button (no REST fallback), UI-04 `new_project_clicks=1`/no defect, UI-16 WAF rows=2, `nonGet==[]`, EXIT 0.
- Index: completed 52, in_progress 0, verifying 0, pending 18. HEAD `752127b` (D-067). Working tree clean (untracked `results/` dirs only).
- **Nothing in flight; no builders dispatched.** Session ending.

## V3 / V3W line-up (all `pending`; depend on WP-12-18 ✓)
| WP | Scope | Wave | Depends | Builder (D-067; current: ROSTER.md) |
|---|---|---|---|---|
| 12-10 | Schedules/Clients/Retention/Archive/Settings | V3 | 18 (+09-11) | fresh Savant — **dispatch first** |
| 12-12 | MarTech & Analytics Explorer | V3 | 18 (+11-05) | LongCat — **dispatch first** |
| 12-13 | Plugin System Activation | V3 | 18 (+09-11) | fresh Savant; security-sensitive → hy4 2nd review |
| 12-14 | Hub Events/Metrics/Shell Windows/Recovery/Diagnostics | V3 | 18 (+09-06) | LongCat |
| 12-16 | Slice V3 Wiring & Flow-4 Phase Gate | V3W | 10,12,13,14 | fresh Savant wiring; orchestrator review + hy4 2nd review |

Dispatch order: **10 + 12 first** (two builders at a time), then 13 + 14 as slots free; 16 after all four. New small standard-tier workpiece for the frontend full-suite failures (catalog count 70-vs-78; explorers sort-whitelist) is dispatched during V3 and **must first establish product gap vs test defect** (D-067(j)); its YAML entry is not yet created — assign ID/scope at dispatch.

## Rules adopted since 2026-12-13

Routing detail from these decisions is consolidated in `buildplan/ROSTER.md` (D-068).

- **D-062** — brief preparation before dispatch (§5.1 item 6 a/b/c); §5.3 stop rule (3 failed attempts or 30 min → stop and report).
- **D-065** — 18+05 re-closed on the corrected gate; every `done_when` clause orchestrator-verified against the evidence files.
- **D-066 (product truth)** — objective is a **working application**; gates/tests/harness are instruments, never the goal. `done_when` = claims about what a user can do. Instrument-vs-product disagreement = a discovery to investigate (neither assumed right); never close on the orchestrator's own assessment; never suppress a symptom. Mechanisms (§5.3): (a) any harness/walker/verdict change that flips a check fail→pass is listed separately with justification and gets the hy4 2nd review before close; (b) classifying a user-visible defect as Tier-2/deferred/outside-criteria needs an owner ruling.
- **D-067** — V3 line-up + orchestrator-only roles + hand-over rhythm (this file). qwen4-max does **no building/fixing/gate-running in its own session** (lead-takeover ban enforced); a Savant subagent prepares every brief **read-only** (preparer never builds); gate/test runs by a subagent reporting a summary + evidence paths, orchestrator signs off; hy4 2nd review for wiring, security-sensitive work, any once-failed workpiece; fallbacks below; hand-over at end of every wave and working day.

## Phase-13 early track (D-067(k)) — run during the V3 build wave
- Branch `track/phase-13-early`, worktree `E:\Crawlforge-p13`, HEAD `22c114f`. Report: `E:\Crawlforge-p13\audit-work\reports\phase-13-early-track-report.md`. **WP-13-01 (MCP steering tools) + WP-13-02 (agent data contract, REST wire vocabulary) already built/tested there.**
- Plan: review the branch against its report's file list for overlap with V3 `owned_paths` → merge → a **fresh Savant builder does a registration-only step** wiring the new MCP steering tools + agent resources into `McpModule`; everything else stays a **WP-13-04 hand-off**.
- Owner rulings on its stop-and-report items: project tools follow the architecture's three tools (plan correction); full 13-tab configuration stays WP-13-04 hand-off; trailing-slash `owned_paths` is plan housekeeping; contract-test location follows the existing conformance-test convention; MCP tools, resources and the JSONL contract all use the REST wire vocabulary.
- Note: MCP findings-query filters (businessImportance/remediationEffort) were routed from 18 to WP-13-02 (D-063/D-065); the early-track WP-13-02 may already cover them — verify on merge.

## Open hand-offs / pending owner items
- **D-066(a) retroactivity:** the ui_04 walker change (fail→pass) in closed 18 — owner has not ruled whether to commission a retroactive hy4 2nd review or bind from the next workpiece. **Ask.**
- WP-12-08 + WP-12-15 provenance pending owner confirmation (D-056; self-described lead-built, unaccounted session).
- New frontend-failures workpiece entry needs creation (ID/scope) at V3 dispatch (D-067(j)).
- WP-13-04 hand-off: full 13-tab configuration + remaining phase-13 scope. O-006 licence audit before first public release.

## Known traps
- **50-row list window history:** stores kept ONE `WindowedPage` (limit 50); API default ascending id made newest records unreachable past page 1. Fixed newest-first + `ListPager` (`7b3b8ed`). `proven=true` requires the current project/audit visible in the hub → Start button → no REST fallback. Do not regress to oldest-first.
- **Harness-change review rule (D-066(a)):** any harness/walker/verdict change flipping a check fail→pass must be listed separately + justified + hy4 2nd review. ui_04 visibility-gated retry is the precedent (the dump is visibility-filtered; `wait_for` is not).
- **Savant may end suddenly** (free preview; D-045 ended it 2026-12-13, D-067 re-admits for V3). On billing/quota/auth errors → hy4 takes brief prep + wiring (D-067(g)). Do not assume Savant availability.
- **WiringGate inventory stamp:** `CODEMAP.generated.md` records the parent HEAD by design (B3 convention); gate verified on the working tree (4/0); a post-commit re-run shows only the stamp lag, not a wiring failure. Regenerate the inventory after adding source files.
- `dotnet` from `app/` only (SDK 10.0.404 pinned; root → .NET 11 preview). `CF_AGENT_ID=cf-wp-12-XX` for builder dotnet; unset for canonical gates. Owner's real projects ("Airpower") never touched — use "Fixture …"/"HOTFIX …" test projects.

## Plan usage (owner-provided, 2026-12-14)
- **Alibaba 92.74% used** (orchestration/review quota — near exhaustion; if it runs out, hy4 orchestrates from this file, D-067(g)).
- **Tencent 43.97% used** (overflow/escalation + hy4 review).
- **LongCat 39.28M tokens left, expiring 2026-12-28** (standard-tier builders 12/14).

## Next session start
1. Read this file and `buildplan/ROSTER.md`. 2. Confirm plan usage / Savant availability. 3. Savant read-only subagent prepares WP-12-10 + WP-12-12 briefs (§5.1 item 6 a/b). 4. Approve briefs; dispatch fresh builders (10 Savant, 12 LongCat), two at a time. 5. Gate/test runs via subagent summaries + evidence paths. 6. During V3, run the phase-13 early-track merge + registration-only step. 7. Hand-over at wave end / day end.
