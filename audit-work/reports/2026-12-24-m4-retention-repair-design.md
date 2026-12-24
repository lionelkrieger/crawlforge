# WP-12-10 retention repair design — A-01 and A-02, 24 December

Design only. No code, test, build, run, profile or Git change was made; this file is the only artefact. Nothing here is authorised for production: D-075 (`audit-work/decisions-log.md:120`) approves the repairs in order, and the build-plan grant excludes contract, schema, migration and suppression work (`buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml:1385-1386`). Every claim is CONFIRMED (I read the code) unless marked ASSUMED or NOT VERIFIED.

## 0 The safety note, checked

| Note claim | Verdict | Evidence |
|---|---|---|
| Scheduler passes only an age limit | CONFIRMED | `ScheduledAuditService.cs:506` builds `new RetentionPolicy(OlderThan: now - _options.RunHistoryRetention)`; no `KeepLastAudits` |
| 90-day default | CONFIRMED | `SchedulingOptions.cs:26-27` |
| Pruner protects nothing without `KeepLastAudits` | CONFIRMED | `RetentionPruner.cs:162-177` — `protectedIds` stays empty |
| Two phases: audit children, then age housekeeping | CONFIRMED | `RetentionPruner.cs:74-115`, `:117-129` |
| Existing scheduling test checks runs, not audits | CONFIRMED | `ScheduledAuditServiceTests.cs:381-411` asserts only run rows, and passes today only because the 30-day-old audit is itself deleted (`:399-402` + `RetentionPruner.cs:197-201`) |
| "03/04 §6.4 requires project retention" | NOT SUPPORTED | `architecture/03-crawl-engine/04-scheduled-audits.md:38` (§6.3) defers to §9.5; §6.4 is UI and contract. The requirement is `architecture/02-data-and-persistence/03-content-store-and-retention.md:17-21` |
| "Adding a floor keeps eleven recent audits" | CONFIRMED | `RetentionPruner.cs:162` — `keepLastOnly` requires `OlderThan` null, so a floor only blocks |
| "A count alone starts new deletions and stops age cleanup" | CONFIRMED | `RetentionPruner.cs:198` prunes every unprotected audit; `:118` skips the log and detached-run pass when `OlderThan` is null |
| "No other production PruneAsync caller" | CONFIRMED | only `ScheduledAuditService.cs:506` in `app/src` |
| "A process-local lock is only a proposal" | CONFIRMED | no mutex, lock file or single-instance guard in `app/src`; the only lock is Electron's (`app/src/electron/src/main.ts:450`) |
| Probe 39/38/40 results | NOT VERIFIED | I ran nothing; the code paths are confirmed, the numbers are the note's |

Two facts the note does not state, both load-bearing:
- `KeepLastAudits` alone is already an exact cap, contradicting its own contract doc ("Keep **at least** this many", `ContentStoreContracts.cs:53` vs `RetentionPruner.cs:162,198`). `RetentionPrunerTests.cs:19-45` pins the cap.
- The pruner never reads audit status (`RetentionPruner.cs:147` selects id, project, is_deleted, `COALESCE(finished_at, started_at)`), and nothing in the app can delete an audit: `AuditsController.cs` has no delete action, and project delete keeps history rows (`ProjectsController.cs:186-198`).

## 1 A-01: the two options

**Option A — separate maintenance entry point.** `IRetentionPruner` (`ContentStoreContracts.cs:39-46`) gains `PruneHistoryAsync(DateTimeOffset cutoff, CancellationToken)`. The audit pass keeps `PruneAsync` and receives a count only; the history pass cannot express audit deletion at all.

**Option B — history cutoff inside the policy.** `RetentionPolicy` (`ContentStoreContracts.cs:54-57`) gains e.g. `RunHistoryOlderThan`; one call carries count plus history cutoff, and the pruner applies the cutoff to `schedule_runs` and `automation_action_log` only.

