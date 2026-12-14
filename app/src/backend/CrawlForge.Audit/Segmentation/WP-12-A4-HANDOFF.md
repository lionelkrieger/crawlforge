# WP-12-A4 handoff — Saved-View-Backed SegmentWire + Segments Route + Engine Binding (UI-06)

| Field | Value |
|---|---|
| Workpiece | `WP-12-A4` (phase-12, wave-12-V2A4) |
| Builder | `cf-wp-12-a4` (standard tier, D-060; model `longcat / LongCat-2.5-Preview`) |
| Status reported to lead | **verified** (engine + contract + route + tests green; `done_when`'s UI-06 walk is WP-12-18's at the V2W gate) |
| Report date | 2026-12-14 |
| Authority | D-060 (owner Lionel, 2026-12-14); architecture `06-frontend-shell-and-ui/02-virtualization-and-explorers.md` §8.7; `04-audit-and-analysis-engine/01-pipeline-and-content-scoping.md` §7.6 |
| Contract change | **additive only, no migration** (`additive_only: true, schema_migration: false`) |

---

## 1. What landed (all inside `owned_paths`)

### 1.1 `CrawlForge.Contracts` — locked SegmentWire DTO

New file `app/src/backend/CrawlForge.Contracts/Audit/SegmentContracts.cs`. No existing member changed.

| Type | Members |
|---|---|
| `SegmentWireCatalog` | `SourceKindRules="rules"`, `SourceKindSavedQuery="savedquery"`, `SourceKinds`, `RuleKinds` (pathpattern, regex, host, queryparameter, pathdepth, statusclass, indexable), `SavedViewSurface="segments"`, `SavedQuerySurface="query-builder"` |
| `SegmentRuleWire` | `Kind`, `Value`, `Negate`, `CaseSensitive` |
| `SegmentRuleTreeWire` | `Include`, `Exclude` |
| `SegmentWire` | `Id`, `Name`, `SourceKind`, `RuleTree`, `SavedQueryId`, `Count`, `CreatedAt`, `UpdatedAt` |
| `SegmentCreateRequest` | `Name`, `RuleTree?`, `SavedQueryId?` |
| `SegmentUpdateRequest` | `Id`, `Name?`, `RuleTree?`, `SavedQueryId?` |

REST JSON (real capture `captured/wp12-a4-segment-wire.json`):

```json
{
  "id": "5",
  "name": "HTML pages",
  "sourceKind": "rules",
  "ruleTree": {
    "include": [ { "kind": "pathpattern", "value": "/pages/*.html", "negate": false, "caseSensitive": false } ],
    "exclude": []
  },
  "savedQueryId": null,
  "count": 2,
  "createdAt": "2026-12-14T14:57:35.5493235+00:00",
  "updatedAt": "2026-12-14T14:57:35.5493235+00:00"
}
```

`count` is **audit-scoped**: `GET /api/segments?auditId={id}` evaluates the persisted
definition over that audit's stored URL records and returns the member URL count;
without `auditId` it is `0`. The segment definition itself is a global saved row.

### 1.2 Route catalog (C# + frontend `routes.ts`)

`app/src/frontend/src/contracts/api/routes.ts` (append-only; no existing entry
reformatted or reordered). C# route = the new `SegmentsController` `[Route("api/segments")]`.

| Key | Method | Path | Group | Additive | Enveloped |
|---|---|---|---|---|---|
| `segments.list` | GET | `/api/segments` | `segments` | true | true |
| `segments.create` | POST | `/api/segments` | `segments` | true | true |
| `segments.update` | PUT | `/api/segments` | `segments` | true | true |
| `segments.delete` | DELETE | `/api/segments` | `segments` | true | true |

Catalog totals move 111 → **115 operations**, 91 → **92 groups** (additive 40 → 44).
`contracts-map.ts` binds `segments.list → readonly Segment[]`, `segments.create → Segment`,
`segments.update → Segment`, `segments.delete → DeletionConfirmation`; `index.ts` re-exports
`segments.ts`.

### 1.3 `SegmentsController` (new file, `CrawlForge.Api/Controllers`)

