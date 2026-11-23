# WP-10-A2 report — Per-URL render-artifact route and persisted browser identity (D-023)

Role: builder **and** coordinator for the serialized wave-10C0 amendment.
Phase YAML: `buildplan/phases/phase-10-flow-2-rendering-and-capture-modes.yaml:351-397`.
Decision: `audit-work/decisions-log.md:29` (D-023). Additive only.

## 1. Review of the inherited (uncommitted) step-1 work

The earlier worker's contracts/frontend changes were reviewed before building on them. Verdict:
**kept, with two corrections and four verifications that had never been run.**

| Finding | Evidence | Action |
|---|---|---|
| C# `ContentArtifactKind.ConsoleLog = 4`, `AuditDto`/`UrlRecordDto` browser members `[AdditiveMember] init`, frontend `RenderBrowser`/`UrlArtifactsResponse`/route/contract-map/consolelog mirror, and extended tests were all present and additive. | `app/src/backend/CrawlForge.Contracts/Enums/PlatformEnums.cs:36-40`; `Entities/CoreEntities.cs:308-321`; `Entities/CrawlEntities.cs:62-75`; `app/src/frontend/src/contracts/api/audits.ts:63-72,85-88,142-145,285-307`; `routes.ts:148-152`; `contracts-map.ts:340-341`; `vocabulary.ts:175-180`. | Kept. |
| The self-inflicted Contracts.Tests failure had a fixed assertion but had never been re-run. | `app/tests/CrawlForge.Contracts.Tests/FrontendMirrorParityTests.cs:211-243` (`UrlArtifactsRouteAndResponseMirrorsTheContract`). | Re-ran: 69/69 green. |
| Frontend typecheck/tests/build had never been run. | — | Ran all three (§5). |
| **Gap:** the step-1 C# tests only proved the *frontend text* carries `renderBrowser`; the backend wire records did not yet expose it. | `FrontendMirrorParityTests.cs:194-208` asserted TS strings only. | Step 3 adds real `RenderBrowserWire` members and route-level assertions (§3). |
| **Gap:** the inherited `routes.test.ts` edits live outside the phase YAML `owned_paths` (which list `frontend/src/contracts/`, not `tests/frontend/contracts/`). | `phase-10...yaml:380-386`; `app/tests/frontend/contracts/routes.test.ts`. | Kept because the brief explicitly requires updating the pinned route counts and frontend contracts tests; disclosed as a deviation in §7. |
| Minor: `vocabulary.test.ts` has no trailing newline. | `app/src/frontend/src/contracts/api/vocabulary.test.ts` (last line). | Left untouched (cosmetic, no behavior). |

## 2. Step 2 — schema v6 (one logical catalog, both providers)

| Change | File:line |
|---|---|
| New `BuildRenderBrowserColumns()` map: nullable `render_browser_product`/`render_browser_version` on `audits` and `url_records` (Varchar 191). | `app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.Additive.cs:382-408` |
| `RenderBrowserColumnsByTable` exposed and merged into `BuildAllTables()` only. | `Schema/SchemaCatalog.cs:76-84,124,196-199` |
| `AdditiveVersionTables` (the v3 embedded FK-rebuild shape) still **excludes** both v5 and v6 columns — the WP-10-A1 lesson (`0307fe8`). | `Schema/SchemaCatalog.cs:214-220`; `SqlRenderer.cs:84-93` |
| Migration v6 `render-browser-columns` appends the new columns; versions 1–5 are untouched and ordered. | `Schema/SchemaCatalog.Migrations.cs:89-113` |
| Repository round-trip needs no mapper change: `EntityMapping` auto-derives `render_browser_product`/`render_browser_version` from the DTO property names. Proven by the real repository read/write in the conformance test. | `app/tests/CrawlForge.ContractConformance.Tests/UrlArtifactsWireConformanceTests.cs:48-80` |
| Both dialects render v6 from the same logical catalog; no provider-specific SQL. | `Schema/SchemaCatalog.Migrations.cs:89-113` |

## 3. Step 3 — API, wire records and conformance

