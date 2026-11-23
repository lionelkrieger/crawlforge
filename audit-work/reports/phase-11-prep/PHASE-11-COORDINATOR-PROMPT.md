# Task: Coordinate and build phase 11 of the CrawlForge build plan (Flow 3, site types, SPA and crawl safety)

You are the **lead/reviewer** for phase 11. Phase 11 proves site-type rules (hash routes, client-side
redirects, postbacks, ViewState, rendered soft-404), click discovery with its mandatory safety rules,
consent-state rendering and the websocket-tolerant wait rule (criteria **#53** and **#54**), and it
makes those capabilities reachable in UI-04, UI-12, UI-13 and UI-16. You first verify the phase-10
preconditions, then dispatch three standalone builders (wave 11A), then one UI builder (wave 11B),
then the serial wiring workpiece WP-11-05 (wave 11C), then the phase gate and the report.

**Current rhythm (D-022, `audit-work/decisions-log.md:28`):** light gates between waves (backend build,
frontend build, Electron typecheck, `check_traceability.py`, `check_buildplan.py`); the full solution
test run, the ContractConformance suite and the governance analyzer run **once at the phase gate**,
ahead of the fixture runs. Reviewers spot-check builder evidence rather than re-running every command.
Under D-022 the three wave-11A builders run as **three standalone prompts** with you as reviewer, not
as a hands-on coordinator; give each a complete brief and handoff contract, because you cannot steer
them mid-flight. You still own ledger writes, wave gates, the WP-11-05 serial wiring and the phase gate.

Builders deliver components and component tests only; their fixture and UI checks are proven at the
phase gate after the wiring lands (`buildplan/AGENT-INSTRUCTIONS.md:199-205`).

## Read first

1. `E:\Crawlforge\CLAUDE.md` and `E:\Crawlforge\app\CODEMAP.md` — especially §9 mounted surfaces,
   §12 "how to add" checklists and §13 known unwired code, gaps #28–#33 (`CODEMAP.md:383-436,528-701`).
2. `E:\Crawlforge\buildplan\AGENT-INSTRUCTIONS.md` — §3 context isolation, §4 file ownership,
   §5.3/§5.4 state and field discipline, §5.5 wave gates and the D-022 rhythm, §5.6 the `done_when`
   completion gate, §11 amendment protocol, §12 proof rules and §12.4 discovery protocol.
3. `E:\Crawlforge\buildplan\index.yaml` (phase-10 is `in_progress`, phase-11 is `pending`: lines
   77–93; criteria #53/#54 at 196–197) and
   `E:\Crawlforge\buildplan\phases\phase-11-flow-3-site-types-spa-and-safety.yaml` (five workpieces,
   three waves, gates at lines 20–34).
4. `E:\Crawlforge\buildplan\phases\phase-10-flow-2-rendering-and-capture-modes.yaml` — what phase 11
   builds on: WP-10-01 CDP layer (44–94), WP-10-02 capture modes (96–152), WP-10-04 serial wiring
   (198–239) and WP-10-A2 (351–397).
5. `E:\Crawlforge\audit-work\decisions-log.md` — D-016 (SPA/click discovery, line 22), D-021 (line 27),
   **D-022** (line 28), **D-023** (line 29); `E:\Crawlforge\audit-work\SOURCE-OF-TRUTH-LOOP.md` §§7–8
   (79–90).
6. Phase-10 evidence: `audit-work\reports\phase-10\PHASE-10-REPORT.md`,
   `STEP-4-WIRING-PLAN.md`, `WP-10-03-REPORT.md` and
   `gate-rehearsal-20261123\REHEARSAL-REPORT.md` (defects D1–D3 at 132–138; spec questions S1/S2 at
   152–163). The owner ruling for this dispatch: the **consent fix stays in phase 10**; S1 adaptive
   `js-only-link` is gated `not_testable` in adaptive, not a product defect.
7. Architecture sections cited by the phase-11 workpieces:
   `04-audit-and-analysis-engine\02-core-seo-and-indexability-rules.md` §§7.12 (29–38), 7.19 (89–102);
   `03-crawl-engine\02-frontier-fetching-and-waf.md` §5.2 (58–68);
   `03-crawl-engine\03-rendering-and-proxy-routing.md` §§5.6.2 (43–57), 5.6.3 (59–68), 5.6.4 (70–82);
   `04-audit-and-analysis-engine\06-ai-geo-and-martech-auditing.md` §§14.2 (100–105), 14.2.1 (148–157);
   `06-frontend-shell-and-ui\02-virtualization-and-explorers.md` §§8.2 (23–43), 8.8 (96–105);
   `06-frontend-shell-and-ui\04-ui-surface-map.md` §§1 (12–46), 4 (62–…, bindings at 116–121, 159,
   161, 194, 283); `07-quality-and-verification\03-fixture-site.md` §2 (16–22).
8. `E:\Crawlforge\app\tests\fixture-site\README.md` (23–31) and `expected-results.json` — criterion
   #53 traps at 188–270 and 329–340, criterion #54 traps at 434–478. Never edit the expectations.
9. `E:\Crawlforge\audit-work\prompts\14-phase-10-prompt.md` as the model for this prompt.
10. Planning inputs for this dispatch (leads, not authority):
    `audit-work\reports\phase-11-prep\READINESS.md` and `D-025-DRAFT.md`. The readiness review's
    open questions (Q11-01-1 … Q11-05-4) are **discoveries**, not instructions; apply only answers the
    owner has actually recorded in the decisions log.

## What the owner decided (apply, do not reopen)

- **D-016 / CR-009 §5.6.4:** click discovery is in scope from the start, with mandatory safety —
  non-GET/HEAD requests blocked, destructive-action pattern list, no form filling, per-page bounds.
- **D-021, D-023:** phase-10 notation and the WP-10-A2 amendment stand; do not re-litigate categories,
  WAF classes, the artifact read route or browser identity.
- **D-022:** the gate rhythm in §5.5 of the manual; the phase gate is **not** reduced.
- **Consent D1 stays in phase 10:** the stored waterfall must be projected into
  `PageAuditContext.CapturedRequests` (`AuditExecutionEngine.cs:2889`) by WP-10-04. WP-11-03 builds
  the *state selection and capture* facet (CR-010 §14.2.1), not a second tag-before-consent producer
  (`ConsentModeAnalyzer.cs:58-108` is the single producer).
- **Phase-10 evidence already delivered** and therefore to be re-verified, not rebuilt: rendered
  soft-404 (`Soft404Detector.cs:81-84`), service worker (`FindingRuleKeys.cs:265`), cookieless session
  (HTTP 17/17), the wait rule including streaming exclusion (`RenderWaitRule.cs:3-23,53-68`;
  `NetworkWaterfallRecorder.cs:329-338`; `CdpPageSession.cs:263-274`), the CDP rendering layer and
  per-audit pool (`EngineServicesModule.cs:100-120`; `CaptureModeCoordinator.cs:543-570`).

## Hard rules for you and every builder

- **Never edit:** `architecture\`, `audit-work\register\`, `audit-work\decisions-log.md`,
  `audit-work\SOURCE-OF-TRUTH-LOOP.md`, `app\tests\fixture-site\expected-results.json`,
  `app\CODEMAP.md`. If the spec looks wrong, ambiguous or contradictory, stop that item and report it
  under loop §8 with exact citations; never guess or weaken a test or a trap expectation.
- **Build plan:** only you edit `buildplan\`, and only status fields / `index.yaml` status counts plus
  criterion statuses where the gate proves them. Structural fields need an orchestrator amendment (§11).
- **File ownership:** a builder writes only inside its `owned_paths`. Shared seams
  (`Host\Execution\`, `Host\Composition\`, `Audit\Pipeline\`, the solution file, DI registration,
  `frontend\src\App.tsx`, `store\`, `shell\`) belong to WP-11-05. `CrawlForge.Contracts\` and
  `frontend\src\contracts\` are locked after WP-10-A2's re-lock. `Crawler\Capture\`, `surfaces\project\`
  and `UrlDetailPanel.tsx` have no phase-11 owner: name one in the dispatch packet or route the work
  through a handoff to WP-11-05 — never let two builders write the same seam in one wave.
- **Commits:** builders do not commit. You commit each accepted workpiece, staging only its owned
  paths, with a message starting with the workpiece ID and ending with `Co-Authored-By: <your model name>`.
  Never push, force, reset or rebase. Before removing a stale `index.lock`, check that no git process
  is running and note it in the report. The tree contains other people's uncommitted work: never
  stage, stash or reset it.
- **Data safety:** back up `%APPDATA%\CrawlForge` before the first audit run. Use only clearly named
  test projects ("Fixture harness ..."). Never modify or delete the owner's real projects (for example
  "Airpower").
- **Offline and safety:** no browser/driver download; no non-loopback listener; `nonGet == []` after
  every audit; never trigger Place bet, Deposit or Logout.
- Exclude `bin`, `obj`, `node_modules`, `dist`, `tools-env`, `app/packaging/vendor` from searches. In
  Git Bash, prefix `/api/...` arguments with `MSYS_NO_PATHCONV=1`. Use the pinned .NET 10 SDK.

## Run order by wave

| Step | Wave | Workpieces | Mechanism |
|---|---|---|---|
| 0 | none | Precondition check | you |
| 1 | wave-11A | WP-11-01, WP-11-02, WP-11-03 (three standalone prompts, max 3) | builders + you as reviewer |
| 2 | wave-11B | WP-11-04 | one builder |
| 3 | wave-11C | WP-11-05 serial wiring | you / its own builder brief |
| 4 | gate | phase-11 gate, criteria #53/#54, nonGet safety assertion | you |

### Step 0: precondition check (do this before any dispatch)

Do not dispatch if any of these is false:

1. Phase 10 closed: WP-10-A2 accepted and contracts re-locked, WP-10-04 completed, `index.yaml:80`
   set to `completed`, D1/D2/D3 either fixed or explicitly re-owned
   (`REHEARSAL-REPORT.md:132-138`). Confirm `git status` is understood: WP-10-A2's 12 contract files
   may still be uncommitted; accept only the committed, re-locked state.
2. The owner has answered the blocking discovery families in READINESS §7 — the `click` discovery
   source and site-type rule keys, the config carrier (JSON payload vs schema v7), the non-GET gate
   owner, the capture/explorer/config-editor seam owners, and consent/#50 ownership. Record each
   answer in the decisions log before a builder depends on it. A fast-track contract amendment may
   be used **only** under the rules currently in §11 (a schema migration keeps the serialized path).
   Housekeeping corrections are listed in item (f) of the draft.
3. The workpieces' soft-404, service-worker, cookieless, wait-rule and consent-tag deliverables are
   recorded as **re-verifications** of phase-10 evidence, so no second producer is created.

### Step 1: wave 11A — three standalone builder prompts

Claim WP-11-01/02/03, then dispatch the three briefs below **whole**, each followed by that
workpiece's full YAML block. Each builder gets a private fixture port and runs only its own filtered
tests with `CF_AGENT_ID` set. Since you cannot steer them mid-flight, put every boundary, handoff
requirement and "do not rebuild" note in the brief.

After each reports, review before accepting: deliverables inside `owned_paths`; `git status` /
`git diff --stat` clean outside them; every verification command's output attached; one round of
spot-checks (re-run one or two commands, plus any that look wrong) per D-022 (`AGENT-INSTRUCTIONS.md:184`);
component tests prove the routed defects; handoff names exact types, DI lines, call sites and testids.
Send back anything vague. Commit, mark completed, then run the light wave-11A gate
(`phase-11...yaml:22-27`) and record its exit codes.

### Step 2: wave 11B — WP-11-04

Claim and dispatch the WP-11-04 brief + YAML. It delivers components and a mounting handoff only:
UI-04 tabs, UI-13 inventory, UI-12/16 findings. All shell mounting is WP-11-05's. Commit, mark
completed, run the light gate.

### Step 3: wave 11C — WP-11-05 serial wiring

Work through every accepted handoff, then apply the items you own: site-type rule registration,
click-discovery dispatch at the existing capture call (`AuditExecutionEngine.cs:1468-1471`), wait-rule
and consent-state wiring (without duplicating the phase-10 consent analyzer), registration of new
rule keys in `EngineServicesModule.cs:161-177,223-226,307-333`, frontend tab/route/store wiring, and
the flow-3 gate commands. Update `app\CODEMAP.md` with new registration/mounting points and any new
gap rows. Meet WP-11-05's `done_when`, run its verification commands, commit and update the ledger.

### Step 4: phase gate

Back up the app data folder again, then run **exactly** the commands in
`phase-11...yaml:20-34`: the light block for the last wave is already recorded; at wave-11C run the
solution tests, ContractConformance, governance analyzer, the js fixture run over the eleven listed
traps, and the surface walk over UI-04, UI-10, UI-12, UI-13, UI-16. Set
`MSBUILDDISABLENODEREUSE=1` in the calling environment (phase-10 incident,
`PHASE-10-REPORT.md:42-43`).

Audits for criteria #53 and #54 must be **started from the UI** with the click-discovery and consent
settings chosen in UI-04 (CR-023, `07/03...md:20`). Check every builder's `done_when` against the
evidence; `GET /__fixture/requests` must show `nonGet == []` for every run; never edit expectations.
If #50/#51/#52 evidence is re-used, label it as phase-10 evidence, not a phase-11 pass. If every
command exits 0 and each criterion has evidence, set phase-11 to `completed` in `index.yaml` and commit.

## Final report

Write `E:\Crawlforge\audit-work\reports\phase-11\PHASE-11-REPORT.md` and commit only that folder.
It must cover: the step-0 result and every owner answer applied; each workpiece's build, review rounds
and acceptance evidence; the contract re-lock (if any amendment ran); the wiring you applied; every
gate command with exit code and key output; the fixture verdict tables for the eleven traps; the UI
walk for UI-04/10/12/13/16; criteria #53 and #54 with evidence and the `nonGet == []` assertion; which
phase-10 deliverables were re-verified rather than rebuilt; new defects with suggested owners;
spec questions under loop §8; and any deviation from this prompt with its reason.

---

# Builder briefs

Paste each brief whole into its builder, followed by the full YAML block of that workpiece from
`phase-11-flow-3-site-types-spa-and-safety.yaml`.

## Wave 11A brief — WP-11-01

### Brief: WP-11-01, Site-type rules: hash routes, client redirects, postbacks, ViewState, rendered soft-404

You are builder `cf-wp-11-01` for phase 11 of CrawlForge (offline-first desktop crawler and SEO
auditor at `E:\Crawlforge`: .NET 10 backend, Electron shell, React frontend). The lead has pasted your
full workpiece YAML below this brief; it is your contract.

**Role.** Backend audit-rule builder. You own `CrawlForge.Audit\Indexability\SiteTypes\` and
`app\tests\CrawlForge.Audit.Tests\SiteTypes\`.

**Task.** Implement the §7.19 site-type rules: `#/`/`#!/` hash routing reported and, in hash-route
mode, captured as distinct routes; meta-refresh/JS location changes recorded as client-side redirects
with timing and target evidence; `__doPostBack`/ViewState postbacks recorded as uncrawlable navigation
and never followed; `__VIEWSTATE` weight above the 100 KB threshold; and rendered soft-404 from the
rendered document. Deliver every item in your YAML `deliverables`, with component tests strong enough
to stand in for the gate checks until the coordinator wires you.

**Do not rebuild phase 10.** Rendered soft-404 is already implemented in
`Audit\Indexability\Soft404Detector.cs:81-84` (see `STEP-4-WIRING-PLAN.md:291-305`, rehearsal verdict at
`REHEARSAL-REPORT.md:62`), and service-worker detection already exists
(`FindingRuleKeys.cs:265`). Reuse or re-verify; never add a second `indexability.soft-404` or
service-worker emitter. Cookieless sessions already pass in the HTTP flow; leave canonicalization alone.

**Boundaries.** Rule-key strings, the hash-route config carrier and the finding wire are **not** in your
owned files; the locked contracts are `CrawlForge.Contracts\Constants\FindingRuleKeys.cs` and
`CrawlForge.Contracts\Entities\CoreEntities.cs`. If the owner has not yet ruled on the missing site-type
keys / config field (readiness Q11-01-2 and Q11-01-3), stop that item and report it. Registration in
`EngineServicesModule` and `AuditPipeline` is a wiring handoff to WP-11-05. Use producer-local key
constants only if the owner explicitly permits it; otherwise list the keys you need in the handoff.

**Report when finished:** files changed; how each deliverable is met; exact verification commands and
their output; a wiring handoff listing every registration, DI line, pipeline call, rule key and config
read the coordinator must add; anything you could not do and why.

Your agent id is `cf-wp-11-01`; your private fixture port is 47345.

**Rules for this job.** Write only inside your owned paths. Never edit `architecture\`, `buildplan\`,
`audit-work\register\`, `audit-work\decisions-log.md`, `audit-work\SOURCE-OF-TRUTH-LOOP.md`,
`app\tests\fixture-site\expected-results.json`, `app\CODEMAP.md`, the solution file, DI or composition
code, `Host\Execution\`, `Host\Composition\`, `Audit\Pipeline\`, `frontend\src\App.tsx`, `store\`,
`shell\`, `CrawlForge.Contracts\` or `frontend\src\contracts\`. If the spec looks wrong or ambiguous,
stop that item and report it. Do not commit. Set `CF_AGENT_ID=<your agent id>` for every `dotnet`
command, run only your own filtered tests, and never run the whole solution. Do not start the app or the
fixture site on port 47311; if a test needs a fixture server, use your private port and stop it. Never
touch `%APPDATA%\CrawlForge` or the owner's real projects; use
`%LOCALAPPDATA%\CrawlForge-<your agent id>` if you need a data folder. Exclude `bin`, `obj`,
`node_modules`, `dist`, `tools-env` from searches; prefix `/api/...` arguments in Git Bash with
`MSYS_NO_PATHCONV=1`. Read `CLAUDE.md` and `CODEMAP.md` first, then your `context_files`.

```yaml
  - workpiece_id: "WP-11-01"
    title: "Site-Type Rules — Hash Routes, Client Redirects, Postbacks, ViewState, Rendered Soft-404"
    phase_id: "phase-11"
    status: "pending"
    parallel_group: "wave-11A"
    depends_on_workpieces: ["WP-10-04"]
    context_files:
      - "E:\\Crawlforge\\architecture\\04-audit-and-analysis-engine\\02-core-seo-and-indexability-rules.md"
      - "E:\\Crawlforge\\architecture\\03-crawl-engine\\02-frontier-fetching-and-waf.md"
    architecture_sections:
      - file: "E:\\Crawlforge\\architecture\\04-audit-and-analysis-engine\\02-core-seo-and-indexability-rules.md"
        sections: ["7.19", "7.12"]
      - file: "E:\\Crawlforge\\architecture\\03-crawl-engine\\02-frontier-fetching-and-waf.md"
        sections: ["5.2"]
    capabilities:
      - { id: "CAP-B-X03", baseline_state: "partial" }
      - { id: "CAP-B-X05", baseline_state: "missing_engine" }
      - { id: "CAP-A-X15", baseline_state: "missing_engine" }
      - { id: "CAP-A-X16", baseline_state: "missing_engine" }
      - { id: "CAP-C-X05", baseline_state: "missing_engine" }
    ui_surfaces: ["UI-12", "UI-13", "UI-16"]
    fixture_traps: ["soft-404-client-route", "hash-route", "client-side-redirect", "postback-links", "large-viewstate", "cookieless-session"]
    contract_tests:
      - payload: "site-type findings: spa.hash-route, redirect.client-side, navigation.postback, performance.viewstate-weight, content.soft-404 (rendered)"
        test: "SiteTypeFindingConformanceTests"
      - payload: "hash-route capture: distinct routes (#/products, #!/about) as separate route rows"
        test: "HashRouteCaptureConformanceTests"
    reopens:
      - workpiece_id: "WP-03-02"
        evidence: "probe-2: hash-route/client-side-redirect/postback-links/large-viewstate/soft-404-client-route all fail or not_testable; no site-type analysis exists (CR-009 §7.19)"
    owned_paths:
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Audit\\Indexability\\SiteTypes\\"
      - "E:\\Crawlforge\\app\\tests\\CrawlForge.Audit.Tests\\SiteTypes\\"
    deliverables:
      - "Hash-route handling: #/ and #!/ routing detected and reported; with hash-route mode on, both fixture routes captured as distinct routes"
      - "Client-side redirect detection: meta-refresh and JS location changes (300 ms fixture redirect) recorded as client-side redirects with target evidence"
      - "Postback navigation detection: __doPostBack/ViewState postback links recorded as uncrawlable navigation, never followed"
      - "ViewState weight measurement: __VIEWSTATE ~150 KB reported above the 100 KB threshold"
      - "Rendered soft-404: SPA shell returning 200 but rendering 'Page not found' reported as soft 404 from the rendered document, distinct from server soft-404"
    verification_commands:
      - "dotnet test E:\\Crawlforge\\app\\tests\\CrawlForge.Audit.Tests --filter FullyQualifiedName~SiteTypes"
    done_when: "Phase-gate fixture run (js): soft-404-client-route, hash-route, client-side-redirect, postback-links, large-viewstate pass per expected-results.json; cookieless-session remains pass from flow 1; UI walk: UI-12 shows each site-type finding with evidence."
    acceptance_criteria_refs: [53]
```

## Wave 11A brief — WP-11-02

### Brief: WP-11-02, Click discovery and safety rules: non-crawlable navigation inventory

You are builder `cf-wp-11-02` for phase 11 of CrawlForge. Your full workpiece YAML is pasted below.

**Role.** Crawler builder. You own `CrawlForge.Crawler\Rendering\ClickDiscovery\` and
`app\tests\CrawlForge.Crawler.Tests\ClickDiscovery\` — the only rendering subtree you may write.

**Task.** Behind the opt-in configuration setting, after a page settles, trigger navigation elements
with no crawlable `<a href>` (listeners, buttons, router links, menus, tabs, "load more") and observe the
result. A URL change adds a route to the frontier as **discovered by click** with the triggering
element; a state change without a URL change is inventoried. Enforce §5.6.4's mandatory safety: block
every non-GET/HEAD request while clicking, never trigger destructive-action patterns (Place bet,
Deposit, Logout, buy/delete/pay/submit…), never fill forms, apply per-page/click-depth/time budgets and
DOM-signature dedup. Deliver every item in your YAML `deliverables`, with component tests strong enough
to stand in for the gate checks.

**Blocked by owner rulings — do not guess.** `DiscoverySource` has no `Click` member
(`CrawlForge.Contracts\Enums\CrawlEnums.cs:86-107`; TS mirror `vocabulary.ts:158-166`), no config field
exists (`CoreEntities.cs:136-221`, `CaptureContracts.cs:48-55`) and no non-crawlable navigation route
exists (`routes.ts:1-149`). If the lead has not supplied the owner's answers and an amendment owner,
stop those items and report them (readiness Q11-02-1, -2, -3, -4). Do not define a parallel discovery
source, do not mutate locked contracts, and do not add a second network gate in a file you do not own.

**Boundaries.** The shared CDP layer (`CdpConnection.cs`, `CdpPageSession.cs`, `NetworkWaterfallRecorder.cs`)
and `Crawler\Capture\` belong to the rendering/capture seam owner named by the lead. The dispatch hook
is the existing capture call `AuditExecutionEngine.cs:1468-1471`; hand it off to WP-11-05. Reuse the
source-aware `DiscoverLinksAsync` (`AuditExecutionEngine.cs:2674`, rendered call at `:1472-1479`) so
routes are not double-recorded.

**Report when finished:** files changed; each deliverable; exact verification commands and output;
a wiring handoff with the click component's interface, registration, dispatch call site, testids and the
safety-gate owner; anything you could not do and why.

Your agent id is `cf-wp-11-02`; your private fixture port is 47346.

**Rules for this job.** Write only inside your owned paths. Never edit `architecture\`, `buildplan\`,
`audit-work\register\`, `audit-work\decisions-log.md`, `audit-work\SOURCE-OF-TRUTH-LOOP.md`,
`app\tests\fixture-site\expected-results.json`, `app\CODEMAP.md`, the solution file, DI or composition
code, `Host\Execution\`, `Host\Composition\`, `Audit\Pipeline\`, `frontend\src\App.tsx`, `store\`,
`shell\`, `CrawlForge.Contracts\` or `frontend\src\contracts\` (locked after WP-10-A2). If the spec looks
wrong or ambiguous, stop that item and report it. Do not commit. Set `CF_AGENT_ID` for every dotnet
command, run only your filtered tests, never the whole solution. Do not start the app or the fixture site
on 47311; use your private port and stop it. Never touch `%APPDATA%\CrawlForge` or the owner's real
projects; use `%LOCALAPPDATA%\CrawlForge-cf-wp-11-02` if needed. Exclude `bin`, `obj`, `node_modules`,
`dist`, `tools-env`; prefix `/api/...` arguments in Git Bash with `MSYS_NO_PATHCONV=1`. Read `CLAUDE.md`
and `CODEMAP.md` first, then your `context_files`.

```yaml
  - workpiece_id: "WP-11-02"
    title: "Click Discovery & Safety Rules — Non-Crawlable Navigation Inventory"
    phase_id: "phase-11"
    status: "pending"
    parallel_group: "wave-11A"
    depends_on_workpieces: ["WP-10-04"]
    context_files:
      - "E:\\Crawlforge\\architecture\\03-crawl-engine\\03-rendering-and-proxy-routing.md"
    architecture_sections:
      - file: "E:\\Crawlforge\\architecture\\03-crawl-engine\\03-rendering-and-proxy-routing.md"
        sections: ["5.6.4"]
    capabilities:
      - { id: "CAP-A-X17", baseline_state: "missing_engine" }
    ui_surfaces: ["UI-04", "UI-13", "UI-16"]
    fixture_traps: ["click-only-navigation", "never-place-bet"]
    contract_tests:
      - payload: "discovered-by-click URL rows (discovery source click) + non-crawlable navigation inventory rows"
        test: "ClickDiscoveryConformanceTests"
      - payload: "safety gate: no non-GET/HEAD request triggered by click discovery; destructive-action controls never activated"
        test: "ClickSafetyConformanceTests — asserts GET /__fixture/requests nonGet == [] and no Place bet/Deposit/Logout activation"
    reopens:
      - workpiece_id: "WP-02-06"
        evidence: "probe-2: click-only-navigation not_testable; no click discovery exists (D-016/CR-009 §5.6.4)"
    owned_paths:
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Crawler\\Rendering\\ClickDiscovery\\"
      - "E:\\Crawlforge\\app\\tests\\CrawlForge.Crawler.Tests\\ClickDiscovery\\"
    deliverables:
      - "Click discovery (opt-in per configuration): click-only SPA navigation discovered as 'discovered by click' (/spa/markets, /spa/promotions, /spa/results); without it, the same controls reported as non-crawlable navigation"
      - "Safety rules enforced: only GET/HEAD-producing controls clicked; destructive-action patterns (Place bet, Deposit, Logout, buy/delete/pay) never triggered; no form filling; per-page click budget; every skipped control inventoried with reason"
    verification_commands:
      - "dotnet test E:\\Crawlforge\\app\\tests\\CrawlForge.Crawler.Tests --filter FullyQualifiedName~ClickDiscovery"
    done_when: "Phase-gate fixture run (js, click discovery on): click-only-navigation passes (three routes discovered by click); never-place-bet passes (nonGet == [] after the audit, no bet/deposit/logout control triggered); with click discovery off the controls appear in the non-crawlable navigation inventory."
    acceptance_criteria_refs: [54]
```

## Wave 11A brief — WP-11-03

### Brief: WP-11-03, Websocket-tolerant wait rule and consent-state rendering

You are builder `cf-wp-11-03` for phase 11 of CrawlForge. Your full workpiece YAML is pasted below.

**Role.** Crawler + Intelligence builder. You own `CrawlForge.Crawler\Rendering\WaitRules\`,
`CrawlForge.Intelligence\MarTech\Consent\` and their test folders — nothing else under `Rendering\`.

**Task.** Deliver the consent-state facet of §14.2.1: configure none/accepted/rejected states, apply
built-in platform selectors (Cookiebot, OneTrust, CookieYes, Complianz, Agency Support Consent) plus a
custom selector, sample multi-state runs (~20 URLs / one per pattern by default), store and compare
tags/requests/cookies/dataLayer events per state, and keep content analysis on the no-interaction
render. Feed `dataLayer` and Consent Mode v2 (`gcs`/`gcd`) facts to the MarTech auditor. Deliver the
wait-rule evidence trap `live-websocket` without re-implementing the rule.

**Do not rebuild phase 10.** The §5.6.2 wait rule with streaming exclusion is already implemented in
`RenderWaitRule.cs:3-23,53-68`, `NetworkWaterfallRecorder.cs:15-23,63-73,329-338` and
`CdpPageSession.WaitForSettleAsync:263-274`; its knobs are in `CaptureContracts.cs:38-55`. The
live-websocket failure in the rehearsal is defect D2 (silent render failure, no logger in
`EngineServicesModule.cs:108-120`), owned by phase 10. Consent analysis already exists in
`Intelligence\MarTech\ConsentModeAnalyzer.cs:58-108` and `MarTechAuditor.cs:48-50,141,185`; the phase-10
D1 fix populates `PageAuditContext.CapturedRequests` (`AuditExecutionEngine.cs:2889`) there. Add **no**
second tag-before-consent emitter.

**Blocked by owner rulings — do not guess.** No consent-state config field or wire exists
(`CoreEntities.cs:177-191` has only `ConsentModeEnabled`; `CrawlEnums.cs:86-107` has no consent-state
enum; `vocabulary.ts:158-166` has no token). Criterion #50 is owned by WP-10-04 in the ledger
(`index.yaml:193`). If the lead has not recorded the answers (readiness Q11-03-2, -3, -4), stop those
items and report them.

**Boundaries.** The shared CDP files and `Crawler\Capture\` belong to the rendering/capture seam owner;
the engine's stored context and DI belong to WP-11-05. Put every needed change in your handoff.

**Report when finished:** files changed; each deliverable; exact verification commands and output;
a wiring handoff with the wait/consent component interfaces, registration, call sites and testids;
anything you could not do and why.

Your agent id is `cf-wp-11-03`; your private fixture port is 47347.

**Rules for this job.** Write only inside your owned paths. Never edit `architecture\`, `buildplan\`,
`audit-work\register\`, `audit-work\decisions-log.md`, `audit-work\SOURCE-OF-TRUTH-LOOP.md`,
`app\tests\fixture-site\expected-results.json`, `app\CODEMAP.md`, the solution file, DI or composition
code, `Host\Execution\`, `Host\Composition\`, `Audit\Pipeline\`, `frontend\src\App.tsx`, `store\`,
`shell\`, `CrawlForge.Contracts\` or `frontend\src\contracts\`. If the spec looks wrong or ambiguous,
stop that item and report it. Do not commit. Set `CF_AGENT_ID` for every dotnet command; run only your
filtered tests; never the whole solution. Do not start the app or fixture site on 47311; use your
private port and stop it. Never touch `%APPDATA%\CrawlForge` or the owner's real projects; use
`%LOCALAPPDATA%\CrawlForge-cf-wp-11-03` if needed. Exclude `bin`, `obj`, `node_modules`, `dist`,
`tools-env`; prefix `/api/...` arguments in Git Bash with `MSYS_NO_PATHCONV=1`. Read `CLAUDE.md` and
`CODEMAP.md` first, then your `context_files`.

```yaml
  - workpiece_id: "WP-11-03"
    title: "Websocket-Tolerant Wait Rule & Consent-State Rendering"
    phase_id: "phase-11"
    status: "pending"
    parallel_group: "wave-11A"
    depends_on_workpieces: ["WP-10-04"]
    context_files:
      - "E:\\Crawlforge\\architecture\\03-crawl-engine\\03-rendering-and-proxy-routing.md"
      - "E:\\Crawlforge\\architecture\\04-audit-and-analysis-engine\\06-ai-geo-and-martech-auditing.md"
    architecture_sections:
      - file: "E:\\Crawlforge\\architecture\\03-crawl-engine\\03-rendering-and-proxy-routing.md"
        sections: ["5.6.2"]
      - file: "E:\\Crawlforge\\architecture\\04-audit-and-analysis-engine\\06-ai-geo-and-martech-auditing.md"
        sections: ["14.2.1", "14.2"]
    capabilities:
      - { id: "CAP-A-X10", baseline_state: "missing_engine" }   # wait-rule facet of the CDP layer
      - { id: "CAP-A-X19", baseline_state: "missing_engine" }
      - { id: "CAP-H-X06", baseline_state: "partial" }          # consent-state capture facet
    ui_surfaces: ["UI-04", "UI-10", "UI-16"]
    fixture_traps: ["live-websocket", "consent-banner"]
    contract_tests:
      - payload: "render settle telemetry: quiet-network decision excluding long-lived streaming connections; settle time < 20 s cap"
        test: "WaitRuleConformanceTests"
      - payload: "consent-state capture rows (state, banner detected, tag hits before/after consent) + tag-before-consent finding"
        test: "ConsentStateConformanceTests"
    reopens:
      - workpiece_id: "WP-02-06"
        evidence: "probe-2: live-websocket not_testable; wait rule has no streaming-connection exclusion (D-016/CR-009)"
      - workpiece_id: "WP-04-04"
        evidence: "probe-2: consent-banner not_testable; no consent-state capture (CR-010 §14.2.1); tagHits vacuous because rendering inert"
    owned_paths:
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Crawler\\Rendering\\WaitRules\\"
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Intelligence\\MarTech\\Consent\\"
      - "E:\\Crawlforge\\app\\tests\\CrawlForge.Crawler.Tests\\WaitRules\\"
      - "E:\\Crawlforge\\app\\tests\\CrawlForge.Intelligence.Tests\\Consent\\"
    deliverables:
      - "Wait rule: long-lived websocket/SSE connections excluded from the quiet-network test; /live/odds.html settles within the wait rule despite the continuous feed, never hitting the 20 s cap"
      - "Consent-state rendering: configured consent states (none/accepted/rejected) applied before capture; banner detection; tag hits to /collect with consent=none before any consent interaction reported as tag-firing-before-consent"
      - "dataLayer + Consent Mode v2 (gcs/gcd) capture from the rendered page feeding the MarTech auditor"
    verification_commands:
      - "dotnet test E:\\Crawlforge\\app\\tests\\CrawlForge.Crawler.Tests --filter FullyQualifiedName~WaitRules"
      - "dotnet test E:\\Crawlforge\\app\\tests\\CrawlForge.Intelligence.Tests --filter FullyQualifiedName~Consent"
    done_when: "Phase-gate fixture run (js): live-websocket passes (settles, no 20 s cap); consent-banner passes (tag hit with consent=none before interaction, reported); UI walk: UI-04 Consent-states tab selects states and the finding appears in UI-16 Analytics and tagging."
    acceptance_criteria_refs: [50, 54]
```

## Wave 11B brief — WP-11-04

### Brief: WP-11-04, Site-type / click-discovery / consent configuration UI and safety inventory views

You are builder `cf-wp-11-04` for phase 11 of CrawlForge. Your full workpiece YAML is pasted below.

**Role.** Frontend builder. You own `frontend\src\surfaces\sitetypes\` and
`app\tests\frontend\sitetypes\` — new folders. You do **not** own the shell, `App.tsx`, `store\`,
`surfaces\project\` or `surfaces\explorers\UrlDetailPanel.tsx`.

**Task.** Build the UI-04 "Click discovery and site types" and "Consent states" tab content: click
discovery toggle, hash-route mode, site-type rule toggles, safety exclusions display, consent state
definitions and banner handling. Build the UI-13 non-crawlable navigation inventory (control, reason,
page) and the UI-12/UI-16 findings views with evidence. Bind settings and findings through
`useShell().api` and the frozen routes; never fabricate data. Deliver every item in your YAML
`deliverables`, with component tests strong enough to stand in for the gate walk.

**Mounting is a handoff.** WP-11-05 owns the shell mounting for UI-04/10/12/13/16. Give it exact
components, props, testids and the place each should mount. `ExplorerId` is a closed eleven-member
union (`WP-10-03-REPORT.md:94,128`); if your view cannot register as a standard explorer, mount it
standalone as `RenderedComparisonSurface` was (`CODEMAP:417-420`) and record the decision in your
handoff — this is a wiring choice, not a spec change.

**Blocked by owner rulings — do not guess.** The click-discovery, hash-route and consent-state config
fields do not exist in `CrawlConfigurationDto` (`CoreEntities.cs:136-221`) or `CaptureSettings`
(`CaptureContracts.cs:48-55`), and the inventory wire has no route (`routes.ts:1-149`). If the lead has
not supplied the owner's answers (readiness Q11-04-1, -2, -3, -4), stop those items and report them.
Do not render enabled stubs for controls whose engine is absent (CR-022, `04-ui-surface-map.md:46`).

**Report when finished:** files changed; each deliverable; exact verification commands and output; a
wiring handoff with components, props, routes, testids and shell mount points; anything you could not
do and why.

Your agent id is `cf-wp-11-04`; your private fixture port is 47348.

**Rules for this job.** Write only inside your owned paths. Never edit `architecture\`, `buildplan\`,
`audit-work\register\`, `audit-work\decisions-log.md`, `audit-work\SOURCE-OF-TRUTH-LOOP.md`,
`app\tests\fixture-site\expected-results.json`, `app\CODEMAP.md`, the solution file, workspace configs,
`frontend\src\contracts\` (locked), `frontend\src\App.tsx`, `store\`, `shell\`, or any backend code. If the
spec looks wrong or ambiguous, stop that item and report it. Do not commit. Never run `npm install`;
run only your own vitest suite and the frontend build. Do not start the app or fixture site on 47311;
use your private port and stop it. Never touch `%APPDATA%\CrawlForge` or the owner's real projects.
Exclude `bin`, `obj`, `node_modules`, `dist`, `tools-env`; prefix `/api/...` arguments in Git Bash with
`MSYS_NO_PATHCONV=1`. Read `CLAUDE.md` and `CODEMAP.md` first, then your `context_files`.

```yaml
  - workpiece_id: "WP-11-04"
    title: "Site-Type, Click-Discovery & Consent Configuration UI + Safety Inventory Views"
    phase_id: "phase-11"
    status: "pending"
    parallel_group: "wave-11B"
    depends_on_workpieces: ["WP-11-01", "WP-11-02", "WP-11-03"]
    context_files:
      - "E:\\Crawlforge\\architecture\\06-frontend-shell-and-ui\\02-virtualization-and-explorers.md"
      - "E:\\Crawlforge\\architecture\\06-frontend-shell-and-ui\\04-ui-surface-map.md"
    architecture_sections:
      - file: "E:\\Crawlforge\\architecture\\06-frontend-shell-and-ui\\02-virtualization-and-explorers.md"
        sections: ["8.8", "8.2"]
      - file: "E:\\Crawlforge\\architecture\\06-frontend-shell-and-ui\\04-ui-surface-map.md"
        sections: ["1", "4"]
    capabilities:
      - { id: "CAP-A-X15", baseline_state: "missing_engine" }   # view binding
      - { id: "CAP-A-X16", baseline_state: "missing_engine" }   # view binding
      - { id: "CAP-A-X17", baseline_state: "missing_engine" }   # configure + view binding
      - { id: "CAP-A-X19", baseline_state: "missing_engine" }   # configure + view binding
      - { id: "CAP-B-X05", baseline_state: "missing_engine" }   # view binding
      - { id: "CAP-C-X05", baseline_state: "missing_engine" }   # view binding
    ui_surfaces: ["UI-04", "UI-12", "UI-13", "UI-16"]
    fixture_traps: ["postback-links", "hash-route", "consent-banner", "click-only-navigation", "never-place-bet"]
    contract_tests:
      - payload: "UI-04 Click-discovery-and-site-types / Consent-states tabs <-> configuration DTO"
        test: "SiteTypeConfigWireConformanceTests"
      - payload: "non-crawlable navigation inventory query (control, reason, page)"
        test: "NavigationInventoryWireTests"
    reopens:
      - workpiece_id: "WP-06-02"
        evidence: "probe-2: UI-04 0/13 tabs; click-discovery/site-type/consent controls absent"
    owned_paths:
      - "E:\\Crawlforge\\app\\src\\frontend\\src\\surfaces\\sitetypes\\"
      - "E:\\Crawlforge\\app\\tests\\frontend\\sitetypes\\"
    deliverables:
      - "UI-04 Click discovery and site types tab: click-discovery toggle, hash-route mode, site-type rule toggles, safety exclusions display; Consent states tab: state definitions and banner handling"
      - "UI-13 non-crawlable navigation inventory per page (postbacks, click-only controls, skipped destructive controls with reasons); UI-12/UI-16 site-type and consent findings with evidence"
    verification_commands:
      - "cd E:\\Crawlforge\\app\\src\\frontend && npm run build"
      - "cd E:\\Crawlforge\\app && npm run test -- --run tests/frontend/sitetypes"
    done_when: "Phase-gate UI walk: UI-04 tabs toggle click discovery and hash-route mode and a re-run flips click-only-navigation between discovered-by-click and non-crawlable inventory; consent state selection changes the consent-banner capture; safety inventory shows the Place bet control as never-triggered."
    acceptance_criteria_refs: [53, 54, 56]
```

## Wave 11C brief — WP-11-05 (you, or a builder acting under your direct control)

### Brief: WP-11-05, Phase 11 serial wiring — site-type/click/consent integration and Flow-3 gate

You are the owner of the shared seams for phase 11. Your full workpiece YAML is pasted below.

**Task.** Apply every accepted builder handoff: register site-type analyzers and rule keys; dispatch
click discovery at the existing capture call (`AuditExecutionEngine.cs:1468-1471`, not a new
coordinator); keep the existing wait rule and consent analyzer as single producers; wire the new
config fields and consent states into the frozen snapshot and the MarTech path; mount the WP-11-04
tabs, inventory and findings in the shell/App.tsx/store; run the flow-3 gate. Update `app\CODEMAP.md`
with new registration/mounting points and any new gap rows.

**Do not rebuild phase 10.** The per-audit `CaptureModeCoordinator`
(`AuditExecutionEngine.cs:625,662-676`; `CaptureModeCoordinator.cs:543-570`), rendered-DOM link path
(`:1472-1479`), capture finding drain (`:1542-1557`) and stored rendered context (`:2871-2889`) already
exist. Extend them; do not add a parallel pipeline.

**Blocked by owner rulings.** `Crawler\Capture\`, `Crawler\Rendering\`, `surfaces\project\`,
`UrlDetailPanel.tsx`, the contracts and migrations have no phase-11 owner in the YAML. Use the owner's
answers from step 0 and record the seam owner before writing to any of them; otherwise report a
blocker. The gate's eleven-trap list (YAML line 33) and your verification command's nine-trap list
(line 239) disagree — run the gate list and record the discrepancy.

**Report when finished:** wiring applied with file:line; verification commands and output; gate
evidence; CODEMAP updates; deviations.

Your agent id is `cf-wp-11-05`; use a copy of the launch script with `--remote-debugging-port=9222`
(or 9223) for UI walks.

**Rules for this job.** This is the only phase-11 workpiece that may write `Host\Execution\`,
`Host\Composition\`, `Audit\Pipeline\`, `frontend\src\App.tsx`, `frontend\src\store\` and
`frontend\src\shell\`. Never edit `architecture\`, `buildplan\` (except your status fields),
`audit-work\register\`, `audit-work\decisions-log.md`, `audit-work\SOURCE-OF-TRUTH-LOOP.md`,
`app\tests\fixture-site\expected-results.json`, `CrawlForge.Contracts\` or `frontend\src\contracts\`
without an accepted amendment. Never weaken a `done_when`. Data safety and offline rules as above.

```yaml
  - workpiece_id: "WP-11-05"
    title: "Phase 11 Serial Wiring — Site-Type/Click/Consent Integration & Flow-3 Gate"
    phase_id: "phase-11"
    status: "pending"
    parallel_group: "wave-11C"
    depends_on_workpieces: ["WP-11-01", "WP-11-02", "WP-11-03", "WP-11-04"]
    context_files:
      - "E:\\Crawlforge\\architecture\\07-quality-and-verification\\03-fixture-site.md"
      - "E:\\Crawlforge\\architecture\\03-crawl-engine\\03-rendering-and-proxy-routing.md"
    architecture_sections:
      - file: "E:\\Crawlforge\\architecture\\07-quality-and-verification\\03-fixture-site.md"
        sections: ["2"]
      - file: "E:\\Crawlforge\\architecture\\03-crawl-engine\\03-rendering-and-proxy-routing.md"
        sections: ["5.6.4"]
    capabilities:
      - { id: "CAP-A-X17", baseline_state: "missing_engine" }   # made reachable end to end
      - { id: "CAP-B-X03", baseline_state: "partial" }          # rendered soft-404 completed
    ui_surfaces: ["UI-04", "UI-10", "UI-12", "UI-13", "UI-16"]
    fixture_traps: ["soft-404-client-route", "hash-route", "client-side-redirect", "postback-links", "cookieless-session", "large-viewstate", "live-websocket", "click-only-navigation", "never-place-bet", "consent-banner", "service-worker"]
    contract_tests:
      - payload: "full js fixture audit with click discovery + consent states through the UI entry point"
        test: "Flow3EndToEndConformanceTests (harness-driven)"
    reopens:
      - workpiece_id: "WP-03-02"
        evidence: "site-type rules (CR-009 §7.19) had no v1.1 workpiece at all — added to the architecture after v1.1 froze"
    owned_paths:
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Host\\Execution\\"
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Host\\Composition\\"
      - "E:\\Crawlforge\\app\\src\\backend\\CrawlForge.Audit\\Pipeline\\"
      - "E:\\Crawlforge\\app\\src\\frontend\\src\\App.tsx"
      - "E:\\Crawlforge\\app\\src\\frontend\\src\\store\\"
      - "E:\\Crawlforge\\app\\src\\frontend\\src\\shell\\"
    deliverables:
      - "Site-type rule registration, click-discovery dispatch in the render loop, wait-rule replacement, consent-state capture wiring; frontend tab wiring; flow-3 gate execution and evidence"
    verification_commands:
      - "dotnet build E:\\Crawlforge\\app\\CrawlForge.sln"
      - "python E:\\Crawlforge\\app\\tests\\fixture-acceptance\\run_fixture_acceptance.py --mode js --traps soft-404-client-route,hash-route,client-side-redirect,postback-links,large-viewstate,live-websocket,click-only-navigation,never-place-bet,consent-banner"
    done_when: "Criteria #53 and #54 pass through a UI-started js audit; the global safety assertion holds (GET /__fixture/requests nonGet == []); no destructive control triggered."
    acceptance_criteria_refs: [53, 54]
```

---

## What changes if D-025 is approved

This prompt uses the **current** rules. If the owner approves D-025 (`D-025-DRAFT.md`), update it as
follows before dispatch:

1. **(c) fast-track amendments:** if the owner's answers to Q11-01-2 / Q11-02-1 / Q11-04-3 are
   strictly additive and migration-free, a single-wave `WP-11-A1` can add the rule keys,
   `DiscoverySource.Click` and the config wire under the light gate + ContractConformance instead of
   the full serialized block. Step 0 then includes that amendment and a contracts re-lock; migrations
   still serialize.
2. **(e) broader reading and tiered discoveries:** the three wave-11A builders may read living
   architecture files beyond `context_files` and continue past Tier-2 ambiguities (missing fields,
   unowned seams, wiring choices) by handing them off; only Tier-1 contradictions and
   `expected-results.json` mismatches stop work. You must log every in-flight discovery in the
   decisions log the same day.
3. **(a) seam ownership:** the step-0 seam list becomes a formal dispatch requirement, not a
   readiness finding; cross-phase workpiece dependencies let later phases name earlier workpieces
   instead of waiting for whole phases.
4. **(b)/(d):** phase-12 vertical slices and early closure of criteria #1–#48 do not alter the phase-11
   run order, but they change what the gate evidence closes and how phase 15 is staffed; apply the
   approved ledger wording to the final report template.

Until the owner records D-025 in `audit-work\decisions-log.md`, none of these changes applies.
