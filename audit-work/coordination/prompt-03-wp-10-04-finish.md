# Task: Finish WP-10-04 (phase-10 serial wiring) for CrawlForge: rehearsal defects, A2 wiring, harness ruling

Run this after prompt 01 (WP-10-A2) and prompt 02 (D-024/D-025 recorded) have committed.

You are the coordinator-builder for the remaining WP-10-04 work on CrawlForge, an offline-first desktop crawler and SEO auditor at E:\Crawlforge (.NET 10 backend, Electron shell, React frontend). Phase 10 adds JavaScript rendering and capture modes. Most of WP-10-04 is committed (f4aa937 and follow-ups); a gate rehearsal on 2026-11-23 found three defects, and contract amendment WP-10-A2 has landed (route + browser identity). You finish the wiring so the real phase gate can pass. You build and verify yourself; you do NOT run the full phase gate (a separate session does that).

## Read first
1. E:\Crawlforge\CLAUDE.md and E:\Crawlforge\app\CODEMAP.md (section 4 audit execution path, section 9 frontend mounting, section 13 gaps #28-#33).
2. E:\Crawlforge\buildplan\AGENT-INSTRUCTIONS.md section 12; the WP-10-04 and WP-10-A2 blocks in buildplan\phases\phase-10-flow-2-rendering-and-capture-modes.yaml.
3. E:\Crawlforge\audit-work\reports\phase-10\gate-rehearsal-20261123\REHEARSAL-REPORT.md (defects D1-D3, spec questions S1/S2) and harness-fixes.md.
4. E:\Crawlforge\audit-work\reports\phase-10\WP-10-A2-REPORT.md (its wiring handoff) and WP-10-03-REPORT.md section 4.
5. The architecture sections cited by WP-10-04 and WP-10-A2, and the consent/MarTech section that ConsentModeAnalyzer implements.

## Owner rulings to apply
D-024 is already recorded in audit-work\decisions-log.md; read it and apply it. (S1: js-only-link is not testable in adaptive mode, so the harness gates it; S2: consent-banner tag-before-consent stays in phase 10 and D1 is fixed here.) If D-024 is missing, stop and report.

## Work items (each with tests that prove it; run them yourself)
1. D1, consent in full rendered audits: BuildStoredContextAsync (Host\Execution\AuditExecutionEngine.cs) builds PageAuditContext with CapturedRequests=null, so ConsentModeAnalyzer never sees the rendered page's analytics hits. Populate CapturedRequests from the stored NetworkWaterfall artifact for URLs with a rendered capture, mapped to the type the analyzer consumes. Add a cross-layer test: stored waterfall containing a pre-consent tag hit -> a consent finding through the real pipeline. No contract change; if one seems needed, stop and report.
2. D2, silent render failure: the CaptureModeCoordinatorFactory is composed without a logger (Host\Composition\EngineServicesModule.cs), so render failures are invisible. Pass the logger. Then root-cause why /live/odds.html (live websocket page) keeps its raw capture in js mode through the per-audit pool while the render tester (shared pool) renders it (about 20.8 s hard-cap capture). Compare pool options and the wait rule between the two paths. Fix the cause with a test if it is in the wiring or the per-audit options; if the fix belongs in accepted Crawler\Rendering code, make the minimal fix, cite it, and record it in your report. Failures must stay isolated per URL (spec §5.6.2).
3. D3, sitemap correlation: LoadCanonicalTargetsAsync queries link_edges.target_canonical_url; the column is canonical_target_url (Data.Migrations SchemaCatalog.Baseline.cs). Fix the query, add a test that runs correlation against a real migrated database, and confirm the warning disappears from an audit log.
4. A2 wiring (from the WP-10-A2 handoff):
   a. During capture, persist the console messages as a ContentArtifactKind.ConsoleLog artifact (JSON array, one per URL) and the resolved browser product/version on the URL record for rendered URLs and on the audit record for audits that render. The browser identity is available from the per-audit pool (see CdpRenderResult.Browser / ResolveBrowserInfo); keep non-js audits free of browser resolution.
   b. Frontend: implement the RenderedArtifactLoader over 'audits.getUrlArtifacts' and pass it where UrlDetailPanel mounts RenderedTab, so the DOM, screenshot, console and waterfall viewers show real data. Show the browser identity in URL detail and the run/report view where it fits the existing layout.
   c. Spec 03/03 §5.6.3 says audit comparison flags a browser-version change between compared audits. If AuditComparisonReader and its wire can carry that additively without a contract change, implement it with a test; otherwise list it in your report as a phase-12 item and do not change contracts.
5. S1 harness change: in app\tests\fixture-acceptance\harness\verdicts.py gate js-only-link as not_testable in adaptive mode with a reason citing D-024; keep the harness self-tests green and add one for this gating.
6. Update app\CODEMAP.md for everything above (close gaps #28, #29, #33 if done; update counts).

## Proof (you run it; this is not the full gate)
- dotnet build CrawlForge.sln 0/0; full solution tests; frontend typecheck, full tests, build; harness self-tests.
- One live end-to-end check of your wiring, using the harness and the debug-port copy of the launch script as in the rehearsal report: a UI-started js audit and a dual audit against the fixture site. Show: the consent finding present (D1); /live/odds.html rendered or its failure logged with a reason (D2); no sitemap-correlation warning (D3); URL detail for /pages/late-meta.html showing DOM, screenshot, console and waterfall plus the browser identity; nonGet == [] after each run.
- Data safety: back up %APPDATA%\CrawlForge to %APPDATA%\CrawlForge-backup-<date> before the first audit; only "Fixture harness ..." projects; never touch the owner's real projects (for example "Airpower"). Stop stale processes on ports 47311, 9222 and 9223 first; never edit the original launch script.

## Rules
- dotnet always with the working directory E:\Crawlforge\app and MSBUILDDISABLENODEREUSE=1 (pinned SDK; never the .NET 11 preview). Git Bash: MSYS_NO_PATHCONV=1 for /api/... arguments.
- Contracts are locked after WP-10-A2: no edits to CrawlForge.Contracts\ or frontend\src\contracts\. If you need one, stop and report it.
- Never edit architecture\, audit-work\register\, audit-work\SOURCE-OF-TRUTH-LOOP.md or app\tests\fixture-site\expected-results.json; never weaken a test or an expectation to make it pass. Spec doubts: stop that item and report it.
- Before every commit run `git status --short` and `git diff --stat`, and stage explicit paths only. Commits by work item, each starting "WP-10-04:", ending with Co-Authored-By: <your model name>. Never push, force, reset, rebase or amend. Do not change ledger statuses.

## Report
Write E:\Crawlforge\audit-work\reports\phase-10\WP-10-04-FINISH-REPORT.md (commit it): per item what changed with file:line, root cause of D2, test names, every command with exit code and counts, the live-check evidence (audit ids, screenshots in a subfolder), anything deferred and why, spec questions.
