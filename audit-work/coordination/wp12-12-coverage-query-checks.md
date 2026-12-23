# WP-12-12 — D-072 query repair constraints

Investigation, not a grant or a change to the frozen contract. Review together with the inventory count display; no CR-035 implementation.

- Reject streaming all raw URLs/detections per request. Lower allocations alone do not meet §2.4 (02/01:26). Also reject an inner join restricted to indexable URLs: it deletes containers seen only on non-indexable pages. Independent audit_id and url_id foreign keys (SchemaCatalog.Additive:220–234) do not guarantee the URL belongs to the same audit.
- Check the existing aggregate writer first (AuditAggregationService:113–123 stores the indexable total). Plan a precomputed per-audit projection for grouped tags and coverage, retaining every non-null container ID and counting distinct same-audit indexable URLs. Document fresh, running, completed, restored/imported and historical audits, refresh/rollback and zero vs missing aggregate. Test the actual writer before relying on this path. No silent raw fallback at scale.
- Page after grouping, with correct total, exact filtering, case-sensitive identity and deterministic order on both providers. Verify no cross-audit matches, zero denominator, duplicate and multi-vendor IDs, late-only filter and overlapping output windows. Check consent separately; it currently consumes the same capped detection list. Preserve unrelated findings and data-layer behaviour.
- Require query-plan evidence for filtered and unfiltered reads and bounded consumption at 500k URLs. Check index reachability, not merely index existence. Reconcile API, repository/aggregation, migrations and MCP ownership before edits. §14.5 view/vendor/pagination drift is separate from fixing truncation under the existing contract.

## Prompt 41 — static findings, not performance evidence

- No container projection identified. The indexability total alone cannot reconstruct per-container counts. Inventory samples 10,000 rows before filtering; coverage reads all pages into memory. MCP's separate 200-row sample is not equivalent. Preserve the failing 10,002-detection test for the paired repair.
- Test case-distinct IDs (`GTM-1` vs `gtm-1`) explicitly: default MySQL text equality may merge what SQLite keeps distinct. Test a URL owned by another audit separately from a legitimate same-audit non-indexable URL. The latter must keep its zero group. Verify the actual import path before claiming a malformed archive has been accepted.
- Before requesting a schema amendment compare a database-side grouped query using existing indexes against §2.4 with real plans and memory measurements. Do not assume an index makes it bounded. No DTO-wide fallback, speculative migration or extension of the current MarTech grants.
