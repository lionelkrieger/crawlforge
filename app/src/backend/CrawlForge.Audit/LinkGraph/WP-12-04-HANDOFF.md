# WP-12-04 — Handoff: Link Graph, DOM-Zone Classification & Weighted Equity — Engine Completion

| Field | Value |
|---|---|
| Workpiece | WP-12-04 (phase-12, wave-12-V2) |
| Builder agent | `cf-wp-12-04` |
| Builder model / tier | `longcat / LongCat-2.5-Preview` — standard tier (D-051) |
| Report status | **verified** (engine + owned unit/contract tests green; `done_when` is proven later at the wave-12-V2W slice gate by WP-12-18) |
| Date | 2026-12-14 |

---

## 1. What already existed (inherited from WP-03-04 / probe-2 #48)

The engine was **largely built** before this workpiece. I completed only the missing
pieces; I did not duplicate or rewrite existing behaviour.

Already present and reused unchanged:

- `LinkZoneClassifier` — six-zone + residual classification with deterministic
  precedence (breadcrumb marker > scoped content region > nav > header > footer >
  aside > default in-content), evidence strings, stack-safe parent index.
- `LinkZoneInventoryService` — document-order anchor extraction + `rel` parsing,
  consuming the locked `IElementInventoryExtractor`.
- `WeightedLinkEquityCalculator` — weighted PageRank (zone weights per §15.2),
  unweighted comparability distribution, percentiles, top-decile concentration,
  batched `metric_summaries` persistence under `link-equity-weighted` /
  `link-equity-unweighted` / `equity-concentration`.
- `LinkGraphAnalyzer` — streaming aggregates (degrees, orphans, undirected
  connected components, zone distribution) and orphan streaming.
- `LinkGraphReadModelProvider` — bounded snapshot window (top nodes by weighted
  equity), zone/external filters, full node/edge streaming feeds.
- Additive schema columns `link_edges.dom_zone`, `zone_evidence`, `weighted_equity`
  (data-migrations seam, already landed) and the locked `DomZone` enum,
  `LinkEdgeDto` additive members, `ILinkZoneClassifier`,
  `IWeightedLinkEquityCalculator`.