| Change | File:line |
|---|---|
| `RenderBrowserWire(Product, Version)` added; `AuditSummaryWire` and `AuditDetailWire` gained trailing `RenderBrowser` init members. | `app/src/backend/CrawlForge.Api/Controllers/AuditWireContracts.cs:25-32,60,95` |
| `AuditWireMapper.ToRenderBrowserWire` emits the object **only when both** persisted values are present; used by both audit wire mappers. | `AuditWireMapper.cs:80-81,95,120` |
| `UrlRecordSummaryWire` gained a trailing optional `RenderBrowser`; `UrlDetailWire` gained a trailing init `RenderBrowser`; both mapped from the URL DTO. | `AuditExplorerWireContracts.cs:35,173`; `AuditExplorerController.cs:267,674` |
| New `GET api/audits/{id}/urls/{urlId}/artifacts` (read-only): exact sibling 404 envelope, artifact reads through `IReadRepository<ContentArtifactDto>` + `IContentStore`, producer's `NetworkWaterfallArtifactWriter.JsonOptions` used for JSON reads, all-null baseline. | `AuditArtifactsController.cs:18-160` (new file) |
| Wire `UrlArtifactsWire` with all six members (renderedDom, screenshotBase64, consoleMessages, networkWaterfall, captureSource, renderBrowser). | `AuditExplorerWireContracts.cs:183-189` |
| New conformance suite: real writers → real route → exact wire, all-null case, sibling 404 parity, with finally-block isolation. | `UrlArtifactsWireConformanceTests.cs` (new file) |
| Pinned counts updated 109→110 ops / 89→90 groups, inventory entry and coveredBy added, sweep case added, renderBrowser assertions added to the existing trap/counter wire tests. | `PayloadInventoryTests.cs:20-27`; `RestEnvelopeConformanceTests.cs:34-37,498`; `inventory/payload-inventory.json:12-13,1239-1256`; `FixtureTrapCaptureTests.cs:40-46,50-53`; `AuditCountersWireConformanceTests.cs:59-64` |

## 4. Handoff to WP-10-04 (the next workpiece)

- **Persisting browser identity during capture:** during a rendered capture the CDP pool resolves the browser through `PreCrawlValidator.ResolveRenderingBrowser` / `PoolBrowserResolver` (architecture 03/03 §5.6.3). The product/version available there must be copied onto `UrlRecordDto.RenderBrowserProduct` / `.RenderBrowserVersion` and `AuditDto.RenderBrowserProduct` / `.RenderBrowserVersion` (new schema-v6 columns, auto-mapped by `EntityMapping`); see `UrlArtifactsWireConformanceTests.cs:46-68` for the real repository round-trip pattern. No contract change is needed — Wire records already emit `renderBrowser`.
- **Console log artifact:** store `ConsoleMessage[]` (CrawlForge.Contracts.Crawl) as one JSON array under `ContentArtifactKind.ConsoleLog` (`PlatformEnums.cs:36-40`) through `IContentStore.PutAsync`. The new route deserializes it into `ConsoleMessageWire { level, text, timestamp }` (`AuditArtifactsController.cs:98-99,126-144`). `NetworkWaterfallArtifactWriter.JsonOptions` is the canonical serializer (`Crawler/Rendering/NetworkWaterfallArtifactWriter.cs:30-33`).
- **Mounting:** the frontend `RenderArtifactLoader` (`app/src/frontend/src/surfaces/explorers/rendered/renderedArtifacts.ts:23-44`) can now be bound to `audits.getUrlArtifacts`; `UrlArtifactsResponse` is structurally assignable to `RenderedUrlArtifacts` (proved at type level in `app/tests/frontend/contracts/routes.test.ts:279-303`). Mount it in `UrlDetailPanel` and keep the honest empty states.
- **Audit comparison browser-version flag (§5.6.3):** not in this amendment (D-023 follow-up); it needs the audit-level `renderBrowser` values now persisted, so it can be added additively in WP-10-04/12.
- Nothing in `Host\Execution`, `Host\Composition`, `Crawler\Capture` or `Crawler\Rendering` was edited.

## 5. Verification log

### Defects found and fixed during verification

- **Cross-test contamination (found on the first conformance run).** The first version of
  `UrlArtifactsWireConformanceTests.StoredArtifacts_ReachTheRealRouteWire` wrote a `RenderedDom`
  artifact against the harness's shared noindex URL, which broke the pre-existing
  `StorageEngineConformanceTests.RenderedDomArtifacts_Absent_G03` lock (HTTP-mode crawl must have
  zero RenderedDom rows). Fixed by using a dedicated synthetic URL and deleting the synthetic URL,
  its artifacts (real content-store + artifact repository) and the audit identity in a `finally`
  block (`UrlArtifactsWireConformanceTests.cs:44-80,165-181,221`).
