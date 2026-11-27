# Task: Run the phase-10 gate for CrawlForge and close phase 10

Run this after prompt 03 (WP-10-04 finish) has committed. Expect about 1.5 to 2 hours (the Scale suite alone is about 50 minutes).

You are the phase-10 gate coordinator for CrawlForge, an offline-first desktop crawler and SEO auditor at E:\Crawlforge (.NET 10 backend, Electron shell, React frontend). All phase-10 work is committed: waves 10A0/10A/10B, contract amendments WP-10-A1 and WP-10-A2, and the WP-10-04 serial wiring including the fixes for the 2026-11-23 rehearsal defects. Your job is to prove phase 10 against the fixture site through the UI, write the phase report and set the ledger. You do NOT fix product code: if something fails, triage it and report it.

## Read first
1. E:\Crawlforge\CLAUDE.md and E:\Crawlforge\app\CODEMAP.md.
2. E:\Crawlforge\buildplan\AGENT-INSTRUCTIONS.md sections 5.5, 5.6 and 12 (phase 10 completes under the rules that applied before D-025; see the note at the top of the manual); buildplan\index.yaml; buildplan\phases\phase-10-flow-2-rendering-and-capture-modes.yaml (every workpiece's done_when, orchestrator_gates, criteria #50, #51, #52).
3. audit-work\prompts\14-phase-10-prompt.md, sections "Step 5: Phase gate" and "Final report" (your checklist).
4. audit-work\reports\phase-10\: PHASE-10-REPORT.md (skeleton to complete), gate-rehearsal-20261123\REHEARSAL-REPORT.md (procedure that worked, harness notes), WP-10-A2-REPORT.md, WP-10-04-FINISH-REPORT.md, the WP-10-0x reports and GATE-INCIDENTS.md.
5. audit-work\decisions-log.md D-021, D-022, D-023, D-024 (D-024: js-only-link is not testable in adaptive; consent stays in #50).
6. app\tests\fixture-site\README.md, expected-results.json, and the harness in app\tests\fixture-acceptance\.
7. audit-work\coordination\HANDOVER-2026-11-23.md section 3 (coordinator rulings to record in the report).

## Run, in order
1. Preflight: `git status --short` clean apart from untracked coordination notes; no stale processes on 47311/9222/9223; app-data backup %APPDATA%\CrawlForge -> %APPDATA%\CrawlForge-backup-<date>-gate.
2. `pwsh -NoProfile -File E:\Crawlforge\app\tools\gates\run-phase-gates.ps1 -Phase phase-10` in full, with MSBUILDDISABLENODEREUSE=1 in the calling environment. Record every command's exit code and key output. GATE-INCIDENTS.md lists known environmental issues (for example the Security.Tests DPAPI stall and its canonical --no-build supplement); treat those as the precedent says, and record them.
3. Fixture acceptance through the UI: js, dual and adaptive audits STARTED FROM THE UI with the mode chosen in UI-04 (harness ui_capture_mode_audit; never a REST start). Criteria #50 (js: js-only link, script-injected content, consent banner tag-before-consent), #51 (dual: late meta change with dual values, raw vs rendered word counts), #52 (adaptive: per-pattern capture overrides honoured, javascript-dependent-template). Also service-worker (informational) and soft-404-client-route.
4. UI walk with screenshots: URL detail rendered tab for /pages/late-meta.html and /pages/js-content.html INCLUDING the DOM, screenshot, console and waterfall viewers and the browser identity (WP-10-A2 done_when); rendered comparison surface and drill-down; run-view capture-mode indicator; UI-04 capture tab and the four CR-029 redirect toggles; UI-19 render tester; UI-21 settings browser.
5. Phase-09 regression: the HTTP run stays 17/17; `--surfaces UI-11,UI-12` shows missing-alt under Images and hreflang-no-return under Internationalization. If ui_walker's known under-wait gives a false negative, prove the surface manually over CDP as the rehearsal did and record both results.
6. `GET /__fixture/requests` nonGet == [] after every audit.

## If everything passes
- Ledger (orchestrator fields only): every phase-10 workpiece "completed" with completed_at; criteria #50, #51, #52 "completed"; phase-10 status "completed"; index.yaml status_summary counts consistent. Run `python audit-work/register/check_buildplan.py` and `python audit-work/register/check_traceability.py`; both must PASS; restore architecture\TRACEABILITY.md if the checker only rewrote line endings.
- Complete PHASE-10-REPORT.md per section "Final report" of 14-phase-10-prompt.md: verdict; per workpiece what was built, review rounds and acceptance evidence; contract re-locks (A1, A2); wiring; every gate command with exit code; fixture verdict tables (js, dual, adaptive, http regression); UI walk per surface; criteria #50-#52 with evidence; D-021 items' status; decisions D-023 and D-024; new defects with suggested owners for phase 11 onward; spec questions; deviations, including the S1 ruling, the CR-031 ruling that http-mode proxy capture is not required, the UI-21 additive wire completion in WP-10-04, and the coordinator mechanism changes on 2026-11-22/23 (chat coordinator with LongCat/MiMo builders, then Claude Code sessions).

## If anything fails
Do not change product code or expectations, and do not mark anything completed. Write the failures with triage (product, harness or environment; file:line; suggested owner) into PHASE-10-REPORT.md under "Gate result: FAILED" and stop.

## Rules
- dotnet with the working directory E:\Crawlforge\app and MSBUILDDISABLENODEREUSE=1; never the .NET 11 preview. UI automation only through a COPY of app\launch-crawlforge.ps1 with --remote-debugging-port=9222 (or 9223). Only "Fixture harness ..." projects; never touch the owner's real projects (for example "Airpower").
- Never edit app\src\, architecture\, audit-work\register\ data files, audit-work\SOURCE-OF-TRUTH-LOOP.md or expected-results.json. Harness-only bugs that block a run: minimal fix in app\tests\fixture-acceptance\ with the reason recorded, committed separately.
- Before every commit run `git status --short` and `git diff --stat`; stage explicit paths. Commits: evidence and report ("Phase-10 gate: ..."), ledger ("Phase-10 gate: ledger ..."), ending with Co-Authored-By: <your model name>. Never push, force, reset, rebase or amend.

End your final message with the verdict paragraph and the report path.
