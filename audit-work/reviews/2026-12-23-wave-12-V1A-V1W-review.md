# Wave-12 V1A → V1W review — TLS outcome amendment and slice-V1 wiring

| Field | Value |
|---|---|
| Date | 2026-12-23 |
| Reviewer | Qoder (independent read-only audit, owner-commissioned) |
| Scope | `wave-12-V1A` = **WP-12-A2** (TLS outcome contract amendment, migration v8) and `wave-12-V1W` = **WP-12-17** (slice V1 wiring: Performance/Accessibility/Security/Robots registration, crawl-input surface mounting) |
| Authority | D-046 (serialized TLS amendment, no fast track); D-048 (migration-test path grant); D-050 (R2-1/R2-2 corrective); D-039 (WiringGate baseline ratchet) |
| Method | Ledger + handoff cross-read **and** code verification of every claim (greps/reads of actual source, not ledger trust). Two test commands attempted; see §3. **No app launch, no fixture walk, no UI automation.** |
| Durable base | HEAD `82cee52` at time of review. **The tree moved during the review** (`4a7be95` → `82cee52`, WP-12-10 work landing concurrently); 19 working-tree entries, none of them mine. |

---

## Bottom line

**Both waves' data plumbing is real, wired and reachable end to end. The capability the A2 amendment existed to enable — CAP-D2-112 / CAP-D2-118 — cannot fire in production, and two of WP-12-17's own declared capabilities (CAP-D1-103, the UI-04 accessibility rule-set tab) are neither delivered nor wireable under the registration WP-12-17 chose.**

Neither wave should be treated as functionally closed on its current evidence. The ledger records both as `completed`; the A2 `done_when` ("WP-12-03 is reopened for the CAP-D2-112/118 rule checks") was satisfied *procedurally* — options armed, adapter wired, call site added — but not *functionally*.

---

## 1. Findings by severity

### 1.1 Blocker — CAP-D2-112 and CAP-D2-118 are structurally unreachable in production

Five verified facts close into a loop with no exit:

1. Production never passes a `certificateValidation` callback (`app/src/backend/CrawlForge.Crawler/Fetching/CrawlTargetTransportFactory.cs:49-62`). Default system chain validation therefore rejects invalid/expired/self-signed certificates, so **every real certificate problem becomes a handshake failure**.
2. A TLS failure classifies as `CrawlStatusClass.FetchError` (`app/src/backend/CrawlForge.Crawler/Fetching/FetchOutcomeClassifier.cs:129-139`).
3. The failure row *does* receive `TlsOutcomeJson` (`app/src/backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:1454-1463`) — the A2 persistence handoff §3.3 is honoured.
4. **But the analyze phase skips every non-Success row** (`AuditExecutionEngine.cs:2091-2094`).
5. The only production call to `AnalyzeTransportAsync` sits inside `AnalyzeOnePageAsync` (`AuditExecutionEngine.cs:2850`), reachable only for Success rows. `app/src/backend/CrawlForge.Audit/Security/SecuritySiteAnalyzer.cs` performs CAP-D2-111 HTTPS-redirect aggregation only and never touches TLS facts.

**Consequence:** the only rows carrying a real certificate/TLS problem are never analyzed; the only rows analyzed carry `certificateStatus: "valid"` with TLS 1.2/1.3 — exactly the values that produce no finding. Both rules fire only in unit tests that inject a synthetic outcome JSON (`app/tests/CrawlForge.Audit.Tests/Security/TlsOutcomeFactAdapterTests.cs`) or a validation callback (`app/tests/CrawlForge.Crawler.Tests/Fetching/TlsCaptureTests.cs`).

`app/src/backend/CrawlForge.Audit/Security/SecurityRuleOptions.cs:47,76` records both as "ARMED" and the engine call site is present, which is why the gap survived review: it reads as delivered at every layer except the one that decides which rows get analyzed.

### 1.2 Blocker — no acceptance path can prove §1.1 is fixed

- There is no TLS cert/key material in `app/tests/fixture-site/` (no `.pem`/`.crt`/`.key`/`.pfx`).
- `app/tests/fixture-acceptance/run_fixture_acceptance.py:1136` degrades a bare `--tls` to plain HTTP and marks `mixed-content` `not_testable`. The `--tls` gate was recorded as deferred ("no fixture cert/key material in this environment", WP-12-17 handoff §2) and not a V1W slice-gate blocker.
- **Even with material, the mixed-content trap exercises CAP-D2-114 — a page-content rule — not the TLS-outcome rules.** The deferred gate was the only thing that could have exposed §1.1, and it would not have.

The existing tests do not cross the filter either: `TlsOutcomeConformanceTests` proves fetch → persist → wire; `TlsOutcomeFactAdapterTests` proves JSON → fact → draft from a hand-built outcome. Neither passes through the analyze-phase status filter.

