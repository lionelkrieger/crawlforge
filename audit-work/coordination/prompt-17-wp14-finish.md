# Job 2 — WP-12-14 finish: G7/G8 metrics + crash-hook wiring + full gate (LongCat)

**Outcome:** record the last 2 metric families at their real producers, wire the native crash hooks into production, and run the full WP-12-14 phase gate.

**Precondition:** Job 1 (re-lock) committed — backend is then free. Do NOT start before that.

**Files you may change (grants G7/G8):** `app/src/backend/CrawlForge.Data.Repositories/SqlRepository.cs`; `app/src/backend/CrawlForge.Data.ContentStore/CompressedContentStore.cs`; `app/src/backend/CrawlForge.Host/CrawlForgeBackend.cs`; focused tests in `app/tests/CrawlForge.Host.Tests/` and `app/tests/CrawlForge.Security.Tests/`. Nothing else (no shell/electron/frontend — already done).

**Confirmed facts (builder report `reports/builder-returns/WP-12-14-2026-12-23.md`):** 8/10 metric families already recorded via `HubEventMetricRecorder` at the hub seam. The remaining 2 never cross the hub: `db_operation_duration_seconds` (producer `SqlRepository.cs:54,186`) and `content_store_bytes` (`CompressedContentStore.cs`). `MinidumpCrashHandler.InstallCrashHooks` (managed+native, idempotent) exists but production never calls it — `CrawlForgeBackend.cs:152-163` subscribes only `UnhandledException`.

**Build:**
1. Record `db_operation_duration_seconds` at the real SqlRepository operations and `content_store_bytes` at CompressedContentStore, using the existing metric recording seam (match how the other 8 families record). Prove real audit → `/metrics` parity for all 15 families.
2. Call `InstallCrashHooks` in `CrawlForgeBackend.cs` startup alongside the existing `UnhandledException` subscription (managed+native).

**Tests:** focused tests for the 2 new families (real producer → real `/metrics` consumer, frozen wire shape) and crash-hook installation. Then the **full phase gate** per done_when: two backend kills → recovery, forced crash → UI-21 dump, enforced CSP, real version, ≤20-page cache. The gate needs app launch + fixture + CDP automation; if you cannot run it, report EXACTLY what is needed — never fake or skip it silently.

**Verify:** `dotnet test` Host.Tests + Security.Tests (exit 0); electron `npx tsc -p tsconfig.build.json`; frontend `npm run build`; scoped vitest. `CF_AGENT_ID=cf-wp14-finish`; port-47312 guard.

**Finish check:** 15/15 families parity proven; crash hooks wired; gate evidence paths (or precise gate blocker). Checkpoint-commit your work (subject `WP-12-14 ...`, only granted files, trailer). Progress note `audit-work/progress/wp14-finish-progress.md`.

**Stop rule (D-072):** fault outside granted files → stop + report file:line. Gate unrunnable → report, don't fake.

**Report ≤200 words:** families recorded, crash wiring, gate result/evidence, commit hash, blockers.
