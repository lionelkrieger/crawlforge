# WP-11-A2 — Consent-state schema v7 + additive `consentStates` carrier

**Builder:** cf-wp-11-a1 · **Wave:** 11A0b (serialized, `schema_migration: TRUE`) · **Owner ruling:** D-029 option (a)
**Spec:** architecture 04/06 §14.2.1 (consent states none/accepted/rejected, platform selectors, ~20-URL multi-state sampling)
**Status:** CODE-COMPLETE — awaiting lead build/test verification.

## Commits (per item)

| Item | Hash | Subject |
|---|---|---|
| 1 | `dee403f` | schema v7 `consent_states_json` migration (D-029) |
| 2 | `c5115b1` | additive `consentStates` wire member + persistence (D-029) |
| 3 | `4f7caf0` | consent-state wire conformance through real routes (D-029) |

Cross-ref WP-11-A1 (accepted, ledger `43cd7f9`): A `e8df8a3`, B `a5b6085`, C `a9e8c2c`, D `c7c850a`, report `b360955`.

---

## Item 1 — Schema v7 migration (`dee403f`)

Additive **NULLABLE** `consent_states_json` (`LogicalType.Json`) on **both** `projects` and `crawl_configurations`, applied by a **new ledger version 7** (`consent-state-columns`). No existing column altered; `beacon_patterns_json` untouched.

### Migration design (v6 precedent)
- Provider-agnostic `AddColumnOperation` rendered per dialect (Sqlite `TEXT`, MySql `JSON`) — same mechanism as v5 capture-mode / v6 render-browser; **no dialect edits** needed.
- A **new** version is required because existing databases already record v1–6 in `schema_migrations`; fresh databases apply v7 sequentially after v6. `SchemaCatalog.LatestVersion` auto-derives from `Migrations[^1].Version` → **7** (no hardcoded version anywhere in the migration tests).
- The version-3 FK-rebuild shape (`BuildAdditiveVersionTables`) **deliberately excludes** the new column (WP-10-A1 lesson); only `BuildAllTables` merges it into the final catalog shape.

