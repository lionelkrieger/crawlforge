# CrawlForge routing — December 23 to lineup review December 28, 2026

D-068: current routing authority; earlier routing in the manual, phase headers, briefs and handovers is historical. Live assignments and evidence links: `audit-work/coordination/00-QUEUE-INDEX.md`. Build status remains in the plan. Dated history: `buildplan/history/ROUTING-HISTORY.md` and Git.

## Owner agreement, December 23

- Coordinator `chatgpt / gpt-6.3-astra` owns sequencing, brief preparation, technical decisions, checks, local checkpoint commits and ledger. Lionel decides product/specification changes and unresolved disputes. No push. See AGENTS.md for attribution.
- `longcat / LongCat-2.5-Preview` is primary builder. Give one outcome, confirmed references and open questions, named paths, proof and stop conditions. No editing outside grants, no hiding a source fault with UI wording (D-072). Return promptly on blockers. Coordinator checkpoints by explicit path on return or interruption; no builder Git writes unless delegated.
- `longcat / LongCat-2.6-Flash-Preview` scouts and investigates; promote to bounded builds after historical and live investigations plus a supervised build trial. Scout when evidence is missing; the coordinator may verify routine fixes directly. Never build from the scouting session. No other builder routes.
- Reviewer: fresh `chatgpt / gpt-6.3-astra`, high effort, no inherited discussion. First derive expected behaviour from approved sources and inspect the exact changes, tests, grants and real user path without the brief or builder conclusions. Then reconcile with reports, rerun selected checks and challenge the brief itself. Review linked changes together. Recheck fixes and affected behaviours. No waiver or stand-in; queue outstanding reviews if capacity runs out.
- Distinguish checkpoint, independent review, runtime proof and completion. None implies the next. Demonstrate the user outcome through UI or MCP on the fixture; D-066 and the proof rules remain binding. Never touch owner projects.

## Shared machine

Start with two disjoint writers plus one investigator and an independent reviewer. Reserve output trees, processes, contracts and data as well as source/test paths. One major backend run, one frontend build, one shared contract writer, one live fixture/conformance or acceptance run at a time. Freeze relevant inputs during proof. Scale to three writers when independent and stable; reassess further increases against machine load, review capacity, ownership and phase ceilings. Diagnose conflicts rather than blind retries. Avoid stacking unreviewed dependencies.

## Horizon

2.5: owner reported 34.6M remaining Dec 23, expires Dec 28. Flash: separate 5M/day, resets 18:00 SAST. Tencent and Alibaba exhausted. Prioritize useful approved implementation, repairs and fixture evidence. Keep at least three independent briefs in reserve; refill as each is assigned and alert Lionel before capacity or prerequisites put that at risk. Hold WP-12-13 sandbox security and WP-12-16 integration for January. Lionel approved CR-035/036 for implementation Dec 23 (D-073/074); normal grants and review still apply. On or after Dec 28 ask for the new lineup before starting any new workpiece; only continue open jobs on active plans until answered.

## Change log

- 2026-12-23: Lionel approved Astra coordination, isolated Astra review, Flash trials, staged parallelism and actual contributor credit, replacing the 13:00 provisional method. Earlier entries through 12:55 in Git at `3a1a358`.
