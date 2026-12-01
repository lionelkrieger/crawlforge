# WP-11-01 — Site-Type Rules — Builder Report

| | |
|---|---|
| Workpiece | WP-11-01 (wave 11A, phase 11) |
| Builder | `cf-wp-11-01` |
| Date | 2026-12-01 |
| Status | **PROOF GREEN (lead: SiteTypes filter 82 passed / 0 failed, build 0/0) — ACCEPTED pending wave-11A gate; D1/D2/D3 routed to WP-11-05 (D-031)** |
| Authority | D-028 (R2 locked keys, R4 carriers, R9 re-verification), D-029; AGENT-INSTRUCTIONS §4/§5/§10.2/§12.4 |
| owned_paths | `app/src/backend/CrawlForge.Audit/Indexability/SiteTypes/` + `app/tests/CrawlForge.Audit.Tests/SiteTypes/` (NEW folders; nothing else touched) |

## 1. Summary

Implemented the four §7.19 site-type rules as a pure, offline, per-URL
`IAuditRuleAnalyzer` family using the LOCKED WP-11-A1 rule keys verbatim
(`FindingRuleKeys.cs:271-283`): `spa.hash-route`, `redirect.client-side`,
`navigation.postback`, `performance.viewstate-weight`. Re-verification items
(rendered soft-404, service-worker, cookieless-session) were re-checked against
the REAL phase-10 single producers — no rebuilds, no second producers (D-028 R9).

Three seam discoveries were reported to the lead the same day (Tier-2, §12.4)
before coding; the capture-side sub-items were STOPPED per the brief and are
listed in §5 for routing. Nothing outside owned_paths was edited.

## 2. Per-item deliverables (file:line) and commits

All paths relative to `E:\Crawlforge`. Production folder:
`app/src/backend/CrawlForge.Audit/Indexability/SiteTypes/`.

