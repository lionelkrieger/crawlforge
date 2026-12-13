# WP-12-19 Handoff — Robots Resilience, Governance Unreachable Verdict & Harness Evaluators

Builder: `cf-wp-12-19` (subq / subq-savant-1.4, successor #3), 2026-12-13.
Status: **components, conformance suites and harness evaluators landed; engine wiring is NOT done**
(Host/Execution belongs to WP-12-17, D-025(b)/D-040). Nothing below is committed by the builder.

Verification (sandbox build path, SDK 10.0.404 from `app\global.json`; see §5):
- Crawler filter `Politeness|Sitemaps`: **118 passed / 0 failed**.
- Intelligence filter `Geo`: **52 passed / 0 failed**.
- Harness self-tests: **67 tests OK**.

## 1. What landed (owned paths only)

`app\src\backend\CrawlForge.Crawler\Politeness\`
- `RobotsTxtParser.cs` — RFC 9309 §2.2.1 group merging in `SelectGroup` (duplicate
  `User-agent` groups for the same token merge their rules; specific token wins over `*`;
  first declared crawl-delay wins).
- `RobotsCache.cs` / `RobotsCacheOptions` — `GetOutcomeAsync(host, currentAuditId, ct)`:
  status classification (200 parsed; 4xx except 429 = absent; 5xx/429/network = unreachable),
  bounded pre-crawl back-off (1 s/2 s/4 s; Retry-After on 429 can shorten a delay but never
  extends it past the per-delay cap), first-unreachable timestamp, last-good copy from an
  earlier audit of the same project (30-day window), 60 s unreachable TTL (recovery probe
  cadence). The legacy `GetDocumentAsync` remains the permissive TTL cache.
  `MaxRetryDelay` was removed (declared but never read; the bounded schedule is the cap).
- `RobotsFetchOutcome.cs` (outcome/status/decision/last-good policy), `RobotsLastGoodStore.cs`
  (`ContentStoreRobotsLastGoodStore`, `RobotsArtifactWriter` for
  `ContentArtifactKind.RobotsTxt` on a materialized `/robots.txt` url_record),
  `RobotsPolicyReader.cs` (`CrawlBehaviourDocument.RobotsPolicy` → `RobotsUnreachablePolicy`),
  `RobotsUnreachableFindingFactory.cs` (Critical/Error `indexability.robots-unreachable`
  with status/error, window, policy, last-good date, run-without-rules marker).

`app\src\backend\CrawlForge.Crawler\Sitemaps\`
- `SitemapDiscoverer.cs` / `SitemapModels.cs` — fallback sources: supplied last-good robots
  document (Sitemap lines still drive discovery, no `/robots.txt` re-fetch), `/sitemap.xml`
  and `/sitemap_index.xml` probes run even when robots is unreachable/absent, configured seeds,
  index recursion.

`app\src\backend\CrawlForge.Intelligence\Geo\`
- `AiBotGovernanceMatrix.cs` (+ `RobotsResolution.cs`) — first-class
  `GovernanceVerdict.Unreachable` when the `/robots.txt` url_record is unreachable
  (429, 5xx, FetchError, or blocked/server-error with no status); evidence carries
  `scopeKind`, `unreachable`, `host`, `statusCode`, `error`, `observedAt`; no per-bot
  allow/deny prediction and no governance-conflict finding from an unreachable document.

`app\tests` conformance suites (5 of 5):
- `CrawlForge.Crawler.Tests\Politeness\RobotsStatusMappingConformanceTests.cs`
- `CrawlForge.Crawler.Tests\Politeness\RobotsGroupMergeConformanceTests.cs`
- `CrawlForge.Crawler.Tests\Politeness\RobotsArtifactLastGoodConformanceTests.cs`
- `CrawlForge.Crawler.Tests\Sitemaps\SitemapFallbackConformanceTests.cs`
- `CrawlForge.Intelligence.Tests\Geo\GovernanceUnreachableVerdictConformanceTests.cs`
  (+ `Geo\Support\GeoRealStack.cs` helpers `AddRobotsUrlAsync`, `StoreBodyAsync(kind)`).

`app\tests\CrawlForge.Crawler.Tests\Sitemaps\SitemapLiveFixtureTests.cs` was updated for the
CR-032 fixture change: the fixture sitemap now declares 9 URLs (adds `/pages/dup-group.html`).

`app\tests\fixture-acceptance\` (D-044 (6) grant)
- `harness\verdicts.py`: evaluators `robots-duplicate-group` and `robots-503-control`
  (registered in `EVALUATORS`), plus the `requires_robots_503` gate.
- `harness\fixture.py`: `FixtureServer.set_robots_status(code)`; `reset()` re-applies the
  configured status because `/__fixture/reset` restores robots.txt to 200 server-side.
- `run_fixture_acceptance.py`: `--robots-503` flag (sets the control before the runs, resets to
  200 at exit), `robots_503_active` in the per-run and pooled verdict contexts.
- `tests\test_robots_resilience_verdicts.py` (new, 20 self-tests proving every verdict path
  flips with the data), `tests\synthetic.py` (`url_overrides`, `robots_503` ctx),
  `tests\test_verdict_logic.py` (probe-2 baseline derived from the trap document + registry
  instead of a hardcoded unevaluated count).

## 2. Engine wiring recipe (WP-12-17), `Host\Execution\AuditExecutionEngine.cs`

The real audit still uses the LEGACY permissive path, so none of the §4.4.1 policy runs yet:

1. **Robots fetch** (`:1204`): `robotsCache.GetDocumentAsync(entryUri.Authority, ct)` →
   `GetOutcomeAsync(entryUri.Authority, auditId, ct)`.
   Then `var policy = RobotsPolicyReader.Read(configuration.ScopeRulesJson or behaviour doc);`
   `var decision = RobotsUnreachableDecision.Decide(outcome, policy);`
   - `decision.MayCrawl == false` (skip-host): record the URL NotCrawled/Disallowed, do not
     fetch, do not enqueue more of this host.
   - otherwise evaluate `decision.Rules` (last-good or empty) as today.
2. **Finding + audit marker**: the `/robots.txt` url_record must be materialized first
   (pre-create it like any URL row) so `RobotsUnreachableFindingFactory.Create(outcome,
   decision, robotsUrl, urlId)` can attach the Critical finding, and set
   `AuditSnapshotDocument.RunWithoutRobotsRules` when `decision.RunWithoutRobotsRules`
   (`Api\Controllers\AuditWireMapper.cs:123` already projects the member).
3. **Last-good store**: register `IRobotsLastGoodStore` →
   `ContentStoreRobotsLastGoodStore(IDbProvider, IContentStore)` and pass it to the
   `RobotsCache` constructor at `:937` (otherwise last-good is never consulted). Persist a
   fetched robots body with `RobotsArtifactWriter.PersistAsync(contentStore, auditId,
   robotsUrlId, body, ct)` so the NEXT audit has a last-good copy.
4. **Sitemap fallback** (`:1112-1147`): `SitemapIngestionRequest(auditId, seedUrls)` currently
   passes neither `RobotsByHost` nor `ConfiguredSitemapSeeds`. Pass the resolved robots
   documents per host (last-good included) and the UI-04 configured seeds
   (WP-12-20 handoff: the start-wire mapping exists, the engine call site is this one).
5. **Recovery**: `UnreachableTtl` (60 s) already bounds re-probing per host; after a recovery
   (200) the cache returns rules again. Already-crawled disallowed URLs are flagged by
   re-evaluating stored rows after the crawl (no second fetch).
6. **AIMD note**: robots fetches deliberately bypass AIMD (`:929-933`, the crawl-delay floor
   source must exist before the controller); the crawl-delay floor still applies to crawl
   waits through `PortAwareCrawlDelaySource`. Retry back-off inside `RobotsCache` is
   `Task.Delay`, not AIMD.

## 3. Harness usage

- `robots-duplicate-group` (no flag): passes when BOTH `/private/blocked.html` (first group)
  and `/dup-group/blocked.html` (second group) are not fetched AND reported (blockReason or
  robots finding); fails when either is fetched; partial when not fetched but unreported.
- `robots-503-control`: run the harness with `--robots-503` (otherwise `not_testable`).
  Passes with the Critical finding carrying status 503 + window, the last-good/30-day or
  run-without-robots-rules state, sitemap fallback (`/pages/orphan.html` seeded) and
  `nonGet == []`; partial/fail name each missing piece.
- The 503 control changes robots.txt for the WHOLE run, so use a dedicated `--robots-503`
  run (the flag resets the fixture to 200 on exit); other traps are evaluated in the
  normal runs.

## 4. Fixture controls (read-only fixture, never edited)

- `GET /__fixture/robots-status?code=503|200` (WP-12-A1) toggles the robots.txt status.
- `GET /__fixture/reset` restores robots.txt to 200, which is why the harness re-applies
  `--robots-503` after every reset (`FixtureServer.reset`).

## 5. Verification (sandbox notes)

The DSH sandbox cannot create NuGet/obj directories under `app\...` subdirectories, so
`dotnet` was run with `--artifacts-path` into the builder scratch tree and the pinned SDK
resolved from a working directory inside `app` (never the .NET 11 preview):

```
# app\tests\CrawlForge.Crawler.Tests
dotnet build CrawlForge.Crawler.Tests.csproj --artifacts-path E:\Crawlforge\artifacts-cf-wp-12-19\v2 -p:NuGetAudit=false --disable-build-servers -m:1 -nodeReuse:false
# in-process xunit runner (VSTest testhost is denied the parent handle in the sandbox)
dotnet E:\Crawlforge\artifacts-cf-wp-12-19\v2\bin\Runner\debug\Runner.dll E:\Crawlforge\artifacts-cf-wp-12-19\v2\bin\CrawlForge.Crawler.Tests\debug\CrawlForge.Crawler.Tests.dll Politeness,Sitemaps
→ RESULT passed=118 failed=0   (equivalent to --filter "FullyQualifiedName~Politeness|FullyQualifiedName~Sitemaps")

# app\tests\CrawlForge.Intelligence.Tests
dotnet build CrawlForge.Intelligence.Tests.csproj --artifacts-path ... (same flags)
dotnet ...\Runner.dll ...\CrawlForge.Intelligence.Tests.dll Geo
→ RESULT passed=52 failed=0    (equivalent to --filter FullyQualifiedName~Geo)
# The Geo suites resolve the repo root by walking up from AppContext.BaseDirectory for
# CrawlForge.sln; under the artifacts path a scratch marker + an assets copy were used
# (sandbox limitation only, the real file is app\assets\ai-agent-profiles\ai-agent-profiles.json).

# app\tests\fixture-acceptance
python -m unittest discover -s tests -v
→ Ran 67 tests ... OK
```

The three plan verification commands are otherwise unchanged and are the lead's to run in a
normal environment.

## 6. Known leftovers / notes for review

- **`__probe.txt` and `__probe2.txt`** are stray files in
  `app\tests\CrawlForge.Crawler.Tests\Politeness\` left by an earlier sandbox-permission probe
  of this workpiece's lineage. The sandbox denied `Remove-Item`, so they could not be deleted;
  they are untracked garbage and should be deleted by the lead before committing.
- The bot-specific browser-UA probe (diagnostic only, §4.4.1) is not implemented in Politeness;
  it is a Host/Execution-level diagnostic and belongs to the WP-12-17 wiring above.
- `MaxRetryDelay` removal is a local `RobotsCacheOptions` member (not a locked contract).
