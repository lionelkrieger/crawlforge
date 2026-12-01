# WP-11-03 — Wait-Rule Re-verify & Consent-State Rendering

**Builder:** cf-wp-11-a1 · **Wave:** 11A (concurrent with cf-wp-11-01, cf-wp-11-02) · **Owner rulings:** D-028 R5/R8/R9/R12, D-029
**Spec:** architecture 03/03 §5.6.2 (wait rule) · architecture 04/06 §14.2/§14.2.1 (consent states)
**Acceptance:** criterion #54 (live-websocket); #50 owned/closed by phase-10 WP-10-04 (D-028 R8) — WP-11-03 re-verifies consent only.
**Status:** ACCEPTED in wave-11A — light inter-wave gate GREEN (lead `22f53fb`). Consent 86/0, Crawler 262/0 (incl. WaitRules Item A + conformance + D-030 session follow-up), build 0/0. Tier-2 RESOLVED: D-030 exemption (WP-11-02 `566b029`) + WP-11-03 settled-without-cap follow-up `326ce4e`. Builder scope complete; full `done_when` (phase-gate fixture js run + UI-04→UI-16 walk) awaits WP-11-04 UI + WP-11-05 engine dispatch (wave 11C).

## Commits (per item)

| Item | Hash | Subject |
|---|---|---|
| A | `9ab6a25` | live-websocket wait-rule re-verification (D-028 R9) |
| B | `57e8cdc` | consent-state plan + platform selectors + application abstraction (D-029) |
| C | `75b052b` | consent provenance from stored CDP waterfall + per-state comparison (D-028 R12, R8) |
| conformance | `5dcab47` | canonical contract conformance classes (phase-11 YAML `contract_tests`) |
| self-review | `176509d` | avoid constant-array arguments (CA1861, `TreatWarningsAsErrors`) |
| proof fix | `d908953` | SelectorWithQuotes assertion → safe `\u0022` form (Consent 86/0, build 0/0) |
| D-030 follow-up | `326ce4e` | session-level settled-without-cap re-verification for `/live/odds.html` (#54) |

Depends on WP-11-A1 (accepted, ledger `43cd7f9`) + WP-11-A2 (accepted, ledger `e5ec085`; carrier `consent_states_json` schema v7).

---

## Item A — Wait-rule RE-VERIFICATION (`9ab6a25`)

**No product change. No second wait rule. No `CdpPageSession`/`CdpConnection`/engine edits** (rendering seam hands off to WP-11-02, D-028 R5). Re-verifies the phase-10 evidence that long-lived websocket/SSE/long-poll connections are excluded from the §5.6.2 quiet-network test, and that the D2 render-budget headroom yields a rendered capture at the cap.

### Files
- [LiveWebsocketWaitRuleReVerificationTests.cs](app/tests/CrawlForge.Crawler.Tests/WaitRules/LiveWebsocketWaitRuleReVerificationTests.cs) (new, namespace `CrawlForge.Crawler.Tests.WaitRules`) — 6 facts over the real `NetworkWaterfallRecorder` + `RenderWaitRule` + `CaptureModeCoordinator`/`CaptureTestStack` + (D-030 follow-up) the real `CdpPageSession.WaitForSettleAsync`/`ScriptedCdpServer`:
  - `LiveOdds_OpenWebsocket_ExcludedFromQuietNetwork_RetainedInWaterfall` — open `/ws/odds` websocket: `InFlightNonStreamingCount == 0`, a websocket frame does not reset the network-quiet clock, entry retained (`ResourceType == "websocket"`) for provenance.
  - `SseMime_AndLongPollPending_AreExcludedFromQuietNetwork` — `text/event-stream` mime + pending-age long-poll exclusion.
  - `GenuinelyQuietPage_SettlesBeforeHardCap` — quiet DOM+network → `Settled` below the cap.
  - `LiveOdds_DomMutatesEvery300ms_NetworkQuiet_DrivesToHardCap` — **pure-rule fact (rule unchanged)**: given NON-exempted DOM input (mutation every 300 ms < 500 ms window), network quiet but DOM age never reaches the window → `HardCapReached`. The D-030 session exemption supplies effective DOM-quiet upstream (see (d)).
  - `LiveOdds_AtCapRender_YieldsRenderedCapture_WithBudgetHeadroom` — D2: budget > hard cap → at-cap render yields `CaptureSource.Rendered`, null failure (real coordinator + `CaptureTestStack`, inline `BudgetAwarePool` mirroring `CancelAfter(budget)`).
  - `LiveOdds_StreamingOnlyActivity_SettlesWithoutCap` (**D-030 follow-up `326ce4e`**) — real `WaitForSettleAsync`, fixture-faithful 500 ms quiet + 20 s cap, open `/ws/odds` websocket sole activity (`InFlightStreamingCount > 0`, `InFlightNonStreamingCount == 0`), streaming-driven DOM churn → **settled without the 20 s cap** (criterion #54).

### Re-verified product evidence (read-only, NOT owned)
- [RenderWaitRule.cs:53](app/src/backend/CrawlForge.Crawler/Rendering/RenderWaitRule.cs#L53) — `Evaluate` settles only when `domReady && domQuietAge >= QuietMs && inFlightNonStreaming == 0 && networkQuietAge >= QuietMs`; else cap → `HardCapReached`.
- [NetworkWaterfallRecorder.cs](app/src/backend/CrawlForge.Crawler/Rendering/NetworkWaterfallRecorder.cs) — `IsStreaming` excludes websocket/eventsource resource types, SSE/ndjson MIME, chunked-no-length, pending-age threshold; `InFlightNonStreamingCount`/`LastActivityAgeMs`.
- Phase-10 baseline (not owned): `Rendering/Cdp/RenderWaitRuleTests.cs`, `NetworkWaterfallRecorderTests.cs`, `CdpControlLayerConformanceTests.cs:303`, `CaptureModes/RenderBudgetHeadroomTests.cs`.

### Tier-2 escalation — "settles WITHOUT hitting the cap" (RESOLVED: D-030 approved, option a)
The brief/deliverable wording "re-verify `/live/odds.html` settles **without hitting the cap**" is **not currently true** on the fixture: `server.mjs:71-74` pushes a websocket frame every 300 ms and `pages.mjs:151-162` writes `#odds.textContent` on each frame → a DOM mutation every 300 ms, faster than the 500 ms quiet window. The network side is quiet (websocket excluded) but the **raw `MutationObserver` in `CdpPageSession` has no streaming-DOM exemption**, so the DOM never settles and the wait runs to the hard cap. Phase-10 D2 only guarantees an at-cap **rendered** capture (not timeout-to-raw); live-websocket is criterion **#54 (phase-11)**, never gated in phase 10.

- Lead independently verified and **escalated to the owner as a wait-rule ENHANCEMENT** (reverses D-028 R9 "re-verify, don't rebuild").
- **RESOLVED — owner APPROVED the DOM-streaming exemption (D-030, option a).** Routed to **WP-11-02** to implement in `CdpPageSession.WaitForSettleAsync` (`RenderWaitRule.cs` unchanged — the exemption is upstream of the pure rule, in the DOM-quiet observer). Single rendering seam owner, R5.
- **Follow-up LANDED (`326ce4e`)** after WP-11-02's exemption commit `566b029`: `LiveOdds_StreamingOnlyActivity_SettlesWithoutCap` drives the REAL `CdpPageSession.WaitForSettleAsync` over the `ScriptedCdpServer` harness (fixture-faithful 500 ms quiet window + 20 s cap; open `/ws/odds` websocket sole activity, `InFlightStreamingCount > 0` / `InFlightNonStreamingCount == 0`; streaming-driven DOM churn `domQuietMs 50 < 500`) and asserts settled **without** the 20 s cap. Existing pure-rule Item A facts kept (rule unchanged). `done_when` ("live-websocket passes — settles, no 20 s cap") is met by the WP-11-02 exemption + this re-verification.
- **No wait-rule product change by WP-11-03** — provable re-verification only; no second wait rule.

---

## Item B — Consent-state plan + selectors + application abstraction (`57e8cdc`)

NEW `Intelligence/MarTech/Consent/` (owned subfolder). **No parent `MarTech/` or `Rendering/` edits.** Pure selection/sampling + script construction — **no rendering, no findings** (single `ConsentModeAnalyzer` producer preserved, D-028 R8). Consumes the LOCKED `consentStates` carrier (WP-11-A2, D-029).

### Files
- [ConsentStateDefinitions.cs:51](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateDefinitions.cs#L51) — `Parse(consent_states_json)` locally (the `MarTechOptions.ParseBeacons` precedent; Intelligence never depends on the API wire records). Absent/malformed → null; state tokens filtered to the locked `ConsentStateTokens` vocabulary, de-duplicated; **none always first** (§14.2.1 content-analysis baseline); positive `sampleSize` honored; `platformSelectors` read.
- [ConsentPlatformSelectors.cs:16](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentPlatformSelectors.cs#L16) — built-in catalog: **Cookiebot, OneTrust, CookieYes, Complianz, Agency Support Consent** (§14.2.1). [:35](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentPlatformSelectors.cs#L35) `Resolve` — custom selector wins, else built-in, else null (unknown platform). Offline fixed catalog (E2).
- [ConsentStatePlanner.cs:57](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStatePlanner.cs#L57) — `DefaultSampleSize = 20`. [:68](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStatePlanner.cs#L68) `BuildPlan`: null carrier → none-only baseline; multi-state samples **≈20 URLs, one-per-URL-pattern first then fill** (configurable cap), or **every URL** (`sampleEveryUrl`); non-sampled URLs keep the none-state content baseline. Pattern key collapses digit runs (`/product/1` ≡ `/product/2`).
- [ConsentStateApplication.cs:22](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateApplication.cs#L22) — `IConsentStateApplier` (the **WP-11-02 CDP hand-off** abstraction). [:60](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateApplication.cs#L60) `ConsentSelectorScript.BuildApplyScript` — JSON-escaped accept/reject click JS (none = no-op); `BuildBannerDetectionScript` — any-selector match.

### Tests — `Intelligence.Tests/Consent/`
- [ConsentStateDefinitionsTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentStateDefinitionsTests.cs) — 10 methods (15 cases incl. theories): absent/malformed/null, none-first, invalid-token filter/dedup, none retention, sample-size guard, every-url, selectors.
- [ConsentPlatformSelectorsTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentPlatformSelectorsTests.cs) — 6 facts: five platforms, case-insensitive, custom override, partial fallback, unknown+custom, unknown→null.
- [ConsentStatePlannerTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentStatePlannerTests.cs) — 9 facts: none baseline, single-state, default-20 cap, one-per-pattern, custom cap, every-url, fewer-than-cap, none-first, every-URL-once.
- [ConsentSelectorScriptTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentSelectorScriptTests.cs) — 9 facts: none no-op, accept/reject click, no-selector, unknown state, quote-escaping, banner detection.

---

## Item C — Consent provenance from stored CDP waterfall + per-state comparison (`75b052b`)

Reads consent provenance from the **stored CDP `NetworkWaterfall` artifact** (D-028 R12 — not proxy), reusing the locked classifiers, and bridges it onto the **single** `ConsentModeAnalyzer`. **No second consent finding producer** (D-028 R8, #50 closed).

### Files
- [ConsentStateProvenance.cs:69](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateProvenance.cs#L69) — `Read(entries)`: analytics hits with **gcs/gcd/pageview** via the locked `NetworkHitClassifier`; consent-platform loads via `MarTechCatalogue` consent signatures (the SAME classifiers the analyzer uses). `DeserializeArtifact` (camelCase, baseline-preserving). [:147](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateProvenance.cs#L147) `ToCapturedRequests` — bridges `RenderedNetworkEntry` → `ProxyCapturedRequest` (the analyzer's input), `CapturedAt` from CDP timing `wallTime` (epoch seconds), conservative `DateTimeOffset.MinValue` when absent/malformed (analyzer never claims a verified before-consent order without a timestamp).
- [ConsentStateComparison.cs:79](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateComparison.cs#L79) — `BuildRow(state, bannerDetected, waterfallJson, dataLayerEventCount)`. [:92](app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentStateComparison.cs#L92) `Compare` — per-state rows (none first) + neutral summaries (counts/gcs/gcd) + `StatesWithAnalyticsHits`. **DATA ONLY — no findings.**

### Tests — `Intelligence.Tests/Consent/`
- [ConsentStateProvenanceReaderTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentStateProvenanceReaderTests.cs) — 12 methods (16 cases): gcs/gcd/pageview extraction, cookiebot load, non-analytics, empty, distinct gcs/gcd, artifact absent/malformed/camelCase, read-artifact, wallTime mapping, absent/malformed timing → MinValue, order/empty-url.
- [ConsentStateComparisonTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentStateComparisonTests.cs) — 7 facts: row build, none-first ordering, neutral counts, states-with-hits (data the single producer consumes), platform-load count, empty, absent-artifact baseline.

---

## Canonical contract conformance (`5dcab47`)

The phase-11 YAML `contract_tests` names two classes; both now exist with the exact names:

- [WaitRuleConformanceTests.cs](app/tests/CrawlForge.Crawler.Tests/WaitRules/WaitRuleConformanceTests.cs) — payload *"render settle telemetry: quiet-network decision excluding long-lived streaming connections; settle time < 20 s cap"*: default 20 s cap, websocket+SSE excluded, quiet settles below cap, streaming-open still settles, hard cap stops wait. (5 facts; complements the fixture-specific Item A suite.)
- [ConsentStateConformanceTests.cs](app/tests/CrawlForge.Intelligence.Tests/Consent/ConsentStateConformanceTests.cs) — payload *"consent-state capture rows (state, banner detected, tag hits before/after consent) + tag-before-consent finding"*: per-state rows from the stored waterfall; **the tag-before-consent finding is produced SOLELY by the single phase-10 `ConsentModeAnalyzer`** fed via `ToCapturedRequests` (asserts `MarTechRuleKeys.ConsentModeMissing` + `before-consent-load` evidence + `sequencingVerdict == "tags-before-consent"`); gcs/gcd correlated by the same analyzer; comparison is data-only. (4 facts; reuses public `AuditContexts`/`ElementInventoryExtractor`.)

---

## CDP / engine hand-off (NOT built here — D-028 R5)

WP-11-03 supplies the consent-state **selection, sampling, selectors, script and provenance**; the execution seams belong to peers. **The WP-11-02 CDP hook has already landed** (`7fe36e8`):

1. **WP-11-02 (`CdpPageSession`, single rendering seam owner) — DONE:** [CdpPageSession.cs:465](app/src/backend/CrawlForge.Crawler/Rendering/CdpPageSession.cs#L465) `ApplyConsentStateAsync(state, acceptSelector, rejectSelector, ct) → Task<bool>` (documented "WP-11-03 hand-off, D-028 R5") + public [:432](app/src/backend/CrawlForge.Crawler/Rendering/CdpPageSession.cs#L432) `EvaluateAsync(expression) → Task<JsonElement>`. The hook signature **matches `IConsentStateApplier` exactly**; it applies the click through its OWN safety-gated `ClickDiscoveryDomScripts.BuildClickScript` (non-GET/HEAD gate layer 2 + destructive-target refusal layer 1), not through `ConsentSelectorScript`. So:
   - An `IConsentStateApplier` adapter can delegate straight to `ApplyConsentStateAsync` (bool → `ConsentApplyResult`); the lead routes the `Crawler`→`Intelligence` reference/DI wiring if that adapter is wanted.
   - `ConsentSelectorScript.BuildApplyScript` is the Intelligence-side reference script (the seam chose its own safety-gated equivalent — no conflict). `BuildBannerDetectionScript` remains usable via `EvaluateAsync` to produce the `bannerDetected` fact per state.
   - WP-11-02 also owns any owner-approved DOM-streaming wait-rule exemption (Tier-2 above).
2. **WP-11-05 (engine render-loop dispatch, wave 11C):** consume `ConsentStatePlan.Assignments` to render each sampled URL in its planned states (calling `ApplyConsentStateAsync` before capture); per state, read the stored `NetworkWaterfall` artifact → `ConsentStateProvenanceReader.ToCapturedRequests` → populate `PageAuditContext.CapturedRequests` → call the **single** `ConsentModeAnalyzer`; assemble `ConsentStateComparison` rows for UI-16.
3. **UI-04 / UI-16 (WP-11-04):** Consent-states tab selects states (the locked carrier); the finding surfaces in Analytics & tagging from the single producer.

`Intelligence` references only `Contracts` (csproj is lead-managed; SDK auto-includes the new `Consent/` subfolder — **no csproj edit**).

## Owned-path compliance
- Created only under the four YAML `owned_paths` (`Crawler/Rendering/WaitRules/` is tests-only re-verify; `Intelligence/MarTech/Consent/` new product; the two test subfolders). **No** parent `Rendering/`/`MarTech/` file, `CdpPageSession`/`CdpConnection`, engine, peer path, `architecture/`, `register/`, `buildplan/`, `decisions-log.md`, `expected-results.json`, or locked-contract edit. `WaitRules/` product dir intentionally untouched (HOLD).

## Verification commands (lead runs)
```
dotnet test app/tests/CrawlForge.Crawler.Tests --filter FullyQualifiedName~WaitRules
dotnet test app/tests/CrawlForge.Intelligence.Tests --filter FullyQualifiedName~Consent
```
Both filters match the new namespaces (`CrawlForge.Crawler.Tests.WaitRules`, `CrawlForge.Intelligence.Tests.Consent`).

## Open items
- **Tier-2 wait-rule enhancement — D-030 APPROVED (option a) + LANDED.** WP-11-02 `566b029` implemented the DOM-streaming exemption (`InFlightStreamingCount` + `WaitForSettleAsync` effectiveDomQuiet); WP-11-03 `326ce4e` added the session-level settled-without-cap re-verification. `done_when` live-websocket "settles, no cap" satisfied (pending wave-gate proof).
- **Phase-gate fixture run (js)** + UI walk (UI-04 → UI-16) — lead/acceptance harness; not started by this builder.
- Per-state engine dispatch + CDP application — WP-11-05 / WP-11-02 (hand-off above).