### Files
- [SchemaCatalog.Additive.cs:423](app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.Additive.cs#L423) — `BuildConsentStateColumns()`: `consent_states_json` Json nullable on `projects` + `crawl_configurations`.
- [SchemaCatalog.cs:93](app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.cs#L93) — `ConsentStateColumnsByTable` property; [:135](app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.cs#L135) lazy; [:212](app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.cs#L212) `BuildAllTables` merge.
- [SchemaCatalog.Migrations.cs:131](app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.Migrations.cs#L131) — `MigrationDefinition(7, "consent-state-columns", consentStateOperations)` (2 `AddColumnOperation`s).
- [CoreEntities.cs:112](app/src/backend/CrawlForge.Contracts/Entities/CoreEntities.cs#L112) — `[AdditiveMember] string? ConsentStatesJson` on `ProjectDto`; [:237](app/src/backend/CrawlForge.Contracts/Entities/CoreEntities.cs#L237) on `CrawlConfigurationDto`.

### Column mapping — no repository edit (not owned)
`ConsentStatesJson` auto-maps to `consent_states_json` via `EntityMap.ToColumnName` snake_case (EntityMapping.cs:105), exactly like `BeaconPatternsJson`. `EntityMap<TDto>.Build()` (EntityMapping.cs:303) derives columns purely from DTO public properties by reflection — **no `SchemaNames` override and no `CrawlForge.Data.Repositories` change required**. The repository persists the raw JSON string into the v7 column.

### Tests — [ConsentStateMigrationTests.cs](app/tests/CrawlForge.Data.Migrations.Tests/ConsentStateMigrationTests.cs) (new)
- [:34](app/tests/CrawlForge.Data.Migrations.Tests/ConsentStateMigrationTests.cs#L34) `Catalog_Version7_AddsNullableConsentStatesJsonToBothParents` — v7 name, both tables, Json nullable, AllTables merge, v3-shape exclusion, exactly 2 AddColumnOperations.
- [:64](app/tests/CrawlForge.Data.Migrations.Tests/ConsentStateMigrationTests.cs#L64) `Sqlite_Migrate_CreatesNullableConsentStatesJsonOnBothTables`.
- [:80](app/tests/CrawlForge.Data.Migrations.Tests/ConsentStateMigrationTests.cs#L80) `Sqlite_DoubleApply_ConsentColumnIsIdempotentNoOp` (criterion #9).
- [:99](app/tests/CrawlForge.Data.Migrations.Tests/ConsentStateMigrationTests.cs#L99) `Sqlite_IncrementalV6ThenV7_AddsConsentColumn` (existing-ledger path).
- [:152](app/tests/CrawlForge.Data.Migrations.Tests/ConsentStateMigrationTests.cs#L152) `LiveMySql_ConsentStatesJson_AddedNullableAndIdempotent` — `[LiveMySqlFact]`, gated on `CF_MYSQL_TEST_HOST`, scratch DB, `information_schema` nullable check + idempotent re-run.
- [AdditivePolicyTests.cs:124](app/tests/CrawlForge.Contracts.Tests/AdditivePolicyTests.cs#L124) `ConsentStateDefinitionsUseTheNewSchemaV7Column` — both DTO members coexist with `BeaconPatternsJson`; baseline null.

---

## Item 2 — Additive `consentStates` wire member (`c5115b1`)

`ConsentSettingsWire` gains optional `ConsentStates`; persisted to the v7 column on **both** project PUT and configuration create/update (A3 `beaconPatterns` pattern). **Absent/null PRESERVES stored** (D-029 carrier semantics — differs from `beaconPatterns` null-clears). `beaconPatterns` member + `beacon_patterns_json` untouched.

### Wire shape
- [ProjectWireContracts.cs:79](app/src/backend/CrawlForge.Api/Controllers/ProjectWireContracts.cs#L79) — `ConsentSettingsWire(..., ConsentStatesWire? ConsentStates = null)`.
- [:95](app/src/backend/CrawlForge.Api/Controllers/ProjectWireContracts.cs#L95) — `ConsentStatesWire(IReadOnlyList<string> States, IReadOnlyList<ConsentPlatformSelectorWire>? PlatformSelectors = null, int? SampleSize = null, bool? SampleEveryUrl = null)`.
- [:105](app/src/backend/CrawlForge.Api/Controllers/ProjectWireContracts.cs#L105) — `ConsentPlatformSelectorWire(string Platform, string? AcceptSelector = null, string? RejectSelector = null)`.
- [ConsentStateTokens.cs:10](app/src/backend/CrawlForge.Contracts/Constants/ConsentStateTokens.cs#L10) — locked vocabulary `none`/`accepted`/`rejected` (+ `All`).

### Persistence + projection
- [ProjectWireMapper.cs:291](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L291) — `ToConsent(..., string? consentStatesJson)` projects the column back (call sites: project read :80, configuration read :158).
- [:306](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L306) `SerializeConsentStates` (camelCase document, only provided knobs written); [:341](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L341) `DeserializeConsentStates` (malformed → null, baseline-preserving).
- ApplyExtensions consent blocks: project [:510](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L510)/[:518](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L518); configuration [:580](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L580)/[:588](app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs#L588) — `consent.ConsentStates is not null ? Serialize : stored` (null preserves).

### Validation
- [ApiControllerBase.cs:165](app/src/backend/CrawlForge.Api/Controllers/ApiControllerBase.cs#L165) — `ValidateConsentStates`: ≥1 locked token, `sampleSize ≥ 1`, non-empty platform; field paths `consent.consentStates.*`.
- Wired: [ConfigurationsController.cs:313](app/src/backend/CrawlForge.Api/Controllers/ConfigurationsController.cs#L313) (update) + [:384](app/src/backend/CrawlForge.Api/Controllers/ConfigurationsController.cs#L384) (create); [ProjectsController.cs:160](app/src/backend/CrawlForge.Api/Controllers/ProjectsController.cs#L160) (update).

### TS mirror
- [projects.ts:126](app/src/frontend/src/contracts/api/projects.ts#L126) `ConsentSettings.consentStates`; [:135](app/src/frontend/src/contracts/api/projects.ts#L135) `ConsentStates`; [:147](app/src/frontend/src/contracts/api/projects.ts#L147) `ConsentPlatformSelector`.
- [vocabulary.ts:141](app/src/frontend/src/contracts/api/vocabulary.ts#L141) `CONSENT_STATE_WIRE_VALUES`; [:147](app/src/frontend/src/contracts/api/vocabulary.ts#L147) `isConsentStateWire`.

### Parity / additive / guard tests
- [FrontendMirrorParityTests.cs:199](app/tests/CrawlForge.Contracts.Tests/FrontendMirrorParityTests.cs#L199) `ConsentStateMirrorMatchesTheBackendVocabulary` (TS == `ConsentStateTokens.All`); [:207](app/tests/CrawlForge.Contracts.Tests/FrontendMirrorParityTests.cs#L207) `ConsentSettingsWireShapeCarriesTheAdditiveConsentStates`.
- [vocabulary.test.ts](app/src/frontend/src/contracts/api/vocabulary.test.ts) — `accepts the additive consent-state definitions (§14.2.1, WP-11-A2)` guard (tokens, create/update consent carrier, null preserves).

---

## Item 3 — Conformance through real routes (`4f7caf0`)

[ConsentStateConfigWireConformanceTests.cs](app/tests/CrawlForge.ContractConformance.Tests/ConsentStateConfigWireConformanceTests.cs) (new, `LiveBackendCollection`): real POST/PUT → `ApplyExtensions` → repository → v7 column on both parents, verified via `SqlRepository<CrawlConfigurationDto>`/`<ProjectDto>` and the real GET projection. `startUrls` required on config create (A3 fix `a8c9a7c`).

| Test | Proof |
|---|---|
| `ConfigurationCreate_PersistsConsentStates_RoundTripsThroughRealRoute` | create + GET round-trip (states/selectors/sampleSize/sampleEveryUrl); stored `consent_states_json` |
| `ConfigurationUpdate_ReplacesConsentStates_AndAbsentOrNullPreservesStored` | present replaces; absent consent / absent member / **null member** all preserve |
| `ProjectUpdate_PersistsConsentStates_RoundTripsThroughRealRoute` | project PUT + GET; stored `projects.consent_states_json`; absent preserves |
| `ConfigurationCreate_RejectsInvalidConsentStates` | unknown token / empty states / sampleSize 0 → 400 `validation` + fieldErrors |
| `ProjectUpdate_RejectsInvalidConsentStates_AndPreservesStored` | 400 leaves stored unchanged |
| `BeaconPatternsAndConsentStates_CoexistIndependently` | both columns populated; updating consentStates leaves `beacon_patterns_json` untouched |

**Payload inventory:** [payload-inventory.json](app/tests/CrawlForge.ContractConformance.Tests/inventory/payload-inventory.json) — consent-state coverage refs added to `projects.get`, `projects.update`, `configurations.create`, `configurations.get`, `configurations.update` (all resolve to real `[Fact]` methods; operation/group counts unchanged → `RestInventoryMatchesFrozenCatalog` unaffected).

---

## Test inventory (new/extended)

- **Data.Migrations.Tests:** `ConsentStateMigrationTests` (4 Sqlite/catalog facts) + `LiveMySqlConsentStateMigrationTests` (1 gated MySql fact). Existing generic `MigrationApplyTests`/`SchemaCoverageTests` are catalog-driven (`LatestVersion`) → automatically exercise v7.
- **Contracts.Tests:** `AdditivePolicyTests.ConsentStateDefinitionsUseTheNewSchemaV7Column`; `FrontendMirrorParityTests.ConsentStateMirrorMatchesTheBackendVocabulary` + `ConsentSettingsWireShapeCarriesTheAdditiveConsentStates`.
- **ContractConformance.Tests:** `ConsentStateConfigWireConformanceTests` (6 facts) + inventory coverage refs.
- **Frontend (vitest):** `vocabulary.test.ts` consent-states guard.

## Discoveries / notes for lead

1. **No repository/dialect edits needed.** `EntityMap<TDto>.Build()` reflects DTO properties → snake_case columns; `ConsentStatesJson` auto-maps like `BeaconPatternsJson`. `AddColumnOperation` renders generically per dialect (v5/v6 precedent). Owned-path boundary respected (`CrawlForge.Data.Repositories`, `Data.Sqlite`, `Data.MySql` untouched).
2. **Carrier semantics differ from A3 beaconPatterns:** `consentStates` absent **or null** preserves stored (D-029); `beaconPatterns` null-clears. Locked in `ConfigurationUpdate_ReplacesConsentStates_AndAbsentOrNullPreservesStored`.
3. **`beacon_patterns_json` is a locked JSON array** consumed by `MarTechOptions.ParseBeacons`; the new consent-state document rides its own column (object wrapper would break the array consumer). Coexistence proven.
4. **Migration tests use `LatestVersion` dynamically** — no hardcoded 6; v7 does not break `DoubleApplyIsIdenticalNoOp` / `IncrementalApplyConvergesToFullCatalog` / `EveryTableMatchesCatalogColumns`. `FirstRunSeedingTests` `Assert.Equal(6, properties.Count)` is seeding-property count, unrelated to schema version.
5. **Working-tree hygiene:** untracked `fixture-acceptance/results/20261127T*` are not mine — left untouched. `vocabulary.test.ts` click-discovery test was lead-normalized (committed `43cd7f9`); my consent-states guard was added on top of the current disk content.

## Verification requested from lead

Solution build (0/0); **Data.Migrations.Tests** (incl. gated MySql if `CF_MYSQL_TEST_HOST` set); Contracts.Tests; **full ContractConformance** (incl. `ConsentStateConfigWireConformanceTests` + `PayloadInventoryTests`); frontend typecheck + build + guards; both checkers. Return any errors verbatim.