`api/segments`, derived from `ApiControllerBase`, conventions copied from `QueriesController`:

- `GET /api/segments` — `search`, `auditId`, `offset`, `limit`, `sort` (`id`/`name`), `order`; `OkEnvelope` + `PaginationMetadata`.
- `POST /api/segments` — `SegmentCreateRequest`; validates name, rule tree (`SegmentEvaluator.ValidateRule`: unknown kind, empty value, bad regex, bad depth, bad status/indexable), and the optional `savedQueryId` reference (must be an existing `query-builder` saved view); `CreatedEnvelope`.
- `PUT /api/segments` — `SegmentUpdateRequest`, id in body; null members preserve the stored value; `NotFoundError` for an unknown/non-segment row.
- `DELETE /api/segments?id={id}` — id in query; `DeletionConfirmationWire`; sibling 404 envelope.
- Storage: `saved_views` rows with `TargetSurface = "segments"`; `FilterJson` carries the rule
  tree; timestamps live in the `ApiSurfaceMetadataStore` sidecar section **`segments`**
  (`application_settings.ui_preferences_json` → `apiSurface`). **No new table/column/migration.**

### 1.4 Engine binding (`CrawlForge.Audit/Segmentation`)

| File | Contents |
|---|---|
| `SavedViewSegmentStore.cs` (new) | `PersistedSegment(Id, Definition, SavedQueryId)`; `ListAsync`/`GetAsync`/`CreateAsync`/`UpdateAsync`/`DeleteAsync`; `CountMembersAsync(auditId)` loads the audit's `url_records` and runs the real `SegmentEvaluator.Evaluate` + `SegmentEvaluator.Aggregate` → member count per segment key; `ToPersisted(SavedViewDto)` parses `filter_json`. |
| `SegmentCandidateFactory.cs` (edited) | `FromUrlRecord` now projects the **literal absolute path** (`/pages/one.html`) into `SegmentCandidate.Path` instead of the template pattern (`/pages/*`); added `RawPath`. See §3 T2. |

`filter_json` document (camelCase):

```json
{ "savedQueryId": null, "include": [ { "kind": "pathpattern", "value": "/pages/*.html", "negate": false, "caseSensitive": false } ], "exclude": [] }
```

The in-memory `SegmentStore` is **unchanged** and still the unit-test surface.

### 1.5 Tests

| Suite | File | Result |
|---|---|---|
| Contracts | `tests/CrawlForge.Contracts.Tests/FrontendMirrorParityTests.cs` (+`SegmentWireMirrorMatchesTheLockedCatalog`) | 94/0 |
| Contract conformance | `tests/CrawlForge.ContractConformance.Tests/SegmentWireConformanceTests.cs` (5 tests) | 5/0 |
| Frontend | `tests/frontend/segments/segments.test.ts` (7 tests) | 7/0 |
| Audit regression | `tests/CrawlForge.Audit.Tests` `--filter ~Templates|~Segmentation` | 81/0 |

`SegmentWireConformanceTests` (real live backend, real `saved_views` table):

1. `PersistedSegment_ReachesTheRealRouteWire` — exact produced member set + the frontend mirror declares every member.
2. `PersistedPagesRule_EvaluatesToMemberCount` — **a persisted segment containing `/pages/*.html`
   evaluates to the correct member count (2 of 4 URLs)** over a synthetic audit's real
   `url_records`; the row is asserted to be `target_surface='segments'` with the rule tree in
   `filter_json`, and to be absent from `/api/queries`.
3. `SegmentCrud_RoundTripsThroughRealRoutes` — create (with `savedQueryId` provenance →
   `sourceKind: "savedquery"`), rename + replace rules, delete, 404, timestamps.
4. `Validation_RejectsBadRuleTrees` — missing name/tree, unknown kind, bad regex, bad depth,
   unknown saved query, missing/unknown id.
5. `SegmentRuleKindMirror_MatchesEngineVocabulary` — the TS source-kind / rule-kind catalogs
   match `SegmentWireCatalog` and the engine `SegmentRuleKind` wire names.

