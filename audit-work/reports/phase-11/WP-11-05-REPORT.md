# WP-11-05 — Phase-11 Serial Wiring & Flow-3 Gate (wave 11C)

Builder: `cf-wp-11-a1`. Integration workpiece: WIRE the proven wave-11A/11B producers
end-to-end (registration → dispatch → capture → persistence → REST → UI). Runs alone;
final phase-11 workpiece. Brief: `audit-work/coordination/prompt-10-wp-11-05.md`;
YAML `buildplan/phases/phase-11-flow-3-site-types-spa-and-safety.yaml:400-450`.

**Division of labour (lead ruling):** builder codes + commits per item; **lead runs every
build / test / typecheck and the phase-gate UI-started js fixture audit** (authoritative
11-trap list per D-028 R12). No audits, fixture launches, or app builds were started here.

## Commit inventory (prefix `WP-11-05:`)

| Item | Hash | Scope |
|---|---|---|
| A — site-type analyzer registration + rule seeds | `dd9408e` | Host/Composition, Audit/Pipeline |
| B — click-discovery dispatch + navigation-inventory merge | `baabb15` | Host/Execution |
| D — hash-route canonicalization (D-031 D1) | `9824076` | Crawler/Canonicalization, Host/Execution |
| E — client-redirect target row + chain hop (D-031 D2) | `27a77c5` | Host/Execution |
| C1 — D-034 ambient pre-capture consent hook | `292e679` | Crawler/Rendering (grant) |
| C1 follow-up — hook selector-pair list (custom + built-in) | `6530f9b` | Crawler/Rendering (grant) |
| C2 — consent multi-state comparison dispatch | `9aca36f` | Host/Execution |
| F — real-REST site-type / hash-route conformance | `5cd4b37` | tests/ContractConformance.Tests |
| G — UI-12 / UI-16 standalone mount | `184dd4a` | frontend shell/AuditViews.tsx |
| Task 3 — real CDP WebSocket event family in the recorder + real-wire test fidelity (D-038) | `587962a` | Crawler/Rendering (grant), Crawler.Tests |
| Task 4 — t_live_websocket realigned to real stored evidence (D-038) | `d045aef` | harness/verdicts.py + verdict tests |

Lead rulings applied: **D-034** (option 1, narrow additive pre-capture consent hook;
`CdpPageSession.cs` + new `ConsentStateScope.cs` owned for this hook only; pool /
`CdpConnection.cs` / `RenderWaitRule.cs` frozen) and **D-035** (both C design notes confirmed:
selector-pair list; transient per-state waterfalls + NONE snapshot/restore + comparison rows
as DATA under the existing locked `MetricKeys.ConsentCompliance`; no contract change).

## A — registration + rule seeds (`dd9408e`)

- `Host/Composition/EngineServicesModule.cs`: `using CrawlForge.Audit.Indexability.SiteTypes;`
  added; `services.AddSingleton(p => new SiteTypeRuleAnalyzer());` (after UrlStructureAnalyzer);
  resolved `var siteTypes = p.GetRequiredService<SiteTypeRuleAnalyzer>();` and added `siteTypes,`
  to the `AuditRuleHost` analyzer array (it IS an `IAuditRuleAnalyzer`, so the always-on read-only
  §7.19 detections dispatch through the real pipeline — D-033).
- `Audit/Pipeline/RuleDefinition.cs`: four `Seed` lines after HreflangValid —
  `SpaHashRoute` (Indexability/Warning/60/medium), `RedirectClientSide` (Indexability/Warning/65/medium),
  `NavigationPostback` (Linking/Warning/55/low), `PerformanceViewstateWeight` (Performance/Warning/45/low).
  `RecommendationKeys.ForRule(k) => "rec." + k`.

## B — click-discovery dispatch + inventory merge (`baabb15`)