- **Compile error in that fix** (missing `CrawlForge.Contracts.Common` using for `ListQuery`) was
  caught by the immediate re-run and corrected (`:4`).

### Pre-existing failures / flaky tests (evidence, no stash used)

- `tests/frontend/tools/queryBuilder.test.tsx` timed out once in the first A2 full-suite run
  (5 000 ms, 942 passed / 1 failed / 7 skipped under 75 parallel workers).
- Temporary `git worktree add --detach <TEMP>\cf-a2-baseline 3b95f7d` (removed afterwards; only
  junctions to the existing `node_modules`/benchmark artifacts were used):
  - isolated `npx vitest run ../../tests/frontend/tools/queryBuilder.test.tsx --testTimeout=5000`
    → **8/8 passed**, exit 0;
  - baseline full frontend suite → **937 passed / 7 skipped**, exit 1 solely because
    `scroll.benchmark.test.ts` could not find the worktree-local seed manifest / CF_AGENT_ID host
    binary (a worktree-environment prerequisite, not a product failure); `queryBuilder` passed.
- Conclusion: the `queryBuilder` timeout is a load-related flake in the unmodified tools UI, not
  caused by the A2 contract/API changes. Final A2 re-run recorded below.

### Commands and results

All `dotnet` commands run with working directory `E:\Crawlforge\app` and `MSBUILDDISABLENODEREUSE=1`.

| Command | Exit | Result |
|---|---|---|
| `dotnet test tests/CrawlForge.Contracts.Tests` (WP-10-A2 verification_commands) | 0 | **69/69 passed**, 0 skipped |
| `dotnet build CrawlForge.sln -c Debug` (WP-10-A2 verification_commands) | 0 | **0 warnings / 0 errors** |
| `dotnet test tests/CrawlForge.Data.Migrations.Tests` | 0 | **56 passed, 2 skipped** (live-MySQL skips), 58 total |
| `dotnet test tests/CrawlForge.Data.Repositories.Tests` | 0 | **145 passed, 1 skipped**, 146 total |
| `dotnet test tests/CrawlForge.ContractConformance.Tests` (WP-10-A2 verification_commands) | 0 | **114 passed, 8 skipped**, 122 total (first run 113/1 due to test contamination, fixed) |
| `npm run typecheck` (frontend) | 0 | tsc --noEmit clean |
| `npm run build` (frontend, WP-10-A2 verification_commands) | 0 | vite build clean (chunk-size warning only) |
| `npm test --workspace @crawlforge/frontend` (default 5 s timeout, run 1) | 1 | 942 passed / 1 failed / 7 skipped — `queryBuilder` 5 s timeout (load flake) |
| `npm test --workspace @crawlforge/frontend` (default 5 s timeout, run 2) | 1 | same single `queryBuilder` timeout reproduced |
| `npx vitest run ../../tests/frontend/tools/queryBuilder.test.tsx --testTimeout=5000` (isolated, A2 tree) | 0 | **8/8 passed** |
| `npx vitest run --testTimeout=30000` (no host override) | 1 | 943 passed / 7 skipped; `scroll.benchmark` host exited early — **stale agent-scoped host DLL** (see below) |
| `npx vitest run --testTimeout=30000` with `CF_BENCH_HOST_DLL=<canonical fresh Host.dll>` | 0 | **950/950 passed (75 files)** — full frontend suite green |
| `dotnet test CrawlForge.sln` (full solution, MSBUILDDISABLENODEREUSE=1) | 1 | **All projects green except one pre-existing E2E failure** (see below). Per-project: Contracts 69, Security 92, Governance 48, MySql 154(+9 skip), Migrations 56(+2 skip), Repositories 145(+1 skip), Audit 841, Crawler 1092, Intelligence 341, Export 88, Sqlite 75, Mcp 87, Api 282, Acceptance 72, Host 42, Boundary 27, ContractConformance 114(+8 skip), Scale 10 (44 m 25 s), E2E 81(+4 skip, **1 fail**), ContentStore empty. |

