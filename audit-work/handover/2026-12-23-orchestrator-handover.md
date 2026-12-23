# Orchestrator hand-over: 2026-12-23 (wave-12-V3 in progress)

Start here, with no chat history. Orchestrator: `alibaba / qwen4-max`. Routing: `buildplan/ROSTER.md` (changed today). This file replaces `2026-12-14-orchestrator-handover.md` for current state; that file's "Known traps" section still applies.

**Budget: about 3,440 Alibaba credits are left and the plan ends on 2026-12-28. When they run out, `tencent / kimi-k3.1-pro` takes over from this file.** Work from this page and subagent summaries. Do not read long files, build, test, review diffs or run gates in this session.

**How every task runs:** dispatch a scout to get the lay of the land, analyse its report, write the brief, assign the builder, send the finished work to the reviewer (`chatgpt / gpt-6.3-astra`), record the result. Details are in `ROSTER.md`.

## Where we are

- HEAD `fa06a85`. WP-12-10, 12, 13 and 14 have substantial work on disk, but the ledger still shows all four, and WP-12-16, as `pending`.
- About 30 modified files and a similar number of untracked paths are uncommitted. This includes `reports/pre-v3/gates-and-judges.md`, which D-068 required in git before V3.
- Full state by item, with evidence: `reports/pre-v3/phase-12-state-check.md`. Read only the section you need.
- The live REST sweep passed in regeneration mode (124 operations, 0 violations). A normal comparison still stops on a stale `captured/trap-noindex-url-detail.json` baseline.
- None of the five new V3 surfaces are mounted. That is WP-12-16's job and is expected.

## New finding: completed V2 work that users cannot reach

Found on 2026-12-23 by reading the source. The app was not run. WP-12-18 is closed, but nothing mounts these:

| Surface | Evidence |
|---|---|
| UI-16 AI search readiness | `surfaces/geo/GeoReadinessSurface.tsx` is imported only by its own barrel |
| UI-16 Custom extraction, Custom search, Snippet results | `surfaces/specialist/extraction/*` result screens are only re-exported; the WP-12-18 deliverable says to mount them |
| UI-16 Templates | No screen or navigation entry found |
| UI-14 relationship graph, URL taxonomy, content sections, health trend | `graphs/VisualizationWorkbench.tsx` is imported by nothing; the mounted `VisualizationSurface` has the link and semantic graphs only |

Why the gate passed:

- `harness/ui_walker.py` `ui_16` passes when any one of 19 entries is found (the closing run found 4). `ui_14` and `ui_15` pass when a navigation label exists, without opening the surface.
- `wiring-baseline.json` accepts the GEO surface as phase-14 work and the graph surfaces as absent from the surface map. `04-ui-surface-map.md` binds them to UI-16 and UI-14 (CAP-J-X01, CAP-J-X02, CAP-E-130, CAP-E-137, CAP-E-138). Under D-066(b) this deferral needs an owner ruling.
- WIRE-05 works per file, so a reachable barrel hides unmounted components.

## Do these, in order

1. **Ledger.** Set the true status of WP-12-10, 12, 13 and 14 from the state check. Record the builder as unknown where it is not recorded. Close nothing.
2. **Commits.** Have a subagent list the uncommitted files by workpiece, then make one checkpoint commit per workpiece. A checkpoint is not a review; Astra reviews each workpiece when it is finished. Leave the fixture `results/` folders out.
3. **Contract re-lock.** A subagent reviews the stale capture and runs a normal conformance comparison (no `CF_UPDATE_SNAPSHOTS`). Re-lock only if it passes. Record a change record for the dictionary query and archive routes; none exists.
4. **V2 wiring review.** Dispatch `coordination/prompt-11-wp-12-18-review.md` to `chatgpt / gpt-6.3-astra`, then compare its report with the key below.
5. **WP-12-12.** Already scouted. Dispatch `coordination/prompt-12-minimax-wp-12-12.md` to `tencent / minimax-m4`.
6. **WP-12-14.** Scout it, then brief and dispatch the remainder to LongCat. Its token pack expires on 2026-12-28.
7. **WP-12-16.** Scout it early, because its brief needs the most analysis. Draft the amendment for the owner: add the missed V2 mounts, using the table above plus anything confirmed in the review from step 4; add `app/src/electron/src/main.ts` and `app/src/frontend/src/shell/` to `owned_paths` (it has to edit both and lists neither); require the walker to open every surface and see its own data. Do not dispatch the build until WP-12-10, 12, 13 and 14 are done.
8. **Hand-over.** Update this file before the credits run out, even if something above is unfinished.

Cap: three builders at a time. This line-up is temporary: on 2026-12-28 ask the owner for the next one before starting new work (`ROSTER.md`). Savant is not used.

## Key for the V2 wiring review

Do not show this key to the reviewer. The review is sound if it reports, with file evidence and without prompting:

- the AI search readiness surface is not mounted;
- the custom extraction, custom search and snippet result screens are not mounted;
- the relationship graph, taxonomy and sections views are not mounted.

If it misses any of the three, or states something false as confirmed, tell the owner before relying on Astra for WP-12-13 or WP-12-16. If it finds gaps this table does not have, have a scout confirm them and add them to the WP-12-16 amendment.

## Waiting for the owner

- Do the missed V2 mounts go into WP-12-16 (recommended, same shell files) or into a corrective workpiece before it?
- How far does the independent-review waiver in the pre-V3 reports reach? It is not in the decisions log. Until he rules, every workpiece still gets the independent review in `ROSTER.md`.
- O-007: the retroactive review of the ui_04 walker change. It names hy4, which is no longer used.
- The phase-13 early track (`22c114f`) is still not merged.
- The MCP metrics defect in `reports/pre-v3/audit-metric-scope-and-pagination.md` is proposed for WP-13-02. Its report says the code was checked; nothing is fixed.