- DI registration in `Host\Composition\EngineServicesModule` and the live call
  sites in `Host\Execution\AuditExecutionEngine.DiscoverLinksAsync` +
  `Host\Execution\LinkGraphEnrichmentPass` (criterion #48 D15 wiring).

Probe-2 #48's "computed but not surfaced / aggregates unwired" was therefore only
**partly** accurate by this wave: the zone/equity wiring already exists. The real
remaining gaps were the deliverable features below.

---

## 2. What I completed (all inside `owned_paths`)

### 2.1 Read model completed (`LinkGraph\LinkGraphReadModel.cs`)

- `LinkGraphNode.ClickDepth` (`int?`) — **click depth (CAP-E-120)**: minimum
  internal-link hops from any seed/list entry point; `null` when unreachable.
- `LinkGraphEdge.AnchorText` (`string?`) — anchor text on every edge (CAP-E-125).
- `LinkGraphAggregate.MaxDepth`, `AverageDepth`, `DepthDistribution`
  (`IReadOnlyDictionary<int,long>`) — **depth distribution (deliverable 2)**.
- `ILinkGraphAnalyzer` extended with `ComputeClickDepthsAsync` and
  `PersistAggregateAsync` (local interface; no locked contract touched).
- `LinkGraphMetricKeys` extended with **additive** keys only (no existing key
  repurposed): `url-count`, `seed-count`, `average-in-degree`, `max-in-degree`,
  `max-depth`, `average-depth`, `depth-distribution`, `zone-distribution`,
  `navigation-edge-count`, `navigation-edge-share`,
  `navigation-only-target-count`, `breadcrumb-edge-count`,
  `breadcrumb-target-count`, `anchor-text-coverage`, `empty-anchor-count`,
  `distinct-anchor-count`, `generic-anchor-count`, `over-optimized-anchor-count`.

### 2.2 Click depth (`LinkGraph\LinkGraphAnalyzer.cs`)

`ComputeClickDepthsAsync` — multi-source BFS over the internal graph from every
`DiscoverySource.Seed`/`List` URL. Compact CSR adjacency (three `int` arrays) plus
an `int[]` depth vector and a `Queue<int>`; self-loops and unresolved references
excluded. Bounded memory at 500k+ URLs. The read model attaches the result to every
node in `GetSnapshotAsync` and `StreamNodesAsync`.

### 2.3 Aggregate analytics persistence (`LinkGraph\LinkGraphAnalyzer.cs`)

`PersistAggregateAsync` writes the whole-graph payload (component counts, orphan
count/rate, edge counts, degree stats, depth stats, `depth-distribution` and
`zone-distribution` JSON dimension payloads) under `metric_summaries`, in one
transaction, **idempotently** (deletes only the keys it owns, then re-inserts).
Equity keys owned by `WeightedLinkEquityCalculator` are never touched.

### 2.4 Anchor-text analysis — NEW (`LinkGraph\AnchorTextAnalyzer.cs`)

`IAnchorTextAnalyzer` / `AnchorTextAnalyzer`:

- `AnalyzeAsync` → `AnchorTextAnalysis`: total edges, edges with anchor text, empty
  anchors, distinct anchor vocabulary, generic-phrase count (bundled offline set),
  over-optimized count (anchor text spanning ≥ N distinct targets, default 5),
  coverage ratio, and the top-N anchor texts by edge count with distinct-target
  counts.
- `StreamUrlProfilesAsync` → per-URL `UrlAnchorTextProfile` (distinct inlink and
  outlink anchor texts, ordinal order, url_records id order).
- `PersistAsync` → the five `anchor-text-*` metric rows (idempotent).

### 2.5 Navigation & breadcrumb analysis — NEW (`LinkGraph\LinkStructureAnalyzer.cs`)

`ILinkStructureAnalyzer` / `LinkStructureAnalyzer`:

- `AnalyzeAsync` → `LinkStructureAnalysis`: navigation edge count and share of
  internal edges, navigation-only target count (URLs whose only internal in-links
  are navigation-zone), breadcrumb edge count, distinct breadcrumb targets.
- `StreamZoneDegreeProfilesAsync` → per-URL `UrlZoneDegreeProfile`
  (navigation in/out, breadcrumb in/out).
- `PersistAsync` → the five `navigation-*` / `breadcrumb-*` metric rows
  (idempotent).

### 2.6 Tests written (owned test folder `tests\CrawlForge.Audit.Tests\LinkGraph\`)

| File | Coverage |
|---|---|
| `LinkGraphConformanceTests.cs` | **dom_zone non-null invariant** over the real producer → real persistence → real read-model consumer; zone precedence on every edge; equity payload one row per URL; aggregate analytics payload round-trip |
| `ClickDepthTests.cs` | hop counts, multi-source seeds, list inputs, self-loops, read-model node/snapshot attachment, empty audit, per-audit isolation |
| `AnchorTextAnalyzerTests.cs` | coverage/empty, generic phrases, over-optimization threshold, top-anchor ordering, per-URL profiles, persistence idempotency |
| `LinkStructureAnalyzerTests.cs` | navigation counts/share/navigation-only targets, breadcrumb reach, per-URL degrees, persistence idempotency, unclassified edges |
| `LinkGraphAggregatePersistenceTests.cs` | component/depth/zone distributions, payload persistence, idempotency + equity keys untouched, empty audit |
| `Support\LinkGraphTestDatabase.cs` | additive optional `anchorText` parameter on `InsertEdgeAsync` (null persists a null anchor) |

---

## 3. Wiring / registration needs for WP-12-18 (slice-V2 wiring wave)

All of the following is **outside my `owned_paths`** — I did not write there.

### 3.1 DI registration — `app\src\backend\CrawlForge.Host\Composition\EngineServicesModule.cs`

Add next to the existing LinkGraph registrations (~line 433–452):

```csharp
services.AddSingleton<IAnchorTextAnalyzer>(p =>
    new AnchorTextAnalyzer(p.GetRequiredService<IDbProvider>()));
services.AddSingleton<ILinkStructureAnalyzer>(p =>
    new LinkStructureAnalyzer(p.GetRequiredService<IDbProvider>()));
```

(`ILinkGraphAnalyzer` / `ILinkGraphReadModel` / `ILinkZoneClassifier` /
`LinkZoneInventoryService` / `WeightedLinkEquityCalculator` /
`LinkGraphEnrichmentPass` are already registered there.)

### 3.2 Execution call sites — `app\src\backend\CrawlForge.Host\Execution\LinkGraphEnrichmentPass.cs`

`RunAsync` already resolves targets, computes + persists equity and stamps
`weighted_equity`. Add the aggregate/structure/anchor persistence so the
visualization window has the whole-graph payload:

```csharp
// after StampEdgeEquityAsync(...)
var aggregate = await _analyzer.ComputeAggregateAsync(auditId, cancellationToken).ConfigureAwait(false);
await _analyzer.PersistAggregateAsync(auditId, aggregate, cancellationToken).ConfigureAwait(false);

var anchors = await _anchorText.AnalyzeAsync(auditId, cancellationToken: cancellationToken).ConfigureAwait(false);
await _anchorText.PersistAsync(auditId, anchors, cancellationToken).ConfigureAwait(false);

var structure = await _linkStructure.AnalyzeAsync(auditId, cancellationToken).ConfigureAwait(false);
await _linkStructure.PersistAsync(auditId, structure, cancellationToken).ConfigureAwait(false);
```

This requires adding constructor parameters to `LinkGraphEnrichmentPass`
(`ILinkGraphAnalyzer analyzer`, `IAnchorTextAnalyzer anchorText`,
`ILinkStructureAnalyzer linkStructure`) and updating its DI factory in
`EngineServicesModule` (it currently constructs `new LinkGraphEnrichmentPass(...)`).

`WeightedLinkEquityCalculator` already exposes `ComputeFullAsync` +
`PersistAsync`; `LinkGraphAnalyzer` now exposes `ComputeAggregateAsync` +
`PersistAggregateAsync`; the two new analyzers expose `AnalyzeAsync` +
`PersistAsync` / `StreamUrlProfilesAsync` / `StreamZoneDegreeProfilesAsync`.

### 3.3 REST / UI mounting (UI-13, UI-14, UI-16) — WP-12-18

- The read model (`ILinkGraphReadModel`) and the two new analyzers are **local**
  interfaces (no locked contract), so no contract amendment is needed to expose
  them. `GET /api/audits/{id}/graph?type=link-network` currently uses its own
  projection (`GraphNodeWire`/`GraphEdgeWire`); UI-14 can consume either that or
  the read model. `LinkGraphEdge.AnchorText` and `LinkGraphNode.ClickDepth` are
  new fields available to any new projection.
- UI-13 (URL detail) already renders inlinks/outlinks with `domZone` + anchor text
  from `LinkEdgeWire`; no engine change was needed.
- UI-16 (visualizations window) whole-graph aggregates: read the persisted
  `metric_summaries` keys listed in §2.1 (or call `ILinkGraphAnalyzer`).

### 3.4 Contract conformance test outside my boundary

`app\tests\CrawlForge.ContractConformance.Tests\` has **no** `LinkGraphConformanceTests`
today (the workpiece's `contract_tests` entry names it). That project is not in my
`owned_paths`, so I delivered the equivalent invariant inside my owned folder
(`LinkGraphConformanceTests`, real producer → real persistence → real consumer) and
**hand the cross-layer conformance test to WP-12-18** (or the conformance workpiece):
assert the REST `LinkEdgeWire.domZone` / `weightedEquity` and the aggregate payload
against the locked wire contracts, both directions.

---

## 4. Tier-2 discoveries (logged, no Tier-1 blocker)

1. **`BatchedLinkEdgeWriter` (`Crawler\Frontier\BatchedLinkEdgeWriter.cs`) is dead
   code and its `INSERT INTO link_edges` omits `dom_zone` / `zone_evidence`.**
   It has no production caller (discovery writes through
   `IWriteRepository<LinkEdgeDto>`), so the invariant holds today. If it is ever
   wired it would break `dom_zone` non-null. Outside my owned path — flagged for the
   orchestrator/Crawler seam owner.
2. **New WIRE-02 findings from this workpiece.** The wiring analyzer reports
   `AnchorTextAnalyzer` and `LinkStructureAnalyzer` as "defined but never referenced
   in production" — expected, because DI registration is WP-12-18's seam. WP-12-18's
   registrations (§3.1) clear both. (The same run shows 13 further new WIRE-02
   findings from sibling V2 workpieces, i.e. the wave's normal pre-wiring state.)
3. **`LinkGraphMetricKeys` had no depth-distribution / structure / anchor keys.**
   Resolved with additive keys only (no existing key repurposed), which is the
   documented `metric_summaries` open-key pattern.
4. **Concurrent-build contention (process note, not a defect).** During this run the
   shared `CrawlForge.Audit` project and the shared `CrawlForge.Audit.Tests` project
   were mid-write by WP-12-05/06/07; several verification attempts failed to compile
   on **their** files (`Templates\*`, `Segmentation\*`, `CustomRules\*`,
   `FindingPrioritizer\*`). My own files compiled cleanly each time; the final run
   below was green. No writes were made outside my `owned_paths`.

---

## 5. Verification evidence (exact commands, `CF_AGENT_ID=cf-wp-12-04`, cwd `E:\Crawlforge\app`)

### 5.1 `verification_commands` (workpiece)

```
dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~LinkGraph
```

```
Test run for E:\Crawlforge\app\tests\CrawlForge.Audit.Tests\bin\cf-wp-12-04\Debug\net10.0\CrawlForge.Audit.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:   105, Skipped:     0, Total:   105, Duration: 18 s - CrawlForge.Audit.Tests.dll (net10.0)
EXITCODE=0
```

(Baseline before my changes: 75 passed / 0 failed. Net new tests: 30.)

### 5.2 Governance analyzer (NR/NET/ID gate, §5.2 of the manual)

```
dotnet run --project E:\Crawlforge\app\tools\governance-analyzer -- --root E:\Crawlforge\app\src --fail-on-violation
```

```
governance-analyzer: 840 files scanned, 0 violation(s); PASS
EXITCODE=0
```

### 5.3 Wiring analyzer (informational; baseline ratchet)

```
dotnet run --project E:\Crawlforge\app\tools\governance-analyzer -- --root E:\Crawlforge\app\src --wiring --wiring-baseline E:\Crawlforge\app\tests\governance\wiring-baseline.json --fail-on-violation
```

```
governance-analyzer: 840 files scanned, 15 violation(s) across 1 rule(s); FAIL
EXITCODE=1
```

All 15 are `WIRE-02` "new dead class" findings from this wave's not-yet-wired
engines; the two owned by WP-12-04 are `AnchorTextAnalyzer` and
`LinkStructureAnalyzer` (see §4.2). The orchestrator handles these at the wave-12-V2W
gate when WP-12-18 registers them.

---

## 6. Files changed (all inside `owned_paths`)

**Source** (`app\src\backend\CrawlForge.Audit\LinkGraph\`):
- `LinkGraphReadModel.cs` (modified) — node/edge/aggregate additions, metric keys, analyzer interface
- `LinkGraphAnalyzer.cs` (modified) — depth distribution, `ComputeClickDepthsAsync`, `PersistAggregateAsync`
- `LinkGraphReadModelProvider.cs` (modified) — click-depth + anchor-text population
- `AnchorTextAnalyzer.cs` (**new**)
- `LinkStructureAnalyzer.cs` (**new**)

**Tests** (`app\tests\CrawlForge.Audit.Tests\LinkGraph\`):
- `LinkGraphConformanceTests.cs` (**new**)
- `ClickDepthTests.cs` (**new**)
- `AnchorTextAnalyzerTests.cs` (**new**)
- `LinkStructureAnalyzerTests.cs` (**new**)
- `LinkGraphAggregatePersistenceTests.cs` (**new**)
- `Support\LinkGraphTestDatabase.cs` (modified — additive optional `anchorText`)

No commit made (orchestrator-only). No contract, migration, architecture, register,
build-plan or frontend file was touched.