`Host/Execution/AuditExecutionEngine.cs`:
- Behavior boundary: `ClickDiscoverySettings.FromBehaviorDocument(behavior?["clickDiscovery"] as JsonObject)`
  + per-audit `ClickDiscoveryDedup`.
- Capture call wrapped in the ambient scope: `using (ClickDiscoveryScope.Begin(clickInvocation))`
  (`AuditExecutionEngine.cs:1516`). The invocation flows via AsyncLocal into the frozen pool's
  `CdpPageSession.CaptureAsync`, which runs the click engine AFTER the document snapshot and
  persists the click inventory rows (WP-11-02 producer, unchanged).
- Click-discovered routes enqueued with `DiscoverySource.Click` via
  `EnqueueDiscoveredRoutesAsync` (`AuditExecutionEngine.cs:3198`) — mirrors the DiscoverLinksAsync
  enqueue (CanonicalizeDetailed / Scope.Evaluate / seen.Add / Admission.Admit / frontier.EnqueueAsync;
  row created on dequeue).
- `MergeNavigationInventoryAsync` (`AuditExecutionEngine.cs:2713`), failure-isolated at the end of
  AnalyzeOnePageAsync: reads the stored click NavigationInventory artifact, unions the
  `PostbackNavigationDetector.DetectPostbacks(context).InventoryRows` (dedup by Control/Reason/Page),
  re-persists ONE artifact per URL — lose neither producer (lead A ruling).

## D — hash-route canonicalization (`9824076`, D-031 D1/D3)

- `Crawler/Canonicalization/CanonicalizationOptions.cs`: additive `public bool PreserveHashRouteFragments { get; init; }` (default off).
- `Crawler/Canonicalization/UrlCanonicalizer.cs`: where fragments were discarded, now
  `if (_options.PreserveHashRouteFragments && IsHashRouteFragment(uri.Fragment)) builder.Append(uri.Fragment);`
  with `IsHashRouteFragment` = starts `#/` or `#!` (ordinal).
- `AuditExecutionEngine.cs:814`: `var hashRouteMode = SiteTypeConfigReader.IsHashRouteModeEnabled(configuration);`
  → `new UrlCanonicalizer(scopeConfig.Canonicalization with { PreserveHashRouteFragments = hashRouteMode })`
  feeds `CrawlRunContext`, so discovery + click routes preserve fragments. `hashRouteMode` is the only
  wire toggle (D-033); absent/null/malformed → false. No frontier/fetcher edit beyond canonicalization
  was needed (no Tier-2 escalation).

## E — client-redirect target row + chain hop (`27a77c5`, D-031 D2)

`AuditExecutionEngine.cs:1543`: when `captureOutcome.RenderedPage.FinalUrl` navigates to a DIFFERENT
document (compare `GetLeftPart(UriPartial.Query)`; fragment-only hash-route changes excluded), create the
post-render target URL row (`GetOrCreateUrlRowAsync`, `DiscoverySource.Render`) and append a client-side
`RedirectHop(chain.Count, entry.Url, finalUrl, 200)` via `SaveChainOutcomeAsync`.
**Constraint:** the locked `RedirectChainHopPayload` has no mechanism/timing/type field; that evidence
rides the WP-11-01 `redirect.client-side` finding. Adding a hop-type field would be a locked-contract
change (not made).

## C — consent multi-state (D-034 / D-035)

### C1 hook (`292e679`)
- New `Crawler/Rendering/ConsentStateScope.cs`: `ConsentSelectorPair(AcceptSelector, RejectSelector)`,
  `ConsentStateInvocation(state, selectors)` (+`Applied`), `ConsentStateScope` AsyncLocal mirroring
  `ClickDiscoveryScope`. Part of the D-034 grant (lead added to owned_paths).
