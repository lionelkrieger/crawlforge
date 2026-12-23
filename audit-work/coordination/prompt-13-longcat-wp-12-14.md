# Prompt 13 — WP-12-14 remainder (builder: longcat / LongCat-2.5-Preview, session cf-wp-12-14)

Dispatched 2026-12-23 by the coordinator. Read `AGENTS.md` first, then this brief. HEAD is `6496dbb` (checkpoint commits landed; preserve committed work). NO commits, no `npm install`. PowerShell; from `app`, `dotnet --version` must print 10.0.x — never the .NET 11 preview, never change `global.json`.

## Spec and ownership

Workpiece: `buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml` WP-12-14 (L1518–1582). Architecture slices: realtime hub §10.3/7.2, metrics §10.5, shell §12/7.2/7.4, security §6.8. Acceptance criteria 2, 19, 20, 21, 36, 41.

owned_paths (per plan): backend `CrawlForge.Api/{Hubs,Metrics}`, `CrawlForge.Host/Diagnostics`, `CrawlForge.Security`; Electron `src/{windows,recovery,startup,supervisor}`; `frontend/src/shell`; tests `{CrawlForge.Host.Tests, CrawlForge.Security.Tests, electron/shell}`.

**Narrow same-day orchestrator grants** (D-036/D-064 precedent; recorded in the 2026-12-23 hand-over; WP-12-16 is blocked until WP-12-14 is done, so ownership is sequential, never concurrent):

- G1 `app/src/electron/src/main.ts` — CSP enforcement only: consume the existing pure CSP builder (`windows/renderer-security.ts:32-63`, currently has no consumer).
- G2 `app/src/electron/src/preload/bridge.ts` — add recovery-report / open-directory IPC only (bridge.ts:46-69 lacks them).
- G3 `app/src/backend/CrawlForge.Host/Composition/SemanticJobProgressRelay.cs` — replace fabricated zero pass summaries (lines 42-57) with persisted counts.
- G4 `app/src/frontend/src/App.tsx` — recovery route mapping only (`?route=recovery` currently maps to hub, lines 25-35).
- G5 `app/src/frontend/src/store/windowedCache.ts` — cache cap 24 → ≤20 only (lines 12-14).
- G6 `Host/Composition/EngineServicesModule.cs` — only if a DI change is strictly required for G3; minimal diff.

Anything outside owned_paths + G1–G6: **stop that item and report the exact file:line** to request a grant. This applies especially to metric producers in DB/content/audit-pipeline code.

## Remaining work (priority order; scout-verified 2026-12-23)

1. **Record the 10 absent metric families at real producers.** They are only declared (`Api/Metrics/MetricFamilyCatalog.cs:14-56`); only hub connections call `Record` (`Api/Hubs/RealtimeHubService.cs:153,172`). Prove real audit → `/metrics` parity across all 15 families. Prefer seams inside owned paths; where instrumentation must land outside, stop-and-report per the grant rule.
2. **Real hub conformance.** Apply G3, then drive all 19 real producer payloads (`Api/Hubs/HubEventCatalog.cs:11-110`) through the real frontend guards/demux in fixture flows. The uncommitted conformance tests are synthetic dispatch / self-recorded metrics / pure-helper checks — replace or augment them with real-producer → real-consumer contract-conformance tests (AGENTS.md wire-shape gotcha).
3. **Native-fault dump + artifact discovery.** `CrawlForge.Security/Diagnostics/MinidumpCrashHandler.cs:23-29` covers managed `UnhandledException` only — add native-fault capture. `electron/src/recovery/recovery-service.ts:67-88` scans non-recursively and misses the actual `diagnostics/{logs,minidumps}` layout (`DiagnosticsOptions.cs:50-54`) — make discovery recursive; dumps must be local, viewable, purgeable.
4. **UI-24 + shell wiring + gate.** Build/mount the UI-24 recovery screen (G4 route), recovery/open-directory IPC (G2), enforce CSP in main (G1), add Compact to the command palette, cache ≤20 (G5). Then run the full gate: fixture event/metric coverage, two backend kills → recovery, forced crash → UI-21 dump, enforced CSP, real version, ≤20-page cache.

Already done on disk (do not redo): hub catalog/cadence/routing, DI + heartbeat + compact registration, embedding relay registration (`EngineServicesModule.cs:552-562` — CODEMAP's "no producer" lead is STALE), UI-23 telemetry/JS-heap/Compact rendering, settings artifact list/purge, real `/api/version`.

## Do NOT touch

WP-12-16-owned `Host/{Execution,Composition}` beyond G3/G6, other `store/` files, explorers/specialist barrels; WP-12-10/12/13 files (including `WafWiringTests.cs`); architecture/, buildplan/, the register, CODEMAP.

## Concurrency and verification

A contract gate-runner and the WP-12-12 builder are active. Before ANY suite that starts `LiveBackendFixture`, check port 47312 (`netstat -ano | findstr ":47312"`); if busy, wait 60 s and retry (≤10×). `$env:CF_AGENT_ID='cf-wp-12-14'`. NEVER set `CF_UPDATE_SNAPSHOTS` or edit captured baselines.

Verify: scoped dotnet tests (Host/Security), electron `npx tsc -p tsconfig.build.json`, frontend build + scoped Vitest — all exit 0 with output; real-producer conformance evidence; gate runs per done_when with evidence paths.

## Report (max ~400 words + evidence paths)

Per-item status; grants used; blockers with exact file:line for ungranted needs; test/gate exit codes + evidence paths; mounting hand-off notes for WP-12-16.
