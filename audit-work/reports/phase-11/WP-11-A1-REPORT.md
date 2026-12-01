# WP-11-A1 — Phase-11 contract amendment (wave-11A0) — builder report

**Builder:** cf-wp-11-a1 · **Workpiece:** WP-11-A1 (runs alone) · **Owner decision:** D-028 (items R1–R4)
**Brief:** `audit-work/coordination/prompt-05-wp-11-a1.md`
**Scope:** additive-only contract amendment. No member renamed/renumbered, no schema migration, no producer logic.
**Division of labour:** builder writes code via file tools and commits; **lead runs every build/test/typecheck**. No audits/fixture runs/app launches were started by this session.

## Commits (one per item, prefix `WP-11-A1:`)

| Item | Hash | Subject |
|---|---|---|
| A | `e8df8a3` | DiscoverySource.Click enum member (wire `click`) + TS mirror (D-028 R1) |
| B | `a5b6085` | four site-type FindingRuleKeys (D-028 R2) |
| C | `a9e8c2c` | NavigationInventory artifact kind + read route (D-028 R3) |
| D | `c7c850a` | hash-route + click-discovery config carriers (D-028 R4) |

Consent-state definitions (the second half of R4) are **on HOLD** — see *Deferrals*.

## Item A — DiscoverySource.Click (R1)

- `app/src/backend/CrawlForge.Contracts/Enums/CrawlEnums.cs:112` — `Click = 6` appended after `Render = 5`; wire `click` via the lowercase convention (`EnumWireNames.ToWireValue`). Parent values frozen.
- `app/src/frontend/src/contracts/api/vocabulary.ts` — `DISCOVERY_SOURCE_WIRE_VALUES` += `'click'`.
- Tests: `EnumVocabularyTests.DiscoverySourceAppendsClickWithoutMovingParentValues` (new); `DiscoverySourceAppendsRenderWithoutMovingParentValues` length 6→7; `FrontendMirrorParityTests.DiscoverySourceMirrorMatchesTheBackendVocabulary` (+`click` lock); frontend `vocabulary.test.ts` discovery-source guard (7 values).
- `AdditivePolicyTests.AllEnumsUseInt32UnderlyingType` covers `Click` generically — no change needed.

## Item B — site-type FindingRuleKeys (R2)

