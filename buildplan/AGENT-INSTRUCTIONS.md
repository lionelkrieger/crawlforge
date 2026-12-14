# CrawlForge — Coding Agent Operating Manual & Concurrency Protocol

| Document control | Value |
|---|---|
| Identifier | CF-BUILD-OPS |
| Version | 2.2 |
| Applies to | Every agent (orchestrator and builders) dispatching or executing workpieces in `E:\Crawlforge\buildplan\phases\` (phase-08 onward; phases 00–07 are frozen history in `buildplan\v1.1\`) |
| Build root | `E:\Crawlforge\app\` |
| Specification root (read-only) | `E:\Crawlforge\architecture\` (26 domain files + README) |
| Orchestration ledger | `E:\Crawlforge\buildplan\index.yaml` |
| Amendment record | v2.2d (2026-12-13): D-045 amends D-043/D-044 slice-V1 routing (sub-revision of v2.2, no version bump) — on 2026-12-13 only, `subq / subq-savant-1.4` builds WP-12-19/20 and `longcat / LongCat-2.5-Preview` builds WP-12-01/02/03, all as `subagent` builders with explicit provider/model under the `alibaba / qwen4-max` orchestrator (D-037 review of every diff unchanged; `tencent / hy4` second reviewer where required); Savant is not used after 2026-12-13 (free preview ends, owner declines paid use) — any Savant workpiece not completed by 23:00 SAST on 2026-12-13 stops at a clean committed checkpoint with a written hand-off to LongCat; from 2026-12-14 LongCat is the primary standard-tier builder and the Tencent models are overflow/escalation only; the bake-off becomes Savant vs LongCat with the D-042 recording fields; review finding F7 lapses (WP-12-01 moves to LongCat). Also carries D-044's standard-tier admission of `subq / subq-savant-1.4` into §10.5. Routing-only: no architecture, register, contract or plan-scope change. v2.2c (2026-12-12): D-043 amends D-042's slice-V1 routing (sub-revision of v2.2, no version bump) — the owner found the Alibaba plan at 72% used (about 22,500 of 80,000 left, resetting 2026-12-29; plan ending 2026-12-28) and the Tencent plan at 39% (about 1,580 of 2,600 points left; plan ending 2027-01-01), so phase-12 slice V1 builds move to Tencent-hosted standard-tier models; `alibaba / qwen4-max` stays orchestrator per D-037. The bake-off keeps recording provider/model, tokens/credits, review rounds, finish tier and wall time per report; the wave-12-V1W cost table keeps reporting Alibaba and Tencent month-to-date usage plus a V2 estimate before the owner confirms the V2 roster; builds prefer off-peak Tencent billing windows (weekends all day; weekdays outside 09:00-12:00 and 14:00-18:00 Beijing time) where the harness allows. LongCat's billing provider is not recorded in the repo (direct `longcat` endpoint), so WP-12-02/03 keep the D-042 LongCat assignment, flagged to the owner. Routing-only: no architecture, register, contract or plan-scope change. v2.2b (2026-12-04): D-042 amends D-037 builder routing (sub-revision of v2.2, no version bump) — LongCat (`longcat / LongCat-2.5-Preview`) joins the standard tier as first-choice standard-tier builder, never orchestrator, wiring owner or reviewer; D-037's LongCat exclusion is lifted, its other exclusions stand; §10.5 gains the slice-V1 bake-off (LongCat → WP-12-02/03, `tencent / mimo-v2.6-flash` → the comparable WP-12-01, all starting at standard tier with §10.5 escalation unchanged), per-V1-workpiece recording of tokens/credits and wall time, and the wave-12-V1W owner gate report (per-model cost and review-round table, Alibaba and Tencent month-to-date plan usage, V2 estimate on measured rates) before any V2 dispatch. Routing-only: no architecture, register, contract or plan-scope change. v2.2a (2026-12-04): phase-12 cross-slice surface follow-up (sub-revision of v2.2, no version bump) — the WAF specialist entry (UI-16) is built by WP-12-08 (slice V2), so it is removed from WP-12-17's V1 mounting/reachability set and added to WP-12-18 (V2); WP-12-03's done_when now walks security findings in UI-12/UI-13 and defers the WAF surface walk to wave-12-V2W. The same pattern was found for the user-dictionary settings section (UI-21), built by WP-12-10 (slice V3): removed from WP-12-18's V2 mount/walk surface set and left to WP-12-16 (V3W, which already mounts UI-21 settings). index.yaml V2 smoke mirror updated. Plan-only; no workpiece moved between slices; no architecture, register or contract change. v2.2 (2026-12-04): phase-12 vertical-slice amendment (D-025(b), D-039, D-040) — the phase-12 YAML is restructured from horizontal waves 12A/12B/12C into six ordered waves (12-V1 → 12-V1W → 12-V2 → 12-V2W → 12-V3 → 12-V3W) with per-slice wiring workpieces WP-12-17 (V1) and WP-12-18 (V2) beside the narrowed WP-12-16 (V3 + full flow-4 phase gate); each later slice's build workpieces depend on the previous slice's wiring workpiece; §5.5 gains the per-slice wiring wave and the D-039 WiringGate step; §9 phase-12 row and index.yaml (max_parallel_agents 8, workpiece_ids, vertical_slices) updated; owner ruling D-040 keeps WP-12-10 in V3, so the phase-13/14 cross-phase notes are unchanged. Plan-only: no architecture, register or contract change. v2.1 (2026-11-23): D-025 process changes adopted — fast-track additive amendments (§11), tiered discoveries with same-day ruling log (§12.4), living-architecture reading beyond `context_files` (§3), workpiece-level cross-phase dependencies + one seam owner per wave (§4, §5.1), phase-12 vertical slices with per-slice wiring/smoke (§5.5, §9), criteria #1–#48 close at their earliest proving gate + parallel phase-15 tracks (§8); **phase 10 completes under the previous (v2.0) rules**. v2.0 (2026-11-17): plan rebuilt around end-to-end flows after runtime-probe-2 disproved the v1.1 completion claims (43/43 workpieces, 48/48 criteria declared complete while no audit could run from the UI and 16/24 surfaces were unreachable). Carried over unchanged from v1.1: orchestrator-only ledger (section 5), blocker reporting (section 7), CF_AGENT_ID build isolation + team execution (section 10), serialized contract/dependency amendments (section 11), orchestrator wave gates (section 5.5). New in v2.0: capability baseline with evidence levels (capability-baseline.yaml), fixture acceptance rule (section 12.1), contract-conformance rule (section 12.2), UI reachability rule (section 12.3), discovery protocol (section 12.4), done_when completion gate (section 5.6), serial shared-wiring workpiece per phase. The full v1.1 amendment history (WP-00-01 scope corrections, WP-02-D1/A1 through WP-07 defect ledger D1-D15, the ratified criterion-#40 composite gate) is preserved verbatim in buildplan\v1.1\AGENT-INSTRUCTIONS.md and remains binding precedent where referenced. HOTFIX-01 (commit db53378) and HOTFIX-01b (commit fc9ac0f) are recorded as completed workpieces WP-08-01/WP-08-02. |

This manual is **mandatory**. An agent that violates the Context-Isolation Rule, the File-Ownership Rule, the Clean-Room Guardrails, or the v2.0 Proof Rules (§12) invalidates its workpiece regardless of test results.

> **Changes adopted by D-025 (2026-11-23) — manual version 2.0 → 2.1.** This revision adopts the
> owner's D-025 process changes: fast-track additive contract amendments (§11), tiered discoveries
> with a same-day orchestrator ruling log (§12.4), reading living architecture files beyond
> `context_files` (§3), workpiece-level cross-phase dependencies and one seam owner per wave (§4,
> §5.1), phase-12 vertical slices with per-slice wiring and smoke tests (§5.5, §9), and criteria
> #1–#48 closing at the earliest gate that proves their surface with parallel phase-15 tracks (§8).
> **Phase 10 completes under the previous rules (v2.0):** its entries, statuses, counts and gate
> cadence are unchanged by this revision. Guardrails are unchanged: fixture harness + CDP UI walker,
> contract-conformance suite, clean-room/governance analyzer, disjoint `owned_paths` + `CF_AGENT_ID`
> isolation, orchestrator-only ledger with wave gates, crawl-safety assertions (`nonGet == []`,
> never-place-bet).

---

## 1. Mission & Directory Boundaries

CrawlForge is a standalone, offline-first desktop website crawler and auditor: an Electron shell supervising a local ASP.NET Core (.NET 10) backend, communicating over loopback REST + a real-time hub, with all persistence local (embedded SQLite by default, optional user-owned MySQL). There are **no accounts, no licenses, no entitlements, no telemetry, and no vendor services**.

Three strict boundaries exist in `E:\Crawlforge`:

1. `E:\Crawlforge\architecture\` — verified, **read-only** modular specifications. Never write, rename, or delete anything here.
2. `E:\Crawlforge\buildplan\` — orchestration files. **Read-only for builder agents.** Only the orchestrator writes the status/claim/timestamp fields defined in §5; phases and workpieces are restructured only through a formal orchestrator amendment (§11).
3. `E:\Crawlforge\app\` — the application under construction. Builder agents may create/modify files **only inside the `owned_paths` of their dispatched workpiece**.

The master files now live at `E:\Crawlforge\architecture\baseline\functional-specification.md` (FS-CRAWL-001) and `E:\Crawlforge\architecture\baseline\crawlforge-extensions-and-ui-stack.md` (FS-CRAWL-002). They are immutable history and **must never be opened by coding agents** (see §3). The living specification is the modular `E:\Crawlforge\architecture\` domain files (v2.0, change records CR-001…CR-018 applied); where baseline and living files differ, the living files govern.

---

## 2. Workspace Topology (target layout inside `E:\Crawlforge\app\`)

Phase 00 creates this skeleton; later workpieces fill only their owned subtrees.

```text
E:\Crawlforge\app\
│   CrawlForge.sln
│   Directory.Build.props                  <-- Server GC, nullable, analyzers, TFM net10.0, CF_AGENT_ID output isolation (§10.2)
│   package.json                           <-- npm workspaces root (frontend, electron, mcp-stdio-adapter)
│   tsconfig.base.json
│   .gitignore                             <-- bin/ obj/ TestResults/ node_modules/ (agent-scoped artifacts never committed)
│
├───src\
│   ├───backend\
│   │       CrawlForge.Contracts\          <-- LOCKED after Phase 00: C# interfaces, enums, DTOs
│   │       CrawlForge.Host\               <-- ASP.NET Core composition root, loopback binding, module discovery
│   │       CrawlForge.Security\           <-- ISecretProtector, port handshake, minidump crash handler
│   │       CrawlForge.Data.Sqlite\        <-- WAL provider + native extension loader
│   │       CrawlForge.Data.MySql\         <-- external provider + connection tester
│   │       CrawlForge.Data.Migrations\    <-- 40-object versioned migrations + deterministic seeding
│   │       CrawlForge.Data.Repositories\  <-- CQRS read/write repositories, aggregation, archive import/export
│   │       CrawlForge.Data.ContentStore\  <-- compressed content-artifact store + retention pruner
│   │       CrawlForge.Crawler\
│   │       │   Limits\                    <-- Unlimited Limits Resolver, robots.txt, virtual robots
│   │       │   Politeness\                <-- AIMD controller (R0, alpha, beta, kappa, EWMA TTFB)
│   │       │   Canonicalization\          <-- canonical URL + on-the-fly regex rewriter
│   │       │   Frontier\                  <-- priority frontier, per-host sub-queues, checkpoints
│   │       │   Fetching\                  <-- HTTP fetcher, redirect recorder, signed requests, pre-crawl validation
│   │       │   Waf\                       <-- 200-OK WAF/challenge fingerprinting pass
│   │       │   ListMode\                  <-- list ingestion + redirect migration matrix validator
│   │       │   Rendering\                 <-- headless Chromium pool (stealth, infinite-scroll, console)
│   │       │   Proxy\                     <-- built-in loopback intercepting proxy + upstream routing
│   │       │   Scheduling\                <-- scheduled audits background service
│   │       CrawlForge.Audit\
│   │       │   Pipeline\                  <-- 8-step orchestrator, tolerant DOM parser, element inventory
│   │       │   Scoping\                   <-- Scoped Visible Text Tree, content_scope_profiles
│   │       │   Indexability\              <-- status/soft-404, header-vs-HTML equivalency, response-vs-rendered
│   │       │   ContentQuality\            <-- shingles, Flesch, Hunspell, pixel-width SERP/social
│   │       │   LinkGraph\                 <-- DOM-zone classification, weighted PageRank / link equity
│   │       │   StructuredData\            <-- JSON-LD/Microdata, i18n, mobile, technology detection
│   │       │   Accessibility\             <-- a11y rule families
│   │       │   Performance\               <-- rendered CWV, budgets, code coverage, composition
│   │       │   Custom\                    <-- extraction, search, JS snippets
│   │       │   Scoring\                   <-- category/overall scores, finding suppression
│   │       CrawlForge.Intelligence\
│   │       │   NGrams\                    <-- 4-zone n-gram & topical density analyzer
│   │       │   Embeddings\                <-- local ONNX / loopback-daemon vectors, semantic linking
│   │       │   Geo\                       <-- llms.txt validation, AI bot governance matrix, generator
│   │       │   MarTech\                   <-- tag/container inventory, dataLayer, Consent Mode v2
│   │       │   LogAnalyzer\               <-- offline streaming log import, bot CIDR, correlation
│   │       CrawlForge.Api\
│   │       │   Controllers\               <-- all 88 loopback REST routes
│   │       │   Hubs\                      <-- SignalR hub: 19 events, throttling, 2s system-health
│   │       │   Metrics\                   <-- pull-only /metrics Prometheus exposition
│   │       CrawlForge.Export\             <-- Excel/CSV/HTML/PDF/XML sitemap + encrypted destinations
│   │       CrawlForge.Mcp\                <-- local MCP server: loopback SSE, 8 tools / 15 resources / 5 prompts
│   │
│   ├───frontend\                          <-- React + Vite renderer (Mantine v7/v8, Zustand)
│   │   └───src\
│   │       contracts\                     <-- LOCKED after Phase 00: TS API/Hub DTO types
│   │       shell\                         <-- AppShell, dockable split panes, Ctrl+K palette, status bar
│   │       theme\                         <-- dark-first Mantine theme
│   │       store\                         <-- Zustand normalized store + plugin hook bus
│   │       grid\                          <-- TanStack Table + Virtual grids (<=50 DOM rows)
│   │       charts\                        <-- Apache ECharts dashboards
│   │       graphs\                        <-- Sigma.js + Graphology (Web Worker layout)
│   │       surfaces\                      <-- explorers\ dashboards\ single-page\ (report surfaces)
│   │       tools\                         <-- standalone tools, SERP preview, Finder picker
│   │       plugins\                       <-- plugin scanner UI, sandboxed iframe bridge
│   │
│   ├───electron\                          <-- main process: window catalog, backend supervisor, preload
│   └───mcp-stdio-adapter\                 <-- packaged stdio child-process bridge to loopback API
│
├───assets\                                <-- bundled, offline-only catalogues (never fetched at runtime)
│       waf-signatures\  stopwords\  dictionaries\  font-metrics\  tech-fingerprints\
│       bot-cidr\  ai-agent-profiles\  onnx-model\  export-templates\  plugin-schema\
│
├───tests\
│       CrawlForge.Contracts.Tests\  CrawlForge.Security.Tests\
│       CrawlForge.Data.Sqlite.Tests\  CrawlForge.Data.MySql.Tests\
│       CrawlForge.Data.Migrations.Tests\  CrawlForge.Data.Repositories.Tests\
│       CrawlForge.Crawler.Tests\          <-- per-area subfolders: Limits\ Frontier\ Fetching\ Waf\ ...
│       CrawlForge.Audit.Tests\            <-- per-area subfolders: Pipeline\ Indexability\ ...
│       CrawlForge.Intelligence.Tests\     <-- per-area subfolders: NGrams\ Embeddings\ Geo\ ...
│       CrawlForge.Api.Tests\  CrawlForge.Export.Tests\  CrawlForge.Mcp.Tests\
│       frontend\                          <-- vitest: contracts\ shell\ grid\ charts\ tools\ plugins\
│       electron\
│       CrawlForge.E2E.Tests\  CrawlForge.Boundary.Tests\
│       CrawlForge.Scale.Benchmarks\  CrawlForge.Acceptance.Tests\
│
├───tools\
│       governance-analyzer\               <-- static negative-requirement verifier (Phase 00)
│       network-audit\                     <-- air-gap boundary harness (Phase 07)
│
├───packaging\                             <-- offline installers, asset manifest (Phase 07)
└───docs\acceptance\                       <-- sign-off reports (Phase 07)
```

Per-agent build artifacts live in each project's `obj\<CF_AGENT_ID>\` and `bin\<CF_AGENT_ID>\` (§10.2); they are transient and git-ignored.

---

## 3. Context-Isolation Rule (mandatory)

1. Before writing any code, load the files listed in your workpiece's `context_files` array; every entry is an exact path inside `E:\Crawlforge\architecture\`. Builders may also read other **living** architecture domain files (anything outside `architecture\baseline\`) when a cross-reference or a neighbouring capability needs checking; record the extra file and the reason in the builder report. Baseline masters remain forbidden (item 2).
2. **Never open** `E:\Crawlforge\architecture\baseline\functional-specification.md` or `E:\Crawlforge\architecture\baseline\crawlforge-extensions-and-ui-stack.md` (the monolithic masters FS-CRAWL-001 / FS-CRAWL-002, frozen as history). They are reserved for auditors and change-record authors, not builders.
3. Reading a living architecture file outside `context_files` is not a blocker; acting on a contradiction is. If a file outside your context changes your understanding of the requirement, report the citation in your handoff and ask the orchestrator to confirm before writing code that depends on it.
4. `E:\Crawlforge\architecture\README.md` may be consulted **only** to resolve a path ambiguity, never as a substitute for the domain files (it is a summary; the domain files are normative).
5. The living architecture files are the v2.0 specification: the masters' content plus applied change records CR-001…CR-018 (see `architecture\changes\INDEX.md`, read-only). Where a domain file quotes a cross-reference (e.g. "§9.2"), the content you need is already inside your listed files or in the locked contracts. Treat the contracts as the compiled form of cross-module agreements. If a domain file appears to conflict with a locked contract, that is a discovery (§12.4) — stop and report; never pick a side yourself.
6. The orchestrator-built **dispatch packet** (§5.1) is the builder's complete task definition. Builders load nothing beyond the packet, this manual, their `context_files`, and — per item 1 (D-025e) — living architecture files consulted for cross-references, recorded in the builder report.

---

## 4. File-Ownership & Parallel Safety Rule (mandatory)

1. Your workpiece's `owned_paths` are your **only** write boundary inside `E:\Crawlforge\app\`. Create/modify/delete files nowhere else — not in sibling projects, not in shared config, not in another agent's test folder.
2. Workpieces in the same `parallel_group` (wave) are guaranteed to have **zero `owned_paths` overlap**. If you discover an overlap, treat it as a plan defect: report a blocker (§7) and stop; never "coordinate" by writing into the other agent's tree. Unowned shared seams are the mirror-image defect: before dispatch the orchestrator names **one owner per shared seam per wave** in the dispatch packet (Host/Execution, Host/Composition, Audit/Pipeline, frontend `App.tsx`/`store`/`shell`, `CrawlForge.Contracts` + frontend contracts, `Data.Migrations`, `Crawler/Rendering`, `Crawler/Capture`, `surfaces/project`, `surfaces/explorers/UrlDetailPanel`); phase-11 and phase-12 record the map per wave as `seam_owners` in their phase YAML (validated by `check_buildplan.py`). A builder needing another wave's seam reports a wiring need in its handoff instead of writing there.
3. **Contract lock.** `src\backend\CrawlForge.Contracts\` and `src\frontend\src\contracts\` are frozen at the end of Phase 00. From Phase 01 onward:
   - Code **against** the locked interfaces/DTOs/TS types. Implement them; do not edit them.
   - If a contract is missing, wrong, or insufficient for your task, **report a blocker** (§7) naming the exact contract member and the required change. The orchestrator routes contract changes through a serialized amendment workpiece (§11); mid-phase mutation of shared contracts is forbidden.
   - Additive-only evolution applies (precedence rule 3): new optional fields may be proposed, parent fields may never be renamed or repurposed.
4. Project files (`.csproj`) inside your owned project folder are yours; the solution file, `Directory.Build.props`, root `package.json`, and workspace configs belong to Phase 00 / Phase 07 / the orchestrator only. New project references are added to **your own** `.csproj`, never to shared build files. Mid-phase package/dependency additions go through a serialized dependency amendment (§11); builders never run `npm install` (§10.3).
5. Test placement: each workpiece owns a dedicated test subfolder (see `owned_paths`). Use the workpiece's `verification_commands` filter (e.g. `--filter FullyQualifiedName~Waf`) so parallel agents never run each other's failing tests. All `dotnet` commands run under your `CF_AGENT_ID` (§10.2) so build/test artifacts never collide.
6. Assets: bundled catalogues live in the `assets\` subfolder assigned to your workpiece. Never introduce a runtime download path for any asset (negative requirements E2, E4, E8).

---

## 5. State Machine Protocol (orchestrator dispatch → execute → verify → record)

Workpiece states: `pending → in_progress → verifying → completed | blocked`.

**Ledger authority (v1.1).** The orchestrator is the **only** writer of `index.yaml` and the phase YAMLs. Builder agents never edit any file under `E:\Crawlforge\buildplan\`. All state transitions are performed by the orchestrator on behalf of builders, based on builder reports. This removes last-writer claim collisions by construction.

### 5.1 Dispatch (replaces agent self-claim)

1. The orchestrator reads `index.yaml`. A phase is dispatchable when its `depends_on_phases` are all `completed` (Phase 00 has none). Within a phase, a workpiece is dispatchable when `status: pending` **and** every entry in `depends_on_workpieces` is `completed`, **and** every `depends_on_workpieces_cross_phase` entry recorded in its phase YAML is `completed`. Cross-phase workpiece dependencies are created only by orchestrator amendment (§11) and never by a builder.
2. The orchestrator respects `max_parallel_agents` — a **ceiling, not a target** (§10.4): count `in_progress` + `verifying` workpieces in that phase before dispatching.
3. The orchestrator writes the claim (single writer, no race): in the phase YAML set the workpiece's `status: in_progress`, `assigned_agent: <teammate-name>`, `started_at: <ISO-8601 UTC>`; mirror in `index.yaml` (phase `status` to `in_progress` on first claim, refresh `status_summary`). No other workpieces' entries are touched.
4. The orchestrator spawns one builder teammate per workpiece (naming convention `cf-wp-xx-yy`, §10.2) and sends a **dispatch packet** containing: the verbatim workpiece YAML entry (including `architecture_sections`, `capabilities` with baseline states, `ui_surfaces`, `fixture_traps`, `contract_tests`, `reopens`, `done_when`), this manual, the exact `context_files` list, `owned_paths`, `deliverables`, `verification_commands`, and the builder's agent id.
5. A builder that cannot proceed (missing context, discovered `owned_paths` overlap, plan defect) reports a blocker (§7) without writing anything outside its `owned_paths`. A workpiece is never executed by an agent that was not dispatched for it.
6. **Brief preparation (mandatory before every dispatch, including re-dispatches).** Before sending a packet the orchestrator prepares the brief in three steps:
   a. **Current state.** Re-read the workpiece entry, check git for work already done on it by earlier builders, and include every open hand-off and every decision since its last dispatch that touches it. Never brief from memory or an earlier reading.
   b. **Confirmed cause (fix and rework briefs).** Reproduce the problem and trace it until the cause is shown with evidence (command and output, log line, or file:line). If that cannot be done cheaply, dispatch a short read-only diagnosis job first and brief from its result. Anomalies seen while preparing are explained in the brief or investigated, never dismissed.
   c. **Honest brief.** Confirmed facts carry their evidence; anything unconfirmed is labelled as a question the builder checks first, stopping and reporting if it proves false. The brief states a finish check the orchestrator has confirmed can pass on the confirmed facts, and the stop rule in section 5.3 item 3.
   The dispatch ledger entry records one line per step (a, b, c) saying what was checked.

### 5.2 Executing (builder)

1. Load `context_files` (§3), then the locked contracts relevant to your `interfaces_implemented`.
2. Implement every item in `deliverables` inside `owned_paths` (§4). Write unit tests alongside the implementation in your owned test folder.
3. Set `CF_AGENT_ID=<your-teammate-name>` for **every** `dotnet` invocation (§10.2). Never run `npm install` (§10.3).
4. Keep the negative-requirement guardrails (§6) in force at all times; run the governance analyzer locally before reporting ready-to-verify.

### 5.3 Verifying and completing (builder reports, orchestrator records)

1. When implementation is done, the builder reports **ready-to-verify** to the orchestrator, which sets `status: verifying` in the phase YAML.
2. The builder runs **every** command in `verification_commands` exactly as written (backend commands under `CF_AGENT_ID`, §10.2). All must exit 0. Builders do **not** additionally build the full solution or run canonical workspace typechecks — the shared compilation surface is proven by the orchestrator's wave-end gates (§5.5).
3. The builder reports **verified** with each command's exit code and a test-summary excerpt, or **failed** with diagnostics. On failure the builder fixes within its owned paths and re-verifies. After three failed attempts at the same check, or 30 minutes without measurable progress, the builder stops and reports what it tried, what it observed and what it suspects, instead of retrying. If the failure originates outside its boundary (contract defect, missing dependency, plan error), the builder reports a blocker (§7) and stops.
4. On a verified report the orchestrator sets `status: completed`, `completed_at: <ISO-8601 UTC>` **only when the workpiece's `done_when` condition has been proven** (§5.6). Until then the workpiece stays `verifying`. The orchestrator updates the workpiece's phase counters in `index.yaml`; and, for each criterion in `acceptance_criteria_refs` **owned by this workpiece** (see `acceptance_criteria_ledger`), sets that ledger entry's `status: completed` only after the criterion's own end-to-end evidence exists. A criterion owned by an earlier workpiece is never re-owned here. The orchestrator may re-run any verification command before accepting a report. **Review rule v2.1 (D-022):** the builder attaches each verification command's output; the reviewer re-runs one or two of them chosen at random plus any whose output looks wrong, rather than all of them, and always checks `git status`/`git diff --stat` for writes outside `owned_paths`.
5. A phase becomes `completed` in `index.yaml` only when **all** its workpieces are `completed` **and** every wave gate (§5.5) has passed; then recompute `status_summary` and unlock dependent phases.

**Product-truth completion integrity (D-066).** The objective is a working application; gates, tests and the fixture harness are instruments that evidence it, never the goal. `done_when` conditions are read as claims about what a user can do. When an instrument and the observed product behaviour disagree, neither is assumed right: it is a discovery, investigated until the cause is found; a workpiece never closes on the orchestrator's own assessment of the product. A symptom is never suppressed to make a report pass. Two binding mechanisms:
   a. Any change to the fixture harness, UI walker or verdict logic made in the same work that turns a check from failing to passing is listed separately in the report with its justification, and gets the `tencent/hy4` second review before the workpiece closes.
   b. Classifying a user-visible defect as Tier-2, deferred, or outside the listed criteria requires an owner ruling; the orchestrator may not make that call alone.

### 5.4 Field discipline

- Allowed ledger edits, **orchestrator only**: `status`, `assigned_agent`, `started_at`, `completed_at`, `blocker_reason`, `blocked_at`, `status_summary` counts, phase `status`, criterion `status`.
- Builder agents have **zero** write access to `buildplan\` and `architecture\`.
- Forbidden without a formal orchestrator amendment (§11): editing `workpiece_id`, `context_files`, `owned_paths`, `deliverables`, `depends_on_*`, `parallel_group`, `verification_commands`, `orchestrator_gates`, or any structural field.

### 5.5 Orchestrator wave gates

After every wave completes, the orchestrator runs that phase's `orchestrator_gates` block (schema in §9) on the **canonical** build surface (`CF_AGENT_ID` unset): full-solution build, governance analyzer, and — where defined — canonical workspace typechecks. A failed gate blocks dispatch of the next wave and is triaged as a blocker against the offending workpiece; completed workpieces are re-opened only when the gate proves a defect in them.

**Gate rhythm v2.1 (D-022, phase-11 onward).** Between waves the gate is light: canonical backend build, frontend build, Electron typecheck, `check_traceability.py` and `check_buildplan.py`. The full solution test run, the contract-conformance suite and the governance analyzer run once, at the phase gate, ahead of the fixture runs. A wave containing a contract amendment (`WP-<phase>-A<n>`) still runs the full block. A failure first seen at the phase gate is triaged to the workpiece that caused it, exactly as a wave-gate failure would be.

**Phase-12 slice gates v2.2 (D-025(b), D-039, D-040).** Phase 12 runs as three vertical slices, each closed by its own small serial wiring workpiece before the next slice is dispatched: wave-12-V1 → wave-12-V1W (WP-12-17) → wave-12-V2 → wave-12-V2W (WP-12-18) → wave-12-V3 → wave-12-V3W (WP-12-16, which also runs the full flow-4 phase gate). Every later slice's build workpieces carry a `depends_on_workpieces` entry on the previous slice's wiring workpiece, so no slice starts until the previous slice is wired and smoke-tested. After **each wiring wave** the orchestrator runs the light gate **plus the D-039 WiringGate procedure** (`app/tools/governance-analyzer/README.md`, "Orchestrator procedure at a wave gate"): regenerate `app/CODEMAP.generated.md` with `--inventory`, run `dotnet test app/tests/governance/CrawlForge.Tests.Governance.csproj --filter "Category=WiringGate"`, and handle findings against `wiring-baseline.json` — a NEW WIRE finding is wired by the builder or accepted by the orchestrator with a documented reason (never silent suppression); a FIXED gap (baseline entry no longer occurs) is deleted from the baseline and the gate re-run. The regenerated inventory is committed with the gate commit. The slice's fixture/UI-walker smoke test is the wiring workpiece's own `run_fixture_acceptance.py --surfaces` run over its slice's surface union (`done_when`: the walker reaches every slice surface with real fixture data, `/__fixture/requests nonGet == []`); a slice workpiece's `done_when` is proven at that slice gate rather than waiting for the phase gate. The full phase-gate battery (solution tests, contract conformance, governance analyzer, full-surface fixture runs) still runs once, after wave-12-V3W.

### 5.6 The done_when completion gate (v2.0, mandatory)

1. Every v2.0 workpiece carries a `done_when` field naming the **fixture-acceptance-harness run and UI path walk** that must pass. Unit tests, typechecks and code reading are necessary but **never sufficient**: a workpiece whose tests are green but whose `done_when` has not been executed stays `verifying`, never `completed`.
2. Engine workpieces deliver components; the phase's **final serial wiring workpiece** owns the shared surfaces (DI registration in `Host\Composition\`, execution wiring in `Host\Execution\`, `Audit\Pipeline\`, frontend `App.tsx`, `store\`, shell/navigation and shared explorer/specialist index files). `done_when` for engine and UI workpieces is therefore proven **at the phase gate, after the wiring workpiece lands** — the orchestrator runs the harness and the UI walker once per phase and records the result against every workpiece it completes.
3. The harness (`app\tests\fixture-acceptance\run_fixture_acceptance.py`, built by WP-08-04) starts the fixture site, launches the app through `launch-crawlforge.ps1`'s normal entry points, runs audits, compares results with `app\tests\fixture-site\expected-results.json`, checks `/__fixture/requests` (global assertion: `nonGet == []`), and walks UI navigation paths over CDP. Its verdicts — not builder assertions — are the completion evidence.
4. A `done_when` that fails is a defect in the owning workpiece (or a discovery, §12.4): the orchestrator re-opens the workpiece, never relaxes the condition. Relaxing a `done_when`, a trap expectation, or an acceptance criterion requires a product-owner change record through the source-of-truth loop — builders and orchestrator alike never edit the spec, the register, or the plan's structural fields.

---

## 6. Clean-Room & Negative-Requirement Guardrails (17 exclusions)

Source of truth: `E:\Crawlforge\architecture\01-foundation-and-governance\01-clean-room-and-exclusions.md` (FS-CRAWL-001 §3 rows 1–8 + FS-CRAWL-002 §1.6 E1–E9). These prevail over **every** other requirement. The Phase 00 static analyzer (`tools\governance-analyzer`) enforces them on every build; a violation fails the workpiece.

| # | Excluded capability | Hard rule for your code |
|---|---|---|
| 1 | Machine identity / OS fingerprinting | Zero reads of OS registration stores (registry), management instrumentation (WMI), platform I/O registries, hardware serials, or any machine identifier. No hardware-derived identity is generated, stored, or transmitted. Entropy secrets are app-generated random bytes only. |
| 2 | Licensing client & state model | No license/subscription/trial/seat concepts, entitlement state machines, cache files, activation/expiry/grace/recheck services, or identity-bearing vendor headers. |
| 3 | Account system | No sign-in, registration, password reset, or user profile. |
| 4 | Remote control plane / relay | No enrollment, cloud relay, heartbeat/liveness reporting, remote credential issuance/rotation/revocation. The loopback-only local MCP server with locally generated credentials is explicitly permitted. |
| 5 | Remote feature flags | No remote flag resolution or proxying; every feature is enabled locally by default; toggles are local-only. |
| 6 | Telemetry & remote diagnostics | No usage analytics, remote crash reporting, identity-dimension log enrichment, or automatic transmission of any diagnostic data. Local structured logs and local native minidumps are permitted; user-viewable and purgeable. |
| 7 | Server-gated functionality | No report-viewing authorization, server-provided audit configuration, vendor cloud logging/alerting, account-bound update feeds, or marketing hooks. User-configured destinations are not vendor services. |
| 8 | Entitlement-based limits | No limit, feature, or report varies with license/account/remote input. |
| E1 | Remote plugin registry/marketplace | Plugins are local user-authored artifacts only; no browsing/download/auto-update/remote code loading. |
| E2 | Remote signature/stop-word catalog services | WAF signatures, stop-words, fingerprints are bundled assets; runtime fetch forbidden; user additions are local. |
| E3 | Challenge solving or bypass | No CAPTCHA solving, challenge replay, token forging, or evasion automation — detection and reporting only. |
| E4 | Cloud reputation/blocklist services | WAF verdicts derive only from the local catalogue + observed response. |
| E5 | Plugin backend mutation | Plugins get read-only data + UI contribution rights; never crawl lifecycle or configuration mutations. |
| E6 | New identity/entitlement concepts | No plugin licensing, accounts, or feature gating. |
| E7 | Remote embedding/vector/LLM APIs | Embeddings only from the bundled offline ONNX model or a user-configured **loopback-only** daemon; non-loopback endpoints rejected at configuration. |
| E8 | Remote log enrichment/bot-verification | Bot CIDR ranges and agent profiles are bundled. DNS verification is the only optional network action: user-triggered, off by default, per-import consent, locally logged. |
| E9 | Remote GEO/llms.txt registries or publishing | No remote registry, auto-publishing, or AI-vendor submission; generation writes local files only. |

**Network boundary (always on):** backend and hub bind loopback only; the built-in intercepting proxy opens no non-loopback listener. Outbound traffic is confined to: user-configured crawl targets (or configured proxy), user-configured export destinations, the user-configured external database, and the optional consented DNS check. Nothing else — ever.

**Precedence invariants (FS-CRAWL-002 §1.4 rules 1–9)** apply to every extension you implement: exclusions prevail; boundary unchanged; additive contract evolution only; baseline-preserving defaults (unconfigured project reproduces baseline exactly); limits resolution unchanged; provider agnosticism (SQLite and MySQL implement every logical schema object); scale invariant (500k+ URLs, bounded memory); privacy invariant (no identity/machine/account dimensions in any event, metric, log, or plugin surface); loopback-local services and offline ingestion.

---

## 7. Blocker Escalation Protocol

1. The builder **stops writing** and sends the orchestrator a blocker report: one paragraph naming the exact file/contract member, expected vs. actual, and the proposed minimal fix. Builders do not edit the ledger.
2. The orchestrator sets the workpiece `status: blocked` in the phase YAML with `blocker_reason` and `blocked_at`, and mirrors `blocked` in `index.yaml` counters. A phase is never marked completed while any workpiece is blocked.
3. A blocker is never resolved by: editing shared contracts mid-wave, writing outside `owned_paths`, reading forbidden context, weakening a negative requirement, or skipping a verification command.
4. The orchestrator triages blockers into: contract amendment (§11), dependency amendment (§11), plan correction (orchestrator amendment), or dependency re-ordering. Builders resume only when the orchestrator resets the workpiece to `pending` and re-dispatches.

---

## 8. Verification & Quality Gates

- **Backend workpieces:** owned tests green via the exact `verification_commands` filter (run under `CF_AGENT_ID`), governance analyzer pass; canonical `dotnet build` clean (warnings-as-errors on nullable/analyzers) proven at the orchestrator wave gate (§5.5).
- **Frontend workpieces:** `npm run typecheck` against locked TS contracts (non-emitting, §10.3), owned `vitest` suites green, no `any`-typed escape hatches around contract DTOs.
- **Every workpiece:** no new outbound traffic classes; no identity dimensions; bundled assets only; deterministic defaults seeded where specified; every cross-layer payload it adds or changes has a contract-conformance test (§12.2); its `done_when` passes at the phase gate (§5.6).
- **Acceptance gates (v2.0):** all 58 acceptance criteria (`07-quality-and-verification\01-master-acceptance-criteria.md`) are verified end-to-end against the fixture site through the UI or MCP — never by unit tests alone. Criteria #1–#48 are reopened v1.1 claims: a criterion is marked `completed` in the ledger as soon as the phase gate covering its surface passes with UI/MCP fixture evidence, and the owning phase/workpiece is recorded in the criterion ledger at that moment. Unproven criteria remain `pending` for phase-15. #49–#58 are the v2.0 end-to-end criteria gated in their flow phases and are re-verified in phase-15. Phase 15 then runs parallel verification tracks rather than one serial pass: **air-gap** (#2, #3, #6, #8, #14, #21, #41), **scale/performance** (#40 composite gate, #4, #20), **MySQL/provider parity** (#18 only if the owner lifts the D-020 deferral; otherwise recorded as deferred), and **the remaining criteria**; each track records its own evidence and reports into the final acceptance workpiece. Criterion #40 uses the **product-owner-ratified composite gate**: p50 ≤ 16.7 ms, dropped-frame rate ≤ 1%, single-vsync fraction ≥ 95%, DOM rows ≤ 50 (worker heap ≤ 512 MB + termination unchanged); the literal p95 ≤ 16.7 ms gate is retired. Open scope decisions (`02-open-scope-decisions.md`) are respected as written — agents never invent product-owner decisions.

---

## 9. Phase & Wave Overview (contract-first parallelism)

Phases 00–07 (v1.1) are frozen history in `buildplan\v1.1\phases\`; their workpiece IDs remain valid references for `reopens`. The v2.0 plan continues the numbering:

| Phase | File | Waves (zero file overlap inside a wave) | Max parallel agents |
|---|---|---|---|
| phase-08 | `phases/phase-08-hotfix-record-and-foundations.yaml` | 8A: HOTFIX-01/01b records → 8B: contract-conformance harness, fixture acceptance harness → 8C: serial wiring | 2 |
| phase-09 | `phases/phase-09-flow-1-http-audit-end-to-end.yaml` | 9A: crawl/audit engine gaps (5) → 9B: REST/hub + project/config/dashboard/explorer/export UI (5) → 9C: serial wiring | 5 |
| phase-10 | `phases/phase-10-flow-2-rendering-and-capture-modes.yaml` | 10A: CDP layer + capture/comparison engine → 10B: rendered UI → 10C: serial wiring | 3 |
| phase-11 | `phases/phase-11-flow-3-site-types-spa-and-safety.yaml` | 11A: site-type rules, click discovery, wait/consent → 11B: config/inventory UI → 11C: serial wiring | 3 |
| phase-12 | `phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml` | Three vertical slices, six waves (D-025(b)/D-040): 12-V1 performance/accessibility/security (WP-12-01/02/03) → 12-V1W wiring (WP-12-17) → 12-V2 content intelligence, link graph and report surfaces (WP-12-04/05/06/07/08/09/11/15) → 12-V2W wiring (WP-12-18) → 12-V3 platform, plugins, visualizations and shell (WP-12-10/12/13/14) → 12-V3W wiring + full flow-4 phase gate (WP-12-16). Each slice's wiring workpiece registers/mounts only its slice and runs a fixture/UI-walker smoke test; the next slice waits on it (§5.5). WP-12-10 stays in V3 (D-040) | 8 |
| phase-13 | `phases/phase-13-flow-5-mcp-steering-and-agent-data-contract.yaml` | 13A: steering tools, agent contract, settings/tokens/log → 13B: serial wiring (#57 gate) | 3 |
| phase-14 | `phases/phase-14-flow-6-google-integrations.yaml` | 14A: connections/OAuth → 14B: sync/audit uses + test double → 14C: serial wiring (#58 gate) | 3 |
| phase-15 | `phases/phase-15-rebaselining-and-acceptance.yaml` | 15A: re-verify #1–#48 → 15B: #49–#58 full matrix → 15C: acceptance report (serial) | 1 |
| phase-16 | `phases/phase-16-distribution-unscheduled.yaml` | 16A: packaging + release (UNSCHEDULED — release-time only, after owner sign-off) | 2 |

**Why this is safe:** the locked contracts from v1.1 phase-00 (plus serialized amendments) still govern every cross-module interface. v2.0 workpieces implement against them in disjoint folders, so parallel builders never conflict. What changes is the **proof**: each phase is an end-to-end flow, and its final serial wiring workpiece + the fixture acceptance harness prove the flow through the running product (§5.6, §12). Shared wiring files are owned **only** by the serial workpiece in each phase — engine/UI builders deliver components and report `verifying`; the orchestrator completes them at the phase gate.

**Wave-gate schema (v1.1).** Each phase YAML carries an `orchestrator_gates` block, executed by the orchestrator after the named waves complete, on the canonical surface (`CF_AGENT_ID` unset):

```yaml
orchestrator_gates:
  after_each_wave:            # commands run after EVERY wave in the phase
    - "<command>"
  after_waves:                # optional extra commands keyed by wave_id
    wave-0B:
      - "<command>"
