# WP-12-06 — Content Intelligence handoff (N-Grams, Vector Semantics, Content Metrics, Scoping)

| Field | Value |
|---|---|
| Workpiece | WP-12-06 (phase-12, wave-12-V2) |
| Builder | `cf-wp-12-06` — `longcat / LongCat-2.5-Preview` (standard tier, D-051) |
| Review rounds | 0 (builder report; orchestrator review pending) |
| Scope | Engine + unit/contract tests inside the six `owned_paths`; wiring/mounting handed to WP-12-18 |
| Writes outside `owned_paths` | none (`git status` clean except this workpiece's files + cf-wp-12-05's untracked trees) |
| Commit / app launch / fixture harness | none performed (orchestrator-only) |

## 1. What already existed (inherited from WP-04-01 / WP-04-02 / WP-03-01)

- **NGrams**: `NGramAnalyzer` (4-zone tokenization, stop-word pipeline, 1/2/3-gram counts, TF,
  top-K bounds + discard counters, site aggregation into `ngram_site_summaries`, density-weighted
  primary terms), `NGramRuleAnalyzer` (per-URL pass + site pass, cannibalization clusters,
  anchor-demand topical gaps, metric contributions), `NGramReadModel` (site/url list, clusters,
  gaps, MCP resource projection), `StopWordFilter` (bundled + `user_stopwords`), and the
  `NGramTokenizer` / `ZoneTextExtractor` helpers. `ngram_frequencies` / `ngram_site_summaries`
  schema (migration v4) and the REST controller already existed.
- **Embeddings**: `BundledOnnxEmbeddingProvider` (bundled `model.onnx`, 384-d, offline),
  `LoopbackDaemonEmbeddingProvider` + `LoopbackEndpointValidator` (loopback-only, DNS-free,
  revalidated per request), `EmbeddingProviderFactory`, `EmbeddingPayload`, `EmbeddingCache`
  (content-hash reuse), `TextChunker`, `WordPieceTokenizer`, `VectorMath`, and
  `SemanticLinkingPipeline` (async embedding phase, content-hash reuse, model-tag switch,
  suggestions-only persistence, suppression-aware findings, progress sink,
  `intelligence.embeddings-unavailable` degradation). `url_embeddings` /
  `semantic_link_opportunities` / `semantic_clusters` schema already existed.
- **Scoping**: `ContentScopeResolver` (§4.2 deterministic include/exclude semantics, §4.3
  visibility extraction, diagnostics), `ContentScopeValidator` + boilerplate preset,
  `ContentScopeProfileStore` (validated profile CRUD), `ScopePreviewService`, `DomRehydrator`.

## 2. What this workpiece completed / fixed

### 2.1 G22 — semantic bands, vector store, synchronous endpoint

- **Band defaults fixed in the engine** (`SemanticJobProgress.cs` `SemanticPipelineOptions`):
  added `OpportunityBandLow = 0.75`. `SemanticLinkingPipeline` now computes
  `bandLow = max(OpportunityBandLow, clamp(options.SimilarityThreshold))`, so the specified
  opportunity band **0.75–0.87** (upper edge exclusive of the 0.88 cannibalization threshold)
  and low-relevance floor **0.35** always apply. The locked `SemanticAnalysisOptions` contract
  is unchanged; its `SimilarityThreshold` can still raise the floor but can no longer lower it
  below the spec default. The former single `0.5` default (still present in
  `SemanticsController`) is now harmless at the engine level.
- **In-memory cosine → vector store**: new `DbVectorSimilarityStore` + `IVectorSimilarityStore`
  (`Embeddings/DbVectorSimilarityStore.cs`). It executes cosine through the provider's
  vector-similarity capability on both providers — `vec_cosine(json_extract(...))` on SQLite,
  `JSON_TABLE` cosine on MySQL (mirrors `MySqlDialect.CosineSimilaritySql`) — over
  `url_embeddings.embedding_payload_json`, with a bounded similarity window and pair-specific
  edge scoring. `SemanticLinkingPipeline` takes an optional `IVectorSimilarityStore`; when
  composed it uses the store, and any store failure is isolated (diagnostic + in-memory
  fallback), so embeddings still never fail the audit.
- **Regression test**: `SemanticBandConformanceTests` (4 tests) proves the bands on a seeded
  embedding set, that `new SemanticAnalysisOptions(0.5, 10)` no longer widens the band (G22),
  that the DB store produces the same bands, and that a throwing store is isolated.
- **Remaining G22 item is the endpoint, not the engine** — see §3.1.

### 2.2 #38 — cannibalization cluster evidence completed

- `NgramCannibalizationCluster` gained `SharedCanonicalTarget` (the single declared canonical
  target when the cluster downgrades to Notice); the finding evidence JSON now carries
  `canonicalTarget`, and `NGramReadModel.ListClustersAsync` round-trips it. Evidence is now
  complete per §5.5: shared n-gram, order, zone, competing URL list with per-URL TF, site DF,
  and canonical targets (per-member + shared).
