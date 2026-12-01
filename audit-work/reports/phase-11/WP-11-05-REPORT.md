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