- `Crawler/Rendering/CdpPageSession.cs` `CaptureAsync` PRE-snapshot hook: reads `ConsentStateScope.Current`,
  tries each selector pair via the EXISTING safety-gated `ApplyConsentStateAsync` until one applies
  (non-GET gate active, destructive refused, `none` no-op), then `WaitForSettleAsync` so post-consent tag
  fires record before the snapshot. Additive only — snapshot logic, click-discovery post-snapshot hook,
  safety gate and `HeadlessRenderingPool` unchanged; `CdpConnection`/`RenderWaitRule` untouched; isolated failure.
  The selector-pair list (custom + all built-in platforms) dismisses the fixture's custom
  `data-agency-consent` banner, which is not a MarTechCatalogue vendor.

### C2 dispatch (`9aca36f`)
`AuditExecutionEngine.cs`:
- `RunConsentStateComparisonPassAsync` (`:1693`), called failure-isolated at crawl end:
  `ConsentStateDefinitions.Parse(configuration.ConsentStatesJson)` → enumerate success URL rows →
  `ConsentStatePlanner.BuildPlan` → for each sampled multi-state assignment call `CaptureConsentStatesAsync`.
- `CaptureConsentStatesAsync` (`:1786`): snapshots the NONE-state RenderedDom/Waterfall/Screenshot
  (`ReadArtifactBytesAsync`), renders each non-none state through `ConsentStateScope.Begin` +
  `capture.CaptureAsync`, persists the per-state waterfall, feeds the SINGLE `ConsentModeAnalyzer` via
  `ConsentStateProvenanceReader.ToCapturedRequests` (per-state findings NOT re-emitted — the none-state
  finding stays the sole producer output, D-028 R8), builds `ConsentStateComparison` rows, persists them as
  DATA under the locked `MetricKeys.ConsentCompliance` (kind="state-comparison", summaries in DimensionsJson,
  Value=states-with-hits count), then RESTORES the NONE-state artifacts so content analysis keeps the baseline.
- Selector pairs = `BuildConsentSelectorPairs` (custom first, then `ConsentPlatformSelectors.BuiltIn`).
- Storage rationale (D-035): `IContentStore` keys by (auditId,urlId,kind); kinds + metric keys locked, so
  per-state waterfalls are transient and the durable comparison summaries satisfy §14.2.1 "stored and
  compared". Durable per-state network evidence inspectable in the UI is a phase-12 additive enhancement,
  not phase-11 scope.

## F — real-REST conformance (`5cd4b37`, no mocks)

- `tests/CrawlForge.ContractConformance.Tests/SiteTypeFindingConformanceTests.cs`: a real js-mode fixture
  audit (js-redirect / postback / viewstate-large / hash-app) runs the always-on SiteTypeRuleAnalyzer through
  the real pipeline; `GET /api/audits/{id}/findings` asserts `redirect.client-side`, `navigation.postback`,
  `performance.viewstate-weight`, `spa.hash-route` present + FindingWire shape; `GET .../urls` asserts the
  WP-11-05 E client-redirect target row (`/pages/js-redirect-target.html`); fixture recorder `nonGet == []`.
- `tests/CrawlForge.ContractConformance.Tests/HashRouteCaptureConformanceTests.cs`: `hashRouteMode` on →
  fragment-bearing URL rows (`#/products`) + `spa.hash-route` through real REST; carrier absent (default off)
  → no `#` rows. Shared `LiveBackendFixture` (live producer → live consumer).

## G — UI mount (`184dd4a`, D-028 R11 standalone)

`frontend/src/shell/AuditViews.tsx` `ReportView`: two new standalone specialist panes in the LOCAL
`ReportPane` union (NO `ExplorerId` change, no `explorers/index.ts` edit; imported from the
`surfaces/sitetypes` barrel):
- `navigation` (UI-12, CAP-A-X17): `NavigationInventoryPane` loads `loadNavigationInventory(services.api, auditId)`
  and renders `NavigationInventoryPanel rows={rows ?? []} showPage title="Non-crawlable navigation"` with honest
  loading/error/empty states. Nav testid `report-nav-navigation`; panel testid `navigation-inventory`.