| Item | Files (key symbols) | Commit |
|---|---|---|
| 1. Options + hashRouteMode carrier reader | `SiteTypeOptions.cs:9` (record, `ViewStateThresholdBytes` default 102400, `Validate`); `SiteTypeConfigReader.cs:18` (`IsHashRouteModeEnabled` reads the ROOT `hashRouteMode` bool of `ScopeRulesJson`, absent/null/malformed → off) | `e41f08c` |
| 2. Hash-route detection | `HashRouteDetector.cs:43` (`DetectRoutes:63`, `CreateFinding:82`); `HashRouteEntry:19`, `HashRouteDetection:27`. Scans raw+rendered anchors for `#/` / `#!` fragments resolved against the page URL; ALWAYS reports `spa.hash-route` (Indexability/Warning) with distinct routes + mode state + `enable-hash-route-mode` suggestion when off | `90a3adb` |
| 3. Client-side redirect detection | `ClientSideRedirectDetector.cs:64` (`DetectRedirects:84`, `CreateFindings:108`); `ClientSideRedirectFact:21`. Meta-refresh (declared delay+target) + captured-waterfall GET text/html navigations after the initial document (the fixture's 300 ms `location.replace`), iframe/frame sources excluded, pre-load traffic excluded; `redirect.client-side` (Indexability/Warning) per distinct target with target + timing + `redirectType=client-side` | `68ec5a2` |
| 4. Postback navigation detection | `PostbackNavigationDetector.cs:76` (`DetectPostbacks`), `:100` (`CreateFinding`), `:147` (`ToInventoryJson` — locked camelCase `NavigationInventoryRow` array). `javascript:__doPostBack` / `WebForm_DoPostBackWithOptions` anchors + onclick triggers; control id = first quoted argument; `navigation.postback` (Linking/Warning) per page with `urlPattern` evidence; inventory rows Control/Reason="postback"/Page. NEVER followed — re-verified the engine scheme gate (`AuditExecutionEngine.cs:2741` admits only http/https) | `c88877e` |
| 5. ViewState weight | `ViewStateWeightAnalyzer.cs:45` (`Measure:69`, `CreateFinding:90`); `ViewStateMeasurement:22`. Decoded base64 byte weight of `__VIEWSTATE` + `__EVENTVALIDATION` (encoded-length fallback for invalid base64); `performance.viewstate-weight` (Performance/Warning) above configurable threshold (default 100 KB); raw preferred, rendered fallback | `7f49df0` |
| 6. Rule-family composition | `SiteTypeRuleAnalyzer.cs:33` (`IAuditRuleAnalyzer`, `SupportedRuleKeys:60` = exactly the four locked keys, `AnalyzeAsync:63`); wiring accessors `DetectHashRoutes:96`, `DetectClientSideRedirects:104`, `DetectPostbacks:112`, `MeasureViewState:120`. Never emits soft-404 / service-worker / session-segment keys | `6aeadd5` |
| 7. D-028 R9 re-verification tests | `tests/.../SiteTypes/SiteTypeReVerificationTests.cs` + `SiteTypeFixturePages.cs` (test-local fixture-markup copies) | `cfb6a02` |
| Self-review fixes | record ctor named-arg casing; CA1861 constant-array avoidance; structural determinism asserts | `195e518`, `7540aa8` |

## 3. Test inventory (NEW — all in `app/tests/CrawlForge.Audit.Tests/SiteTypes/`)

72 test methods (82 cases incl. Theory expansion — lead proof pass measured
82 passed / 0 failed). No existing test was changed.

| File | Methods | Coverage |
|---|---|---|
| `SiteTypeConfigReaderTests.cs` | 9 (19 cases) | carrier absent/null/false/non-bool/malformed → off; explicit true → on; coexistence with other behavior keys; option bounds |
| `HashRouteDetectorTests.cs` | 11 | fixture `#/products`+`#!/about` distinct routes; always-reported + suggestion; mode-on evidence; plain anchors negative; rendered-only/both sources; absolute-ref resolution; bounded evidence; null docs; determinism; invalid options |
| `ClientSideRedirectDetectorTests.cs` | 13 | fixture waterfall 300 ms target+timing; meta-refresh delay/target (quoted, fractional); meta+waterfall merge; iframe exclusion; fragment-only negative; pre-load negative; non-HTML/non-GET negative; healthy negative; bare reload negative; same-document negative; multi-target order; null waterfall |
| `PostbackNavigationDetectorTests.cs` | 11 | fixture two links + control ids; uncrawlable finding + urlPattern; **locked-shape camelCase inventory round-trip** (producer JSON → `NavigationInventoryRow[]` read-shape deserialize); non-postback javascript negative; onclick trigger; both-capture dedup; rendered-only; missing-id fallback; bounded evidence vs complete inventory; null docs; determinism |
| `ViewStateWeightAnalyzerTests.cs` | 11 | fixture 152000 chars → 114000 bytes > 102400 finding; small postback page measured-not-reported (675+150); configurable threshold both directions; EVENTVALIDATION-only; non-hidden negative; rendered fallback; raw preference; no-inputs negative; invalid-base64 fallback; determinism; invalid options |
| `SiteTypeRuleAnalyzerTests.cs` | 9 | exactly four locked keys; combined context all four fire; **single-producer boundary** (SPA shell + SW context never emits soft-404/SW/session keys); healthy negative; **AuditRuleHost composition** (registration-shape rehearsal); wiring accessors; null context; pre-cancelled token; determinism |
| `SiteTypeReVerificationTests.cs` | 8 | REAL `Soft404Detector` rendered SPA-shell verdict (`rendered-client-route`, source=rendered, rawTitle preserved); REAL production `AuditPipeline` emits EXACTLY ONE `indexability.soft-404`; family never duplicates; REAL `ResponseRenderedComparer` single `render.service-worker-registered` Notice (registered/bypassed/scriptUrl); family never duplicates; REAL `UrlCanonicalizer.CanonicalizeDetailed` strips `(S(abc123xyz))` + `CanonicalizationFindingFactory` reports `canonicalization.session-segment-removed`; healthy negative; idempotence |
| `SiteTypeFixturePages.cs` | — | test-local copies of pages.mjs SPA_SHELL / sw-app / cookieless shapes (fixture site itself untouched) |

## 4. Rule-registration hand-off note — WP-11-05 (wave 11C)

The family is registration-ready; NO pipeline/DI/catalog edits were made by
WP-11-01 (per brief + seam_owners). WP-11-05 should:

1. **DI + adapter list** — `Host/Composition/EngineServicesModule.cs`
   `RegisterAudit`, the `IAuditRuleAnalyzer` factory array (:163-177): register
   `SiteTypeRuleAnalyzer` as a singleton (stateless; `new SiteTypeRuleAnalyzer()`
   or with `SiteTypeOptions`) and add it to the array. Registering the concrete
   singleton also lets the engine resolve the wiring accessors (below).
2. **Catalog seeding** — `Audit/Pipeline/RuleDefinition.cs` `AuditRuleCatalog`
   constructor (after :102). Suggested lines (categories/severities match the
   emitted drafts; priorities are local importance rankings):
   ```csharp
   Seed(FindingRuleKeys.SpaHashRoute, AuditCategory.Indexability, FindingSeverity.Warning, priority: 60, "medium");
   Seed(FindingRuleKeys.RedirectClientSide, AuditCategory.Indexability, FindingSeverity.Warning, priority: 65, "medium");
   Seed(FindingRuleKeys.NavigationPostback, AuditCategory.Linking, FindingSeverity.Warning, priority: 55, "low");
   Seed(FindingRuleKeys.PerformanceViewstateWeight, AuditCategory.Performance, FindingSeverity.Warning, priority: 45, "low");
   ```
3. **Navigation-inventory persistence** — `SiteTypeRuleAnalyzer.DetectPostbacks(context)`
   returns `PostbackDetection.InventoryRows` (locked `NavigationInventoryRow`
   shape). Persist via `PostbackNavigationDetector.ToInventoryJson(rows)`
   (camelCase array — the read authority for `audits.getNavigationInventory`)
   as ONE `ContentArtifactKind.NavigationInventory` artifact per URL, MERGED
   with WP-11-02 click-discovery rows (same shape; reason distinguishes
   "postback" vs "click-only route"). Read route already delivered by WP-11-A1.
4. **Client-side redirect chain + target row** — see §5 D2.
   `DetectClientSideRedirects(context)` exposes target/mechanism/timing facts
   for the chain store (`UrlElementRedirectChainStore`, distinct client-side
   hop type) and for enqueuing the post-render final URL.
5. **Hash-route capture** — see §5 D1. `DetectHashRoutes(context).Routes`
   enumerates the distinct routes the capture seam must preserve when
   `hashRouteMode` is on. The REPORTING half works without any engine change
   (the analyzer reads the carrier from the frozen configuration snapshot).
6. **Contract-conformance completion** — see §5 D3.

## 5. Seam discoveries (Tier-2, reported to lead 2026-12-01 before coding; §12.4)

**Routing outcome (D-031, lead, 2026-12-01): all three discoveries route to
WP-11-05 (wave 11C, integration owner); WP-11-01 edits none of these seams.**
D1 is granted to WP-11-05 as an additive scope extension
(`CanonicalizationOptions.PreserveHashRouteFragments` keeping only `#/`/`#!`
fragments + engine consumption of `behavior.hashRouteMode` + distinct frontier
fragment keys; fetch/render still resolves the base document) —
`HashRouteDetector.DetectRoutes` facts feed it. D2 (engine consumes
`PageCapture.FinalUrl` → URL row + redirect-chain hop with timing) and D3
(through-real-REST `SiteTypeFindingConformanceTests` /
`HashRouteCaptureConformanceTests` in ContractConformance) are WP-11-05 wiring.
The registration hand-off in §4 is confirmed for WP-11-05.

**D1 — Hash-route CAPTURE gap (brief-anticipated STOP sub-item).**
Distinct route rows are impossible today:
- `Crawler/Canonicalization/UrlCanonicalizer.cs:148-149` discards fragments
  unconditionally; `CanonicalizationOptions.cs` has no fragment/hash-route option.
- `Crawler/Canonicalization/CrawlScopeConfigParser.cs` never reads `hashRouteMode`.
- `Host/Execution/AuditExecutionEngine.cs:2749` (`DiscoverLinksAsync`)
  canonicalizes `#/products` back to the base URL → seen-set dedup.
- Harness `t_hash_route` (`verdicts.py:383-394`) requires URL rows with `#` in
  canonicalUrl AND a hash finding. WP-11-01 delivers the finding half; the
  capture half needs `Crawler/Canonicalization` + `Host/Execution` edits outside
  owned_paths. Minimal fix (GRANTED to WP-11-05 by D-031): additive
  `CanonicalizationOptions.PreserveHashRouteFragments` (keep only `#/`/`#!`),
  engine reads `behavior.hashRouteMode` into it, frontier keys fragment routes
  distinctly (fetch/render resolves the base document). NOT edited by WP-11-01.

**D2 — Client-redirect target row + chain recording (wiring hand-off).**
`PageCapture.FinalUrl` ("client redirects included",
`Crawler/Rendering/CdpRenderingModels.cs:19`) reaches the engine via
`RenderedCaptureOutcome.Page` (`CaptureModeCoordinator.cs:248-260`), but the
engine never creates a URL row for the post-render final URL nor records the
client-side hop in the redirect chain (§7.19 "distinct redirect type … with
timing"). Harness `t_client_side_redirect` (`verdicts.py:396-406`) requires a
`/pages/js-redirect-target.html` row. WP-11-01 reports the redirect from stored
waterfall evidence; target-row creation + chain recording = Host/Execution
wiring (WP-11-05). NOT edited by WP-11-01.

**D3 — Contract-test placement.** The block names
`SiteTypeFindingConformanceTests` / `HashRouteCaptureConformanceTests`, but
`ContractConformance.Tests` is outside owned_paths and `Audit.Tests` references
neither Api nor Host. WP-11-01 delivers producer-side shape conformance in its
own folder (camelCase evidence + `message` projection contract;
`NavigationInventoryRow` producer→read-shape round-trip). The full
through-the-real-REST-read-path conformance test is routed to WP-11-05 (D-031);
`HashRouteCaptureConformanceTests` depends on D1.

**Note (evidence-shape limitation, documented in code).** The locked
`ProxyCapturedRequest` carries no CDP resource type, so a post-load fetch of an
HTML partial is indistinguishable from a main-frame navigation in
`ClientSideRedirectDetector`; iframe/frame sources are excluded. A future
additive resource-type carrier would sharpen classification (remark in
`ClientSideRedirectDetector.cs`).

## 6. Re-verification evidence (D-028 R9 — single producers, NOT rebuilt)

| Trap | Single producer (unchanged) | WP-11-01 re-check |
|---|---|---|
| soft-404-client-route | `Soft404Detector` rendered path (`Indexability/Soft404Detector.cs:81-105`) + pipeline dedicated step (sole emitter, WP-09-05 dedup) | `SiteTypeReVerificationTests` — real detector verdict `rendered-client-route`; real production pipeline emits exactly one `indexability.soft-404`; family never duplicates |
| service-worker | `ResponseRenderedComparer.ReportServiceWorker` (`Indexability/ResponseRenderedComparer.cs:261-285`) | real comparer emits single `render.service-worker-registered` Notice (registered/bypassed true, scriptUrl `/sw-app/sw.js`); family never duplicates |
| cookieless-session | `UrlCanonicalizer` + `CanonicalizationFindingFactory` (`Crawler/Canonicalization/`) | real canonicalizer strips `(S(abc123xyz))` → `/pages/session.aspx`; factory reports `canonicalization.session-segment-removed`; idempotent |
| postback "never followed" | engine scheme gate `AuditExecutionEngine.cs:2741` | re-verified by reading; detector only reports/inventories, never enqueues |

## 7. Verification commands (LEAD runs; builder spawned none)

```
set CF_AGENT_ID=cf-wp-11-01
dotnet build E:\Crawlforge\app\CrawlForge.sln
dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~SiteTypes
```

Phase-gate fixture proof (criteria #53 site-type traps) runs through WP-11-05's
UI-started js audit after registration + D1/D2 routing; WP-11-01 unit evidence
alone does not complete the workpiece (§5.6).

## 8. Compliance

- owned_paths only; no architecture/register/buildplan/decisions-log/
  expected-results/locked-contract edits; no peer paths (WP-11-02 Rendering,
  WP-11-03 Consent/WaitRules) touched.
- Locked rule keys used verbatim; no new keys, no contract members invented.
- Commits prefixed `WP-11-01:` with the required Co-Authored-By trailer; explicit
  paths staged; no push/force/reset/rebase/amend.
- No builds/tests/audits/fixture runs/app launches spawned by the builder.
- Tier-2 discoveries reported to the lead same day (plan message, 2026-12-01);
  no Tier-1 (spec/expected-results contradiction) encountered.
