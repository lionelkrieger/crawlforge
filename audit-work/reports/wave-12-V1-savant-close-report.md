# Wave-12-V1 — Savant Close Report (D-045 trigger: both Savant workpieces closed)

Date: 2026-12-13, ~13:50 SAST (11:50Z). Orchestrator: lead.
Trigger: WP-12-20 and WP-12-19 both completed and committed well before the
23:00 SAST Savant sunset; the sunset reminder is disarmed.

## WP-12-20 — Crawl Inputs in Project Setup (UI-04)

- Commit: `b5fa029` (13 files, +1345). Ledger: `ff4f270`.
- Builder: subq / subq-savant-1.4, single builder, clean completion with report.
- Wall time: ~09:09–09:40Z (~31 min).
- Review: lead, 1 round, APPROVED. Spot re-run: project vitest 87/87 (exit 0);
  wire-conformance key count 15→17 verified.
- Tokens/credits: not exposed to builder or orchestrator by the harness.
- Finish tier: standard. Escalations: none.
- Handoff: `WP-12-20-HANDOFF.md` (start call sites → buildAuditStartRequest;
  engine sitemap-seeds / robots-policy call sites) → WP-12-17.

## WP-12-19 — Robots Resilience + Governance Unreachable Verdict

- Commit: `e2243d6` (27 files, +2370/−53). Ledger: `46aa683`.
- Builder lineage (all subq / subq-savant-1.4):
  - a `4bf83346`: ~09:09–09:59Z (~50 min) — turn ended without report;
    incomplete; two compile breaks left (RobotsResolution undefined, UrlFact arity).
  - b `b797b060`: ~10:02–10:12Z (~11 min) — fixed both compile breaks
    (lead-verified), then died without a closing message.
  - c `2144d6f1`: dispatched ~10:25Z — orphaned by the harness restart
    (~10:25–11:00Z, GUI port changed); zero output.
  - #3 `95a53aef`: ~11:02–11:35Z (13:02–13:35 SAST, ~33 min) — clean
    completion with full report.
- Review: lead pre-review during the lineage (crawler side + Geo spec-faithful;
  parked findings carried in the successor packet); final review of #3:
  ownership clean (incl. Geo + D-044(6) harness grants), diffs spec-faithful
  (§4.4.1 status mapping / bounded 1-2-4s back-off / Retry-After shortens-only /
  60s unreachable TTL / 30-day last-good; RFC 9309 §2.2.1 merge; era-aware
  probe-2 baseline derived from the EVALUATORS registry). 1 round, APPROVED.
- Lead spot re-runs (canonical SDK 10.0.404 from app/): Crawler
  Politeness|Sitemaps **121/0**; Intelligence Geo **52/0**; harness self-tests
  **67 OK** (builder sandbox counts 118/52/67 — canonical filter catches 3 more).
- Tokens/credits: not exposed. Finish tier: standard.
- Parked finding resolved: unused RobotsCacheOptions.MaxRetryDelay removed;
  bounded schedule documented as the cap.
- Completion basis: phase-11 precedent (D-025(b)/D-040) — engines complete at
  builder-verified + orchestrator-reviewed before wiring. Live CR-032 trap
  proof (robots-duplicate-group + robots-503-control end to end) moves to the
  wave-12-V1W slice gate after WP-12-17 wiring; the 503 trap needs a dedicated
  `--robots-503` harness run. Browser-UA diagnostic probe + AIMD-on-retries
  confirmation carried in `WP-12-19-HANDOFF.md` for 17.

## Reviewer route note

The harness displays the lead model as `subq-savant-1.4`; the runtime reports
`qwen4-max`. Recorded as the harness reports it.

## Escalations (session-wide, at report time)

1. **LongCat route instability**: 0 clean completions in 4 attempts — 01a died
   mid-build; 03a died after sending the verified TLS-gap finding (→ D-046);
   01b orphaned by the harness restart after completing implementation + all
   test files; 03b died ~18 min in with zero output. Staggered re-dispatches
   per owner instruction (one LongCat stream, no retry loops). 01#3
   (`47c9fe29`, 5th attempt) running and producing at report time. If it also
   dies, route options (D-045 Tencent overflow / lead-built exceptions) go to
   the owner before further attempts.
2. **Harness restart** ~10:25–11:00Z orphaned two running children without
   death notifications (GUI port 58174→61108); detected via process check.
3. **Sandbox obj/bin ACL denials** → per-agent scratch-tree adaptations
   (builder-verified); the ACL-repair skill verdict was NOT_THIS_CLASS. Owner
   switched the session to full file access ~11:25Z; canonical builds work
   since (lead spot re-runs use canonical paths).
4. **D-046 (owner ruling)**: TLS-outcome contract gap → serialized WP-12-A2
   (migration v8) after the V1 builds close; WP-12-03 delivers 6/8 capabilities
   now, reopened for CAP-D2-112/118 after A2; WP-12-17 waits on A2 + reopen.
5. **Lead compile unblock in 03 territory** (`980f726` + `5bf3d0c`): three
   mid-edit syntax repairs in the inherited Security code so the tree builds;
   no design choices changed; 03's successor must reconcile the pre-D-046
   certificate/TLS evaluators with the ruling.

## LongCat pack usage

The harness does not expose per-child token/credit usage to the orchestrator.
D-045 roster baseline: ~45.6M tokens, expires 2026-12-28. No rate-limit error
text surfaced from any child (deaths arrived without closing messages).

## Wave state at report time

- wave-12-V1: A1 ✓ (`3132370`), 20 ✓ (`b5fa029`), 19 ✓ (`e2243d6`);
  01 in_progress (#3 fixing 6 test failures; lead baseline 29/35, governance
  PASS); 03 pending (re-dispatch after 01 closes); 02 pending (after 03).
- Next: WP-12-A2 (lead-built, serialized, migration v8) after the V1 builds
  close → WP-12-03 reopen (CAP-D2-112/118) → WP-12-17 (V1W wiring; F5 note +
  19/20 handoffs + dedicated --robots-503 gate run).
- Savant sunset 23:00 SAST: both workpieces closed ~11:45Z, inside the window;
  reminder disarmed.