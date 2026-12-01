# WP-11-02 — Click Discovery & Safety Rules (wave 11A) — builder report

**Builder:** cf-wp-11-02 · **Workpiece:** WP-11-02 · **Seam:** SINGLE wave-11A rendering seam owner (D-028 R5)
**Brief:** `audit-work/coordination/prompt-07-wp-11-02.md` · **Authority:** D-016/CR-009 §5.6.4, D-028 R5/R6, D-029
**Division of labour:** builder writes code via file tools and commits per item; **lead runs every build/test/typecheck**. This session started NO builds/tests/audits/fixture runs/app launches.
**Owned paths exercised:** `CrawlForge.Crawler/Rendering/ClickDiscovery/` + `tests/CrawlForge.Crawler.Tests/ClickDiscovery/` + `Crawler/Rendering/CdpPageSession.cs` + ONE additive read-only property on `Crawler/Rendering/NetworkWaterfallRecorder.cs` (lead grant D-032 for D-030). **Zero edits to `CdpConnection.cs`** (the gate lives entirely in the session). `RenderWaitRule.cs` untouched. No `Crawler/Capture`, `Host/Execution`, contracts, shell, or peer (WP-11-01/03) edits.

## Commits (one per item, prefix `WP-11-02:`)

| Item | Hash | Subject |
|---|---|---|
| 1 | `6d9e2b5` | ClickDiscoverySettings + mandatory destructive-action safety list + behavior-document parser |
| 2 | `feeec19` | NavigationInventory artifact writer (camelCase, read-authority parity) + shape/round-trip tests |
| 3 | `7a6c63e` | bounded click-discovery engine + ambient scope/runner + conformance tests |
| 4 | `7fe36e8` | CDP non-GET/HEAD safety gate + consent-state hook + lifecycle hook in CdpPageSession + safety/lifecycle tests |
| 5 | `a13b5f2` | report + WP-11-05 dispatch hand-off |
| fix | `a09a1a4` | analyzer hygiene (CA1861 constant-array argument; sync evaluate core) |
| fix | `b470edd` | InMemoryContentStore corrected to the real IContentStore contract (PutAsync/OpenReadAsync/DeleteAsync) + positional ContentArtifactDto |
| fix | `0937841` | build fix — import peer Rendering harness namespace for FakeBundleLayout (CS0246) |
| fix | `70d7769` | 4 proof failures — form-submit reason precedes destructive match; scripted CDP server commits navigation so the pool settles |
| 6 | `566b029` | D-030 (option a, grant D-032) DOM-streaming settle exemption + 4 conformance tests |

## Item 1 — settings + safety list + carrier parser

- `app/src/backend/CrawlForge.Crawler/Rendering/ClickDiscovery/ClickDiscoverySettings.cs:22` — engine settings. Defaults preserve the §5.6 baseline: `Enabled=false`, `PerPageClickBudget=12`, `MaxClickDepth=1`, `TimeBudgetMs=5000` (the spec leaves bounds configurable; these are the engine defaults the WP-11-A1 wire doc-comments defer to the producer).
- `ClickDiscoverySettings.cs:40` — `BuiltInDestructivePatterns`: the §5.6.4 example set (logout, sign out, delete, remove, deposit, withdraw, bet, place, buy, checkout, pay, submit) plus closely-related destructive verbs. **The built-in floor can be extended but never removed.**
- `ClickDiscoverySettings.cs:128` — `IsDestructive`: case-insensitive, whitespace-normalized containment over a control's combined text/label/attributes. Deliberately broad: a false positive only SKIPS a control (safe); a false negative could trigger a destructive action (never acceptable).
- `ClickDiscoverySettings.cs:156` — `FromBehaviorDocument(JsonObject?)`: projects the additive `clickDiscovery` member of `scope_rules_json` (WP-11-A1/D-028 R4) onto engine settings; absent/null → defaults; `safetyExclusions` extends the floor. Crawler stays independent of the API wire type (`ClickDiscoverySettingsWire`).
- Tests: `ClickDiscoverySettingsTests` (defaults, parser, invalid-budget fallback, fixture/spec pattern matching, safe-navigation non-matching, extend-never-remove).

## Item 2 — navigation-inventory artifact writer

