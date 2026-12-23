# D-074 / CR-036 B — transaction checks before assignment

Flash 29 and coordinator, static investigation only. No new WP, contract or implementation authority. Apply CR-036:49–53,59–60, not assumptions about current code.

ScoringRecomputeCoordinator:44–67 checks only non-deletion and reads project rules. ReapplyFlagsAsync:101–144 reads before starting the flag-write transaction. AuditScoringService:84–89 opens another connection and reads rules again; AuditScoreRecorder:51–82 commits scores and metrics separately. A later rollback cannot undo a flag commit. Do not expose this sequence as the POST.

- Separate project-wide rule inputs (FindingSuppressionService:71–90) from the three audit-local outputs. The project loop at ScoringRecomputeCoordinator:77–99 is not the selected-audit operation. Do not run it from the new POST. Test a shared-rule edit through audit B during recompute A. A per-audit lock alone cannot protect those inputs. Neither a sole writer process nor process-local locking across all entry points is proven.
- Require completed, usable input evidence, not merely scores or a nonzero finding count. Test genuine zero findings, absent audit (404), running/incomplete/deleting and simultaneous same-audit POST (409, not silent queueing). Check prune and project removal races; absence of a deleting enum does not prove coordination impossible.
- Verify one snapshot and transactional flag, score and scoring-metric publication on SQLite and MySQL. Inject failure/cancellation after flags, after score replacement and during metrics. Compare **all three** to pre-call rows. Preserve unrelated metrics, evidence and other audits. Check reader consistency across dashboard and MCP multi-read paths. No fixture traffic.
- GET reconciles current scores, not the identity of a past transaction. Identical scores or suppressed counts cannot certify commit. Show uncertainty after response loss; GET before retry, no stale results across audit switches.

Before implementation register the corrective work and check grants for scoring, rules, repository transactions, composition, readers, API, frozen frontend route catalog, conformance and provider tests. Preserve existing public contracts unless separately authorized. No runtime, contention or provider proof yet.
