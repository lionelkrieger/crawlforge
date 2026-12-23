# WP-12-14 progress — cf-wp-12-14 (2026-12-23)

Checkpoint: 8987f04 (coordinator, unverified). No builder commits; no `npm install`.

## Priority items

1. **Metrics (10 absent families)** — 8/10 recorded at the real owned hub seam
   (`Api/Hubs/HubEventMetricRecorder.cs`, wired in `RealtimeHubService.PublishAsync`).
   Remaining (grant G7, backend frozen): `db_operation_duration_seconds`
   (`Data.Repositories/SqlRepository.cs:54,186`), `content_store_bytes`
   (`Data.ContentStore/CompressedContentStore.cs`).
2. **Real hub conformance / G3** — done. `SemanticJobProgressRelay` reads persisted
   `metric_summaries` + low-relevance findings; G6 DI factory. Real-producer tests:
   `Host.Tests/HubEventMetricConformanceTests.cs`, `SemanticJobProgressRelayTests.cs`.
3. **Native fault + discovery** — done (capability). Vectored handler in
   `Security/Diagnostics/{MinidumpCrashHandler,NativeMethods}.cs`; recursive recovery
   discovery in `electron/src/recovery/recovery-service.ts`. Production wiring
   (`CrawlForgeBackend.cs:152-163`) pending grant G8 (backend frozen).
4. **UI-24 + shell** — G4 route + `shell/RecoveryView.tsx`; G5 `MAX_WINDOWED_PAGES=20`;
   G1 CSP in `main.ts`; G2 typed surface; Compact palette entry. **G9 closed**:
   `preload.ts` + `main.ts` now expose/implement `getRecoveryReport` /
   `openDiagnosticsDirectory`, so the recovery report is reachable while the backend
   is down.

## Grants used

G1 (main.ts CSP), G2 (bridge.ts typed surface), G3, G4, G5, G6, **G9 (preload.ts +
main.ts G2 handlers + payload-inventory.json)**. G7/G8 granted but NOT started
(backend re-lock contention; await "backend free").

## G9 follow-up (2026-12-23)

- `payload-inventory.json` updated: expectedBridgeChannels 9→11,
  expectedTotalChannels 11→13; added `crawlforge:recovery-report` and
  `crawlforge:open-directory` entries (JSON validated, 13 channels).
- `PayloadInventoryTests` now pass (11/11 in the filtered run).
- **3 sibling tests still fail** because they hardcode the pre-G9 surface and are
  OUTSIDE the G9 grant (not yet edited):
  - `IpcContractConformanceTests.BridgeChannels_FrozenNine_MatchSpec`
    (IpcContractConformanceTests.cs:41 `Assert.Equal(9, ...)`, :29-40 hardcoded set)
  - `IpcContractConformanceTests.PreloadInline_ChannelsMatchBridge`
    (IpcContractConformanceTests.cs:58 `Assert.Equal(11, ...)`, :53-57 expected set)
  - `IpcContractConformanceTests.ShellBridge_MembersMatchContract`
    (IpcContractConformanceTests.cs:175 member list)
  Await grant to update these three to 11/13 + the two members.

## Verification (exit 0)

- `dotnet test CrawlForge.Host.Tests` — 69/69.
- `dotnet test CrawlForge.Security.Tests` — 95/95.
- electron `npx tsc -p tsconfig.build.json` — 0 (re-run after G9).
- frontend `npm run build` — 0.
- vitest `app/tests/electron/shell/ShellDiagnosticsConformanceTests.test.ts` — 14/14.
- vitest `app/tests/frontend/shell/store.test.ts` — 16/16.

## Phase gate (done_when)

Not yet run: needs app launch + fixture site + CDP automation (two backend kills →
recovery, forced crash → UI-21 dump, enforced CSP, real version, ≤20-page cache).
Will attempt; if not runnable here, report the exact command/CDP steps needed.
