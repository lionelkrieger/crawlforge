# Audit metrics: site-level rows displaced by per-URL rows

**Status:** Code-verified discovery and implementation proposal. No fix, plan amendment, or acceptance run is recorded here.

## Finding

`app/src/backend/CrawlForge.Mcp/McpResourceSurface.cs` contains two examples of the same read-path problem:

- `ReadAsync` requests only offset 0, with `DefaultReadLimit = 200`, and returns the items without pagination metadata.
- `AuditSummaryAsync` passes only the audit ID when it reads `MetricSummaryDto`. A first page full of per-URL rows can omit site-level diagnostics without telling the caller they were omitted.
- `UrlDetailAsync` also reads that audit-wide first page, then filters only by a `serp` metric-key prefix. On this path it neither selects the requested URL's metrics before pagination nor filters the result by the requested URL afterward. It can therefore miss that URL's rows and display same-audit metrics belonging to other URLs.

These MCP paths are confirmed by source inspection. Other readers that consume only one unscoped page have the same risk; this is not a claim that every REST or report reader is affected. For example, `AuditExplorerController` already filters one metric read by audit ID and metric key. `GET /metrics` is a separate local runtime telemetry surface, not the source of these persisted audit rows.

## Recommended implementation

**Filter by scope in storage, before applying a page limit.** Keep audit summaries and URL detail as separate read operations, even if they share a table.

| Consumer | Query and result |
|---|---|
| Audit summary | Read precomputed audit-level aggregates and diagnostics by audit ID, optionally restricted by family. A site row may still be dimensioned by vendor, host, or another site-level key. Do not include per-URL detail or rebuild summaries by scanning raw rows at request time. |
| URL detail | Read by audit ID, requested URL ID, and the applicable metric keys before pagination. Preserve the existing check that the URL belongs to the audit. |
| Generic metrics listing | Expose explicit scope/family filters and stable ordering with continuation or pagination metadata. Never present the first mixed page as exhaustive. |

Use the existing `(audit_id, metric_key)` index for a narrow fix where a metric key uniquely identifies its scope. That is not sufficient for all families: `MarTechMetricContributions.FromConsent` emits URL-level `consent-compliance`, while `AuditExecutionEngine` also persists consent-state comparison rows under that key. Verify the intended scope of each producer; do not assume key prefixes, empty dimensions, or insertion order identify site totals.

If disjoint key filters are insufficient, introduce a shared read model with explicit scope and an optional URL identity indexed for the two query shapes. A schema-based implementation should retain `dimensions_json` for other dimensions, backfill existing rows by known producer shape, and define how unclassified legacy rows are handled. Do not silently classify unknown rows as audit-level. Preserve existing public fields and shapes; route any additive wire change or migration through a serialized amendment. Raising the row cap, sorting site rows first, or fetching every per-URL page to assemble a summary is not the durable fix.

## Build-plan routing

| Workpiece | Recommended ownership |
|---|---|
| **WP-13-02 — Agent Data Contract: JSONL Export, Resources, Evidence-Paged Findings** | Primary owner for the confirmed MCP consumer defect: scope the audit summary and URL detail reads, preserve the resource contract, and add conformance coverage. Use the same scoped projection for other agent outputs where they represent the same data. |
| **WP-12-12 — MarTech & Analytics Explorer** | Owns producing or correcting any missing MarTech site aggregates, including analytics coverage and consent metrics, if producer review confirms a gap. This does not own generic metrics storage or MCP pagination. |
| **Serialized contract/schema amendment, if needed** | Owns shared repository/query, schema migration, or wire changes crossing workpiece seams. Assign the amendment through the orchestrator before affected consumers depend on it. |
| **WP-12-14 / WP-12-16** | WP-12-14 owns runtime metric families and `/metrics`/hub diagnostics, not this persisted read defect. WP-12-16 owns Phase 12 wiring and the flow gate, not the backend query fix. |

This is recommended routing, not a change to the ledger. Architectural anchors: `architecture/02-data-and-persistence/01-database-providers-and-cqrs.md` §8.1 (precomputed, indexed report reads), `architecture/04-audit-and-analysis-engine/06-ai-geo-and-martech-auditing.md` §14.4 (MarTech metric keys), and `buildplan/AGENT-INSTRUCTIONS.md` §11 (serialized amendments).

## Acceptance evidence to collect

1. Through the real repository and MCP resource path, create more than 200 per-URL metric rows **before** audit-level rows. Assert that the audit summary returns the site metrics, with no per-URL rows displacing them.
2. Include the same metric key at both scopes, a vendor-dimensioned audit-level row, and several URLs with distinct metric values. Assert that each resource receives exactly the rows for its scope and that URL detail returns only the requested URL's rows. Verify that a URL from another audit is not returned.
3. If a generic list is exposed, traverse multiple pages and verify deterministic ordering, no missing or duplicated rows, and explicit continuation or pagination metadata.
4. If storage changes, verify backfill, provider query/index behavior, and a representative large-audit read. If a public payload changes, check conformance and parity for consumers of that payload. Do not mark the discovery resolved on a larger page limit alone.
