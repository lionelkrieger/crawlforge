# WP-12-A3 Handoff — Finding Model Contract Amendment (CR-020/D-019)

Status: **completed** (lead-built serialized amendment, wave-12-V2A, 2026-12-14,
D-052/D-057). Consumers: **WP-12-18** (V2W wiring), the issue explorer (UI-16),
the MCP finding resources. Read together with `WP-12-05-HANDOFF.md`.

## 1. What landed

| Layer | Surface | Shape |
| --- | --- | --- |
| Contract | `FindingDto.BusinessImportance` | additive `int?` (rule's local priority/importance ranking, independent of severity); null = baseline |
| Contract | `FindingDto.RemediationEffort` | additive `FindingRemediationEffort?`; null = baseline |
| Contract | `FindingRemediationEffort` (`Contracts.Enums`) | `Unspecified = 0` (baseline), `Low = 1`, `Medium = 2`, `High = 3`; wire names are lowercase via `EnumWireNames` |
| Contract | `FindingDraft.BusinessImportance` / `.RemediationEffort` | same optional members; an analyzer-supplied value wins over the catalog |
| Schema | migration **v9** `finding-priority-columns` | two `AddColumnOperation`s: `findings.business_importance` and `findings.remediation_effort` (`Int32`, nullable); excluded from the v3 FK-rebuild shape |
| Storage | `SqlRepository<FindingDto>` | reflection mapping (no `SchemaNames` change); round-tripped by the conformance test |
| Producer | `FindingEmitter.ResolvePriority` | draft value ?? catalog `RuleDefinition.Priority`; effort: draft value ?? `FindingPriorityMapping.FromDifficulty(RemediationDifficulty)` |
| Producer | `FindingPriorityMapping` (`Audit/Pipeline`) | catalog difficulty tokens `low`/`medium`/`high` → typed effort; absent/unknown → null |
| Evidence | `FindingEmitter.EnrichEvidence` | **no longer** stamps `priority`/`remediationDifficulty` into `EvidenceJson` (CR-020: typed fields, never free-form JSON); `firstSeenAuditId` unchanged |
| REST wire | `FindingWire` | additive `businessImportance` + `remediationEffort` members (`AuditWireMapper.ToFinding`/`ToFindingDraft`); null = baseline |
| REST query | `GET /api/audits/{id}/findings` | new filters `businessImportance`, `remediationEffort`; new sort fields on the whitelist; unknown values → 400 validation |
| MCP wire | finding resources | automatic: the DTO is serialized by `McpProtocol.JsonOptions` (camelCase, null-omitting, `JsonStringEnumConverter` → PascalCase enum names, unlike REST `EnumWireNames`) |
| Frontend | `contracts/api/audits.ts` | `Finding.businessImportance?/remediationEffort?`, `FindingListQuery` filters, `RemediationEffort` union; parity-locked by `FrontendMirrorParityTests.FindingWireShapeCarriesTheTypedPriorityMembers` |

## 2. WP-12-18 wiring needs (V2W)

1. **Crawl drafts lose the typed values**: `AuditExecutionEngine.RecordCrawlDraftsAsync`
   (Host/Execution) constructs `FindingDto` from `FindingDraft` positionally and
   drops `BusinessImportance`/`RemediationEffort`. Propagate them.
2. **Security findings lose them too**: `SecurityFindingPersistence.ToFindingDto`
   (`Audit/Security`) drops the same members.
3. **Re-audit copy**: `AuditExecutionEngine.CopyExternalBrokenLinkFindingsAsync`
   copies via raw SQL (`category, severity, evidence_json, recommendation_key`);
   add the two typed columns or the values vanish on re-audit.
4. **Direct DTO producers bypass the emitter**: crawler analyzers (broken-link,
   redirect chain, orphans) create `FindingDto` directly, so no catalog stamping
   applies. Decide whether to route them through `FindingEmitter`/`ResolvePriority`
   or stamp at their call sites.
5. **Issue explorer UI (UI-16)**: add the columns and filter controls. The shared
   explorer definition (`surfaces/explorers/coreExplorers.tsx`) and
   `IssueExplorer.tsx` are outside this workpiece's owned paths; the REST query
   surface and the TS query contract are ready.
6. **MCP**: there is no findings-query tool with filter arguments (the 8 MCP tools
   are audit lifecycle/single-page); the typed members ride the finding resource
   JSON. Adding filterable MCP queries would be a separate MCP surface amendment.
7. **Enum casing**: MCP serializes enums PascalCase (`Medium`) while REST uses the
   locked lowercase vocabulary (`medium`). A uniform vocabulary needs a change in
   `McpProtocol.JsonOptions` (outside this workpiece).

## 3. Known pre-existing follow-up (not A3)

`npm run typecheck` in `app/src/frontend` fails on
`src/graphs/VisualizationWorkbench.tsx:157` (`colorMode` is `'status' | 'zone' | 'depth'`
but `LinkGraphSurface` accepts `'status' | 'depth'`). That file was committed by WP-12-15
(9f8879a) and is outside WP-12-A3's owned paths; `npm run build` (the wave-gate command)
passes. Routed for the V2W gate / a WP-12-15 follow-up.

## 4. Verification evidence (2026-12-14, SDK 10.0.404 from `app/`, `CF_AGENT_ID=lead`)

- `CrawlForge.Contracts.Tests`: **93/0** (incl. the new frontend-mirror parity test).
- `CrawlForge.ContractConformance.Tests`: **152/0**, 8 skipped (incl.
  `FindingPriorityConformanceTests` 3/3: real emitter → real SQLite persistence →
  real findings REST route + real MCP resource; baseline nulls; analyzer override;
  typed filters/sort; fresh-DB v9 proof).
- `CrawlForge.Data.Migrations.Tests`: **68/0**, 3 MySQL-gated skips (incl.
  `FindingPriorityMigrationTests` 4/4: catalog v9, fresh nullable columns,
  double-apply idempotence, incremental v8→v9; consent v7 / TLS v8 version
  assertions updated 8→9).
- `CrawlForge.Audit.Tests`: **1215/0** (`FindingEmitterTests` now asserts the typed
  members and the absence of the evidence JSON fields).
- `CrawlForge.Mcp.Tests`: **87/0**; `CrawlForge.Data.Repositories.Tests`: **145/0**, 1 MySQL skip.
- `dotnet build CrawlForge.sln -c Debug`: 0 warnings / 0 errors.
- Frontend `npm run build`: clean; Electron `npx tsc -p tsconfig.build.json`: exit 0.
- Governance analyzer (`--root app/src --inventory CODEMAP.generated.md`): **passed**, 0 violations.
- `check_traceability.py` PASS (250 tagged / 275 total, 24 surfaces); `check_buildplan.py` PASS (69 workpieces, 9 phases).

## 5. Plan corrections (orchestrator, D-057)

1. `owned_paths` += `app\tests\CrawlForge.Audit.Tests\Pipeline\FindingEmitterTests.cs`
   (exact-file grant): it asserted the pre-CR-020 evidence stamping that deliverable 3
   replaces. Precedent D-048/D-052/D-055.
2. The contract enum is named `FindingRemediationEffort`, not `RemediationEffort`: the
   engine-local `CrawlForge.Audit.FindingPrioritizer.RemediationEffort` (WP-12-05) is
   imported side by side in existing tests, and a same-named enum breaks their
   compilation (CS0104). The persisted member is still `FindingDto.RemediationEffort`.
