# Recovery-screen diagnostics purge — read-only trace (2026-12-24)

Scope read: AGENTS.md, architecture/05-api-hub-and-mcp/04-metrics-and-diagnostics.md §10.5 (L17-25),
architecture/06-frontend-shell-and-ui/01-electron-shell-and-ui-stack.md §7.4 (L72-77), and the purge code path.
All claims CONFIRMED by reading code unless marked GUESS. No code changed; nothing run.

## 1. Can one click delete twice? — Yes, in one IPC call when the backend is ready

Path: `RecoveryView.tsx` L261-270 button `onClick={() => void purge()}` -> `purge()` L202-214 calls
`shellBridge().purgeDiagnostics?.()` (L206) -> `preload.ts` L49 `ipcRenderer.invoke('crawlforge:diagnostics-purge')`
-> `main.ts` L384 `ipcMain.handle(IPC_CHANNELS.diagnosticsPurge, () => recovery.purgeDiagnostics())`
-> `recovery-service.ts` L142 `async purgeDiagnostics()`.

- Phase 1 (backend delete): L144 `if (status.state === 'ready' && status.baseUrl !== null && status.sessionToken !== null)`
  then L145-148 `const response = await this.http.delete(\`${status.baseUrl}/api/diagnostics/artifacts\`, ...)`.
  Backend: `DiagnosticsController.cs` L61-70 `PurgeArtifactsAsync` -> L69 `_handler.PurgeArtifactsAsync(parsed, ...)`
  -> `MinidumpCrashHandler.cs` L247-250 -> `DiagnosticArtifactRegistry.cs` L172-199 `PurgeAsync` deletes every
  registered file (L183-187 `TryDeleteFile(entry.FilePath); _registry.Entries.Remove(entry);`).
- Reply shape: `DiagnosticsController.cs` L17 `record DiagnosticPurgeResponse(int PurgedCount)` serialized camelCase
  (`ApiJsonOptions.cs` L26 `PropertyNamingPolicy = JsonNamingPolicy.CamelCase`) inside `"data"`
  (`ApiJsonOptions.cs` L179 `writer.WritePropertyName("data")`) => `{"data":{"purgedCount":N}}`.
  Frontend contract agrees: `contracts/api/system.ts` L200-201 `readonly purgedCount: number;`.
- Receiver reads the wrong key: `recovery-service.ts` L155 `const purged = data?.purged ?? record.purged;`
  -> undefined for the real reply, L156 `if (typeof purged === 'number')` is false, no return.
- Phase 2 (local delete in the same call): falls through to L166-175 `let removed = 0; const artifacts =
  await this.listArtifacts(); ... await this.fs.deleteFile(artifact.path); removed++;`. `main.ts` L66
  `await fs.rm(filePath, { force: true });`. So one click issues backend DELETE, then shell deletes locally again.
- Reported count is Phase 2's `removed` (L177 `return removed;`), so a successful backend purge of N shows 0 or the
  leftover count — the "wrong name" bug (L155). CONFIRMED.
- When state is not `ready` (offline/recovering): Phase 1 skipped, only the local loop runs (L166-177).

## 2. What the user sees (`RecoveryView.tsx` L205-213, feedback at L273-277)

- Success (any non-throwing return): L207 `` `Purged ${purged} local diagnostic artifact${purged === 1 ? '' : 's'}. Nothing was transmitted.` ``
- Zero files: same string with `Purged 0 local diagnostic artifacts.`; also L206 `?? 0` shows "Purged 0" if the
  bridge member is absent. No distinct zero message. CONFIRMED.
- Failure: only if the IPC invoke rejects -> L209-210 `catch { setFeedback('Purge failed — artifacts remain local.'); }`.
  Per-file local delete errors are swallowed (L172-174 `catch (error) { this.logger.warn(...) }`), so partial failure
  still shows success with the lower count. CONFIRMED.
- Unreadable reply: L151 `JSON.parse(response.body)` throws or shape lacks a numeric field -> caught/ignored
  (L160-162 `// Fall through to the local count when the envelope is unexpected.`), silently deletes locally and
  reports success. Non-200 status (L149 `response.status === 200`) and null response (probe timeout/error,
  `main.ts` L155-156 `catch { return null; }`) also fall through silently to local deletion. CONFIRMED.
- Backend offline: `status.state !== 'ready'` skips HTTP (L144) and deletes local files directly; user sees the
  success message. If listing fails, `walk` L100-104 swallows the error -> "Purged 0". CONFIRMED.
  (Separate from purge: the list notice "The local backend returned an unreadable diagnostic artifact list." is
  `RecoveryView.tsx` L157, listing only.)