- `analytics` (UI-16, CAP-H-X06/CAP-A-X19): `SiteTypeAnalyticsPane` fetches the real `audits.listFindings` route
  and renders `SiteTypeFindingsPanel findings={findings} onOpenUrl={openUrl} title="Consent & tagging"` (default
  site-type filter keeps `analytics.consent-mode-missing`); drill-down hands the URL to the urls pane via the
  shared `openUrl`. Nav testid `report-nav-analytics`; panel testid `site-type-findings`.
- Carrier semantics preserved (hashRouteMode null=off; clickDiscovery default-group→null PRESERVES;
  consentStates absent/null PRESERVES) — no editor/store carrier change was needed (WP-11-04 already live).

## Proof handoff (lead runs at code-complete)

All nine commits above are code-complete (the C1 hook lands as `292e679` + selector-pair refinement
`6530f9b`; C2 `9aca36f` depends on the refined `ConsentSelectorPair` form). Lead to run: full backend build + Crawler/Consent suites +
frontend typecheck + the ContractConformance suites (F) + the phase-11 UI-started js fixture gate
(authoritative 11 traps: soft-404-client-route, hash-route, client-side-redirect, postback-links,
cookieless-session, large-viewstate, live-websocket, click-only-navigation, never-place-bet,
consent-banner, service-worker). done_when criteria #53/#54 via the UI-started js audit; global
`GET /__fixture/requests` `nonGet == []`; no destructive control triggered; `t_hash_route` requires URL
rows with `#` in canonicalUrl + the hash finding; `t_client_side_redirect` requires the
`/pages/js-redirect-target.html` row.

### Known constraints / notes for the lead
- E: locked hop payload carries no client-side type/timing field (evidence rides the WP-11-01 finding).
- C2: comparison data under the existing `consent-compliance` metric key (D-035); no new key/kind/contract.
- F tests start real bounded js audits on the shared live backend; they assert producer→consumer wire
  presence + shape, and clean up their scratch project/configuration/audit.
- If any compiler error is unresolvable within owned_paths, ping lead for a targeted build verbatim.

## Task 3/4 — D-038 WebSocket wire-family fix + verdict realignment (2026-12-02)

Builder `cf-wp-11-05-t34`. Authority: **D-038** (owner option A, `audit-work/decisions-log.md:57`,
logged in `77d7f2e`) — `js:live-websocket` is a PRODUCT defect: the recorder never consumed the
real CDP WebSocket event family, so `InFlightStreamingCount` stayed 0 on a real feed, the
**unchanged** D-030 exemption (`CdpPageSession.cs:295-303`) never fired, and `/live/odds.html` ran
to the 20 s cap (audit 53 stored waterfall: exactly 1 entry, the document). Scope here = task3
(product + real-wire test fidelity) + task4 (verdict realignment). Gate re-run 3 stays with the
lead; no app build, fixture launch or acceptance run was started here.

| Item | Hash | Scope |
|---|---|---|
| Task 3 — real `Network.webSocket*` family in `NetworkWaterfallRecorder` + real-wire tests | `587962a` | Crawler/Rendering (grant) + Crawler.Tests |
| Task 4 — `t_live_websocket` realigned to real stored evidence, wallTime window dropped | the commit carrying this section (subject `WP-11-05: task4 - realign t_live_websocket …`) | harness/verdicts.py + tests |

### Task 3 — what changed per file