- `app/src/backend/CrawlForge.Contracts/Constants/FindingRuleKeys.cs:271`–274 — four constants appended (exact wire strings): `SpaHashRoute="spa.hash-route"`, `RedirectClientSide="redirect.client-side"`, `NavigationPostback="navigation.postback"`, `PerformanceViewstateWeight="performance.viewstate-weight"`. Catalog 65→69; existing keys frozen.
- `app/src/frontend/src/contracts/api/vocabulary.ts:308`+ — `FINDING_RULE_KEYS` += the four entries (PascalCase names match the parity test's `.`/`-` split derivation).
- Tests: `EnumVocabularyTests.FindingRuleKeysLockThePhase11SiteTypeKeys` (new); `FindingRuleKeysStayUnique...` count 65→69; frontend `vocabulary.test.ts` rule-key guard 65→69 + four assertions. `FrontendMirrorParityTests.FindingRuleKeysMirrorMatchesTheBackendConstants` is generic (reflection over all constants) — auto-covers the new keys.

## Item C — NavigationInventory kind + read route (R3)

- `app/src/backend/CrawlForge.Contracts/Enums/PlatformEnums.cs:47` — `ContentArtifactKind.NavigationInventory = 5` (wire `navigationinventory`); parent values frozen.
- `app/src/backend/CrawlForge.Contracts/Crawl/RenderingContracts.cs:139` — `sealed record NavigationInventoryRow(string Control, string Reason, string Page)`. **Locked storage shape:** one camelCase JSON array of these rows per URL, written through the content store exactly like the console-log / network-waterfall arrays. The producer is WP-11-02/05; this workpiece delivers the storage kind + read contract only.
- `app/src/backend/CrawlForge.Api/Controllers/AuditArtifactsController.cs:133` — read-only `GET /api/audits/{id}/navigation-inventory` (`audits.getNavigationInventory`). Filters artifacts by `auditId` + `kind=NavigationInventory` through the real repository (enum filter parses case-insensitively to the stored int), pages through **all** matching artifacts (no silent truncation), deserializes each stored array via the canonical camelCase options (`NetworkWaterfallArtifactWriter.JsonOptions`, the same read authority the console-log route uses), concatenates rows, and pages with `offset`/`limit` in the uniform envelope. Unknown audit → identical sibling 404 envelope (`Audit {id} does not exist.`). No writes, no rendering.
- TS mirrors: `vocabulary.ts:183` kind += `navigationinventory`; `audits.ts:318` `NavigationInventoryRow` interface; `routes.ts:152` route entry; `contracts-map.ts:344` `RouteContract<ListQuery, readonly NavigationInventoryRow[], IdParams>`. Route catalog 90→91 groups, 110→111 operations.
- Tests: `NavigationInventoryWireConformanceTests` (new, real write path → real route); `EnumVocabularyTests.ContentArtifactKindAppendsNavigationInventoryWithoutMovingParentValues` (new) + the two existing kind tests length 5→6; `FrontendMirrorParityTests.ContentArtifactKindMirror...` (+lock); frontend `vocabulary.test.ts` artifact-kind guard; `tests/frontend/contracts/routes.test.ts` (+operation, counts 91/40/111); `RestEnvelopeConformanceTests` catalog 110→111 + DrivePlan `ExpectSuccess` case; `PayloadInventoryTests` 110→111 / 90→91; `payload-inventory.json` expectedGroups 91 / expectedOperations 111 + new operation entry with coverage refs.

## Item D — hash-route + click-discovery config carriers (R4, minus consent)

**Persistence investigation (done first).** The carriers ride the EXISTING `crawl_configurations.scope_rules_json` behavior document (API-owned; `CrawlScopeConfigParser.Parse` reads only its named sections and ignores unknown top-level keys — verified at `CrawlScopeConfigParser.cs:126`–134, so the new keys pass scope validation). No new column, no migration, no repurposing of another column. `ProjectDto` has **no** behavior-document column (its additive JSON columns are rewrite/host-mapping/beacon/zone-weights), so these carriers are **configuration-scoped only**; `PUT /api/projects/{id}` does not carry them (the project-level round-trip in the brief belongs to the consent carrier, on hold).

- `app/src/backend/CrawlForge.Api/Controllers/ProjectWireContracts.cs:134` — `ClickDiscoverySettingsWire(bool? Enabled, int? PerPageClickBudget, IReadOnlyList<string>? SafetyExclusions)`, every knob nullable = engine default (mirrors `CaptureSettingsWire`; the producer WP-11-02/05 owns the defaults — the spec §5.6.4 leaves bounds configurable, no fixed number, so none was guessed).
- `ProjectWireContracts.cs:266/310/358` — `bool? HashRouteMode = null` + `ClickDiscoverySettingsWire? ClickDiscovery = null` appended to `AuditConfigurationWire`, `ConfigurationCreateRequest`, `ConfigurationUpdateRequest` (trailing optional params; existing positional constructions in `CrawlForge.Api.Tests` still compile).
- `app/src/backend/CrawlForge.Api/Controllers/ProjectWireMapper.cs:481` — `ApplyExtensions(CrawlConfigurationDto, …)` gains trailing `hashRouteMode`/`clickDiscovery`; merge block at `:547`–566 shallow-merges non-null members into `ScopeRulesJson` (siblings preserved; absent/null preserves stored verbatim; non-null `clickDiscovery` replaces the stored document, absent knobs take defaults). `ToClickDiscovery` projection at `:194`; `ToClickDiscoveryDocument` materializer at `:576`; `ToConfiguration` projects both members back.
- `app/src/backend/CrawlForge.Api/Controllers/ConfigurationsController.cs` — create/update pass the request members through `ApplyExtensions`; `ValidateClickDiscovery` at `:380` (budget ≥ 1 when provided; non-empty exclusion entries) wired into both create and update validation.
- TS mirrors: `projects.ts:192` `ClickDiscoverySettings`; `projects.ts:282` shared `SiteTypeConfigurationFields` base; the three config interfaces extend it. `contracts-map.ts` configuration routes pick up the fields automatically via the shared request/response types.
- Tests: `SiteTypeConfigWireConformanceTests` (new, real create/update/GET routes); `FrontendMirrorParityTests.ConfigurationWireShapesCarryTheAdditiveSiteTypeFields` (new) + updated extends-clause locks; frontend `vocabulary.test.ts` site-type guard; `payload-inventory.json` coverage refs on `configurations.create/get/update`.

**Preservation semantics (binding lead ruling):** absent/null **preserves** the stored value for both new carriers. This deliberately differs from the A3 `beaconPatterns` null-clears convention; documented here and in the wire doc-comments.

## Full new/changed test inventory

**New test files**
- `app/tests/CrawlForge.ContractConformance.Tests/NavigationInventoryWireConformanceTests.cs`
- `app/tests/CrawlForge.ContractConformance.Tests/SiteTypeConfigWireConformanceTests.cs`

**New test methods**
- `EnumVocabularyTests.DiscoverySourceAppendsClickWithoutMovingParentValues`
- `EnumVocabularyTests.FindingRuleKeysLockThePhase11SiteTypeKeys`
- `EnumVocabularyTests.ContentArtifactKindAppendsNavigationInventoryWithoutMovingParentValues`
- `FrontendMirrorParityTests.ConfigurationWireShapesCarryTheAdditiveSiteTypeFields`
- `NavigationInventoryWireConformanceTests.StoredInventory_ReachTheRealRouteWire`
- `NavigationInventoryWireConformanceTests.PagedInventory_RespectsOffsetAndLimit`
- `NavigationInventoryWireConformanceTests.EmptyInventory_ReturnsEmptyPage`
- `NavigationInventoryWireConformanceTests.UnknownAudit_UsesSiblingNotFoundEnvelope`
- `SiteTypeConfigWireConformanceTests.ConfigurationCreate_PersistsSiteTypeCarriers_RoundTripsThroughRealRoute`
- `SiteTypeConfigWireConformanceTests.ConfigurationUpdate_ReplacesCarriers_AndAbsentMemberPreservesStored`
- `SiteTypeConfigWireConformanceTests.ConfigurationCreate_AbsentCarriers_ProjectNull_DefaultOff`
- `SiteTypeConfigWireConformanceTests.ClickDiscovery_InvalidSettings_AreValidationErrors`
- frontend `vocabulary.test.ts`: `accepts hashRouteMode and clickDiscovery on read/create/update (WP-11-A1)`

**Changed test methods / locks**
- `EnumVocabularyTests`: DiscoverySource render test length 6→7; both ContentArtifactKind tests length 5→6; FindingRuleKeys uniqueness count 65→69.
- `FrontendMirrorParityTests`: DiscoverySource mirror (+`click`); ContentArtifactKind mirror (+`navigationinventory`); `ConfigurationWireShapesCarryTheAdditiveCaptureFields` extends-clause locks now include `SiteTypeConfigurationFields`.
- `RestEnvelopeConformanceTests`: catalog count 110→111; DrivePlan `ExpectSuccess` += `audits.getNavigationInventory`.
- `PayloadInventoryTests.RestCatalog_Has89GroupsAnd109Operations`: asserted counts 110→111 / 90→91 (method name kept stale by precedent).
- `tests/frontend/contracts/routes.test.ts`: +`GET /api/audits/{id}/navigation-inventory`; counts 91 groups / 40 additive / 111 operations.
- frontend `vocabulary.test.ts`: discovery sources (+`click`); artifact kinds (+`navigationinventory`); rule keys 65→69 + four assertions.
- `inventory/payload-inventory.json`: expectedGroups 91 / expectedOperations 111; new `audits.getNavigationInventory` operation; coverage refs added to `configurations.create/get/update`.

## Deferrals / discoveries

1. **Consent-state definitions (R4 second half) — HOLD (Tier-2).** No suitable existing JSON column on `projects` or `crawl_configurations` for consent-state definitions (none/accepted/rejected + platform selectors + ~20-URL sampling). Reported to lead; escalated to owner Lionel. Options offered: (a) v7 migration `consent_states_json` (separate serialized workpiece), (b) descope, (c) config-only on `scope_rules_json`. **No code written, no column/migration added, no repurposing of `beacon_patterns_json`** (would break `MarTechOptions.ParseBeacons`). Awaiting owner ruling via lead. `ConsentStateConfigWireConformanceTests` not created.
2. **Site-type carriers are configuration-scoped.** `ProjectDto` lacks a behavior-document column, so the brief's `PUT /api/projects/{id}` round-trip is not applicable to hash-route/click-discovery; it applies to the consent carrier (on hold). Flagged for lead awareness — not a blocker for D-minus-consent.
3. **Brief test-name drift.** The brief referenced a `Wp10A1AdditiveEnumMembersAppendedWithoutRenumbering` test and a `ConfigurationWriteWireMirrorsTheCSharpOptionalMembers` test that do not exist under those names in the current tree. The real enum locks live in `EnumVocabularyTests`; the real configuration-wire parity test is `FrontendMirrorParityTests.ConfigurationWireShapesCarryTheAdditiveCaptureFields`. Updated the real tests accordingly.
4. **Stale initial reads.** Several first file reads returned content that did not match disk (e.g. `EnumVocabularyTests`, `AdditivePolicyTests`, `routes.ts`, `vocabulary.test.ts`, `contracts-map.ts` headers). Every file was re-read immediately before editing and each edit validated against current disk content; all edits applied cleanly and committed content matches the real tree. Flagged in case the lead sees unexpected diffs.

## Tree hygiene

- Staged explicit paths only; one commit per item; no push/force/reset/rebase/amend.
- Untracked fixture-acceptance results (`20261127T*`) and phase-10 logs present in the tree are **not** this workpiece's — left untouched.
- **No `captured/*.json` committed.** `NavigationInventoryWireConformanceTests.StoredInventory_ReachTheRealRouteWire` writes a NEW evidence file `captured/wp11-a1-navigation-inventory.json` when the lead runs it (meaningful new evidence, not drift) — flag for the lead to commit. Running the conformance suite may also regenerate other captured fixtures (drift) — lead to triage.

## Proof commands for the lead (light gate, D-025)

- `dotnet test app/tests/CrawlForge.Contracts.Tests` (CF_AGENT_ID=cf-wp-11-a1)
- `dotnet test app/tests/CrawlForge.ContractConformance.Tests` (spins live backend + scratch DB; fixture site per harness)
- frontend typecheck + vitest (contracts guards) + build
- both checkers
- Full solution build 0 warnings / 0 errors.

**Status:** A/B/C/D-minus-consent code-complete and committed. Consent-state carrier awaiting owner ruling. Lead to run all proofs and return compiler/test errors verbatim for fast fixes.