Frontend consumer (`tests/frontend/segments`): the real producer JSON is fed through
`isSegment`/`isSegmentArray` and through the real typed client (`segments.list`,
`segments.create`), asserting the URL/query/body round-trip.

---

## 2. Verification (from `E:\Crawlforge\app`, `CF_AGENT_ID=cf-wp-12-a4`)

| Command | Result |
|---|---|
| `dotnet test tests/CrawlForge.Contracts.Tests` | **Passed! Failed: 0, Passed: 94, Skipped: 0** |
| `dotnet test tests/CrawlForge.ContractConformance.Tests --filter FullyQualifiedName~Segment` | **Passed! Failed: 0, Passed: 5, Skipped: 0** |
| `dotnet build CrawlForge.sln -c Debug` | **Build succeeded. 0 Warning(s) 0 Error(s)** |
| `cd src/frontend && npm run build` | **exit 0** |
| `cd src/frontend && npx vitest run ../../tests/frontend/segments` | **Test Files 1 passed; Tests 7 passed** |
| `npm run typecheck` (extra) | exit 0 |
| governance analyzer `--root app/src --fail-on-violation` | **filesScanned 889, violations [], passed true, exit 0** |
| full `tests/CrawlForge.ContractConformance.Tests` (extra) | 156 passed / 1 failed / 8 skipped — the one failure is the pre-existing `McpWireConformanceTests.ToolCall_RunScheduleNow_ConformantContent` schedule no-overlap race; it **passes in isolation** (re-run 1/0) and is unrelated to segments |

---

## 3. Discoveries

**T1 — Tier-2 (unowned seam, not written): `app/tests/frontend/contracts/routes.test.ts`
hardcodes the old catalog totals.** The file is **outside WP-12-A4's `owned_paths`** (the
YAML grants `app/tests/frontend/segments/` only; WP-11-A1's amendment owned
`app/tests/frontend/contracts/`). Adding the four additive route entries makes its
runtime assertions fail (`npx vitest run ../../tests/frontend/contracts` → 3 failed /
74 passed):

```
mirrors every additive operation verbatim   expected length 40, got 44
groups operations into exactly 91 spec rows expected 41 to be 40
(expands to exactly 111 unique method+path operations also fails)
```

Exact mechanical fix when the orchestrator grants the path (or routes it to the owner):
`111 → 115` (two assertions + test title), `40 → 44` (additive ops), `91 → 92` (groups),
`additiveGroups 40 → 41`, and append the four operations to `ADDITIVE_OPERATIONS`:
`GET /api/segments`, `POST /api/segments`, `PUT /api/segments`, `DELETE /api/segments`.
I did **not** write there. Everything inside `owned_paths` is green.

**T2 — Tier-2 (engine semantics, changed inside `owned_paths`): segment path-pattern rules
now match the literal URL path.** `SegmentCandidateFactory.FromUrlRecord` previously set
`SegmentCandidate.Path` to the **template pattern** (`/pages/*`), so a rule such as
`/pages/*.html` could never match (the collapsed pattern does not end in `.html`). The
workpiece's `done_when` requires `/pages/*.html` to evaluate correctly, so the factory now
uses the literal absolute path (query/depth still come from `UrlPathPattern`; non-http URLs
fall back to the pattern). WP-12-05's engine tests still pass 81/0 (the `/pages/*` rule
matches both the pattern and the literal path). Recorded because it changes the engine's
candidate-path semantics and WP-12-18 should know.

**T3 — Tier-2 (design, additive): "source rule tree OR saved-query id".** The engine's
`SegmentDefinition` evaluates include/exclude rules; the query-builder rule tree
(`group`/`condition`) is a different shape with no translator in the engine. A segment
therefore always persists its materialized rule tree; `savedQueryId` is optional
**provenance** and `sourceKind` is `savedquery` when it is set. A create request with a
`savedQueryId` but no `ruleTree` is rejected (validation). If the owner wants pure
query-backed segments, that needs a query→segment translator (a follow-up).