### 1.3 Major — accessibility rule-set configuration is not wired (WP-12-17 deliverable 3)

Deliverable 3 claims "the accessibility rule-set configuration tab (UI-04)". Verified state:

- `AccessibilityAnalyzerOptions.FromRuleSetConfig` (`app/src/backend/CrawlForge.Audit/Accessibility/AccessibilityAnalyzerOptions.cs:112-123`) has **zero production call sites** — tests only.
- UI-04 exposes an "Accessibility" **analysis-category toggle** (`app/src/frontend/src/surfaces/project/configurationModel.ts:668`), not a per-rule rule-set tab.
- DI hardcodes the options (`app/src/backend/CrawlForge.Host/Composition/EngineServicesModule.cs:235-241`).

No per-rule accessibility configuration reaches the analyzer. WP-12-17 handoff §3.4 discloses this as a follow-up, but the deliverable line was not corrected.

### 1.4 Major — CAP-D1-103 (colour contrast from rendered styles) is not delivered

`RenderedStyleSnapshot` exists and `app/src/backend/CrawlForge.Audit/Accessibility/Rules/ColorContrastRule.cs:75` reads `context.Options.RenderedStyles`, but nothing constructs a snapshot in production and DI never sets the member. Contrast always degrades to a requires-rendering notice. WP-12-17 lists `CAP-D1-103` (baseline `unwired`) among its delivered capabilities.

### 1.5 Major — the singleton registration makes §1.3 and §1.4 unwireable, not merely unwired

`EngineServicesModule.cs:228-274` registers `IAuditRuleAnalyzer` once, constructs `AccessibilityAnalyzer` with fixed options, and binds it via `AnalyzerRuleAdapter([], accessibility.AnalyzeAsync)`. Per-audit rule-set configuration and per-URL rendered styles both require per-audit/per-URL state that this shape cannot carry. Fixing §1.3/§1.4 requires changing the registration, not adding a call — this is an architecture-level decision, not a wiring omission.

### 1.6 Major — R2-5 is a correctness bug, not a tracked note

`AuditExecutionEngine.cs:1461-1463` reads `tlsRecorder.GetOutcomeJson(entry.Url)`. `TlsOutcomeRecorder.GetOutcomeJson` (`app/src/backend/CrawlForge.Crawler/Fetching/TlsOutcomeCapture.cs:61-68`) is **https-only** and keyed by `host:port`. `app/src/backend/CrawlForge.Crawler/Fetching/FetchFailedException.cs` carries only `Kind` — no failing URL.

On a **redirect-hop** TLS failure the stored outcome is therefore either null (entry scheme is `http`) or taken from the **wrong authority** (entry host ≠ failing hop host). First-hop failures are correct. The recorded chain is already in scope at the call site (`AuditExecutionEngine.cs:1442`), so a partial fix exists without a contract change. The ledger understates this as "R2-5 TLS failure-row uses entry.Url not the failed redirect hop (tracked)".

### 1.7 Major — `LabVitalsSampleCache` grows unbounded; its doc claim is false

Registered as a singleton (`EngineServicesModule.cs:217`). Keyed `(AuditId, UrlId)`, so there is **no cross-audit value contamination** — but `Clear()` still has no call site (R2-7), despite the class doc claiming it is "cleared by the composition root between audits". Unbounded growth across a long-lived desktop session.

### 1.8 Moderate — analysis-category toggles gate scoring, not analysis

`enabledCategories` is normalized and persisted (`app/src/backend/CrawlForge.Api/Controllers/ConfigurationsController.cs:112-119,736-744`) and round-tripped on the wire (`app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs:124-161`), but the engine reads it only to copy it into the scoring snapshot (`AuditExecutionEngine.cs:445-450`). No analyzer or rule is gated on it.

Pre-existing WP-09-06/09-07 gap, outside both waves — but it bears on V1W because `SecurityRuleOptions.cs:16-18` names "the host's category filter" as the security family's outer toggle, and that filter does not exist at analysis time.

### 1.9 Moderate — the A2 transport swap carries an unreviewed cookie and proxy delta

A2 replaced `HttpClientHandler` (baseline `Create`) with `SocketsHttpHandler` + `ConnectCallback` (`CrawlTargetTransportFactory.cs:49-104`).

- **Cookies:** `HttpClientHandler` defaults `UseCookies = true`; `SocketsHttpHandler` has no cookie container. Cookie handling now rests entirely on `app/src/backend/CrawlForge.Host/Execution/CookieJarFetchHook.cs`, which merges on send and captures `Set-Cookie` from every response including redirect hops — so FS-CRAWL-001 §5.11 holds and the previous double-send is gone. **Benign, and arguably a fix**, but the A2 handoff's "redirect, retry and proxy behaviour are unchanged" does not cover it.
- **Proxy:** the callback branches on `InitialRequestMessage.RequestUri.Scheme`, not the connect endpoint, so an HTTPS target through an HTTP proxy would TLS-handshake directly against the proxy. The engine currently wires no upstream proxy into the crawl fetcher, so this is **latent, not active** — but "system proxy defaults apply" is not a safe claim for HTTPS-through-proxy.

