# Task: Finish contract amendment WP-10-A2 for CrawlForge (render-artifact route + persisted browser identity)

You are the builder AND coordinator for WP-10-A2 on CrawlForge, an offline-first desktop crawler and SEO auditor at E:\Crawlforge (.NET 10 backend, Electron shell, React frontend). The owner approved it as decision D-023 (see audit-work\decisions-log.md). It is a serialized contract amendment: nothing else builds in phase 10 while it runs. ADDITIVE ONLY: never rename, renumber, reorder or remove an existing member, parameter, route, column or type.

## Read first
1. E:\Crawlforge\CLAUDE.md and E:\Crawlforge\app\CODEMAP.md.
2. E:\Crawlforge\buildplan\AGENT-INSTRUCTIONS.md sections 11 and 12.
3. The WP-10-A2 block in E:\Crawlforge\buildplan\phases\phase-10-flow-2-rendering-and-capture-modes.yaml (your contract: deliverables, contract_tests, verification_commands, done_when). The WP-10-A1 block in the same file is the precedent.
4. Precedent commits: `git show --stat 2cb4311` (A1 contracts), `git show 0307fe8` (A1 schema v5 + wire mapping, both providers, including the SQLite FK-rebuild lesson about SchemaCatalog.AdditiveVersionTables). Follow the same patterns.
5. E:\Crawlforge\audit-work\reports\phase-10\WP-10-03-REPORT.md section 4 (the frontend RenderedTab expects RenderedUrlArtifacts).

## Current state (uncommitted in the working tree, made by an earlier worker that ran out of steps)
Step 1 (contracts) is done but not fully verified:
- C#: ContentArtifactKind.ConsoleLog = 4 (Enums\PlatformEnums.cs); AuditDto and UrlRecordDto += RenderBrowserProduct / RenderBrowserVersion as [AdditiveMember] init properties (Entities\CoreEntities.cs, Entities\CrawlEntities.cs).
- Frontend: RenderBrowser interface; AuditSummary/UrlRecordSummary += renderBrowser; UrlArtifactsResponse; route 'audits.getUrlArtifacts' GET /api/audits/{id}/urls/{urlId}/artifacts (additive, enveloped) in routes.ts + contracts-map.ts; 'consolelog' in the artifact-kind vocabulary.
- Tests extended in CrawlForge.Contracts.Tests (EnumVocabularyTests, AdditivePolicyTests, FrontendMirrorParityTests), app\tests\frontend\contracts\routes.test.ts and src\contracts\api\vocabulary.test.ts.
- Last known: build 0/0; Contracts.Tests 68/69, the failure being its own new UrlArtifactsRouteAndResponseMirrorsTheContract (assertion fixed, never re-run). Frontend typecheck/tests/build never run.
Review this work critically before building on it: check it against the brief above and fix what is wrong.

## What to do
1. Verify and finish step 1: Contracts.Tests green; frontend `npm run typecheck`, the contracts tests, `npm run build` green.
2. Step 2, schema v6 (both SQLite and MySQL, one logical catalog, following v5): nullable render_browser_product / render_browser_version columns on audits and url_records; repository round-trip for the new DTO members; migration and repository tests green (they will fail until this lands: that is expected). Keep the v3 FK-rebuild rendering correct at its own version.
3. Step 3, API and conformance:
   - Wire records: audit summary/detail and URL summary/detail wire records += renderBrowser { product, version } (null unless both values present), mapped from the DTOs.
   - New read-only action GET api/audits/{id}/urls/{urlId}/artifacts returning UrlArtifactsResponse: renderedDom (RenderedDom artifact text), screenshotBase64 (Screenshot artifact bytes as base64), networkWaterfall (NetworkWaterfall JSON array), consoleMessages (ConsoleLog JSON array), captureSource and renderBrowser from the URL record. Missing artifacts are null. Unknown audit or URL gives the same 404 envelope the sibling URL-detail route uses. Read through the existing repositories and content store only; no writes.
   - Contract tests: UrlArtifactsWireConformanceTests in app\tests\CrawlForge.ContractConformance.Tests, feeding artifacts stored through the real writers (NetworkWaterfallArtifactWriter and the content store) through the real route, asserting the exact wire shape including the all-null case. Update the pinned route-catalog counts and per-route cases (PayloadInventoryTests 109 -> 110 operations, 89 -> 90 groups; RestEnvelopeConformanceTests count and a case for the new route; inventory\payload-inventory.json; the captured sweep). Add renderBrowser to the relevant wire conformance assertions.
4. Run the WP-10-A2 verification_commands plus: the full solution test run (MSBUILDDISABLENODEREUSE=1), the frontend full test suite, typecheck and build. Everything must be green except tests that were already failing before your changes; prove any such pre-existing failure (for example the same test failing at commit 3b95f7d via a temporary `git worktree add` in %TEMP%, removed afterwards). Never use git stash.

## Rules
- Run all dotnet commands with the working directory E:\Crawlforge\app (the SDK is pinned there by global.json; from the repo root a .NET 11 preview is picked up, never use it). Set MSBUILDDISABLENODEREUSE=1. In Git Bash, prefix commands carrying /api/... with MSYS_NO_PATHCONV=1.
- Do not start the desktop app or the fixture site; this workpiece is proven by contract and conformance tests (the UI proof happens in a later workpiece).
- Never edit architecture\, audit-work\register\, audit-work\SOURCE-OF-TRUTH-LOOP.md or app\tests\fixture-site\expected-results.json. If the spec looks wrong or ambiguous, stop that item and report it.
- Do not touch engine or capture code (Host\Execution, Host\Composition, Crawler\Capture, Crawler\Rendering) or frontend surfaces; persisting the browser identity and console log during capture, and the frontend artifact loader, are the next workpiece. List what that workpiece needs in your handoff.
- Commits (never push, force, reset, rebase or amend):
  a. "WP-10-A2: ..." with the contract, schema, API and test changes (stage by explicit paths; leave unrelated untracked folders such as audit-work\coordination alone).
  b. A ledger commit: in the phase-10 YAML set WP-10-A2 status "completed" with assigned_agent, started_at and completed_at; in index.yaml move the counts (pending -1, completed +1). Message: "WP-10-A2: ledger (completed) — contracts RE-LOCKED".
  End every commit message with Co-Authored-By: <your model name>.

## Report (also write it to E:\Crawlforge\audit-work\reports\phase-10\WP-10-A2-REPORT.md and include it in commit a)
What changed per step with file:line; review findings on the step-1 work; every verification command with exit code and counts; pre-existing failures with evidence; the wiring handoff for the next workpiece (exact types, call sites, where the browser identity and console messages are available during capture); spec questions if any.