## 3. Same set of files? — No, the shell's local fallback is wider

- Backend deletes only registry entries: `DiagnosticArtifactRegistry.cs` L179-187 `_registry.Entries.Where(...)`;
  registry tracks files under `DiagnosticsOptions.cs` L51-54 `LogDirectory => ... "logs"`, `MinidumpDirectory =>
  ... "minidumps"` (root = `<data>/diagnostics`, L40-42). Unregistered files are never touched.
- Shell scans three roots recursively: `recovery-service.ts` L30 `['logs', 'diagnostics', 'crash-dumps']`, L79-87
  `listArtifacts`, L90-124 `walk` (depth 8, L33) pushes every non-directory entry (L117-122), no kind/registry filter.
  That includes unregistered files, `<data>/logs/*`, `<data>/crash-dumps/*`, handshake/port descriptors, and
  `<data>/diagnostics/artifacts.json` itself (the registry file; `DiagnosticArtifactRegistry.cs` L33, L48) — deleted
  in Phase 2 after the backend purge. CONFIRMED.

## 4. Where is the user asked to confirm? — Nowhere on this path

- `RecoveryView.tsx` L261-270: `<Button ... onClick={() => void purge()} ... data-testid="recovery-purge">Purge diagnostics</Button>`
  — no modal/confirm. No confirmation in `main.ts` L384 (`ipcMain.handle(IPC_CHANNELS.diagnosticsPurge, () => recovery.purgeDiagnostics())`).
- Also unconfirmed in Settings: `SettingsSurface.tsx` L364-365 `onClick={() => void purgeArtifacts()}` "Purge artifacts".
  (Only log-import purge has a confirm modal: `LogsSurface.tsx` L473-482; unrelated.) CONFIRMED.

## 5. Does any test connect the real sender to the real receiver? — No

- Electron test fakes the sender's wrong key: `electron/tests/recovery-service.test.ts` L54
  `return { status: 200, body: '{"data":{"purged":5}}' };` and L62 `expect(purged).toBe(5)` — never exercises
  `purgedCount`, and L65-66 asserts local files untouched, which hides Phase 2. CONFIRMED.
- `app/tests/electron/shell/ShellDiagnosticsConformanceTests.test.ts` L157-168 only tests the offline local path
  (`fs.files.size` -> 0); no ready-backend real shape.
- Backend tests assert the real name: `MinidumpLocalityTests.cs` L54 `GetProperty("purgedCount")`;
  `SystemSurfaceRouteTests.cs` L253-254 `ReadDataAsync<DiagnosticPurgeResponse>()` / `PurgedCount` — but never feed
  it into RecoveryService.
- `IpcContractConformanceTests.cs` L70-100 checks IPC channel names only, not payload keys. Frontend recovery tests
  (`app/tests/frontend/shell/recoveryArtifacts.test.tsx`) cover listing only, no purge button test. CONFIRMED
  (grep for `purged`/`purgeDiagnostics` across `app/tests` found only the above).

## 6. Files a repair would touch, and safe testing on throwaway files

Likely change set (no fix written): `app/src/electron/src/recovery/recovery-service.ts` (read `purgedCount` L155;
don't run local deletion after a successful backend purge L149-164); `app/src/electron/tests/recovery-service.test.ts`
(L54 fixture to real `{"data":{"purgedCount":5}}`, assert no local delete pass); a contract-conformance test under
`app/tests/CrawlForge.ContractConformance.Tests/` feeding the real controller/registry JSON into RecoveryService
(AGENTS.md "contract-conformance test that feeds the real producer output into the real consumer"). No backend or
frontend contract change needed since `purgedCount` is the frozen wire name (`system.ts` L201). CONFIRMED by reading
those files; test placement is a recommendation.

Safe testing: unit level with `FakeFileSystem`/`FakeHttp` (as in `recovery-service.test.ts` L18-31) seeded under a
throwaway `DATA_DIR = 'C:/data'`-style prefix; live level only against a temp dir passed via `CRAWLFORGE_DATA_DIRECTORY`
(`main.ts` L170-172 `const dataDirectoryOverride = process.env.CRAWLFORGE_DATA_DIRECTORY`) seeded with clearly named
throwaway files (`PurgeProbe-*/diagnostics/logs/*.log`, `diagnostics/minidumps/*.dmp`, `diagnostics/artifacts.json`),
never `%APPDATA%\CrawlForge` (AGENTS.md: owner's real projects must never be modified). I did not run any of this.