**T4 — pre-existing flake (not mine):** `McpWireConformanceTests.ToolCall_RunScheduleNow_ConformantContent`
fails only in the full-suite run ("Schedule 1 already has an active run (no overlap)");
passes in isolation. Same no-overlap conflict already documented for `schedules.runNow` in
`RestEnvelopeConformanceTests`.

---

## 4. What WP-12-18 must bind (UI-06 + UI-11…UI-16 picker)

Nothing is mounted by A4 (UI mounting is WP-12-18's seam). Consume:

- **Types**: `app/src/frontend/src/contracts/api/segments.ts` — `Segment`, `SegmentRule`,
  `SegmentRuleTree`, `SegmentCreateRequest`, `SegmentUpdateRequest`, `SegmentListQuery`,
  guards `isSegment` / `isSegmentArray`, vocabularies `SEGMENT_RULE_KIND_WIRE_VALUES` /
  `SEGMENT_SOURCE_KIND_WIRE_VALUES`.
- **Routes** (typed client `api.request(...)`):
  - list/picker: `segments.list` with `{ query: { auditId, limit, search? } }` →
    `ApiEnvelope<readonly Segment[]>`; each row carries `id`, `name`, `count` (member URL
    count for that audit), `ruleTree`, `sourceKind`, `savedQueryId`, timestamps.
  - create: `segments.create` `{ body: SegmentCreateRequest }`.
  - update: `segments.update` `{ body: SegmentUpdateRequest }` (id in body; null preserves).
  - delete: `segments.delete` `{ query: { id } }`.
- **UI-06 Project › Segments**: CRUD surface over the four routes (list + name search +
  create/edit/delete). `ProjectViews.tsx` is WP-12-18's.
- **UI-11…UI-16 segment picker**: fetch `segments.list` with the current `auditId`; render
  `name (count)`; send the selected segment's `ruleTree` (or `id`) to the report surfaces.
  The backend already computes `count`; the surfaces filter by the rule tree.
- **Engine site pass** (still WP-12-05's/18's wiring, not A4): `SegmentSiteAnalyzer` +
  `SegmentStore`/`SavedViewSegmentStore` must be registered in `Host/Composition` and invoked
  in `Host/Execution` for `segment.membership` / `segment.summary` findings. A4 only binds
  the persisted store and the REST counts; it does not register DI or run the site pass.
- `SegmentEvaluator` is **not** registered in DI; `SegmentsController` constructs its own
  (via `SavedViewSegmentStore`). If 18 registers it, the controller can be simplified, but it
  is not required.

---

## 5. Boundaries respected

- Writes only inside: `CrawlForge.Contracts/` (new `Audit/SegmentContracts.cs`),
  `CrawlForge.Audit/Segmentation/` (new `SavedViewSegmentStore.cs`, edited
  `SegmentCandidateFactory.cs`, this handoff), `CrawlForge.Api/Controllers/` (new
  `SegmentsController.cs`), `frontend/src/contracts/api/` (new `segments.ts`, edited
  `routes.ts`, `contracts-map.ts`, `index.ts`), `tests/CrawlForge.Contracts.Tests/`,
  `tests/CrawlForge.ContractConformance.Tests/`, `tests/frontend/segments/`.
- **No WP-12-18 file touched**: `SemanticsController`, `ConfigurationsController`,
  `ProjectWireContracts`/`ProjectWireMapper`, `Host/Execution/*`, `Host/Composition/*`,
  `Audit/Security/*`, `Audit/Pipeline/*`, `frontend/src/shell/*`, `surfaces/project/*`,
  `surfaces/explorers/*`, `graphs/*`, `contracts/api/projects.ts` are unchanged by me
  (`git status` shows them modified only by the concurrent WP-12-18 session).
- No edit to `architecture/`, `audit-work/register/`, `buildplan/`, `audit-work/decisions-log.md`.
- No workpiece status edit, no contract re-lock, no commit, no `npm install`, no app launch,
  no ports 9222/9223/47311 touched. `CF_AGENT_ID=cf-wp-12-a4` for every `dotnet` invocation;
  `dotnet --version` = 10.0.404.
