# Task: Implement decision D-025 (process changes) in the CrawlForge build plan

Run this only after prompt 01 (WP-10-A2) has committed its ledger change: both edit buildplan\index.yaml.

You are the plan orchestrator for CrawlForge, an offline-first desktop crawler and SEO auditor at E:\Crawlforge. The owner (Lionel) approved on 2026-11-23 a set of process changes to speed up phases 11-15 while keeping the guardrails that prevent a repeat of the v1.1 failure (declared complete, actually unwired). A planning agent already drafted the exact edits. Your job: record the decisions, apply the edits to the plan and operating manual, restructure the affected phase plans, and prove the plan still passes its checkers. You change ONLY plan, manual and decision files; no product code, no spec.

## Concurrency check first
Other sessions build in this repository. Run `git status --short`. If anything under buildplan\ or audit-work\decisions-log.md is modified or untracked, STOP and report: another session is mid-edit. Other uncommitted paths (app\...) are not yours: never stage, stash, reset or touch them. Make small commits as you go so you hold the files briefly. Never push, force, reset, rebase or amend.

## Read first
1. E:\Crawlforge\CLAUDE.md, audit-work\SOURCE-OF-TRUTH-LOOP.md (sections 5-9), buildplan\AGENT-INSTRUCTIONS.md (all), buildplan\index.yaml.
2. audit-work\reports\phase-11-prep\D-025-DRAFT.md (the exact edits: items a-f with current text, replacement and status), READINESS.md (especially section 6, seam ownership, and section 7, spec questions) and SUMMARY.md.
3. The phase YAMLs under buildplan\phases\ for phases 11-16.
4. audit-work\reports\phase-10\gate-rehearsal-20261123\REHEARSAL-REPORT.md and the phase-10 commits since f4aa937 (`git log --oneline`), for the evidence behind the changes: nearly every phase-10 defect surfaced late in the single serial wiring workpiece.

## Step 1: record decisions (one commit)
In audit-work\decisions-log.md, same table format, appended in ID order:
- If D-024 is not present, add it first:
  | D-024 | 2026-11-23 | **Phase-10 gate-rehearsal spec questions resolved (owner, 2026-11-23).** (S1) In adaptive mode the js-only-link trap is not testable: adaptive renders a sample per pattern and switches only on material change (architecture 03/03 §5.6.1), so the harness gates js-only-link as not_testable in adaptive; JS mode proves it for criterion #50. (S2) Consent-banner tag-before-consent stays a phase-10 requirement (criterion #50); the consent wiring defect is fixed in WP-10-04. | Harness verdict gating changed for adaptive js-only-link; no product change for S1. D1 fixed in WP-10-04 before the phase-10 gate. |
- Then D-025:
  | D-025 | 2026-11-23 | **Faster delivery for phases 11-15, guardrails unchanged (owner, 2026-11-23).** (a) Workpiece-level dependencies across phases 11-14 replace whole-phase waits where a workpiece does not need the earlier phase's output; every wave names exactly one owner per shared seam. (b) Phase 12 runs as three vertical slices (core explorers/dashboards; specialist analysis engines; shell/plugins/visualizations), each with its own small wiring workpiece and fixture/UI-walker smoke test. (c) Strictly additive contract amendments that add no schema migration are fast-tracked without freezing unrelated builders, validated by the conformance suite at the next light wave gate; breaking or cross-cutting changes and any migration stay serialized. (d) v1.1 criteria #1-#48 close at the earliest gate whose fixture/UI evidence proves their surface; phase 15 splits into parallel verification tracks (air-gap/security, scale/performance, MySQL parity, remaining). (e) Builders may read living architecture files outside their context_files (the frozen baseline stays banned); only spec/contract contradictions and expected-results mismatches stop work for a CR, other ambiguities are ruled by the orchestrator in flight and logged here the same day. (f) Plan housekeeping corrections. | Applied to AGENT-INSTRUCTIONS.md, index.yaml and the phase 11-16 YAMLs; phase 10 finishes under the previous rules. Guardrails unchanged: fixture harness + CDP UI walker, contract-conformance suite, clean-room/governance analyzer, disjoint owned_paths + CF_AGENT_ID isolation, orchestrator-only ledger with light wave gates, crawl-safety assertions (nonGet == [], never-place-bet). |
