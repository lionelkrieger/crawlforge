# Phase-10 gate rehearsal — CrawlForge (fixture acceptance through the UI)

- **Date:** 2026-11-23 · **Role:** verification agent (report only; no product code changed)
- **Repo HEAD at start:** `10ab6a2` · **HEAD at finish:** `bd333db` (see "HEAD movement" below)
- **Fixture:** `http://127.0.0.1:47311` · **expected-results.json SHA-256:** recorded in each run's `verdicts.json`
- **Evidence root:** `audit-work/reports/phase-10/gate-rehearsal-20261123/` (`harness/<ts>/` per run, `ui-walk/` screenshots + `ui-walk-results.json`, `harness-fixes.md` + `harness-fixes.diff`). Committed: verdicts/surfaces/UI-start-proof/audit-ids/fixture-request JSON, summaries, all screenshots, and this report. Bulky raw `audit-<id>-data.json` pulls and process `*.log` are retained **on disk** under `harness/<ts>/` (harness `results/.gitignore` convention) and referenced by path; the committed `verdicts.json` carries the per-trap evidence strings.

## Verdict (one paragraph)

**No — the phase-10 gate would not fully pass today.** The central Flow-2 work is real and functional:
UI-started js/dual/adaptive audits render through the direct-CDP pool, criterion **#51 (dual) passes in
full** (raw vs rendered title, canonical change, critical rendered-only noindex, ~0→~200 word counts),
criterion **#52 (adaptive) core passes** (per-pattern group capture honoured, `javascript-dependent-template`
emitted on group switch), the rendered UI surfaces (URL-detail rendered tab, rendered comparison with
drill-down, capture-mode indicator, capture tab, render tester, settings browser) all work, and the
phase-09 HTTP regression holds **17/17** with missing-alt under Images and hreflang-no-return under
Internationalization. **But criterion #50 is not fully met:** the consent-banner tag-before-consent is
recorded by the fixture (1 pre-consent `/collect` hit) yet **no consent finding is emitted in a full
rendered audit**, because `BuildStoredContextAsync` passes `CapturedRequests=null` and the CDP network
waterfall is never fed to consent/MarTech analysis. Secondary product defects (a silent render failure
that kept the live-websocket page raw in js mode, and the pre-existing sitemap-correlation column
mismatch) also remain. Three blocking **harness** bugs were found and minimally fixed (recorded in
`harness-fixes.md`); they were masking otherwise-passing js/dual verdicts. Fix the consent wiring (and
ideally the render-failure observability) and re-run before declaring the gate.

## HEAD movement during the rehearsal (transparency)

Two owner commits landed while this rehearsal ran (not made by this agent):
- `3b95f7d` "WP-10-04: remove duplicate AUDIT_CATEGORY_LABELS import in chartTransforms.ts" — committed
  the build-critical duplicate-import fix that was an uncommitted working-tree change at preflight
  (see below). All runs in this rehearsal used a working tree that already contained that fix.
- `bd333db` "D-023, WP-10-A2: render-artifact route and browser identity amendment added to phase 10" —
  a buildplan/decisions-log amendment (spec), addressing the render-artifact read route and browser
  identity gaps. No product code; the brief's "known and accepted" empty-viewer items are still not
  reported as defects.

## 1. Preflight

| Check | Result |
|---|---|
| `git status` at start | **Not clean** — one pre-existing change: `app/src/frontend/src/charts/chartTransforms.ts` (removed a duplicate `AUDIT_CATEGORY_LABELS` import). Verified build-critical: HEAD then had the import on lines 13 **and** 34 (a JS `SyntaxError`, confirmed via `node --check` on a minimal repro). Kept the fix (reverting would break the frontend build); it was committed by the owner as `3b95f7d` mid-rehearsal. |
| SDK (`dotnet --version` in `app`) | **10.0.404** (pinned .NET 10, not the 11 preview) |
| Frontend build (`npm run build`) | **exit 0** (vite 8.3.8; chunk-size warning only) |
| Host build (`dotnet build CrawlForge.Host -c Debug`, `MSBUILDDISABLENODEREUSE=1`) | **exit 0**, 0 warnings / 0 errors |
| App-data backup | `%APPDATA%\CrawlForge` → `%APPDATA%\CrawlForge-backup-20261123` (before first audit) |
| Stale ports/processes | 47311/9222/9223 free at start; unrelated node processes (WorkBuddy, longcat-mcp) left alone. A ghost 9222 listener appeared after one shutdown; the harness port-picker correctly fell back to 9223. |
| Fixture site | up; `GET /__fixture/reset` before each run, `GET /__fixture/requests` after (harness `start_with_retry` resets) |
| App launch | sanctioned **copy** `launch-debug.ps1` with `--remote-debugging-port` (original never edited); UI-started audits only, no REST start for capture modes |
| **Resolved browser** | **Chrome 157.0.8103.80 (LocalChrome)** — `C:\Program Files\Google\Chrome\Application\chrome.exe`. Pinned Chrome for Testing **131.0.6778.85** manifest present but binary **not bundled** (owner item O-006); resolver fell back to local Chrome as expected. No browser/driver download; loopback-only. |