- `app/src/backend/CrawlForge.Crawler/Rendering/ClickDiscovery/NavigationInventoryArtifactWriter.cs:31` — `JsonOptions => NetworkWaterfallArtifactWriter.JsonOptions`. The read route (`AuditArtifactsController.GetNavigationInventoryAsync`) deserializes stored arrays with exactly those options — **the producer reuses the read authority**, guaranteeing byte-identical camelCase shape (NetworkWaterfall precedent).
- `NavigationInventoryArtifactWriter.cs:36` — `Serialize(IReadOnlyList<NavigationInventoryRow>)` → UTF-8 camelCase JSON array.
- `NavigationInventoryArtifactWriter.cs:46` — `PersistAsync(store, auditId, urlId, rows)` → `ContentArtifactKind.NavigationInventory` (WP-11-A1 kind = 5), one artifact per URL.
- Tests: `NavigationInventoryArtifactWriterTests` (camelCase keys, round-trip through the real read-route deserializer, options identity, Persist kind + readable bytes, empty array). Support: `InMemoryContentStore`.

## Item 3 — bounded click-discovery engine

- `app/src/backend/CrawlForge.Crawler/Rendering/ClickDiscovery/IClickDiscoveryPage.cs` — minimal live-page abstraction (`EvaluateAsync`, `GetCurrentUrlAsync`, `EnableNonGetSafetyGateAsync`, `BlockedNonGetRequests`) implemented by `CdpPageSession`; a scripted double implements it for deterministic tests.
- `ClickDiscoveryEngine.cs:75` — `RunAsync`: enumerate click-only controls (no crawlable `<a href>`); **layer 1** never trigger destructive patterns or form-submission controls; dedup by DOM signature per audit; click within per-page budget + time budget; observe history/hash URL change → `ClickDiscoveredRoute` (`DiscoverySource.Click`); a state change without URL change → unaddressable-state inventory; every skipped/triggered control inventoried with a reason. Discovery OFF → the same controls reported as non-crawlable navigation (no clicks, no gate).
- `ClickDiscoveryDomScripts.cs` — enumeration (buttons, ARIA link/button/tab/menu roles, router-link data attributes, onclick, non-crawlable anchors; excludes form inputs + crawlable anchors), `element.click()` click script (same-document), URL/mutation state script. Marker comments let the test doubles dispatch.
- `ClickDiscoveryDedup.cs` — thread-safe per-audit signature set (repeated menus triggered once per audit).
- `ClickDiscoveryResult.cs` — `ClickDiscoveredRoute(Url, Control, Page)` with `Source => DiscoverySource.Click`; `ClickSafetyFacts`; inventory rows.
- `ClickDiscoveryScope.cs:97` — `ClickDiscoveryScope.Begin(invocation)` (AsyncLocal ambient) + `ClickDiscoveryInvocation` (settings, artifact context, per-audit dedup, result sink) + `ClickDiscoveryRunner.RunAsync` (`:124`, runs the engine, persists the inventory artifact, fills the sink).
- Tests: `ClickDiscoveryConformanceTests` (3 SPA routes discovered-by-click; OFF→inventory; budget; dedup; state-change; 8 destructive patterns never-clicked; form-submit never-clicked; safety facts; page url). Support: `ScriptedClickPage`.

## Item 4 — CDP safety gate + consent hook + lifecycle hook (CdpPageSession.cs)