### 1.10 Minor — still-open tracked items, verified open

| Item | Verified state |
|---|---|
| Cookie-security adapter (CAP-D2-115) | `AuditCookieJar.SecurityObservations` (`app/src/backend/CrawlForge.Crawler/Politeness/AuditCookieJar.cs:294`) and `SecurityRuleAnalyzer.AnalyzeCookiesAsync` (`app/src/backend/CrawlForge.Audit/Security/SecurityRuleAnalyzer.cs:282`) both exist; **no call site joins them** → `security.cookie-attributes` never fires. WP-12-17 handoff §3.3. |
| `SecurityFindingPersistence` | Retained contrary to the lead ruling to delete it (WP-12-17 handoff §3.5). Not DI-registered, no production call site — dead code. `app/src/backend/CrawlForge.Audit/Pipeline/WP-12-A3-HANDOFF.md:30` notes its `ToFindingDto` would drop A3 typed fields if revived: a latent trap. |
| R2-4 `RunWithoutRobotsRules` | Constant declared (`app/src/backend/CrawlForge.Contracts/Audit/AuditSnapshotDocument.cs:20`), read by `app/src/backend/CrawlForge.Api/Controllers/AuditWireMapper.cs:151`, **nothing writes it** → wire member always null. |
| Robots artifact persistence | Still blocked on `RobotsFetchOutcome` not carrying the raw body (WP-12-17 handoff §3.2). |
| Browser-UA diagnostic probe | Still a WP-12-19 handoff §6 follow-up. |

---

## 2. What is correctly wired (verified, not ledger-trusted)

- **A2 data chain end to end:** `HttpFetchResult.TlsOutcomeJson` → recorder → migration v8 `tls_outcome_json` (`app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.Migrations.cs:167`) → `UrlRecordDto` → `AuditWireMapper.ToTlsOutcomeWire` → `app/src/backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:269` → TS `TlsOutcome` (`app/src/frontend/src/contracts/api/audits.ts:288-333`) → UI-13 `app/src/frontend/src/surfaces/explorers/urls/UrlDetailPanel.tsx:355-390`. The detail route is **not** status-filtered, so UI-13 does display TLS failure facts even though no rule consumes them.
- **All 8 security rule keys promoted** to `Contracts.Constants.FindingRuleKeys` (`app/src/backend/CrawlForge.Contracts/Constants/FindingRuleKeys.cs:293-323`).
- **Engine TLS wiring:** capture transport `AuditExecutionEngine.cs:982-984`; recorder into fetcher `:1021-1025`; success persist `:1544`; failure persist `:1461`.
- **Robots (§4.4.1):** `RobotsCache` + `RobotsUnreachableDecision` + last-good store at `:1002-1006` and `:1200-1224`.
- **Sitemap seeds:** `configuredSitemapSeeds` read at `:853`, passed to `SitemapIngestionRequest` at `:1232`. *(The WP-12-17 handoff names the member `ConfiguredSitemapSeeds`; it is a positional parameter, which is why a name-based grep misses it.)*
- **R2-2 skip-host guard:** `:1226-1228`, applied whenever any seeded host is blocked.
- **R2-1 list-bounded:** engine read `AuditExecutionEngine.cs:770-777`, consumed at `:1037`; live-form lift `app/src/frontend/src/shell/ProjectViews.tsx:186,216` (hub/overview quick-start correctly keeps `DEFAULT_LIST_MODE`).
- **UI-16 specialist mounting:** `app/src/frontend/src/shell/AuditViews.tsx:576,579` over `app/src/frontend/src/surfaces/specialist/index.ts`.
- **UI-12 categories:** accessibility / performance / securityandprotocol present (`app/src/frontend/src/surfaces/explorers/issues/IssueExplorer.tsx:59-61`).
- **UI-04 crawl inputs:** List Mode panel, robots policy selector, sitemap-seeds editor (`app/src/frontend/src/surfaces/project/editorPanels.tsx:80,191,648`).
- **Security site pass + performance pipeline registered** (`EngineServicesModule.cs:213-227`).

---

## 3. Gate reproducibility — both A2 verification commands fail on the current tree

Neither failure originates in V1A or V1W, but both mean **the A2 gate is not currently reproducible**, and no wave can be gate-verified until they are cleared.

### 3.1 `CrawlForge.Contracts.Tests` — 93 passed / 1 failed (real, reproducible)