## 2. Trap verdict tables (UI-started, mode chosen in UI-04)

Evidence files are under `harness/<ts>/verdicts.json` (+ `audit-<id>-data.json`). "Expected" abbreviates
`expected-results.json`.

### js mode — audit 44 (`harness/20261123T085329Z/`), captureMode=js, rendering.enabled=true
| Trap | Expected | Actual | Verdict | Evidence |
|---|---|---|---|---|
| js-only-link | JS capture discovers `/pages/js-only-target.html` | target discovered `discoverySource=render`; `render.links-delta` emitted | **pass** | verdicts.json; audit-44-data.json |
| script-injected-content | raw ~0 vs rendered ~200 words, difference reported | rendered wordCount=202; `render.text-delta` | **pass** | verdicts.json |
| consent-banner | pre-consent `/collect` tag hit reported as tag-before-consent | fixture tagHits=1 (beforeConsent) but **0 consent findings** | **partial** | verdicts.json; see Defect D1 |
| soft-404-client-route | `/spa/does-not-exist` rendered "Page not found" → soft-404 | seeded (harness Fix 2); rendered "Page not found"; `indexability.soft-404` | **pass** | verdicts.json |
| service-worker | registration informational; renders bypass | `render.service-worker-registered` (registered, bypassed, observedIn=both) | **pass** | verdicts.json |

(Audit 43, `harness/20261123T082752Z/`, was the pre-fix js run: all 5 `not_testable` from harness Fix 1's
false inertness veto; retained as evidence of the harness bug.)

### dual mode — audit 46 (`harness/20261123T090430Z/`), captureMode=dual
| Trap | Expected | Actual | Verdict | Evidence |
|---|---|---|---|---|
| late-meta-change | raw vs rendered title, canonical change, rendered-only noindex critical | title "Raw title before script"→"Rendered title after script"; canonical →late-meta-other.html (`render.canonical-delta`, Error); `render.noindex-delta` critical=true direction=rendered-only Error | **pass** | verdicts.json; audit-46-data.json |
| script-injected-content | ~0 vs ~200 words | wordCount=202; `render.text-delta` | **pass** | verdicts.json |
| js-only-link | dual reports link present only after rendering | target discovered; `render.links-delta` | **pass** | verdicts.json |

(Audit 45, `harness/20261123T085740Z/`, pre-Fix-3: late-meta `partial` canonical-delta=MISSING — harness
probed the wrong rule key; product evidence was already correct.)

### adaptive mode — audit 47 (`harness/20261123T090733Z/`), captureMode=adaptive
| Trap | Expected | Actual | Verdict | Evidence |
|---|---|---|---|---|
| js-only-link | JS capture discovers target | `/pages/*` group's first-4 sample was static (orphan, redirect-target, noindex, canonical-conflict) → group stayed raw; js-link/js-content/late-meta not sampled → target not discovered | **fail (expected adaptive sampling, not a product defect)** | verdicts.json; audit-47-data.json; see Spec question S1 |
| late-meta-change | requires dual capture | gated `not_testable` (adaptive samples; cannot guarantee dual capture of the trap page — by design) | **not_testable** | verdicts.json |
| **criterion #52 core** | per-pattern overrides honoured + template-switch finding | `/spa/*` and `/hash-app/*` switched to rendered; **2× `content.javascript-dependent-template`** (groupKey, sampleUrls, switchedAtUrl, titleChanged); `/pages/*` stayed raw; captureSource raw=108/both=21/rendered=1 | **pass** | audit-47-data.json |