**Recommendation: A.**
1. It is the only option where one lifetime cannot delete the other's rows. Under B a single policy object still carries both, and every future caller must re-learn which combination means what.
2. A-03 is not being fixed. Today a suppression FK failure at `RetentionPruner.cs:106` aborts the whole call, so the housekeeping at `:118-129` never runs: on any project with a URL-scoped suppression, maintenance is entirely dead. Two entry points let history housekeeping proceed while the audit pass stays blocked.
3. `OlderThan` keeps its documented meaning (`ContentStoreContracts.cs:52`), so §9.5's alternative "or an age limit" (`03-content-store-and-retention.md:17`) stays expressible per project later.
4. Cost is one interface member, one pruner method, one extra scheduler call. Implementers to update are test doubles only: `SchedulingTestDoubles.cs:100`, `ScheduledAuditServiceTests.cs:553-577`.

Both options need a contract amendment, which D-075's grant excludes — decision 5. A contract-free fallback exists (two `PruneAsync` calls, the history one passing `KeepLastAudits: int.MaxValue` so `RetentionPruner.cs:165-177` protects every audit), but it is a sentinel, it still purges soft-deleted audits, and it cannot expire *linked* runs. I do not recommend it.

## 2 Four lifetimes

| Data | Lifetime after the repair | Where |
|---|---|---|
| Audits and every audit-scoped row (incl. `content_artifacts`, and that audit's `schedule_runs`) | count: last N per project, default 10, no age condition | `RetentionPruner.cs:99-112` unchanged; policy becomes `KeepLastAudits: N` alone |
| Linked runs (`audit_id NOT NULL`) | age, `started_at < cutoff` — **new**; today they die only with their audit (`RetentionPruner.cs:47,99-104`) | new history method |
| Detached runs (`audit_id IS NULL`) | age, unchanged | `RetentionPruner.cs:125-127` moves into the history method |
| `automation_action_log` | age, unchanged | `RetentionPruner.cs:122-124` moves into the history method |

The history method must never touch `audits`, `url_records` or `content_artifacts`. `RetentionPrunerTests.cs:144-165` already pins the detached and log half. Whether a linked run may expire while its audit survives is decision 2.

## 3 Open audits, ties, several projects

- **Projects:** protection is already per project (`RetentionPruner.cs:167`). A soft-deleted project is not special-cased — the pruner never reads `projects.is_deleted` (`:147`).
- **Ties:** order is `COALESCE(finished_at, started_at)` desc, then id desc (`RetentionPruner.cs:147,170-171`) — deterministic; on a tie the higher id survives. The timestamp is completion time, so a long audit that finishes last outranks newer starts.
- **Null timestamps:** `Timestamp ?? DateTimeOffset.MinValue` (`:170`) makes a timestamp-less audit the first candidate. Production audits are created with `FinishedAt: null` (`AuditExecutionEngine.cs:469,613`) and receive one only at finalisation (`:3184`) or cancel (`AuditsController.cs:466`).
- **Open audits:** status is never read, so Running, Queued and Paused audits rank like any other. Paused is live and resumable — crash recovery converts Running/Queued to Paused and says "never lost" (`AuditExecutionEngine.cs:311-331`), and graceful drain pauses too (`:334-356`). Count-based expiry can therefore delete a resumable audit.
- **Recommended rule (fixture-compatible, no migration):** never select an audit whose `finished_at IS NULL` for policy pruning, and skip the whole pass while any audit row has `status = Running`. Both columns exist (`SchemaCatalog.Baseline.cs:61,63-64`), and none of the four uncommitted test files breaks, because `SampleFactory` seeds `FinishedAt = BaseTime` (`SampleFactory.cs:104-107`) and status `Queued` (`SampleFactory.cs:124-127`; `AuditStatus.Queued = 0`, `CrawlEnums.cs:9`). Cost: see B4. Explicit `AuditId` pruning (`RetentionPruner.cs:182-190`) should stay exempt — it is deliberate and unreachable from the app today.

## 4 Would the repair delete audits that are safe today? Yes — exactly these

Today an audit is deleted only if `is_deleted` or older than 90 days (`RetentionPruner.cs:197-201` with `ScheduledAuditService.cs:506`). After the repair it is deleted if it ranks below the tenth in its project, at any age.

- **≤10 finished audits in a project:** nothing is deleted; audits older than 90 days inside the last ten become newly protected. Fewer deletions.
- **>10 finished audits:** every audit ranked 11th or lower is deleted however recent. A project with 50 recent audits loses 40.
- **Older than 90 days but inside the last ten:** stops being deleted (today it is).
- **When:** on the next app launch. `_lastPruneAt` is instance state, the first tick runs before the first delay (`ScheduledAuditService.cs:117-123,497-503`), and lifecycle participants start before the host reports ready (`CrawlForgeBackend.cs:166-167`; `ExecutionModule.cs:100-104`).

This is what §9.5's default says ("Default retention keeps the last 10 audits per project", `03-content-store-and-retention.md:20-21`) and what the uncommitted facts demand (`ScheduledAuditServiceTests.cs:444`, `:483`). It is still a new deletion class on real projects — decision 1. I recommend a one-shot dry run (report per project what would be pruned, delete nothing) before the first destructive pass.

## 5 A-02: where saving and cleanup must exclude each other

Four windows, all CONFIRMED:
1. **Publish → index commit.** `CompressedContentStore.PutAsync` moves the file into place at `:52-61`, then commits the index row at `:64-110`. In between the file exists with no visible row; the sweep's snapshot (`RetentionPruner.cs:227-235`) cannot see it and `:246-252` deletes it, after which the row commits pointing at missing bytes.
2. **Index commit → replacement reclaim.** `PutAsync:113-116` → `DeleteIfUnreferencedAsync:318-329` counts references and deletes. A concurrent writer that published the same content-hash key but has not committed is invisible to that count, so a live file is deleted — same defect, inside the store.
3. **Archive import.** `ProjectArchiveService.ImportAsync` publishes files at `:246` inside a transaction opened at `:151` and committed at `:250`; rollback compensation deletes them at `:263-273`. Files sit on disk while rows are uncommitted (window 1 again), and compensation can delete a key another writer has since referenced.
4. **Export and reads.** `ExportAsync` selects keys at `:104-108` and copies bytes at `:110-117`, throwing `InvalidDataException` at `:113` if a file vanished; `OpenReadAsync` checks `File.Exists` then opens (`CompressedContentStore.cs:124-131`). `TryDeleteFileAsync` swallows `IOException` (`RetentionPruner.cs:255-266`), so on Windows an open handle accidentally protects a file and on POSIX the delete succeeds under the reader.

Design:
- **In-flight registry, root-scoped and process-wide** — a static registry keyed by the full root (`CompressedContentStore.cs:39`), not per instance: the store is a singleton in production (`CoreServicesModule.cs:79-87`) but tests and tools build their own. Publishers register the key *before* `File.Move`/`SaveCompressedAsync` and deregister in a `finally` *after* the index commit and after the replacement-reclaim decision. The sweep skips registered keys.
- **Sweep order:** enumerate candidates → acquire exclusion → take a **fresh** `referenced` snapshot → delete only keys absent from it, unregistered, and re-checked immediately before each delete. Enumerating outside the exclusion is what lets a publication that commits *during* enumeration survive (design return 43, and the uncommitted isolation test — §9).
- **Acquire exclusion before opening any DB transaction**, never while holding one (`ProjectArchiveService.cs:78,151`; `CompressedContentStore.cs:64-65`). Import and export must take it before `BeginTransactionAsync`.
- **Post-commit check:** if the file is missing after commit, fail loudly rather than return a row that points at nothing.
- **Readers** register per key around open-and-copy so the sweep skips those keys; a key genuinely reclaimed because its audit was pruned must surface as "artifact reclaimed", not a generic IO error.
- Not a plain marker file (a crash would leave the root blocked) — see §6.

## 6 Is a lock inside one process enough? No

- **Shipped app:** one process owns the root — `CoreServicesModule.cs:79-87` (one store over `DataDirectory/content-store`), `:38-43` (one SQLite database at `DataDirectory/crawlforge.db`), `EngineServicesModule.cs:668-670` (one pruner), and the MCP surface resolves the same instance (`McpModule.cs:72`). The shell spawns only the backend (`app/src/electron/src/supervisor/backend-supervisor.ts:207`).
- **Nothing enforces it.** `DataDirectory` is a host option (`CrawlForgePaths.cs:14-17`), so a second process can be pointed at the same root; there is no mutex or lock file in `app/src`; and the supervisor's manual restart kills without waiting for exit (`backend-supervisor.ts:191-197,335-344`), so an old backend can be mid-prune while a new one starts — and a new process prunes on its first tick (§4).
- **Two databases over one folder:** not reachable in the shipped composition (database path and content root both derive from `DataDirectory`), but constructible — `CompressedContentStore(string rootDirectory, IDbProvider provider)` (`CompressedContentStore.cs:37`) takes any root, `MySqlDbProvider` exists, and `ProviderSwitchOrchestrator` (`CrawlForge.Data.MySql/ProviderSwitchOrchestrator.cs:28`) has no caller in `app/src`. In that state the snapshot from one database cannot prove absence in the other, so the sweep deletes the other database's files.
- **Therefore:** a root-scoped **OS-level** exclusion (named mutex, or a lock file opened exclusively so the OS releases it on process death) plus a **root identity marker** naming the owning database, with a startup check that refuses to sweep when the marker names a different database. A process-local lock is necessary but not sufficient.

## 7 Cancellation, failure, crash

- **Pruner:** the audit delete is one transaction (`RetentionPruner.cs:76-114`); a crash before commit loses nothing and `RetentionPrunerTests.cs:167-193` pins rollback. Reclaim is post-commit and not transactional (`:133-136`), so a crash mid-sweep leaves orphans — safe, reclaimed next pass. Cancellation inside `ListStorageKeysAsync` (`CompressedContentStore.cs:199`) leaves a partial sweep — also safe.
- **Publisher:** cancel or exception between `File.Move` (`:60`) and commit (`:110`) leaves an orphan file, reclaimed later — but `WriteCompressedAsync` never removes its temp file on failure (`:284-308`) and `tmp/` is never swept (`ListStorageKeysAsync:191-197` enumerates only `sha256`), so cancelled writes leak disk without bound. Fix in the same step.
- **Import:** crash between publish and commit leaves orphans with no rows (reclaimed); crash after commit is consistent; compensation must re-check "still unreferenced" before deleting (`ProjectArchiveService.cs:263-273`).
- **Registry and exclusion:** release in `finally`; cross-process state must be an OS lock, not a file flag.
- **Scheduler:** `MaybePruneAsync` sets `_lastPruneAt` *before* running (`:503`) and swallows every non-cancellation exception with no log (`:512-515`), so a failed pass is invisible and retried only after `PruneInterval` (1 day, `SchedulingOptions.cs:29-30`). Advance the timestamp only after both passes succeed, and log which pass failed.

## 8 What changes

1. `CrawlForge.Contracts/Persistence/ContentStoreContracts.cs` — `IRetentionPruner` gains `PruneHistoryAsync(DateTimeOffset cutoff, CancellationToken)`; `RetentionPolicy` unchanged. **Locked-contract change → change record + owner approval.**
2. `CrawlForge.Data.ContentStore/RetentionPruner.cs` — history method (linked + detached runs, action log, never audits); candidate selection skips `finished_at IS NULL`; pass skipped while any audit is `Running`; sweep reorder, fresh snapshot, per-key re-check, registry and exclusion, `finally` release.
3. `CrawlForge.Data.ContentStore/CompressedContentStore.cs` — registry and exclusion on `PutAsync`, `SaveCompressedAsync`, `OpenReadAsync`/`OpenCompressedAsync`; post-commit existence check; temp-file cleanup on failure.
4. `CrawlForge.Data.Repositories/ProjectArchiveService.cs` — exclusion acquired before `BeginTransactionAsync` in export (`:78`) and import (`:151`); compensation re-checks references.
5. `CrawlForge.Crawler/Scheduling/ScheduledAuditService.cs` — `MaybePruneAsync` issues two passes (`KeepLastAudits: options.DefaultAuditRetention`, then history at the cutoff), logs per-pass failure, advances `_lastPruneAt` only on success.
6. `CrawlForge.Crawler/Scheduling/SchedulingOptions.cs` — add `DefaultAuditRetention` (default 10) with validation; document `RunHistoryRetention` as history-only.
7. `CrawlForge.Host/Composition/EngineServicesModule.cs` — unchanged unless a separate interface is introduced (`:668-670`).
8. New: root identity marker and OS lock under the content root, created where the root is known (`CoreServicesModule.cs:79-85`).

No schema change, no migration, no wire-contract change, no suppression change. Test doubles to update later: `SchedulingTestDoubles.cs:100`, `ScheduledAuditServiceTests.cs:553-577`.

## 9 Order of work, and what each step proves

| # | Step | Proving test |
|---|---|---|
| 1 | Change record for the history entry point | owner approval (no test) |
| 2 | History method: linked + detached runs and action log by age, never audits | new fact: a linked run older than the cutoff is gone while its audit row, URLs and artifact file survive; `RetentionPrunerTests.cs:144-165` keeps the detached/log half green |
| 3 | Audit pass becomes count-only; scheduler passes `KeepLastAudits: 10` | the uncommitted `ScheduledAuditServiceTests.cs:413-445` and `:447-484` go green; `RetentionPrunerTests.cs:19-45` keeps the cap |
| 4 | Skip while any audit is `Running`; protect `finished_at IS NULL` | new facts: a Running audit present ⇒ zero deletions; an unfinished audit outside the last ten survives; pinned fixtures unchanged |
| 5 | Registry, exclusion, sweep reorder | `RetentionSweepIsolationTests.cs:38-124` (live file survives, bytes readable) and `:126-148` (genuine orphan still reclaimed); new facts for the publish→commit window, for import inside an uncommitted transaction, and for export between key selection and byte copy |
| 6 | Scheduler: two passes, per-pass logging, timestamp on success | `ScheduledAuditServiceTests.cs:363-379` cadence stays green; new fact that a failing audit pass stops neither the history pass nor the scheduler |
| 7 | Cross-process lock and root marker | needs a spawned-process test; a two-instance in-process fact proves only the in-process half |
| 8 | A-03 untouched | disposable-fixture run showing the audit pass is still blocked by the suppression FK, i.e. no deletions |

Do the existing failing tests prove the right thing?
- `ScheduledAuditServiceTests.cs:413-445` — yes. It pins "age must not delete inside the last ten", and `:437-438` asserts the pass actually ran, which is what makes it an oracle rather than a no-op.
- `ScheduledAuditServiceTests.cs:447-484` — proves the cap, and *requires* the new deletions of §4. Adopt only with decision 1.
- `LinkedRetentionTests.cs:27-78` — the weakest oracle. It requires deleting a linked run while its audit survives, which no architecture section states (§6.3 defers to §9.5, which prunes run history *with* audits), and it removes a surviving audit's provenance. Decision 2.
- `RetentionSweepIsolationTests.cs:38-124` — a good oracle: index row kept, bytes readable, pre-existing file untouched, orphan reclamation still proven by `:126-148`. One constraint: it injects a committed write *inside* the pruner's own `ListStorageKeysAsync` call, so a design holding an exclusive root lock across enumeration would deadlock it. That is why §5 enumerates outside the exclusion and re-snapshots.
- `RetentionPrunerTests.cs:213-269` (A-03) — a reproduction, not an acceptance oracle: `:260` demands the suppression keep a URL id whose row the same prune deletes. Not used to justify anything here.

## 10 Only Lionel can decide

1. Should the default now delete audits beyond the last ten per project? That deletes audits which are safe today (§4).
2. Should a run linked to a surviving audit expire by age, or should a linked run live exactly as long as its audit?
3. Should an unfinished audit (running, queued, paused) be protected from retention, knowing no audit can be deleted in the app today, so a protected row could be permanent?
4. Is one global default of ten acceptable for now, or is §9.5's per-project retention setting in scope?
5. Do you approve a contract amendment (change record) for a second retention entry point? D-075's grant excludes contract changes; without it the only route is the sentinel workaround I do not recommend.
6. Should retention be skipped entirely while any audit is running (my recommendation), accepting that a long crawl delays cleanup?
7. How should an abandoned paused audit be removed — an audit delete action is UI/API surface outside this grant?

## 11 How this keeps A-03 from causing new deletions

A-03 is not designed here, and nothing in §8 touches `finding_suppressions`, `SchemaCatalog.Baseline.cs:347`, `SuppressionMatcher` or the delete order. The audit transaction keeps its exact statement sequence (`RetentionPruner.cs:95-112`), so the FK failure at `:106` still aborts the whole audit pass and rolls back: no partial deletion, and the file reclaim at `:133-136` never runs. Because the history pass is a separate entry point, that failure can no longer block run-history and action-log housekeeping, and it cannot cause audit deletions. The count-based default therefore stays inert on any project with a URL-scoped suppression until A-03 is separately approved and proved on a disposable fixture. Do not "fix only the FK" to make the new default take effect.

## 12 Breaking my own design

- **B1 Re-audit reads a finished source audit.** `RunAnalysisOnlyAsync` copies url and artifact rows from the source audit in pages, each commit separate (`AuditExecutionEngine.cs:2673-2730`). Count-based expiry can delete the source mid-copy, leaving the new audit's rows pointing at reclaimed files. Only the "skip while any audit is Running" rule closes it.
- **B2 Import compensation can delete a referenced file** (`ProjectArchiveService.cs:263-273`) if another writer dedups onto the same key between publish and rollback — needs the re-check in §5, not exclusion alone.
- **B3 `DeleteIfUnreferencedAsync`** (`CompressedContentStore.cs:113-116,318-329`) has the same publish-then-reference race as the sweep and must sit inside the exclusion too.
- **B4 Protecting unfinished audits creates an unremovable class** — no audit delete action exists, and project delete keeps history rows. Decision 3.
- **B5 A permanently `Running` row blocks retention forever** (crash before startup recovery, or a foreign process). The gate needs a staleness rule, which is an age condition the spec does not have.
- **B6 Two processes** (§6) defeat any process-local registry; only the OS lock plus marker handles it, and step 7's proof needs a spawned process.
- **B7 Two databases over one root** (§6) defeat the snapshot entirely — only the marker handles it.
- **B8 Per-key re-validation still has a TOCTOU** (publish → re-check → delete → commit); only the registry closes it, and the post-commit check merely surfaces the loss.
- **B9 Ordering by completion time** (`RetentionPruner.cs:147,170-171`) lets a long audit that finishes last evict a genuinely newer one under a cap of ten. Acceptable, but it should be stated rather than discovered later.
- **B10 Temp files leak** (`CompressedContentStore.cs:284`, `:191-197`) on every cancelled write: unbounded and outside retention's reach.

## 13 Could not verify

- The probe numbers in the coordination note (39/38/40) — I ran no tests.
- Whether any UI or report reads a linked run row for a surviving audit (backend only was searched).
- Whether the archive import/export endpoints can run concurrently with a maintenance tick in the shipped app (no guard found; the controllers were not inspected for one).
- Whether `SqliteDbProvider` gives the export's read transaction snapshot isolation (ASSUMED).
- Whether an out-of-repo composition can register `MySqlDbProvider` (none found in `app/src`).
- Whether Windows `File.Delete` throws against an open `File.OpenRead` handle in this configuration (ASSUMED standard sharing).
- The note's `CrawlForgeBackend:165–167` citation — the call is at `CrawlForgeBackend.cs:166`.