```

`max_parallel_agents` is a **ceiling, not a target**: the orchestrator may stagger dispatch or run fewer concurrent builders (§10.4) without any plan change.

---

## 10. Team Execution Protocol (v1.1)

### 10.1 Roles

- **Orchestrator (team lead):** sole ledger writer; computes dispatchable workpieces and claims them; spawns and dispatches builders; runs wave gates (§5.5); triages blockers; performs amendments (§11); re-dispatches failed agents. Writes only ledger fields under `buildplan\` and files inside amendment workpieces it owns.
- **Builder (teammate):** implements exactly one dispatched workpiece; writes only inside its `owned_paths`; reports `ready-to-verify` / `verified` / `failed` / `blocked` to the orchestrator with evidence (exit codes, test summaries). Never writes to `buildplan\` or `architecture\`.

### 10.2 Build isolation (CF_AGENT_ID)

- Phase 00's `Directory.Build.props` scopes MSBuild outputs per agent: when `CF_AGENT_ID` is set, every project uses `obj\$(CF_AGENT_ID)\` and `bin\$(CF_AGENT_ID)\` (relative paths resolve per project). Unset = canonical `obj\` / `bin\`.
- Every builder sets `CF_AGENT_ID=<its-teammate-name>` for **all** `dotnet` commands (build, test, run). Concurrent agents therefore never share `obj`/`bin`/restore artifacts, even when compiling the same solution or the same referenced projects.
- The orchestrator's wave gates run with `CF_AGENT_ID` **unset** (canonical surface).
- Teammate naming: `cf-wp-xx-yy` matching the workpiece id (e.g. `cf-wp-01-03`); `assigned_agent` records that exact name.

### 10.3 Dependency discipline

- `npm install` runs only in WP-00-01 or by the orchestrator. Builders never install packages.
- A new NuGet/npm dependency needed mid-phase is a **blocker** → serialized dependency amendment (§11). Root `package.json`, lockfiles, `Directory.Build.props`, and the solution file remain Phase 00 / Phase 07 / orchestrator property.
- Frontend verification is non-emitting (`tsc --noEmit`); no shared incremental cache writes (no shared `.tsbuildinfo`).

### 10.4 Throughput & agent failure

- Caps are ceilings: the orchestrator may stagger spawns or run fewer concurrent builders under rate-limit pressure; this requires no plan change.
- **Agent failure ≠ workpiece failure:** if a builder dies or stalls, the orchestrator resets the workpiece to `pending` and re-dispatches to a fresh teammate. Partial files inside `owned_paths` are inherited by the replacement (ownership is unchanged); `assigned_agent` is updated; nothing else mutates.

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

---

## 11. Contract & Dependency Amendment Protocol (v1.1)

1. Amendments are dedicated serialized workpieces created by orchestrator amendment: `WP-<phase>-A<n>` (contract) or `WP-<phase>-D<n>` (dependency), with `owned_paths` limited to the shared surface being changed (e.g. `CrawlForge.Contracts\` + its test folder) and explicit deliverables and `verification_commands`. **Fast track (D-025c):** an amendment that adds only new optional enum members, DTO properties or wire fields, with **no schema migration and no rename/renumber/removal**, may run as a single-wave `WP-<phase>-A<n>` with the light inter-wave gate plus the ContractConformance suite, instead of holding all dispatch in the phase. The orchestrator must record `additive_only: true, schema_migration: false` in the workpiece; any migration, wire-token change or parent-member change disqualifies it and the full serialized block (items 2–4) applies. Migrations are always serialized.
2. While an amendment runs, the orchestrator holds new dispatch in that phase; running builders finish their current verification or hold at a safe point. No builder writes against a contract surface mid-amendment.
3. After the amendment passes its verification and the wave gate, the orchestrator re-locks the contracts, resets affected blocked workpieces to `pending`, and re-dispatches. Additive-only evolution (precedence rule 3) applies to every amendment.
4. Amendments are recorded in the phase YAML and `index.yaml` like any workpiece; they count against `max_parallel_agents` (they run alone).

---

## 12. The v2.0 Proof Rules (mandatory)

These four rules exist because v1.1 checked workpieces in isolation with unit tests that supplied their own inputs, and declared the product complete while it could not run an audit from its own UI. They prevail over any convenience argument.

### 12.1 Fixture acceptance rule

- The definition of done is the **living architecture** (`E:\Crawlforge\architecture\`), proven against the **fixture site** (`app\tests\fixture-site\`, 31 traps in `expected-results.json`). A capability counts as working only when a real audit against the fixture produces the expected trap verdicts **through its bound UI surface** (or through MCP/API for the exempt capabilities listed in the UI surface map).
- Every workpiece's `done_when` names the harness run and UI path walk that prove it. The harness runs through the **normal entry points** (`launch-crawlforge.ps1` build steps + Electron shell + REST/hub as the UI uses them) — diagnostic workarounds, direct engine calls with hand-fed inputs, and seeded databases are not acceptance evidence.
- After every fixture audit the harness checks `GET /__fixture/requests`: `nonGet` must be empty (crawl safety, criterion #54). The `never-place-bet` trap must never be clicked or submitted.
- Trap expectations and criteria are spec artifacts. If the product and `expected-results.json` disagree, that is a **discovery** (§12.4) — never edit the expectations to make a run green.

### 12.2 Contract-conformance rule

- Every cross-layer payload — REST request/response, hub event, Electron IPC message, MCP tool/resource/prompt shape, storage-to-engine row — has a **conformance test** in `app\tests\CrawlForge.ContractConformance.Tests` asserting the exact wire shape against the locked contracts (both directions where applicable).
- A workpiece that adds or changes a payload lists it in `contract_tests` and delivers the test in the same workpiece. The known REST counter-key mismatch (engine `counters_json` keys vs `AuditWireMapper.ParseCounters`) is tracked as a `KnownGap` test owned by WP-09-06; phase-08 gates and the phase-09 wave 9A and 9B gates exclude exactly that gap (it cannot pass before WP-09-06 lands); the wave 9C gate and every later gate run the full suite.
- Unit tests that construct their own inputs prove logic, not integration. They never substitute for a conformance test or a harness run.

### 12.3 UI reachability rule

- A surface is **reachable** only when a navigation path from the main window (per `06-frontend-shell-and-ui\04-ui-surface-map.md`) leads to it, and **functional** only when its bound capabilities can be configured, triggered, and viewed there with real data. A mounted component showing placeholder or empty-state-only content is not complete.
- The harness's UI walker drives the real Electron renderer over CDP and records each surface's configure/trigger/view result. Every in-scope surface must be made reachable and functional by some workpiece (checked by `check_buildplan.py`); the binding table in the UI map is authoritative for which capability belongs to which surface.
- Builders of UI workpieces test navigation, not just rendering: if your surface needs a route, a nav entry, or a store slice owned by the serial wiring workpiece, deliver the component and report the wiring need in your handoff — do not edit shared shell files yourself.

### 12.4 Discovery protocol (SOURCE-OF-TRUTH-LOOP §8)

- Discoveries are tiered. **Tier 1 (stop work):** the living spec contradicts itself or a locked contract, a `fixture-site/expected-results.json` expectation mismatches the product, or a negative requirement or safety gate would be weakened. Stop the affected item, write nothing outside `owned_paths`, report with exact citations and evidence.
- **Tier 2 (continue and log):** a missing field, an unowned seam, a stale register note, a wiring/UI-mounting decision or a plan/leadership ambiguity that does not change a requirement. Continue only in `owned_paths`, use baseline-preserving defaults where the spec already defines them, and raise the item in the handoff. No builder may guess at a Tier 1 answer.
- The orchestrator logs **every** in-flight discovery — both tiers — in `audit-work\decisions-log.md` workflow **the same working day**, with its tier, citations, interim ruling and owner. Tier 1 items that change the specification become **change records** (`architecture\changes\CR-xxx`) approved by the product owner and applied to the living architecture **before** building continues; plan corrections go through orchestrator amendments (§11). Builders never edit the architecture, the register, the baseline, the decisions log or the plan.
- A discovery is not a failure. Concealing one (working around it, guessing, weakening a test or an expectation) invalidates the workpiece.

---

*End of operating manual. Authority order: negative requirements → living architecture domain files (with applied CRs) → locked contracts → this manual → workpiece YAML. Completion authority: the fixture acceptance harness and UI walker (§5.6, §12), never builder self-declaration.*