- `NGramConformanceTests` (4 tests) asserts the real `ngram_frequencies` /
  `ngram_site_summaries` row shapes, the complete cluster evidence, and discard-and-count
  bounds over the real SQLite provider.

### 2.3 G24 — scoping validation enforced

- `ContentScopeResolver.ResolveDetailed` now runs `ContentScopeValidator.TryValidate` and, when
  any entry is invalid, **rejects the scope** (baseline full visible text, `IsValid=false`,
  `ValidationErrors`, `scope-invalid:` diagnostic) instead of silently skipping the bad entry
  and partially stripping. `ScopeResolution` and `ScopePreviewResult` expose
  `ValidationErrors` / `IsValid`; `ContentScopeProfileStore` already validated profile CRUD.
- `ScopingEnforcementConformanceTests` (5 tests) proves: unconfigured baseline is identical to
  full visible text; the scoped tree drives `ContentQualityAnalyzer` word count and
  `ShingleNearDuplicateDetector` near-duplicate detection; invalid selectors are rejected with
  descriptive errors + baseline fallback in both resolver and preview; profile-store CRUD
  rejects invalid selectors before persistence.

## 3. Wiring / registration / UI-mounting needs for WP-12-18 (and orchestrator routing)

### 3.1 G22 synchronous endpoint + 0.5 default — `CrawlForge.Api/Controllers/SemanticsController.cs` (NOT in any owned_paths)

- `DefaultSimilarityThreshold = 0.5` (`:18`) — change to `0.75` (or reference
  `SemanticPipelineOptions.OpportunityBandLow`). The engine now clamps anyway, so this is
  clarity/consistency, not a correctness blocker.
- `Run` (`:52-62`) `await`s `ISemanticLinkAnalyzer.RunAsync` inline and returns `state:
  "completed"`. Spec §12.8 requires **job accepted immediately** with progress over the hub.
  Suggested: inject a background job service (or `Task.Run` + `IRealtimeHub`) and return
  `state: "queued"`; relay `SemanticJobProgress` to `embedding-progress` (≤1/s) and
  `embedding-completed`. `embedding-progress` / `embedding-completed` currently have **no
  producer** (CODEMAP §6).
- `Similar` (`:71-103`) reads `semantic_link_opportunities`, so it cannot return true
  top-K similar URLs for a reference URL outside the band. Use
  `IVectorSimilarityStore.LoadPairsAsync(auditId, minSimilarity, 1+eps)` and rank.
- **Routing note**: `CrawlForge.Api/Controllers/` is not in WP-12-18's `owned_paths` (Host/
  Execution, Host/Composition, Audit/Pipeline, frontend shell). This is an unowned seam —
  Tier-2, needs an orchestrator ruling/amendment or an explicit grant.

### 3.2 Vector store registration + auto-run — `Host/Composition/EngineServicesModule.cs` `RegisterIntelligence` (WP-12-18)

```csharp
services.AddSingleton<IVectorSimilarityStore>(p =>
    new DbVectorSimilarityStore(p.GetRequiredService<IDbProvider>()));
```
and pass it as the 8th constructor argument of `SemanticLinkingPipeline` (`vectorStore:`).
Without this the pipeline keeps the failure-isolated in-memory path (still spec-banded).

### 3.3 Background semantic pass after crawl completion — `Host/Execution/AuditExecutionEngine.cs` (WP-12-18)

Spec §12.6: run after crawl completion / incremental idle. Suggested call site:
`RunSitePassesAsync` / `ScoreAndFinalizeAsync` (where `RunNgramSitePassAsync` is called from
`AnalyzePhaseAsync`), invoking `ISemanticLinkAnalyzer.RunAsync` fire-and-forget with a
`IProgress<SemanticJobProgress>` relayed to `IRealtimeHub`. Keep it failure-isolated.

### 3.4 G24 configuration-time rejection — `CrawlForge.Api/Controllers/ConfigurationsController.cs` / `ProjectsController.cs` (unowned)

Call `ContentScopeValidator.Validate(scope)` before persisting `CrawlConfigurationDto.ContentScope`
and `ProjectDto.ContentScope`; map `ContentScopeValidationException.EntryErrors` to the uniform
validation error. Engine-side enforcement now exists, but spec §4.2 says invalid selectors are
rejected **at configuration time**. Same unowned-seam routing note as §3.1. (Optional
defense-in-depth in `AuditPipeline.ResolveScopeAsync`, which WP-12-18 owns.)

### 3.5 #38 REST wire completeness — `CrawlForge.Api/Controllers/NgramsController.cs` + `IntelligenceWireContracts.cs` (unowned)

`NgramCannibalizationClusterWire(Ngram, Pages[UrlId, CanonicalUrl, Occurrences])` drops
zone/order/site DF/canonical targets and rounds TF to a long. The engine/read model now carry
the complete evidence; extend the wire **additively** (new optional fields) so UI-16 can show
zone/order/site DF/canonical hints. Same unowned-seam routing note.