- `CdpPageSession.cs:766` — **MANDATORY safety gate** in `HandleRequestPausedAsync`: when `_nonGetSafetyGate` is active and `request.method ∉ {GET, HEAD}` → `Fetch.failRequest(errorReason="BlockedByClient")`, increment `BlockedNonGetRequests`, return. The check is FIRST — it wins over resource-blocking and the credential-header split. A null/unknown method is treated as non-GET (blocked, safety-first).
- `CdpPageSession.cs:415` — `EnableNonGetSafetyGateAsync`: idempotent; sets the instance flag and sends `Fetch.enable` (`urlPattern:"*", requestStage:"Request"`) once (`_fetchEnabled` tracked; also set when InitializeAsync enables Fetch for credentials/resource-blocking). The flag is a per-session **instance** field (not AsyncLocal) so it is observed on the CDP receive loop.
- `CdpPageSession.cs:432` — `EvaluateAsync` (public `Runtime.evaluate`, returnByValue+awaitPromise, returns `result.value`); `GetCurrentUrlAsync` (`:448`). Thin additive wrappers — the general CDP execution hook WP-11-03 drives.
- `CdpPageSession.cs:465` — **consent-state hook** `ApplyConsentStateAsync(state, acceptSelector, rejectSelector)` (WP-11-03 hand-off): enables the gate (layer 2), refuses a target matching the built-in destructive list (layer 1), then clicks the selector as a same-document interaction; `none`/unknown/null-selector → no click. No new consent domain types (stays out of WP-11-03's `Consent/` folder). Per-state sampling dispatch is WP-11-05 (wave 11C) — not built here.
- `CdpPageSession.cs:389`–408 — **lifecycle hook** in `CaptureAsync`: the audit document (`finalUrl`, `html`, `screenshot`) is snapshotted FIRST; then, if `ClickDiscoveryScope.Current` is present, `ClickDiscoveryRunner.RunAsync` runs on the live session. **Snapshot-before-click preserves the captured render's integrity.** Isolated: a click-discovery fault (`CdpCommandException`/`OperationCanceledException`/`IOException`/`ObjectDisposedException`/`InvalidOperationException`) is logged and never breaks the render.
- Tests: `ClickSafetyConformanceTests` (REAL session: POST/PUT/DELETE/PATCH/OPTIONS blocked; GET/HEAD allowed; baseline opt-in; Fetch.enable idempotent; consent none/accepted/destructive-refusal/null-selector). `ClickDiscoveryLifecycleTests` (REAL frozen pool: ambient scope flows → 3 routes + inventory persisted + gate enabled + capture integrity; OFF→inventory/no gate; no-scope baseline untouched). Support: `ScriptedCdpServer` (configurable evaluate + event emission).

## Safety-gate design (how the crawl-safety assertion holds)

Two independent layers, both active for the WHOLE automated-interaction window (consent application AND click discovery):

1. **Layer 1 — destructive-never-click.** Controls whose text/label/attributes match the built-in (extendable) destructive list, and form-submission controls (`type=submit`/`image`), are never triggered; form inputs are never filled. They are inventoried with a reason. Proven by `ClickDiscoveryConformanceTests.DestructivePatterns_NeverTriggered` (Place bet / Deposit / Logout / Buy / Delete / Pay / Submit / Withdraw) and `ClickSafetyConformanceTests.ConsentAccepted_DestructiveTarget_NeverClicked`.
2. **Layer 2 — CDP non-GET/HEAD block.** While automated interaction runs, every non-GET/HEAD request is blocked at the rendering control layer (`Fetch.failRequest` `BlockedByClient`) — zero outbound. Even a safe-looking control that issues a POST is blocked. Proven at the CDP level by `ClickSafetyConformanceTests.GateActive_BlocksEveryNonGetHeadRequest`.

The gate is **opt-in**: baseline renders (no consent, no discovery) never enable `Fetch.enable`, so `DefaultProfile_BlocksNothing_NoFetchInterception` and the phase-10 CDP suite stay green (`ClickDiscoveryLifecycleTests.NoAmbientScope_BaselineRender_NoGate_NoInventory`). The spec scopes the block to "while click discovery runs"; the gate is enabled before any automated clicking and stays active for the session. The fixture's `nonGet == []` holds because (a) destructive controls are never clicked and (b) any non-GET a click issues is blocked before it reaches the server. The gate is proven by the lead's live fixture run at the phase gate (after WP-11-05 wires dispatch) plus these unit/conformance tests.

## Integration seam (D-028 R5/R6 reconciliation — lead-confirmed Tier-2)

`HeadlessRenderingPool.cs` is NOT in WP-11-02's owned_paths and WP-11-05 may never edit `Crawler/Rendering`. The pool creates+disposes `CdpPageSession` privately and returns only `RenderedPage`, so the engine call site has no live session post-hoc. Resolution (lead-approved): an **AsyncLocal ambient `ClickDiscoveryScope`**. WP-11-05 wraps the EXISTING `capture.CaptureAsync` call in `ClickDiscoveryScope.Begin(...)`; the invocation flows through the standard async/await chain into `CdpPageSession.CaptureAsync`, which runs the engine on the live session after snapshotting the document.

**Condition 1 (AsyncLocal flow) VERIFIED:** grep across `app/src/backend` for `SuppressFlow|ExecutionContext|TaskScheduler|UnsafeQueueUserWorkItem` → zero matches. The engine→coordinator→pool→session chain is plain async/await; the coordinator's `ConfigureAwait(false)` does NOT suppress ExecutionContext/AsyncLocal flow. Proven end-to-end by `ClickDiscoveryLifecycleTests.AmbientScope_FlowsThroughPool_DiscoversRoutes_PersistsInventory_EnablesGate` through the real frozen pool.

## Dispatch hand-off note for WP-11-05 (wave 11C, D-028 R6 — engine call site)

WP-11-05 owns `Host/Execution` + `Host/Composition`. **No `Crawler/Rendering` or `Crawler/Capture` edit is needed.** At the render loop (`AuditExecutionEngine.cs:1486`, the existing `capture.CaptureAsync` call):

1. **Parse config once per audit:** `var clickSettings = ClickDiscoverySettings.FromBehaviorDocument(behavior?["clickDiscovery"] as JsonObject);` (`behavior` is the parsed `scope_rules_json`, already available at `AuditExecutionEngine.cs:792`).
2. **Create ONE dedup per audit:** `var clickDedup = new ClickDiscoveryDedup();` (lives for the audit; repeated menus triggered once).
3. **Wrap the existing capture call** for rendered captures:
   ```csharp
   var invocation = new ClickDiscoveryInvocation(
       clickSettings, auditId, urlId, urlRecord.CanonicalUrl, _contentStore, clickDedup);
   RenderedCaptureOutcome captureOutcome;
   using (ClickDiscoveryScope.Begin(invocation))
   {
       captureOutcome = await capture.CaptureAsync(new RenderedCaptureRequest(...), ct);
   }
   ```
   The engine runs inside the render (after the document is snapshotted) and **persists the `NavigationInventory` artifact itself** — the read route `audits.getNavigationInventory` returns the rows with no further wiring.
4. **Dispatch discovered routes to the frontier** after capture:
   ```csharp
   if (invocation.Result is { } clickResult)
   {
       foreach (var route in clickResult.DiscoveredRoutes)
       {
           // Enqueue route.Url with DiscoverySource.Click (route.Source), subject to the
           // same scope/depth evaluation as DiscoverLinksAsync (AuditExecutionEngine.cs:2721).
           // The triggering element is route.Control; the page is route.Page.
       }
   }
   ```
   Use the existing scope evaluator + `frontier.EnqueueAsync(new FrontierEntry(canonical, host, depth+1, priority, DiscoverySource.Click))` pattern. Respect `maxDepth` and the configured scope exactly as link discovery does.
5. **Safety facts** (optional observability): `invocation.BlockedNonGetRequests` and `invocation.Result.ToSafetyFacts(...)` expose the never-triggered destructive controls and the blocked non-GET count.
6. **Consent-state sampling** (WP-11-03 hand-off): the CDP execution hook is `CdpPageSession.ApplyConsentStateAsync(state, acceptSelector, rejectSelector)` (or drive `EvaluateAsync` with WP-11-03's selector script after calling `EnableNonGetSafetyGateAsync`). Per-state sampling/dispatch is WP-11-05's; the hook is safety-compatible (gate + destructive refusal). Coordinate the consent invocation shape with WP-11-03 via the lead.

**Defaults:** discovery OFF unless `clickDiscovery.enabled=true`. With discovery OFF the engine still produces the non-crawlable navigation inventory (the `click-only-navigation` trap's "without it" branch). The fixture's three routes (`/spa/markets`, `/spa/promotions`, `/spa/results`) are discovered by click when ON.

## Full new test inventory (tests/CrawlForge.Crawler.Tests/ClickDiscovery/)

- `ClickDiscoverySettingsTests.cs` — 10 facts/theories (defaults, parser, destructive matching, extend-never-remove).
- `NavigationInventoryArtifactWriterTests.cs` — 5 (camelCase shape, read-route round-trip, options identity, Persist kind, empty array).
- `ClickDiscoveryConformanceTests.cs` — 10 facts + 8 theory cases (discovery, OFF inventory, budget, dedup, state-change, destructive never-clicked, form-submit, safety facts, page url).
- `ClickSafetyConformanceTests.cs` — 5 + 2 theory cases (non-GET block, GET/HEAD allow) + 6 facts (baseline opt-in, idempotent enable, consent none/accepted/destructive/null).
- `ClickDiscoveryLifecycleTests.cs` — 3 (ambient flow through real pool, OFF, no-scope baseline).
- `DomStreamingSettleExemptionTests.cs` — 4 (D-030: streaming-only settles without cap; non-streaming-in-flight waits; baseline no-streaming unaffected; pure-DOM-churn-no-streaming goes to cap).
- Support: `Support/InMemoryContentStore.cs`, `Support/ScriptedClickPage.cs`, `Support/ScriptedCdpServer.cs`.

## Item 6 — DOM-streaming settle exemption (D-030 option a; grant D-032)

The `/live/odds.html` websocket feed mutates the DOM every 300 ms (< the 500 ms quiet window), so the pure wait rule never sees DOM quiescence and the render runs to the 20 s hard cap (criterion #54). Owner-approved exemption (D-030 option a): when streaming is the SOLE ongoing activity, treat the page as settled without the cap.

- `app/src/backend/CrawlForge.Crawler/Rendering/NetworkWaterfallRecorder.cs` — ONE additive public read-only property `InFlightStreamingCount`, mirroring `InFlightNonStreamingCount` but counting `IsStreaming` entries (the recorder's existing websocket/SSE/chunked/long-poll authority). Zero change to `IsStreaming` or any existing member (lead grant D-032).
- `app/src/backend/CrawlForge.Crawler/Rendering/CdpPageSession.cs` (`WaitForSettleAsync`) — snapshots `InFlightNonStreamingCount` + `LastActivityAgeMs` once per poll; computes `effectiveDomQuietMs = QuietMs` when `domReady && mutations >= 0 && domQuietMs < QuietMs && inFlightNonStreaming == 0 && networkQuietAgeMs >= QuietMs && InFlightStreamingCount > 0`; passes that to the UNCHANGED `_waitRule.Evaluate` → `Settled`. The observer-absent / navigation-activity / scroll-baseline gates still apply afterward.
- `RenderWaitRule.cs` UNCHANGED (not owned; the pure rule is intact).
- Safety: fires ONLY when streaming is the sole ongoing activity (non-streaming network quiet first). A genuinely-loading page (non-streaming in flight) still waits; pure client-side DOM churn with NO streaming still goes to the cap (`InFlightStreamingCount == 0`); baseline no-streaming pages are unaffected.
- Tests: `ClickDiscovery/DomStreamingSettleExemptionTests.cs` (real session + scripted CDP): streaming-only settles without cap; non-streaming-in-flight still waits to cap; baseline no-streaming quiet DOM settles normally; pure-DOM-churn-no-streaming still goes to cap.
- Regression check: the existing `WaitRules/LiveWebsocketWaitRuleReVerificationTests` drive the PURE rule directly (unchanged) and `CaptureModes/RenderBudgetHeadroomTests` use a fake pool (not the real session) — both unaffected. WP-11-03 adds the settled-without-cap re-verification assertion in its own `WaitRules/` path after this commit (coordinated via lead).

## Deferrals / discoveries

1. **Wait-rule DOM-streaming exemption — IMPLEMENTED** (item 6, D-030 option a / grant D-032). Was on HOLD pending the owner ruling; the lead relayed approval and it is now committed (`566b029`). `RenderWaitRule.cs` untouched; WP-11-03 adds the session-level re-verify assertion in its path.
2. **MaxClickDepth is single-pass (depth 1).** The engine enumerates candidates once from the crawled page and clicks them (all depth 1), which discovers the fixture's three routes and is conservatively bounded. `MaxClickDepth` is carried in settings; multi-depth re-enumeration is a future extension (not required by §5.6.4's fixture proof). Flagged for lead awareness — not a blocker.
3. **Hash-route anchors excluded from click discovery.** Anchors with a hash href (`#/products`) are left to WP-11-01's hash-route capture (no double-discovery / no peer-path overlap). Click discovery targets buttons / ARIA roles / router-link data attributes / non-crawlable anchors — the `click-only-navigation` trap's controls.
4. **Fixture gate is downstream of WP-11-05.** The `click-only-navigation` / `never-place-bet` traps pass end-to-end only after WP-11-05 wires the engine call site (D-028 R6). This workpiece proves the component via unit/conformance tests; the lead's live fixture run at the phase gate is the acceptance proof.

## Tree hygiene

- Staged explicit paths only; one commit per item; no push/force/reset/rebase/amend.
- Untracked fixture-acceptance results (`20261127T*`) and phase-10/11 logs in the tree are NOT this workpiece's — left untouched.
- No `captured/*.json` committed; no contract/spec/register/buildplan/decisions-log/expected-results edits.

## Proof commands for the lead

- `dotnet build E:\Crawlforge\app\CrawlForge.sln -p:WarningLevel=0`
- `dotnet test E:\Crawlforge\app\tests\CrawlForge.Crawler.Tests --filter "FullyQualifiedName~ClickDiscovery"` (CF_AGENT_ID=cf-wp-11-02)
- Regression: `dotnet test E:\Crawlforge\app\tests\CrawlForge.Crawler.Tests --filter "FullyQualifiedName~Rendering"` (gate is opt-in; phase-10 CDP/pool suite stays green).
- Phase gate (after WP-11-05 dispatch): `python app/tests/fixture-acceptance/run_fixture_acceptance.py --mode js --traps click-only-navigation,never-place-bet` + the global `nonGet == []` assertion.

**Status:** items 1–6 code-complete and committed (incl. the 4 proof-failure fixes and the D-030 DOM-streaming exemption). Lead to run all proofs and return compiler/test errors verbatim for fast fixes. Consent hook ready for WP-11-03; dispatch contract ready for WP-11-05; D-030 session exemption ready for WP-11-03's settled-without-cap re-verify.