- **`app/src/backend/CrawlForge.Crawler/Rendering/NetworkWaterfallRecorder.cs`** (the ONLY product
  file touched; +169 lines): five new cases in the `OnEvent` switch (`OnEvent` already holds
  `lock (_gate)`, so the new private handlers never re-lock) —
  `webSocketCreated` → `AdmitWebSocketEntry` opens `{Url, Method="GET", ResourceType="websocket",
  StartedMs}` under the SAME `_maxEntries` soft bound as `OnRequestWillBeSent` (at the bound new
  ids are dropped, known ids keep updating) and `TouchActivity` (streaming ⇒ deliberately does NOT
  reset `_lastActivityMs`); `webSocketWillSendHandshakeRequest` → defensive admit from
  `request.url`/`request.method` when `webSocketCreated` was missed, fills an empty `Url`
  otherwise; `webSocketHandshakeResponseReceived` → the EXISTING `ApplyResponse` (the 101 response
  is shape-compatible: status/headers/headersText/timing/encodedDataLength — no duplicated logic);
  `webSocketClosed` / `webSocketFrameError` → `Completed` (+`Failed`) then `TouchActivity`;
  `webSocketFrameSent` / `webSocketFrameReceived` → **no cases at all** (per-frame traffic must not
  touch entries or the quiet clock); unknown requestIds return silently. Class doc comment now
  documents the family and cites D-038. `IsStreaming`, `MapResourceType`, `TouchActivity`,
  `GetEntries`, both in-flight counts, the `RenderedNetworkEntry` shape, `RenderWaitRule.cs`,
  `CdpPageSession.cs`, `Contracts/` and all TypeScript are UNCHANGED.
- **`tests/CrawlForge.Crawler.Tests/ClickDiscovery/DomStreamingSettleExemptionTests.cs`**: the
  synthetic `WebSocketRequest` helper (`requestWillBeSent` + `type:"websocket"` — a wire shape real
  Chrome never emits) is replaced by `EmitOpenWebSocketAsync` (`Network.webSocketCreated`
  `{requestId,url:"ws://127.0.0.1:9/odds-feed"}`) + `EmitWebSocketHandshakeAsync`
  (`webSocketHandshakeResponseReceived` `{requestId,timestamp,response:{status:101,statusText,
  headers:{Upgrade,Connection},headersText}}`) in both positive tests; `NonStreamingInFlight_StillWaitsToCap`
  additionally asserts `InFlightStreamingCount > 0` so it proves the exemption is blocked by the xhr,
  not by a missing ws. Intent of the negative proofs preserved (pure DOM churn / baseline still assert
  `InFlightStreamingCount == 0` and still go to the cap).
- **`tests/CrawlForge.Crawler.Tests/WaitRules/LiveWebsocketWaitRuleReVerificationTests.cs`**:
  `OddsWebSocketRequest` → `OddsWebSocketCreated` (`ws://127.0.0.1:9/ws/odds`) +
  `EmitOddsHandshakeAsync`; `LiveOdds_StreamingOnlyActivity_SettlesWithoutCap` keeps its assertions
  (`InFlightNonStreamingCount == 0`, `InFlightStreamingCount > 0`, settled, elapsed < 20 000). Older
  pure-rule / recorder facts untouched — the one remaining synthetic `requestWillBeSent
  type:"WebSocket"` emission is now explicitly commented as a `MapResourceType` regression fact, never
  as real-Chrome evidence. Class doc records the D-038 defect + the fidelity rule.
- **`tests/CrawlForge.Crawler.Tests/Rendering/Cdp/NetworkWaterfallRecorderTests.cs`**: +12 tests for
  the real family (created→streaming entry, status 0, not completed, `InFlightStreamingCount == 1`,
  `InFlightNonStreamingCount == 0`, quiet clock NOT reset; handshake→101 + `TimingJson` carried +
  `MimeType` null-safe; handshake without timing→`TimingJson` null; frame sent/received→entry record
  equality + no activity reset; closed→both in-flight counts 0, entry retained; frameError→terminal;
  handshake-request-without-created admits from `request.url`; created-without-url filled from the
  handshake; unknown requestIds ignored; `_maxEntries` soft bound; the full `/live/odds.html` wire
  sequence leaves streaming active while `GetDocumentResponse` still returns the 200 document; SSE by
  type and by mime + the legacy synthetic websocket shape still classify streaming).