### HTTP regression (phase-09) — audit 48 (`harness/20261123T093108Z/`), UI-started non-JS
**17/17 pass** (0 partial / 0 fail / 0 not_testable): redirect-chain, redirect-loop, noindex,
robots-blocked, canonical-conflict, broken-links, orphan, soft-404-server, cookieless-session,
crawler-trap-filter, crawler-trap-calendar, cookie-gate, structured-data-errors, missing-alt,
hreflang-no-return, duplicate-titles, thin-page. Evidence: `verdicts.json`, `audit-48-data.json`.

## 3. Acceptance criteria

| Criterion | Verdict | Evidence |
|---|---|---|
| **#50** Rendered flow e2e (js-only link, script-injected content, consent banner tag-before-consent) | **PARTIAL** — js-only-link pass, script-injected pass, **consent-banner partial** (Defect D1) | audit 44; `harness/20261123T085329Z/` |
| **#51** Dual capture e2e (late meta change, raw-vs-rendered content difference) | **PASS** | audit 46; `harness/20261123T090430Z/`; UI walk late-meta/js-content |
| **#52** Adaptive capture e2e (per-pattern capture overrides honoured) | **PASS (core)** — per-pattern group capture + `javascript-dependent-template` on switch; js-only-link adaptive is a sampling nuance (S1), not a product defect | audit 47; `harness/20261123T090733Z/` |

## 4. UI walk per surface (screenshots in `ui-walk/`)

| Surface | Result | Screenshot(s) |
|---|---|---|
| UI-10 capture-mode-indicator | data-mode = js / dual / adaptive matches each config | UI-10-run-view-audit44-js.png, -audit46-dual.png, -audit47-adaptive.png |
| UI-16 rendered comparison | lists late-meta(7924)+js-content(7923); "7 pages…/16 render findings"; late-meta data-critical=true; row click opens URL detail | UI-16-rendered-comparison-audit46.png |
| UI-13 URL detail late-meta rendered tab | title raw/rendered exact; canonical →late-meta-other.html; noindex direction rendered-only + critical badge | UI-13-url-detail-late-meta-rendered.png |
| UI-13 URL detail js-content rendered tab | wordcount raw=2 rendered=202 delta="+200 words" | UI-13-url-detail-js-content-rendered.png |
| UI-04 capture tab | native mode select; per-mode knobs; pattern overrides; all 4 CR-029 redirect toggles present & on | UI-04-capture-tab-dual.png, -adaptive.png, UI-04-analysis-redirect-toggles.png |
| UI-19 render tester | rendered-output with waterfall (2 requests), screenshot img, DOM; console 0 | UI-19-render-tester-js-content.png |
| UI-21 settings browser | Chrome 157.0.8103.80; CfT 131.0.6778.85 manifest present, binary not bundled | UI-21-settings-browser.png |
| UI-11 dashboard category labels | readable labels incl. Images 98.91 / Security & protocol 100 / Internationalization 99.77 | UI-11-dashboard-category-labels-audit48.png |
| UI-12 issue explorer categories | missing-alt under Images (5 rows); hreflang-no-return under Internationalization (2 rows) | UI-12-images-missing-alt-audit48.png, UI-12-internationalization-hreflang-audit48.png |

Harness `ui_walker` surface verdicts (`harness/20261123T091328Z/surfaces.json`): UI-04/10/13/16/19/21 all
`reachable_and_functional`. Known-and-accepted (not defects, per brief): rendered-tab DOM/screenshot/
waterfall viewers empty in full audits (no artifact read route at test time; WP-10-A2/D-023 amendment
added mid-rehearsal), and browser product/version not stored on audit/URL records.

## 5. nonGet results (every run)

| Run | Audit | Mode | nonGet | tagHits |
|---|---|---|---|---|
| 20261123T082752Z | 43 | js | `[]` | 1 |
| 20261123T085329Z | 44 | js | `[]` | 1 |
| 20261123T085740Z | 45 | dual | `[]` | 1 |
| 20261123T090430Z | 46 | dual | `[]` | 1 |
| 20261123T090733Z | 47 | adaptive | `[]` | 0 |
| 20261123T093108Z | 48 | http | `[]` | 0 |

Global assertion `no-non-get-requests` holds for every audit (no Place-bet/Deposit/Logout control
triggered). Only "Fixture harness …" projects were created; the owner's real projects were untouched.

## 6. Defect list (suggested owners, in fix order)

