# Job 9 — WP-12-10 O3: Archive settings UI (LongCat, pure UI)

**Outcome:** build the Archive settings section (export/import a project archive) against the already-complete backend. The shell MOUNT is WP-12-16 (held for January) — build the component, not the mount.

**Precondition:** Job 1 (re-lock) committed. (This part is pure UI; no contract change.)

**Files you may change:** NEW `app/src/frontend/src/surfaces/settings/ArchiveSection.tsx` + NEW `app/tests/frontend/settings/archiveSection.test.tsx`. Read-only references: `store/apiClient.ts:130-142` (archive export/import methods), `contracts/api/routes.ts:54-55`, `contracts/api/contracts-map.ts:233-234`. **Do NOT edit** backend, contracts, shell/, or other surfaces.

**Confirmed facts (scout-wp10):** archive backend is done — `ProjectArchivesController.cs:20,41`, `ProjectArchiveContracts.cs`, `ProjectArchiveService.cs`, `CoreServicesModule.cs:88`, `routes.ts:54-55` (GET `/api/projects/{id}/archive` ZIP, POST `/api/projects/archive/import`), `apiClient.ts:130-142`, `ProjectArchiveRouteTests.cs`. Only the UI is missing. **Database location/size settings are NOT buildable** — `contracts/api/system.ts` has no storage fields; that needs a contract (report it, do not invent).

**Build:** an `ArchiveSection` component that exports the active project's archive (ZIP download via the existing apiClient method) and imports an archive (file picker → POST import), with real progress/success/error states and honest empty/disabled states. Use the real wire shapes from apiClient/contracts-map.

**Tests:** real-shape vitest — export success/error, import success/error, empty/disabled states. 

**Verify:** frontend `npm run build` + `npx vitest run ../../tests/frontend/settings` (scoped), exit 0. `CF_AGENT_ID=cf-wp10-archive`; port-47312 guard if any live suite.

**Finish check:** component + tests green; mount left to WP-12-16 (report hand-off). Checkpoint-commit (subject `WP-12-10 Archive settings UI`, only your two new files, trailer). Progress note `audit-work/progress/wp10-archive-progress.md`.

**Stop rule (D-072):** database storage fields absent → report (needs contract), don't invent. Shell mount = WP-12-16 held. Fault outside your files → stop + report file:line.

**Report ≤150 words:** component behavior, tests, commit hash, mount hand-off, blockers.

**WP-12-10 remainder (NOT in this brief):** O1 schedule wire (limitOverrides + completion results) and O2 retention backend need NEW additive contracts → a CR + owner approval + re-lock first; O4 retention UI follows O2; O5 shell mounts belong to WP-12-16 (January). Dictionary DELETE is already covered by approved CR-033.