**The single full-solution failure — pre-existing, not caused by A2:**
`CrawlForge.E2E.Tests.WafDetectionReportingE2ETests.ChallengeAudit_EmitsWafBlockAlert_AndBlockMetrics`
(`tests/CrawlForge.E2E.Tests/WafDetectionE2ETests.cs:224`) asserts a site-wide `waf-block-rate`
finding (UrlId null) and `WafBlocks >= 19` / `WafBlockRate > 0.9` metrics, which require crawling 19
challenge pages. But the fixture's challenge is classified **Interstitial** (a *hard* class), and
D-021 / WP-10-05 made hard classes **stop the host for the run**
(`Crawler/Waf/WafBlockPolicy.cs:63` → `HostStop`; engine host-stop at `AuditExecutionEngine.cs:1414`).
So only the index + one challenge page are fetched (2 URLs), below the 20-URL minimum for the
site-wide block-rate diagnostic (`WafDetectionPolicy.DefaultMinimumUrlsForBlockRate`), and the
assertion fails. The observed finding is `waf-challenge-detected` with `challengeClass=2
"Interstitial"`. This is a WP-10-05 behavior/test mismatch that predates A2; A2 touches no WAF,
engine or E2E code.

**Baseline confirmation (no stash):** `git worktree add --detach <TEMP>\cf-a2-e2e-baseline 3b95f7d`,
then `dotnet test tests/CrawlForge.E2E.Tests --filter FullyQualifiedName~ChallengeAudit_EmitsWafBlockAlert_AndBlockMetrics`
→ **the identical test FAILS at the pre-A2 baseline** (exit 1, 1 failed / 0 passed, same
`Assert.Contains` filter-not-matched). Worktree removed afterwards (`git worktree remove --force`).
This proves the failure is pre-existing and independent of the A2 contract/schema/API changes. It is
left for the WAF/E2E owner (a WP-10-05 follow-up or a test update to the D-021 host-stop semantics);
it is **not** an A2 defect and is not "fixed" here.

**Stale-benchmark evidence (pre-existing, not caused by A2):** the grid benchmark harness
(`tests/frontend/grid/bench/harness.ts:94-108`) hard-resolves
`src/backend/CrawlForge.Host/bin/cf-wp-00-03/Debug/net10.0/CrawlForge.Host.dll`. That binary's
LastWriteTime is **2026-11-14 23:47** — before WP-10-A1 (2026-11-19/20) — so it predates the
`ManagedChallenge` enum member and schema v6. Its `host-bench.log` shows
`Schema migrations applied; schema version 5` then
`FormatException: Unknown challenge class 'managed-challenge' in bundled asset`
(`WafSignatureCatalogue.cs:241`). The canonical fresh DLL (LastWriteTime 2026-11-23 13:34) runs the
benchmark cleanly via the harness's documented `CF_BENCH_HOST_DLL` override. No product code was
changed to make this pass.

**Baseline worktree evidence (no stash):** `git worktree add --detach <TEMP>\cf-a2-baseline 3b95f7d`
with junctions to the existing `node_modules` and benchmark artifacts; removed afterwards
(`git worktree remove --force`). Isolated `queryBuilder` → 8/8 pass; baseline full suite → 937
passed / 7 skipped with only the worktree-local benchmark prerequisite failing (missing seed
manifest, then missing CF_AGENT_ID host binary). `queryBuilder` passed at baseline, confirming the
A2-tree timeout is a load flake in unmodified tools UI, not an A2 regression.

## 6. Spec questions / discoveries (loop §8)

- None that change a requirement. `ContentArtifactKind.ConsoleLog` has no explicit producer yet; the architecture §5.6.2 requires console capture, and D-023 assigns persistence to the next workpiece, so the additive enum member is safe now.
- The phase YAML `done_when` includes a WP-10-04 phase-gate UI walk; that walk is not part of this serialized amendment and is explicitly deferred to WP-10-04.

## 7. Deviations

- `app/tests/frontend/contracts/routes.test.ts` is outside `owned_paths` but was inherited from step 1 and is required by the brief's "frontend contracts tests green" plus pinned-count update; no product code lives there.
- The inherited `vocabulary.test.ts` lacks a trailing newline (cosmetic, unchanged).
- Running the Boundary/Acceptance/conformance suites regenerated `app/tools/network-audit/evidence/*` and several `ContractConformance.Tests/captured/*` payloads as test side effects. The owned `captured/` evidence is committed with this workpiece; the `network-audit/evidence/*` files are **left unstaged** (they are boundary-harness output, not A2 product changes, and match the phase-10 practice of restoring them at the gate).
- Another agent's D-025 ledger commits (`2f74d67`…`0772d0a`) landed on `buildplan/` while this amendment ran. The A2 ledger commit below re-read the current `index.yaml`/phase YAML and only moves the WP-10-A2 workpiece counts, leaving the D-025 changes intact.
