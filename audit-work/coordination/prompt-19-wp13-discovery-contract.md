# Job 4 — WP-12-13 discovery determinism + §6.4 contract + conformance tests (LongCat) — NO sandbox security

**Outcome:** make plugin discovery/manifest deterministic and complete the §6.4 protocol contract, with real conformance tests. **Sandbox SECURITY is held for January — do NOT touch it.**

**Files you may change:** `app/src/electron/src/plugins/plugin-scanner.ts`; `app/src/electron/src/plugins/plugin-installer.ts`; `app/src/frontend/src/plugins/sandboxProtocol.ts`; `app/src/frontend/src/plugins/manifestValidator.ts`; tests `app/tests/electron/plugins/` and `app/tests/frontend/plugins/`. **Do NOT edit** `pluginManager.ts`, `pluginRegistry.ts`, `sandboxBridge.ts`, `sandboxFrame.ts`, `networkGrantGuard.ts` security logic, `main.ts`, `preload.ts`, `store/`, `shell/`, `App.tsx` (security held / WP-12-16).

**WARNING:** commit `2b0ae0b` contains partial, AUTH-interrupted edits to `sandboxBridge.ts`/`sandboxFrame.ts`/`sandboxProtocol.ts` — **unfinished and UNSAFE to rely on.** Re-verify `sandboxProtocol.ts` from the spec; do not trust the partial bridge/frame edits (they are security, held).

**Confirmed facts (scout-wp13):** scanner does not sort directory entries (`plugin-scanner.ts:111-120`); Electron prefilter accepts non-spec ids/unanchored semver and omits required description/engine (`:211-245`); installer relies solely on the prefilter (`plugin-installer.ts:53-95`). §6.4 `app.getInfo/api.get/hub.subscribe/storage/log` absent (`sandboxProtocol.ts:29-50`); completion carries `auditId/finalCounters/reportReady`, not the dashboard-summary payload; onLoad contribution completion must precede tab-strip finalization. Existing tests are synthetic (jsdom doesn't execute srcdoc; fake FS/delegate).

**Build:** (1) sort scanner entries deterministically; (2) prefilter enforces spec ids/anchored semver/required description+engine; installer validates independently via manifestValidator; (3) add the §6.4 protocol methods; completion carries the dashboard-summary payload; onLoad completion ordering; (4) add the plan-named `PluginLifecycleConformanceTests` + real producer→executed-consumer coverage (real registry→manager→bus/hubDemux→bridge integration using existing seams WITHOUT editing store/).

**Held (do NOT implement):** hook ACK/timeouts, three-failure quarantine, integrity re-consent, immediate revocation via host/frame rebuild, grantNetwork manifest-ref restriction, frame `event.source===parent`. Those are January security work.

**Verify:** electron `npx tsc -p tsconfig.build.json`; frontend `npm run build`; scoped vitest plugins — exit 0. `CF_AGENT_ID=cf-wp13-discovery`; port-47312 guard.

**Finish check:** determinism + §6.4 + conformance tests green; security files untouched. Checkpoint-commit (subject `WP-12-13 ...`, only granted files, trailer). Progress note `audit-work/progress/wp13-discovery-progress.md`.

**Stop rule (D-072):** fault outside granted files → stop + report file:line. Anything requiring security logic → report as January hand-off, don't implement.

**Report ≤200 words:** per-item status, tests, commit hash, January security hand-off, blockers.