`ContractSurfaceTests.AllFortyEntityDtosExist` (`app/tests/CrawlForge.Contracts.Tests/ContractSurfaceTests.cs:194-195`) asserts exactly 40 entity DTOs; actual is **42**. The two additions are `ClientContextDto` and `ProjectClientContextDto` (`app/src/backend/CrawlForge.Contracts/Entities/ClientContextEntities.cs`), from WP-12-10 client-archive work. Stale lock from a later wave; reproduces in isolation.

### 3.2 `CrawlForge.ContractConformance.Tests` — blocked by committed capture-baseline drift

Full-suite run: **142 failed / 17 passed / 6 skipped** of 165. Root cause is deterministic, not flakiness or contention:

```
System.InvalidOperationException : Capture baseline mismatch for fixture-requests-after-audit.json
(line 3: baseline '"tagHits": []' vs actual '"tagHits": [').
   at LiveBackendFixture.SaveCaptureAsync(...) line 357
   at LiveBackendFixture.RunMainAuditAsync() line 605
   at LiveBackendFixture.InitializeAsync() line 144
```

`app/tests/CrawlForge.ContractConformance.Tests/Harness/LiveBackendFixture.cs` is a **live-backend integration harness** — it builds the backend under `CF_AGENT_ID`, boots it headlessly on a loopback port with isolated scratch data, starts its own fixture site on port 47312, and runs a bounded http-mode audit (maxUrls 220 / maxDepth 6 / maxDurationSeconds 180) with live SignalR capture. The guard throws during `InitializeAsync`, so **every fixture-dependent test fails with it**.

`TlsOutcomeConformanceTests` fails **4/4 in isolation** in 27 ms, all four dying in `InitializeAsync` before any test body runs. By contrast `AuditSnapshotMarkerConformanceTests.AbsentMarker_ProjectsNull_ForTheBaselineFixtureAudit` passes in isolation (105 ms) because it does not touch the live fixture — not because the suite failure is flaky.

- **Baseline last committed in `4424c84 WP-08-03`** — the original harness — and never regenerated. The committed content is `{"nonGet": [], "tagHits": []}`.
- `tagHits` is written by the fixture's `/collect` endpoint (`app/tests/fixture-site/server.mjs:57`).
- The non-empty hits coincide with recent dataLayer/analytics capture work (`58af2be`, `e8688b6`, WP-12-12). **Causation is not established here** — confirm which change owns it before accepting the baseline.

**The audit did not dirty the tree.** `SaveCaptureAsync` throws before writing; `git status` on `captured/` is clean. `CF_UPDATE_SNAPSHOTS=1` was **not** run. Note for whoever accepts it: a previously green run rewrote 51 captured files (~2149 insertions / 2769 deletions), mixing intended contract-shape changes with nondeterministic counter drift — that is a triage decision, not a reflex.

---

## 4. Recommended actions, in order

1. **Decide §1.1.** Either add a targeted pass that analyzes TLS facts for non-Success rows carrying an outcome, or withdraw the CAP-D2-112/118 claim. Armed-but-unreachable is the worst state: it reads as delivered at every layer except the one that matters.
2. **Add cert material plus a TLS-outcome trap that asserts a *finding is emitted***, not merely that mixed content is detected (§1.2).
3. **Change the accessibility registration shape** before re-claiming CAP-D1-103 or the UI-04 rule-set tab — §1.3/§1.4/§1.5 are one fix, and it is an architecture decision.
4. **Fix §1.6** using the recorded chain's last hop.
5. **Scope or clear `LabVitalsSampleCache` per audit** (§1.7).
6. **Clear the two gate blockers** (§3.1 entity lock — relax to a floor assertion or update to 42; §3.2 `tagHits` baseline — establish which change owns it, then accept or revert).
7. **Correct the ledger**: WP-12-17 deliverable 3 and the CAP-D1-103 capability line overstate what landed.

---

## 5. Scope and verification limits

- **Read-only.** No files were modified by this review. No commits.
- **Static inspection plus targeted greps** for every finding; no app launch, no fixture walk, no UI automation, no CDP session.
- **Two test commands attempted** (§3). `Contracts.Tests` gave a reproducible result; `ContractConformance.Tests` could not produce a verdict because of §3.2.
- **No finding in §1 depends on a suite result.** §1.1 in particular is a static reachability argument — the status filter and the sole production caller are both read directly from source.
- The working tree moved during the review (`4a7be95` → `82cee52`) and ~10 `node.exe` / ~9 `dotnet.exe` processes were active; line numbers are against `82cee52`.
- **This review does not close WP-12-A2 or WP-12-17** and does not modify the build plan, the register or `decisions-log.md`. Per `SOURCE-OF-TRUTH-LOOP.md`, authority flows decisions → register → architecture → build plan → app; a review is an audit artifact and changes nothing upstream. Owner decisions are required for §4 items 1, 3, 6 and 7.