- **`tests/CrawlForge.Crawler.Tests/ClickDiscovery/Support/ScriptedCdpServer.cs`**: inspected only —
  `FakeConn.EmitAsync(method, params, sessionId)` serializes an arbitrary method/params pair, so the
  new event names pass through untouched. **No change was needed** (nothing in it blocks the family).

Frontend safety confirmed READ-ONLY (nothing edited): `resourceType` is a free-form string in the TS
mirror (`app/src/frontend/src/contracts/api/tools.ts:104` `readonly resourceType: string;`) and the
viewer renders it raw (`app/src/frontend/src/surfaces/explorers/rendered/NetworkWaterfallViewer.tsx:84`
`{entry.resourceType || '—'}`; note the brief's `src/components/…` path is stale). Status 101 falls
through `statusColor`, no exhaustive switch anywhere.

### Task 4 — what changed per file

- **`harness/verdicts.py`**: `_waterfall_window_ms` DELETED (it parsed `timingJson.wallTime`;
  Chrome's `response.timing` ResourceTiming never contains `wallTime` — that lives on the CDP event
  envelope — so the leg was unfalsifiable and could never pass). Added `import re` + module-level
  `LIVE_ODDS_RE = Home\s+\d+(?:\.\d+)?\s*-\s*\d+(?:\.\d+)?\s+Away` (tolerant of spacing) with the
  fixture provenance cited. `t_live_websocket(ev, ctx)` rewritten, all legs required for pass,
  in order: (1) row present else `_absent`; (2) RENDERED — `row.captureSource ∈ {rendered, both}` or
  `artifacts.renderedDom` or `artifacts.renderBrowser`, else fail naming the captureSource;
  (3) STREAMING OBSERVED — ≥1 stored `networkWaterfall` entry with lowercased `resourceType ∈
  {websocket, eventsource}` or url containing `/ws/odds`, else fail
  "feed never established in stored render evidence (N waterfall entries)"; (4) FEED DROVE THE DOM —
  primary `artifacts.renderedDom`, fallback the `render.text-delta` finding's
  `evidence.details.renderedValue` via `ev.url_findings(...)` (the style other verdicts use, cf.
  `t_late_meta_change`), asserting "Connecting..." absent AND the odds pattern matched, and saying
  which side failed. PASS evidence states the streaming entry count + statuses, the matched odds text,
  the DOM source, and cites `LiveOdds_StreamingOnlyActivity_SettlesWithoutCap` (real-wire session test,
  D-038) for the settles-without-cap leg. Tuple contract kept; pass/fail only (the old `partial`
  unmeasurable-window branch is gone with the leg). `harness/audits.py` UNCHANGED —
  `pull_audit_data` already stores `artifacts` per trap URL and `Eval.artifacts(path)` exists.
- **`tests/synthetic.py`**: `build_data(..., artifacts={path: payload})` scripts the per-URL stored
  render artifacts (None where nothing was captured, like a non-rendered URL); docstring updated.
  No existing shape changed.
- **`tests/test_verdict_logic.py`**: new `LiveWebsocketVerdictTests` (10 cases) built on REAL wire
  shapes — pass on renderedDom + a 101 websocket entry; fail when not rendered; fail on the exact
  audit-53 reality (1 document-only waterfall entry); fail while "Connecting..." remains; fail with no
  odds value; pass via the render.text-delta fallback with no renderedDom artifact; fail with no DOM
  evidence at all; eventsource counts; `/ws/odds` url match counts; and the js-inert / http gates still
  `not_testable` (no false pass). Probe-2 counts (`PROBE2_COUNTS`) unchanged.

### Verification against the real gate-run-2 evidence (read-only)

Running the NEW verdict over `app/tests/fixture-acceptance/results/20261201T073855Z/audit-53-data.json`
(lead-owned file, not staged) reproduces D-038 exactly:
`fail — /live/odds.html feed never established in stored render evidence (1 waterfall entries, none
websocket/eventsource and none on /ws/odds)`. That same payload already carries
`renderedDom = <div id="odds">Home 1.69 - 1.67 Away</div>` (placeholder replaced) and
`captureSource = rendered`, i.e. legs 1, 2 and 4 hold today and only leg 3 needed the product fix —
so gate run 3 should pass once the backend is rebuilt. The fixture's own script source
(`'Home ' + e.data + ' Away'`) does NOT satisfy `LIVE_ODDS_RE`, so leg 4 is only satisfiable by
real pushed feed data.

### Test runs (SDK `dotnet --version` = 10.0.404, pinned by `app/global.json`; no SDK switch, no `-p:StaticWebAssetsEnabled=false` needed)

| Run | Command / scope | Result |
|---|---|---|
| C# filtered | `dotnet test tests/CrawlForge.Crawler.Tests/…csproj --filter "FullyQualifiedName~DomStreamingSettleExemption\|FullyQualifiedName~LiveWebsocketWaitRule\|FullyQualifiedName~NetworkWaterfallRecorder" -v minimal` | **Passed! Failed: 0, Passed: 38, Skipped: 0, Total: 38** (26 before this task + 12 new recorder tests) |
| C# full project | same csproj, no filter | **Passed! Failed: 0, Passed: 1188, Skipped: 0, Total: 1188**, Duration 46 s |
| Harness verdict self-tests | `python -m unittest tests.test_verdict_logic tests.test_verdict_shape -v` (task2's "18 synthetic verdict tests" convention: 13 + 5) | **Ran 28 … OK** (18 before + 10 new live-websocket cases) |
| Harness full discover | `python -m unittest discover -s tests -v` | **Ran 50 … OK** (was 40) |

Falsifiability of the new tests: `git show HEAD:…NetworkWaterfallRecorder.cs` contains ZERO
case-sensitive `webSocket` event references, so every new recorder/session test observes no streaming
entry against the pre-fix product — the pre-D-038 synthetic `requestWillBeSent type="websocket"`
shape was precisely what hid the defect.

### D-037 §10.5 — builder model

This builder ran on **`alibaba / qwen3.8-flash`** (the D-037 roster overflow/standard tier), not the
assigned complex tier: the complex-tier routes (`tencent / hy4`, `minimax-m3`, `qwen3.7-plus`,
`deepseek-v4-pro`) were **unavailable in this session**, so the standard tier was used with
orchestrator review plus an independent second review, as directed. Deviation recorded here per §10.5.

### Deviations from the brief

1. The 12 new recorder tests went into the EXISTING
   `tests/CrawlForge.Crawler.Tests/Rendering/Cdp/NetworkWaterfallRecorderTests.cs` instead of creating
   `Rendering/NetworkWaterfallRecorderWebSocketTests.cs` — the brief's fallback path applied only "if
   none exists". Same filter namespace, single recorder test authority.
2. `LiveWebsocketWaitRuleReVerificationTests.LiveOdds_OpenWebsocket_…` still emits the legacy synthetic
   shape (kept per "keep the older pure-rule facts untouched"), but is now commented as a
   `MapResourceType` regression fact only.
3. `tests/synthetic.py` was edited (additive `artifacts=` parameter). It is verdict-test support under
   the granted verdict-tests scope; without it no stored render artifact could be scripted.
   `harness/audits.py` untouched, as instructed.
4. The task-4 commit hash cannot appear inside its own commit message/report; the precedent for a
   follow-up hash line is `fb0eb5d` ("report - record … hash in inventory"). The hash is delivered in
   the builder's final message to the lead.

### Notes / worries for the lead (reported, not fixed)

- A websocket whose handshake is rejected (e.g. 403) still classifies as streaming — `IsStreaming` keys
  on `resourceType == "websocket"` before any response facts — so such a page is eligible for the
  D-030 exemption. Pre-existing D-030 semantics, unchanged here; the stored entry's non-101
  `statusCode` is the discriminator if a future workpiece wants one.
- `EntryState.Failed` is still invisible in the locked `RenderedNetworkEntry` (exactly as for
  `loadingFailed`), so a frameError and a plain close are only distinguishable by status 0 vs 101 in
  stored evidence. No contract change was made.
- `webSocketCreated` never sets `_sawNavigationActivity` in `CdpPageSession.OnEvent` (only
  `requestWillBeSent` / `Page.frameNavigated` / `Page.loadEventFired` do) — correct, and worth keeping:
  a websocket alone must never satisfy the navigation-activity gate.
- Leg 4's fallback depends on `render.text-delta` existing, which the dual comparer emits only when
  BOTH raw and rendered documents exist; the primary `renderedDom` artifact covers js mode (audit 53
  had it), so the fallback is defence-in-depth, not the main path.
- Gate re-run 3 needs the backend REBUILT (the fix is in `CrawlForge.Crawler.dll`); a run against a
  stale binary will reproduce audit 53's single-entry waterfall and fail leg 3.

## Lead review record — task3/4 (D-037 §10.5)

- **Orchestrator review (lead): APPROVE**, round 1, no change requests. Product diff verified
  line-by-line (169 insertions / 0 deletions on the recorder only; lock discipline, `_maxEntries`
  soft-bound parity with `OnRequestWillBeSent`, `TouchActivity`/`IsStreaming` quiet-clock semantics,
  `ApplyResponse` reuse); test rewiring checked against the real CDP family; verdict legs 1-4 checked
  including the `Connecting...` / odds-regex discrimination on the REAL audit-53 `renderedDom`.
- **Independent second review: APPROVE-WITH-NITS**, round 1. Reviewer: `subagent` on
  `alibaba / glm-5.3` — substitute reviewer because `tencent / hy4` is unavailable in this session
  (deviation recorded in D-038). The reviewer validated the wire shapes against Chromium's
  authoritative `Network.pdl`, reproduced the filtered C# suite **38/38**, adversarially verified the
  verdict regex against `pages.mjs`/`server.mjs` and the stored audit-53 payload, and confirmed
  end-to-end event reachability (`CdpConnection.cs:265` → `CdpPageSession.OnEvent:593-600` →
  `Recorder.OnEvent`, `Network.enable` in `InitializeAsync:174`) — the new cases are not dead code.
- **Builder:** `subagent` `cf-wp-11-05-t34` on `alibaba / qwen3.8-flash` (standard tier — the D-037
  complex-tier routes were unavailable in this session; deviation pre-recorded in D-038).
  Review rounds: 1. Finished tier: standard.
- **Lead independent re-verification:** filtered C# 38/38; harness `unittest tests.test_verdict_logic
  tests.test_verdict_shape` = 28 OK; full discover = 50 OK; light-gate battery green (Host build 0/0
  on pinned SDK 10.0.404, frontend build, electron tsc, `check_traceability.py` PASS,
  `check_buildplan.py` PASS). Backend rebuilt by the lead's Host build before gate run 3 (the
  builder's rebuild note is satisfied).
- **Non-blocking follow-ups (second-review nits, deferred to the phase-gate record):**
  1. `NetworkWaterfallRecorder.cs` doc comment for `webSocketWillSendHandshakeRequest` and three
     test emissions present `request:{url,method}` as real; the real `WebSocketRequest` carries only
     `headers`. The defensive url-fill path therefore cannot fire on real Chrome — keep the
     tolerance, correct the labels so it is not presented as wire fidelity.
  2. `HandshakeResponseJson` in the recorder tests adds envelope `wallTime` + `response.timing`
     which the real event does not carry (harmless; mark as a deliberate tolerance probe).
  3. `t_live_websocket` has no unit case for the row-absent (`_absent`) leg.
