# WP-12-07 — Custom Extraction, Search & JS Snippets: Configuration UI, Dynamic Columns, Tools

| Field | Value |
|---|---|
| Workpiece | WP-12-07 (wave-12-V2, parallel_group wave-12-V2) |
| Builder | `cf-wp-12-07` (successor #2; predecessor `a3400aaf` died ~11:22 with no closing message) |
| Model / tier | `longcat / LongCat-2.5-Preview`, standard tier (D-051) |
| Owned paths | `app/src/backend/CrawlForge.Audit/Custom/`, `app/src/frontend/src/surfaces/specialist/extraction/`, `app/tests/CrawlForge.Audit.Tests/Custom/`, `app/tests/frontend/extraction/` |
| Status | **verified** (both `verification_commands` exit 0); `done_when` is the V2W gate's fixture/UI proof, **not** claimed here |

---

## 1. Predecessor partial-work reconciliation

The predecessor left 3 modified + 2 new files and **no** frontend, **no** tests, **no** handoff.
Everything inherited was kept and completed; nothing was discarded.

| File | Predecessor state | Action taken |
|---|---|---|
| `Custom/CustomContentExtractor.cs` | Rewritten for source raw/rendered/both + capture targets (`::outer`, `@attr`), async AngleSharp open, diagnostics | Kept; compiles; covered by the existing 84-test baseline + new pipeline/conformance tests |
| `Custom/CustomDiagnostics.cs` | Added `SourceUnavailable` | Kept |
| `Custom/CustomExtractionOptions.cs` | Added `RuleSources` | Kept |
| `Custom/CustomDefinitionPayload.cs` | New typed config payload (rules/search/snippets, tolerant parse, selector codec) | Kept; **fixed** `EncodeSelector(rule)` → `CustomSelectorEncoding.Encode(rule)` (the only compile break); `Serialize()` now emits the **baseline bare array** for a rules-only payload (export-reader compatibility, §3.2); added `IsEmpty`, `MergeExtractionOptions/MergeSearchOptions/MergeSnippetOptions` |
| `Custom/CustomSelectorEncoding.cs` | New selector grammar codec | Kept; mirrored 1:1 in TS (`extractionPayload.ts`) |

Inherited tests (`tests/CrawlForge.Audit.Tests/Custom/`, 84 green) were left in place; **25 new tests** were added (109 total).

---

## 2. What already existed (not rebuilt)

- **Engine executors**: `ICustomContentExtractor`/`CustomContentExtractor` (§7.9 bounds, CSS/XPath/regex, coercion, truncation, diagnostics), `ICustomContentSearch`/`CustomContentSearch` (§7.16 plain/regex, snippets, bounds), `IJsSnippetRunner`/`JintSnippetRunner` (§7.17 isolated Jint wrapper, typed columns, row bound), `PathScope`, `CustomTextUtility`, `DomHtmlSerializer`, `DynamicColumnSchema`, `JsSnippetOptions`, `CustomSearchOptions`.
- **DI + engine call sites**: `Host/Composition/EngineServicesModule.cs:465-467` registers the three engines; `Host/Execution/AuditExecutionEngine.cs` injects them and calls them in `PersistCustomContentAsync` (:2979) via its own `ParseCustomDefinitions` (:3033).
- **Persistence**: `extracted_content`, `content_search_results`, `snippet_results` + DTOs/repositories; `ContentExplorerController` already exposes `audits/{id}/extracted-content` (+`/summary`), `/search-results`, `/snippet-results`.
- **Frontend contracts + client routes**: `contracts/api/content.ts`, `routes.ts` (`audits.listExtractedContent`, `audits.extractionSummary`, `audits.listSearchResults`, `audits.listSnippetResults`), `contracts-map.ts`.
- **Export**: `CrawlForge.Export/Datasets/ExportDatasetReader.cs` already consumes `DynamicColumnSchema` for the `custom-extraction` and `snippets` datasets.
- **Query builder**: `grid/queryBuilder.ts` already reserves `extract:<ruleKey>:<column>` / `snippet:<snippetKey>:<column>` and `foldTreeIntoFilters`.
- **Finder picker engine**: `tools/picker/selectorEngine.ts` + `xpath.ts` (`@medv/finder`, offline) already capture a resilient CSS selector + positional XPath + match counts.

---

## 3. What I completed

### 3.1 Engine (Audit/Custom)

| File | Contents |
|---|---|
| `CustomContentPipeline.cs` (**new**) | Per-audit runner: `RunAsync(PageAuditContext, string? payloadJson, ct) -> CustomContentOutcome` (values + matches + snippets + diagnostics). Parses `CustomDefinitionPayload`, merges per-audit options onto the composition-root defaults, runs the real engines, honours the §7.17 rendering gate, never throws on a malformed payload. **This is the drop-in replacement for `AuditExecutionEngine.ParseCustomDefinitions` + the three calls** (see §4.1). |
| `CustomRulePreview.cs` (**new**) | Single-URL preview for the UI-04 "test before crawling" affordance: `PreviewExtractionAsync` / `PreviewSearchAsync` / `PreviewSnippetAsync` over already-fetched HTML (no network). The REST route is the Api seam (§4.3). |
| `CustomDefinitionPayload.cs` | `IsEmpty`, `Merge*Options`, rules-only baseline serialization (see §1). |

### 3.2 Frontend surfaces (`src/surfaces/specialist/extraction/`)

| File | Contents |
|---|---|
| `extractionKeys.ts` | Typed value kinds, source raw/rendered/both, capture targets, selector methods, diagnostic kinds, bounds, test ids. |
| `extractionPayload.ts` | TS mirror of `CustomDefinitionPayload` + `CustomSelectorEncoding` (encode/decode/parse/serialize), validation, immutable row ops, `ruleFromCapturedSelector` (Finder → rule). |
| `extractionModel.ts` | Pure projections over the **locked** content wire: extraction/search/snippet datasets, dynamic columns (multi-value expansion to the busiest page, typed), totals. |
| `dynamicColumns.ts` | Dynamic column → query-builder field (`extract:`/`snippet:`) and export column (`custom.`/`snippet.` + `[n]` labels); `parseDynamicField`. |
| `extractionData.ts` | Loaders over the **locked** routes with envelope-pagination drain and honest offline/error degradation. |
| `ExtractionConfigPanel.tsx` | **UI-04** tab: rules (CSS/XPath/regex, output type, multiple matches, source, capture target, length cap, required, path scope), custom search (plain/regex, negative terms, raw markup, path scope), snippets (row bound, timeout, isolation, path scope), and the single-URL **test-before-crawling** form (injected `onTestRule`). |
| `CustomExtractionExplorer.tsx` | **UI-16** extraction explorer: counts, per-rule summary, dynamic columns, query fields, export columns, drill-down. |
| `CustomSearchExplorer.tsx` | **UI-16** search explorer: per-item overview chips, occurrences, matched snippets. |
| `SnippetResultsSurface.tsx` | **UI-16** snippet results: dynamic typed columns joined to URLs. |
| `SelectorRuleBuilder.tsx` + `selectorRule.ts` | **UI-19** Finder-style point-and-click builder: resilient CSS + XPath alternative, live match-count preview, **Send to extraction** (typed rule) and **Send to scoping** (selector + XPath). |
| `index.ts` | Barrel for mounting. |

All grids use the accepted `DataGrid`/`useGridEngine` (≤50 DOM rows, proven at 10 000 rows).

### 3.3 Tests

- `tests/CrawlForge.Audit.Tests/Custom/` (**+25**, 109 total, 0 failed):
  - `CustomRuleConfigConformanceTests.cs` — the workpiece's named contract test. Real payload → real engines → real SQLite repositories; camelCase wire keys; selector source/target tokens; rules-only baseline array; malformed payload tolerance; negative terms.
  - `DynamicColumnConformanceTests.cs` — the workpiece's named contract test. `DynamicColumnSchema` naming/expansion/types/invalid-values + the query-field (`extract:<rule>:<ordinal>`) and export-header (`custom.<rule>[.ordinal]`, `[n]`) projections.
  - `CustomContentPipelineTests.cs` — pipeline rendering gate, path scoping, snippet timeout override, options merge, `CustomRulePreview`.
- `tests/frontend/extraction/` (**48 tests**, 0 failed): payload codec/validation, wire conformance + loaders, surface virtualization + fixture data + states, selector builder, config panel.

---

## 4. Wiring / mounting handoff to WP-12-18 (exact symbols + call sites)

### 4.1 Engine call site (Host/Execution — 18's seam)

`AuditExecutionEngine.PersistCustomContentAsync` (:2979-3026) + `ParseCustomDefinitions` (:3033-3069).

Replace the parse + three calls with:

```csharp
var outcome = await new CustomContentPipeline().RunAsync(context, payload, ct);
foreach (var value in outcome.Values)   await _extractedContentWrites.CreateAsync(/* ExtractedContentDto */, ct);
foreach (var match  in outcome.Matches)  await _searchResultWrites.CreateAsync(/* ContentSearchResultDto */, ct);
foreach (var draft  in outcome.Snippets) await _snippetResultWrites.CreateAsync(/* SnippetResultDto */, ct);
```

`new CustomContentPipeline()` reproduces the DI defaults (`EngineServicesModule.cs:465-467` registers default-constructed engines). The rendering gate is inside the pipeline, so the engine's outer `RenderingMode != None` check can be dropped. Until 18 lands this, the engine's legacy parser reads only `rules` (source tokens still work; path scopes, negative terms, raw-markup targeting and snippet timeouts do **not** reach the engines).

### 4.2 Configuration REST wire — **Tier-1 discovery / required additive contract change**

The storage column and the engine already exist, but **no REST contract member carries the payload**:

- `Api/Controllers/ProjectWireContracts.cs:284-309` `AuditConfigurationWire` — no custom-extraction member.
- `ProjectWireContracts.cs` `ConfigurationCreateRequest` / `ConfigurationUpdateRequest` — none.
- `src/frontend/src/contracts/api/projects.ts:344-378` (`AuditConfiguration`, `ConfigurationCreateRequest`, `ConfigurationUpdateRequest`) — none (locked `contracts/`).
- Storage carrier: `Contracts/Entities/CoreEntities.cs:155` `CrawlConfigurationDto.CustomExtractionRulesJson`.
- Engine reads it: `AuditExecutionEngine.cs:2981`; export reads it: `ExportDatasetReader.cs:667`.

**Required additive change** (fast-track eligible: new optional member, no migration, no rename): add `CustomExtraction` (`string?` — the opaque JSON document, exactly what `CustomDefinitionPayload.Serialize()` / `serializeDefinitionPayload()` emit) to `AuditConfigurationWire`, `ConfigurationCreateRequest`, `ConfigurationUpdateRequest` and the TS mirrors, and map it in `ProjectWireMapper` (read near :122-160, write near :701-718) to/from `CustomExtractionRulesJson`.

**Recommendation:** D-053 already grants WP-12-18 the V2 `Api/Controllers` seam; the orchestrator should also grant 18 the `src/frontend/src/contracts/api/projects.ts` mirror (and confirm the C# wire record) so the additive member lands in the wiring wave rather than a separate serialized amendment. I did **not** touch either contract surface.

### 4.3 UI-04 tab swap + test route

- `src/surfaces/project/editorPanels.tsx:995` `ExtractionPanel` is still the disabled placeholder. Swap it for
  `<ExtractionConfigPanel value={value.customExtraction} onChange={(next) => onChange({ ...value, customExtraction: next })} onTestRule={...} />`
  and extend `ConfigurationFormValue` (`surfaces/project/configurationModel.ts`) with `customExtraction: CustomDefinitionFormValue` + `configurationFromWire`/`configurationToCreateRequest`/`configurationToUpdateRequest` (serialize with `serializeDefinitionPayload`, parse with `parseDefinitionPayload`). **These two `surfaces/project` files are outside both my and WP-12-18's `owned_paths`** — orchestrator plan correction needed (§4.6).
- Single-URL test route (18's Api seam): `POST api/tools/custom-rule-test` (or extend `analysis.single-page`) → `CustomRulePreview.PreviewExtractionAsync/PreviewSearchAsync/PreviewSnippetAsync`. The panel already injects `onTestRule` and renders values + diagnostics.

### 4.4 UI-16 mounting (18's `surfaces/specialist/index.ts`)

Add `export * from './extraction';` and mount `CustomExtractionExplorer`, `CustomSearchExplorer`, `SnippetResultsSurface` in the UI-16 report nav. Pass `configuredRules={payload.rules}` (from the configuration form) so columns use configured types; the surfaces infer types when it is omitted.

### 4.5 UI-19 mounting + dynamic columns

- Query builder: `dynamicColumnFields(columns)` → `QueryFieldDef[]`; the locked `grid/queryBuilder.extractionField/snippetField` naming is preserved. `CustomExtractionExplorer`/`SnippetResultsSurface` already expose `extractionQueryFields`/`snippetQueryFields` and `extractionExportColumns`/`snippetExportColumns`.
- Finder: the existing `tools/picker/SelectorPicker` can reuse `SelectorRuleBuilder`'s `selectionToRule`/`captureSelection`; `tools/**` and `tools/QueryBuilderTool.tsx` are outside both our `owned_paths` (§4.6).

### 4.6 Owned-path gaps for the wiring wave (Tier-2, orchestrator)

WP-12-18's `owned_paths` do not include `src/surfaces/project/editorPanels.tsx` + `configurationModel.ts` (UI-04), `src/tools/QueryBuilderTool.tsx` + `src/tools/picker/*` (UI-19), or `src/surfaces/explorers/UrlExplorer.tsx` (UI-13 dynamic columns). Its deliverables name all of these. Recommend a plan correction granting 18 those paths (or a follow-up workpiece).

---

## 5. Tier-2 discoveries (baseline-preserving defaults applied)

1. **Export reader only parses the bare-array payload.** `ExportDatasetReader.LoadExtractionRulesAsync` (:667) does `Deserialize<List<CustomExtractionRule>>`. `CustomDefinitionPayload.Serialize()` therefore emits the **baseline bare array** when the payload is rules-only, so rules-only configurations keep typed export columns. A payload that also carries search items/snippets emits the object document, which the export reader silently drops (`JsonException` → `[]`); export columns are still produced from observed rules but typed `text`. Recommend 18 switch that reader to `CustomDefinitionPayload.Parse` (engine-owned parser) — no contract/migration change.
2. **Per-audit options vs DI singletons.** `CustomExtractionOptions`/`CustomSearchOptions`/`JsSnippetOptions` are records; the pipeline merges payload settings onto the DI defaults, so unconfigured bounds reproduce the documented baseline exactly.
3. **`CustomExtractionSource.Auto` baseline** is rendered-when-available-else-raw, matching the predecessor's documented behaviour and §7.9 "in rendering mode they run against the post-render DOM".
4. **`CustomDefinitionPayload.ToSearchOptions`/`ToSnippetOptions`** remain as convenience helpers; the pipeline uses the `Merge*` variants.

No Tier-1 safety/negative-requirement change was found: the custom family is pure offline analysis (no network, no identity dimensions), the snippet sandbox keeps CLR interop disabled and `cf.loadScript` local-only (exclusion E1), and all evaluation is time-/statement-/row-bounded.

---

## 6. Verification (exact commands, exit 0)

```
$env:CF_AGENT_ID='cf-wp-12-07'; cd E:\Crawlforge\app
dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~Custom
=> Passed! - Failed: 0, Passed: 109, Skipped: 0, Total: 109   [exit 0]

cd E:\Crawlforge\app\src\frontend && npm run build
=> ✓ 1622 modules transformed. ✓ built in 988ms                  [exit 0]
```

Frontend suites (not a `verification_commands` entry, run with the existing toolchain):

```
cd E:\Crawlforge\app\src\frontend; npx vitest run ../../tests/frontend/extraction
=> Test Files 5 passed (5); Tests 48 passed (48)
```

Typecheck: `npm run typecheck` in `src/frontend` and in `tests/frontend` report **zero** errors in any `surfaces/specialist/extraction/*` or `tests/frontend/extraction/*` file (the only remaining errors are other agents' in-progress `src/graphs/VisualizationWorkbench.tsx` / `src/surfaces/comparison/*`).

Ownership: `git status` shows writes only under the four `owned_paths` (plus the predecessor's `Custom/` edits). During the build, `CrawlForge.Audit/Scoring/*` (cf-wp-12-09) and `surfaces/comparison/*` (cf-wp-12-09) were intermittently mid-edit; those transient failures were retried and are not this workpiece's defect. No full-solution build, no fixture harness, no app launch, no `npm install`.

## 7. `done_when` status (not claimed)

The V2W gate proof (extraction rule in UI-04 → dynamic column in UI-13 from the rendered DOM of `/pages/js-content.html`; custom search finds the injected text; a snippet column; the Finder picker sends a selector into a new rule; exports include the columns) requires WP-12-18's wiring of §4.1–§4.5. All engine + component + test prerequisites are in place and green.