### 3.6 UI-16 surfaces (UI-13/UI-16/UI-21)

The engine/read-model symbols the specialist surfaces consume:
`NGramReadModel` (`ListAsync`, `ListClustersAsync`, `ListGapsAsync`, `GetAnalysisResourceAsync`),
`NgramsController` routes, `SemanticsController` routes, `DbVectorSimilarityStore`,
`ContentScopeResolver`/`ScopePreviewService`. No UI component work was done here (WP-12-08
builds the specialist surfaces; WP-12-18 mounts them).

## 4. Tier-2 discoveries (continue + log; no Tier-1 stop)

1. **Unowned Api seam** — the G22 endpoint, the G24 config-time validation, and the #38 n-gram
   wire all live in `CrawlForge.Api/Controllers/`, which no wave-12-V2 workpiece owns. Engine
   behavior is correct without them; the product-level proof needs an orchestrator routing
   decision.
2. **`CrawlForge.Intelligence.csproj` has no `CrawlForge.Data.MySql` reference** (csproj is
   outside `owned_paths`), so `DbVectorSimilarityStore` renders the MySQL `JSON_TABLE` cosine
   expression locally (a mirror of `MySqlDialect.CosineSimilaritySql`). If a shared accessor is
   preferred, that is a dependency amendment (§11). The MySQL branch is not covered by a live
   test here.
3. **Vector index** — spec §12.4 says nearest-neighbour queries are "indexed and bounded"; the
   locked `url_embeddings` schema has no vector index. The store bounds output by the
   similarity window and `SemanticPipelineOptions.MaxAnalyzedUrls` (default 5000). A schema
   index would be a migration (Tier-1) and was not attempted.
4. **Per-page validation cost** — `ContentScopeResolver` now compiles every selector on every
   page resolve. Correct and bounded; if it shows up in profile, cache the compiled selectors
   per scope instance.

## 5. Verification (exact commands, `CF_AGENT_ID=cf-wp-12-06`, run from `E:\Crawlforge\app`, SDK 10.0.404)

### Command 1

```
dotnet test E:\Crawlforge\app\tests\CrawlForge.Intelligence.Tests --filter "FullyQualifiedName~NGrams|FullyQualifiedName~Embeddings"
```

Exit code **0**:

```
Test run for E:\Crawlforge\app\tests\CrawlForge.Intelligence.Tests\bin\cf-wp-12-06\Debug\net10.0\CrawlForge.Intelligence.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:   166, Skipped:     0, Total:   166, Duration: 3 s - CrawlForge.Intelligence.Tests.dll (net10.0)
```

(158 pre-existing NGrams+Embeddings tests + 4 `NGramConformanceTests` + 4
`SemanticBandConformanceTests`.)

### Command 2

```
dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~Scoping
```

Exit code **0**:

```
Test run for E:\Crawlforge\app\tests\CrawlForge.Audit.Tests\bin\cf-wp-12-06\Debug\net10.0\CrawlForge.Audit.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:     5, Skipped:     0, Total:     5, Duration: 669 ms - CrawlForge.Audit.Tests.dll (net10.0)
```

(5 `ScopingEnforcementConformanceTests`; the filter previously matched 0 tests.)

Full logs: `%TEMP%\wp-12-06-intelligence.txt`, `%TEMP%\wp-12-06-scoping.txt`.

## 6. Files changed (all inside `owned_paths`)

- `src/backend/CrawlForge.Intelligence/NGrams/NGramModels.cs` (cluster shared canonical target)
- `src/backend/CrawlForge.Intelligence/NGrams/NGramRuleAnalyzer.cs` (evidence completion)
- `src/backend/CrawlForge.Intelligence/NGrams/NGramReadModel.cs` (evidence round-trip)
- `src/backend/CrawlForge.Intelligence/Embeddings/SemanticJobProgress.cs` (`OpportunityBandLow`)
- `src/backend/CrawlForge.Intelligence/Embeddings/SemanticLinkingPipeline.cs` (band fix, vector store, fallback)
- `src/backend/CrawlForge.Intelligence/Embeddings/DbVectorSimilarityStore.cs` (new)
- `src/backend/CrawlForge.Audit/Scoping/ContentScopeResolver.cs` (validation enforcement)
- `src/backend/CrawlForge.Audit/Scoping/ScopePreviewService.cs` (validation surface)
- `tests/CrawlForge.Intelligence.Tests/NGrams/NGramConformanceTests.cs` (new)
- `tests/CrawlForge.Intelligence.Tests/Embeddings/SemanticBandConformanceTests.cs` (new)
- `tests/CrawlForge.Audit.Tests/Scoping/ScopingEnforcementConformanceTests.cs` (new)

`done_when` is **not** claimed: the fixture/UI proof runs at the wave-12-V2W slice gate after
WP-12-18. Status reported to lead: **verified** (engine + owned tests green).
