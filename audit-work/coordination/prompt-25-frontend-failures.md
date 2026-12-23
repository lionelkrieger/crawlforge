# Job 10 — WP-12-21 frontend-failures (LongCat, test-only)

**Outcome:** fix the genuine queryBuilder timeout flake and ratchet the explorers sort-whitelist guard so it cannot stale again. The two named D-065 failures (vocabulary 70-vs-78, explorers sort-whitelist) are **already-fixed stale-test defects** (commit `29dc7b8`, AH-25) — verify green, NO product change.

**Files you may change:** `app/tests/frontend/tools/queryBuilder.test.tsx` (depth-cap test `:130`); `app/tests/frontend/grid/explorers.test.tsx` (`EXPECTED_SORTABLE` `:217-239`); optionally a shared sort-whitelist constant or a conformance test tying it to the backend. Read-only reference: `AuditExplorerController.cs` `TryBindSort`; `src/contracts/api/vocabulary.test.ts:58,298`; `vocabulary.ts:291-380` (78 keys).

**Confirmed facts (scout-fc-2):** vocabulary baseline 78 = catalog 78 keys (green); explorers `EXPECTED_SORTABLE.issues` now lists businessImportance/remediationEffort (green); `gates-and-judges.md:228-245` rules both stale-test defects, no product change. Genuine flake: `queryBuilder.test.tsx:130` "Test timed out in 5000ms" under CPU contention (suite 1 failed/952 passed).

**Build:** (A1) make `queryBuilder.test.tsx:130` deterministic — raise/relax the timeout, use fake timers, or reduce contention sensitivity; test-only, no product change. (A2) tie `EXPECTED_SORTABLE.issues` to the backend `TryBindSort` whitelist via a shared constant or a conformance test so it cannot stale. Confirm vocabulary + explorers tests green.

**Commands:** `npm test -w @crawlforge/frontend -- src/contracts/api/vocabulary.test.ts tests/frontend/grid/explorers.test.tsx tests/frontend/tools/queryBuilder.test.tsx`; parity `dotnet test app/tests/CrawlForge.Contracts.Tests --filter FrontendMirrorParityTests`. `CF_AGENT_ID=cf-wp12-21`; port-47312 guard.

**Finish check:** queryBuilder deterministic green; guard ratcheted; vocabulary/explorers green. Checkpoint-commit (subject `WP-12-21 ...`, only your files, trailer). Progress note `audit-work/progress/wp12-21-progress.md`.

**Stop rule (D-072):** if a failure is a real PRODUCT defect (not a test defect), stop + report file:line; do not change product code for stale tests.

**Report ≤150 words:** A1/A2 outcome, test results, commit hash, blockers.