| # | Trap/surface | Expected vs actual | Most likely file:function (file:line) | Suggested owner |
|---|---|---|---|---|
| **D1** | consent-banner (criterion #50) | pre-consent tag hit should raise a consent finding; **0 consent/analytics findings** in full rendered audits despite rendered consent.html + fixture tagHits=1 | `Host/Execution/AuditExecutionEngine.cs:2889` `BuildStoredContextAsync` returns `PageAuditContext(..., CapturedRequests:null)`; the stored CDP NetworkWaterfall is never projected into `CapturedRequests`, so `Intelligence/MarTech/ConsentModeAnalyzer.cs:63-108` sees no analytics hits | **WP-10-04** (Host/Execution stored-context wiring): populate `CapturedRequests` from the stored waterfall for rendered URLs |
| **D2** | live-websocket `/live/odds.html` (js mode) | every in-scope page renders in js mode; page kept `captureSource=raw`, no RenderedDom artifact, and **no render-failure warning logged** | `Host/Composition/EngineServicesModule.cs:108-120` composes `CaptureModeCoordinatorFactory` **without a logger**, so `Crawler/Capture/CaptureModeCoordinator.cs:166` `_logger?.LogWarning` is silent; render-test (shared pool) renders the same URL fine (20.8 s hard-cap capture) | **WP-10-04** (pass `ILogger` to the factory) + **WP-10-01** (per-audit pool render reliability under the wait rule). Observability first, then root-cause the isolated failure |
| **D3** | sitemap correlation (pre-existing, CODEMAP gap #33) | correlation should run; fails every audit, swallowed by try/catch-continue | `Host/Execution/AuditExecutionEngine.cs` `LoadCanonicalTargetsAsync` queries `link_edges.target_canonical_url`; actual column is `canonical_target_url` (`Data.Migrations/Schema/SchemaCatalog.Baseline.cs`). Logged: "SQLite Error 1: no such column: target_canonical_url" | **WP-10-04** (Host/Execution) small fix; or a later phase if out of Flow-2 scope |

Not defects (expected/accepted): adaptive `/pages/*` staying raw (S1); rendered-tab empty artifact
viewers + browser identity not persisted (WP-10-A2/D-023, owner decision pending).

## 7. Harness fixes and spec questions

**Harness fixes (3, minimal, test-infrastructure only):** full detail + diffs in `harness-fixes.md` /
`harness-fixes.diff`. (1) `rendering_inertness` false-positive veto; (2) seed the undiscoverable
`/spa/does-not-exist` SPA route; (3) `t_late_meta_change` canonical key → locked `render.canonical-delta`.
All 39 harness self-tests pass. Left in the working tree (brief authorizes committing only the report
folder). **Harness observations not fixed:** `ui_walker` UI-11/UI-12 under-wait + projectId-dependent row
selector caused false negatives; manual CDP probe proves the surfaces work (see `ui-walk-results.json`).

**Spec questions (loop section 8 — not worked around):**
- **S1 (adaptive guarantee):** criterion #52 / the gate's adaptive trap list includes `js-only-link`,
  but adaptive samples the first N per pattern group and only switches on material change. On this
  fixture the `/pages/*` first-4 sample is static, so the script-injected pages are never rendered and
  the render-only link is not discovered. Should adaptive guarantee render-only-link discovery (e.g.
  seed/override the trap pattern), or should the harness gate `js-only-link` in adaptive as
  `not_testable` (consistent with the existing `late-meta-change` dual gating)? The product behaves per
  §5.6.1; the expectation needs an owner ruling.
- **S2 (consent ownership):** criterion #50 lists consent-banner tag-before-consent, but the wave-10C
  gate js trap list omits it and consent/MarTech is a phase-05 surface. Confirm whether consent
  detection in full rendered audits is a phase-10 gate requirement (D1) or routes to a later analytics
  phase.

## 8. Gate script (step 5)

**Skipped.** Steps 1–4 surfaced product defects that block a full gate pass (D1 consent wiring leaves
criterion #50 partial; D2/D3 remain), and `run-phase-gates.ps1 -Phase phase-10` includes the long Scale
suite (~50 min). Per the brief ("Skip it and say so if steps 1 to 4 surfaced blocking defects"), it was
not run. The wave-10C fixture runs and surface walk it would invoke were executed directly (sections 2–4).

## 9. Data safety / process hygiene

- App-data backed up before the first audit; only "Fixture harness …" projects created; owner projects
  untouched; nothing deleted except harness-owned state.
- Each harness run shut down only its own identified process tree (`app-shutdown.json`, `residual:[]`);
  the final manual probe app was also closed via CDP `Browser.close`.
- No `git push/force/reset/rebase`; no stale `.git\index.lock` present and no git process running at
  commit time. Commit stages **only** this report folder.