Commit: "D-024, D-025: rehearsal rulings and process changes (owner, 2026-11-23)".

## Step 2: operating manual and index (one commit per draft item)
Apply items (c), (e), (f), (a), then (b) and (d) from D-025-DRAFT.md. For each edit, verify the quoted "current" text still matches the file exactly (line numbers may have moved); if it no longer matches, adapt the edit faithfully and note it. Do not alter phase-10 entries, statuses or counts: phase 10 is being closed by another session under the current rules. Add a short "Changes adopted by D-025" note at the top of AGENT-INSTRUCTIONS.md naming the new version (v2.1 -> v2.2 or the manual's own scheme) and stating that phase 10 completes under the previous rules.

## Step 3: phase plans
1. Seam owners from phase 11: for each phase-11 wave, name exactly one owner per shared seam (list in draft item A1), using READINESS.md section 6. Record it in the phase-11 YAML in the shape the draft proposes (or a `seam_owners` map per wave if the draft leaves the shape open), and make check_buildplan.py validate it if the checker can do so with a small, tested change; otherwise document the manual check in AGENT-INSTRUCTIONS.
2. Cross-phase dependencies (a): re-express phase 13 and 14 dependencies at workpiece level as the draft proposes (phase-14 auth, connections and test double after the phase-09 flow; phase 13 parallel to phase 12 with only its final wiring workpiece waiting on shared read-models; phase-12 engines that do not need SPA/click discovery may start during phase 11). Base each dependency on what the workpiece actually consumes (its context_files, contract_tests and the code it builds on); where you cannot tell, keep the existing dependency and list it as an open item.
3. Phase 12 slices (b): restructure the phase-12 YAML into three slices. Each slice gets its own small serial wiring workpiece and a smoke test in its done_when (fixture run and/or UI-walker surfaces for that slice). Keep every existing workpiece ID, capability, surface, trap and criterion; new wiring workpieces get new IDs following the existing scheme. Ownership must stay disjoint.
4. Criteria (d): apply the draft's ledger notes; for each of #1-#48 set the phase/workpiece whose gate first proves its surface, per the draft and the UI surface map; keep #18 deferred per D-020. Split phase 15 into parallel tracks with disjoint owned paths and raise its max_parallel_agents accordingly.
5. The phase-11 contract amendment the readiness review found missing (click discovery source, site-type rule keys, non-crawlable navigation route, config carrier): do NOT design it. Add a placeholder workpiece WP-11-A1 (status pending, fast-track eligible only if it needs no migration) whose deliverables reference READINESS.md questions Q11-01-2, Q11-02-1, Q11-02-4, Q11-01-3, Q11-03-2, Q11-04-3, and mark it blocked on owner answers.
Commit per sub-step.

## Step 4: prove it
Run `python audit-work/register/check_buildplan.py` and `python audit-work/register/check_traceability.py` from E:\Crawlforge (use forward slashes in Git Bash). Both must PASS. If check_traceability only rewrote line endings of architecture\TRACEABILITY.md, restore it. If a checker needs a change to understand the new structure (slices, cross-phase dependencies, seam owners, parallel phase-15 tracks), make the smallest change, add a self-test, and commit it separately.

## Rules
- Never edit architecture\, audit-work\register\ data files (capabilities.yaml, findings), audit-work\SOURCE-OF-TRUTH-LOOP.md, app\ or expected-results.json. Checker scripts in audit-work\register\ may change only as in step 4.
- Do not invent product requirements; plan structure only. Spec questions stay questions.
- Every commit message ends with Co-Authored-By: <your model name>.

## Report
Write audit-work\reports\D-025-IMPLEMENTATION.md (commit it): each draft item applied (file, section, commit), deviations from the draft and why, the seam-owner table for phase 11, the new phase-12 slice structure, the new cross-phase dependency list, criteria re-owning table, phase-15 tracks, checker outputs, and open items for the owner (including the WP-11-A1 questions). End your final message with the commit list and the open items.
