# WP-12-10 — retention safety gate, 23 December

**Do not start the host against an existing profile for investigation.** Use only an explicitly isolated, verified disposable database AND content root. No launch needed for the following probes. No claim about actual owner data or historical losses. No production authorization from this note.

## Why the schedule screen is not the boundary

`CrawlForgeBackend:165–167` starts lifecycle participants before the host reports ready. `ExecutionModule:38,102` starts the scheduler; `ScheduledAuditService:113–136` queues a tick before its first delay. `:231` invokes maintenance before schedule processing. `:498–515` marks the attempt before executing it; non-cancellation exceptions are swallowed, so another tick is not an immediate retry. A fresh instance does not retain that timestamp.

`EngineServicesModule:655–682` registers default options and real pruner. `SchedulingOptions:27` supplies 90 days. `ScheduledAuditService:506` passes **only** OlderThan. `ContentStoreContracts:51–57` scopes that flag to audit data. `RetentionPruner:147–198` loads all projects, uses finished/start time and protects no IDs without KeepLastAudits. `:94–114` deletes audit children, URLs and audits; `:117–129` does separate age cleanup. The existing scheduling test `ScheduledAuditServiceTests:380–410` checks linked runs, not the survival of audits.

02/03 §9.5:20–21 and 03/04 §6.4 require project retention, default last ten with full documents. Age is an alternative, not a default extra condition. Adding a floor to the current call still keeps eleven recent audits. Replacing it with a count alone would initiate new deletions and change age cleanup. Do neither as a shortcut. Verify explicit policy, default, two projects, incomplete/in-use audits, ties, linked runs and detached records separately before release.

## Three independent probes, not one fix

1. **39, scheduler: reproduced.** Builder SDK 10.0.404, ScheduledAuditServiceTests: 18 passed, 2 new failures (:444 and :483). Stock options, controlled clock, disposable SQLite and real pruner with fake artifact files. With no schedules or linked runs, a tick lost a 91-day manual audit among two, and kept all eleven recent audits. Both cases observed one prune without exception. Not a host run. Keep red tests with repair.
2. **38, suppression:** explicit prune with active and reversed URL-scoped preferences. `SchemaCatalog.Baseline:347` holds the URL reference. Do not drop preferences or null the URL: `SuppressionMatcher:42–48` would widen scope. Require identity across re-audits under 04/01 §7.5, unrelated URL/rule/project controls, reversal, archive round trip, migration and rollback. Treat URL-pattern comparison with rule key as a distinct issue.
3. **40, file isolation:** `RetentionPruner:224–252` takes a key snapshot before listing files. Interleave a committed real write before listing. Require its bytes remain readable, not only its index row. Also consider dedup, publication before index commit (`CompressedContentStore:49–64`), import and genuine orphan reclamation. A fresh lookup alone cannot protect a file not indexed yet.

**40 results:** LongCat and coordinator (`cf-astra-sweep-check`, SDK 10.0.404) separately ran RetentionSweepIsolationTests: 1 fail, 1 pass each. A real PutAsync for B finishes before enumeration while explicitly pruning A. B retains both database rows, including the new ID, but its new file is gone (:110–116); genuine orphan reclamation passes. The later readback and pre-existing file assertions were not reached. The first coordinator invocation without restore lacked isolated build assets; normal restore and build succeeded. This is a deterministic interleaving, not a frequency estimate or proof of losses on any real profile.

Report failed maintenance without exposing stored content. Preserve scheduler availability. Do not enable deletion by fixing only the FK. Require independent linked review and disposable fixture proof before acceptance.
