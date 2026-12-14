# Agentic harness optimisation for CrawlForge

- **Date:** 2026-12-15
- **Source material:** `Optimizing Electron Repos for Agents.md` (repository engineering for AI coding agents in Electron applications)
- **Scope:** `E:\Crawlforge`
- **Status:** recommendations only. No repository files were changed.

## 1. Why this is worth doing

The source document's thesis is that a repository used by coding agents should be engineered as an **execution harness** - compiler-enforced process boundaries, typed cross-process contracts, fast deterministic verification and lean context - rather than as a long prompt. Its cited evidence says harness design dominates **cost, failure modes and long-horizon drift**, while raw model capability often remains the binding constraint on hard reasoning.

Numbers from the source worth remembering:

| Claim | Figure |
|---|---|
| Token swing per solved task across harnesses | up to **40x** |
| Median runtime change with an actionable root `AGENTS.md` | **-28.64%** |
| Median output-token change with the same file | **-16.58%** |
| Agents following a stale instruction file over working code | **90.1%** of choices |
| Code adherence after a user-level "code wins" precedence sentence | 4.2% -> **91.4%** |
| Billed spend attributable to prompt cache writes/reads | ~**87%** |
| Build-time gain after removing barrel files (Atlassian) | **-75%** |
| Token reduction from TypeScript LSP vs grep (CircleCI benchmark) | **30-33%** |

CrawlForge already has unusually strong *process* discipline (source-of-truth loop, builder permission locks, contract-conformance and acceptance test projects, a fixture site, a runtime-probe evidence culture). The gap is that most of those rules are enforced by **convention, review and prose**, not mechanically, and that the JavaScript/Electron half of the repository has almost no automated gates. The source document is essentially a catalogue of ways to make the existing discipline self-enforcing.

## 2. Evidence basis

Inspected in this session:

- [CLAUDE.md](CLAUDE.md) (57 lines (41 non-blank)), [.claude/settings.json](.claude/settings.json), [.claude/settings.builder.json](.claude/settings.builder.json)
- [app/package.json](app/package.json), workspace package files for frontend, electron, mcp adapter, tests
- [app/tsconfig.base.json](app/tsconfig.base.json), [electron tsconfig](app/src/electron/tsconfig.json), [frontend tsconfig](app/src/frontend/tsconfig.json)
- [app/src/electron/src/main.ts](app/src/electron/src/main.ts), [preload.ts](app/src/electron/src/preload.ts), [preload/bridge.ts](app/src/electron/src/preload/bridge.ts)
- Directory topology of `app/src`, `app/tests`, `app/packaging`, `docs/`, `audit-work/`
- Test inventory (`app/tests/**/*.csproj`, `app/tests/**/*.test.ts`), fixture site files
- Root and app `.gitignore`, absence of `.github/`, lint configs, git hooks, `AGENTS.md`

Not inspected in depth: the internals of the .NET test projects, the full Electron main process, packaging scripts. Where a statement is an inference rather than an observation it is marked **(risk)**.

## 3. Condensed principles

1. **Harness over prompt.** Spend effort on the repository's executable constraints, not on longer instruction files.
2. **Make drift structurally impossible.** Compiler and linter boundaries with remediation text in the error, not prose warnings.
3. **One canonical context map, three tiers.** Small always-on root map; path-scoped rules; on-demand skills.
4. **Measure cost per verified task.** Cut static early context, keep cache prefixes stable, avoid lossy tool-output compression that causes recovery turns.
5. **Deterministic judges before parallelism.** Scale concurrency only after a single loop has reliable verification and clean recovery.
6. **Demote repeated human corrections.** Every repeated review comment becomes a lint rule, type, factory or test.

## 4. Findings and recommendations

Priority: **P0** = do first, high leverage or blocks the rest; **P1** = next wave; **P2** = compounding improvement.

### Layer 1 - Context engineering

#### AH-01 (P0) One canonical agent map with a shim for other tools

- **Principle:** one canonical root instruction file, 50-100 lines, imported by tool-specific files instead of duplicated.
- **Current state:** [CLAUDE.md](CLAUDE.md) is 57 lines (41 non-blank) and already lean. There is no `AGENTS.md` anywhere in the repository, so Codex/Cursor/Copilot-style agents receive no orientation. The source document notes 42.2% of popular repos carry multiple formats and 16.1% of AGENTS.md/CLAUDE.md pairs have already diverged.
- **Recommendation:** make `AGENTS.md` canonical and reduce `CLAUDE.md` to `@AGENTS.md` plus Claude-specific notes (session profiles), or keep `CLAUDE.md` canonical and add an `AGENTS.md` pointer. Do not maintain two full copies. Keep the file under 100 lines; move detail into tiers.
- **Acceptance check:** a single file contains the build/run facts; the other contains only an import line and tool-specific notes; no duplicated paragraphs.

#### AH-02 (P1) Path-scoped rules for the real process zones

- **Principle:** Tier 2 rules load only when touching the relevant subtree.
- **Current state:** `.claude/` contains only permission settings. All guidance is global in CLAUDE.md, so Electron, React, .NET and test conventions compete for the same always-on budget.
- **Recommendation:** add `.claude/rules/*.md` with `paths:` frontmatter (Claude Code reads only `paths:`; other fields are silently ignored) for:
  - `app/src/electron/**` - preload is sandboxed and self-contained; no Node builtins in preload; channel constants; main-process security factories.
  - `app/src/frontend/**` - renderer must never import `electron` or Node; all backend access through `contracts/`; design tokens and ARIA conventions.
  - `app/src/backend/**` - .NET conventions, DI registration, contract ownership.
  - `app/tests/**` - fixture-site reset/verify discipline, never touch owner data.
  - `architecture/**`, `buildplan/**` - read-only; builders must not edit.
- **Acceptance check:** each rule file is under ~40 lines and contains only conventions not already enforced by a linter.

#### AH-03 (P1) Skills for the recurring multi-step runbooks

- **Principle:** Tier 3 on-demand procedures, ~30-100 tokens of discovery metadata upfront.
- **Current state:** no skills directory. The same multi-step procedures live in prompts, build plans or reviewer heads.
- **Recommendation:** add skills for: *add an IPC channel* (shared constant -> main handler -> preload bridge -> parity test), *run a fixture audit* (reset -> audit through UI/MCP -> check `nonGet`), *add a UI surface bound to a capability* (capability ID -> surface map -> route -> tests), *package and verify fuses*.
- **Acceptance check:** each skill has a one-line description and a full runbook, and is referenced from the root map.

#### AH-04 (P1) Adapt the "code wins" precedence rule to a spec-first repo

- **Principle:** stale instructions are an active drift vector; a user-level precedence sentence moved code adherence from 4.2% to 91.4% and eliminated destructive rewrites.
- **Current state:** CrawlForge governance says the opposite for normative documents: architecture is the only specification and code must be fixed to match it ([SOURCE-OF-TRUTH-LOOP.md](audit-work/SOURCE-OF-TRUTH-LOOP.md)).
- **Recommendation:** add a one-sentence precedence rule at user level, but scoped: *for descriptive documentation (CODEMAP, user guide, comments, audit claims), existing code wins; for `architecture/`, `buildplan/` and the register, the specification wins and the code must be fixed.* This keeps the source document's mechanism without breaking CrawlForge's authority chain.
- **Acceptance check:** the sentence exists in the user-level config and is echoed in the root map.

#### AH-05 (P1) Remove barrels and enforce grep-able exports

- **Principle:** re-export barrels obscure go-to-definition and inflate module graphs; Atlassian measured -75% build time, ~-50% unit test time, -88% affected tests per build.
- **Current state:** 26 `index.ts` files under `app/src/frontend/src` (e.g. `contracts/index.ts`, `contracts/api/index.ts`, `contracts/common/index.ts`, `contracts/hub/index.ts`, `contracts/plugins/index.ts`, `contracts/store/index.ts`).
- **Recommendation:** remove re-export barrels in favour of direct module imports; add `noBarrelFile` plus `import/no-default-export` once a linter exists (AH-08). Migrate incrementally, one contracts subtree at a time, running typecheck after each.
- **Acceptance check:** no file whose entire content is re-exports; each exported symbol has one canonical name.

#### AH-06 (P2) Budget MCP and prefer CLI + skills for agent tooling

- **Principle:** large MCP servers consume tens of thousands of tokens before work starts; prefer CLI plus concise skills and deferred schema loading.
- **Current state:** CrawlForge ships a local MCP server as a product feature, and this session has Serena available. The source document's point is about *agent tooling*, not the product.
- **Recommendation:** distinguish the shipped MCP server from the development tooling. For development, keep exactly one code-navigation MCP (Serena) and prefer CLI (`dotnet`, `npm`, `gh`, `ast-grep`) elsewhere. If more servers are added, use deferred tool loading.
- **Acceptance check:** documented list of MCP servers enabled for development sessions and why.

### Layer 2 - Mechanical boundaries and security

#### AH-07 (P0) Per-zone TypeScript project references and a `tsc -b` gate

- **Principle:** each execution zone gets its own composite project reference so forbidden cross-process imports fail with a compiler error, not a runtime surprise.
- **Current state:** [tsconfig.base.json](app/tsconfig.base.json) is shared directly by the electron and frontend workspaces; there are no project references and no root solution tsconfig. Frontend gets DOM libs; electron inherits ES2022 only while `@types/node` is hoisted. Nothing distinguishes shared contracts, main, preload and renderer.
- **Recommendation:** add `tsconfig.shared.json` (no DOM, no Node), `tsconfig.electron-main.json` (Node + electron/main), `tsconfig.preload.json` (electron/renderer only), `tsconfig.web.json` (DOM only), and a root solution file with `references`, `composite: true`, `emitDeclarationOnly` into a gitignored cache. Wire `tsc -b` into build/typecheck so Vite's esbuild cannot ship unchecked types.
- **Acceptance check:** an import of `electron` from the renderer or `node:fs` from the preload fails at typecheck, and CI runs `tsc -b`.

#### AH-08 (P0) Boundary lint rules with remediation text

- **Principle:** dependency-cruiser for transitive graph validation, plus fast per-file lint overrides; embed the exact fix in the error message.
- **Current state:** no linter of any kind (no ESLint, oxlint, Biome or dependency-cruiser config). Nothing prevents cross-zone imports in JS/TS.
- **Recommendation:** add dependency-cruiser with CrawlForge-specific rules:
  - renderer -> electron / Node builtins / preload / main: forbidden
  - preload -> Node builtins / main: forbidden
  - main -> renderer: forbidden (IPC only)
  - shared contracts -> Node / electron / any process code: forbidden
  - frontend -> backend internals: forbidden (only `contracts/` and loopback APIs)

  Mirror the per-file cases in oxlint or ESLint `no-restricted-imports`. Error messages must contain the fix, e.g. *"The renderer must not import electron. Fix: add the channel to IPC_CHANNELS in preload/bridge.ts, implement handleSecure in main.ts, expose it via contextBridge, invoke window.crawlForgeShell.*"*.
- **Acceptance check:** a deliberately added forbidden import fails locally and in CI with the remediation text visible.

#### AH-09 (P0) IPC single source of truth and a real parity test

- **Principle:** typed channel constants, runtime schema validation, no raw `ipcRenderer` on `window`, no `sendSync`, plain `Result` objects instead of thrown errors across IPC.
- **Current state:** [preload.ts](app/src/electron/src/preload.ts#L40) hard-codes channel strings while [bridge.ts](app/src/electron/src/preload/bridge.ts) owns `IPC_CHANNELS`; the preload comment says `bridge.ts` is kept in sync by contract tests, so a parity check may already exist - it should be strengthened rather than invented. The preload exposes named functions only (good) and wraps the push subscription with an unsubscribe closure (good). `showFileDialog` passes `request: unknown` and the main handler at [main.ts:324](app/src/electron/src/main.ts#L324) dereferences `request.mode` without a schema parse. Handlers do not validate `event.senderFrame`. `crawlforge:get-bridge` returns the handshake descriptor to any sender.
- **Recommendation:**
  1. Generate or import channel names from one constants module. Sandboxed preloads cannot require local modules, so either generate `preload.ts` from the shared constant at build time or keep the parity test as the enforced link.
  2. Zod-parse every IPC payload in the main process before use.
  3. Add `handleSecure()` with sender-frame origin validation and thin handlers.
  4. Return `Result<T, IpcError>` objects from `ipcMain.handle` instead of throwing.
  5. Extend the parity test to enumerate every `window.crawlForgeShell` key and assert 1:1 against `IPC_CHANNELS` **and** `ipcMain` registrations.
- **Acceptance check:** deleting a preload member or renaming a channel breaks a test; an invalid payload is rejected with a typed error, not a TypeError.

#### AH-10 (P1) Single-Door window and IPC factories enforced by lint

- **Principle:** forbid raw `BrowserWindow` / `ipcMain.handle` outside audited factories via `electron-security/require-factory`; enforce `contextIsolation`, `sandbox`, `nodeIntegration: false`, deny-by-default permissions, navigation allowlist and window-open denial in one place.
- **Current state:** [main.ts:199](app/src/electron/src/main.ts#L199) constructs `BrowserWindow` directly with `contextIsolation: true`, `nodeIntegration: false`, `sandbox: true` (good settings, but repeated at each call site). `ipcMain.handle/on` are registered inline in a 406-line `main.ts`. `setWindowOpenHandler` at [main.ts:387](app/src/electron/src/main.ts#L387) opens any `http(s)` URL externally without an origin allowlist - the exact `no-open-external-with-dynamic-url` case.
- **Recommendation:** extract `createSecureWindow()` and `handleSecure()`; add an origin allowlist for external links and a branded `ValidatedUrl` type so dynamic strings cannot reach `shell.openExternal` without parsing. Add the lint rule once AH-08 lands.
- **Acceptance check:** a new `BrowserWindow` or `ipcMain.handle` outside the factory fails lint; external links to non-allowlisted origins are blocked.

#### AH-11 (P2) Serve the packaged renderer over `app://` with strict CSP, and verify fuses

- **Principle:** `file://` cannot receive HTTP CSP headers and inherits extra privileges unless restricted; flip security fuses at release packaging only, and keep inspect arguments enabled in E2E builds.
- **Current state:** [CLAUDE.md](CLAUDE.md) states the frontend loads over `file://` and Vite `base` must stay `'./'`. [app/packaging](app/packaging/) has a `verify-packaging.ps1` but no fuse configuration was found in the shallow listing.
- **Recommendation:** register a privileged `app://` scheme before `app.whenReady()`, validate paths against traversal, serve packaged assets with `default-src 'self'; script-src 'self'; object-src 'none'; base-uri 'none'`, and branch dev CSP on `!app.isPackaged`. Flip fuses (RunAsNode false, node options env false, cookie encryption, asar integrity, only-load-from-asar, file-protocol extra privileges false) in release packaging, not in E2E binaries. Keep `EnableNodeCliInspectArguments` enabled in E2E builds or Playwright launch will time out.
- **Acceptance check:** packaged app has the CSP header and expected fuse bits; E2E still launches.

#### AH-12 (P1) Add a .NET architecture test

- **Principle:** the nine boundary rules are language-agnostic; project references are only the first layer.
- **Current state:** [CrawlForge.Boundary.Tests](app/tests/CrawlForge.Boundary.Tests/) and a governance analyzer already exist, and project references block direct illegal assembly references. But no ArchUnitNET or NetArchTest package is referenced (verified: zero matches in `app/Directory.Packages.props`), so namespace/type-level direction and transitive drift are unguarded.
- **Recommendation:** add ArchUnitNET or NetArchTest to the boundary test project and encode layer direction: `Contracts` depends on nothing; `Data.*` may use `Contracts`; `Api` must not consume `Data.Sqlite` directly; `Audit` must not depend on `Api`; only `CrawlForge.Host` composes DI. Give every rule a fix message. Keep the governance analyzer for what it already covers.
- **Acceptance check:** a deliberately added namespace-level violation fails the boundary test.

### Layer 3 - Verification speed

#### AH-13 (P0) Failure-only `agent:*` scripts for both stacks

- **Principle:** compact, deterministic output; avoid lossy stdout proxies that cause recovery turns.
- **Current state:** `app/package.json` has only `typecheck` and `test` fan-outs. There are no `agent:*` wrappers, and .NET commands are not exposed from the root at all.
- **Recommendation:** add scripts such as:
  - `agent:dotnet:build` -> `dotnet build -v q`
  - `agent:dotnet:test` -> the accepted test set with a minimal logger
  - `agent:typecheck` -> `tsc -b --pretty false`
  - `agent:lint` -> oxlint + depcruise `--output-type err-long`
  - `agent:test:electron`, `agent:test:renderer`, `agent:test:ipc` -> vitest with minimal reporter and bail

  Set `NO_COLOR=1`. Document them at the top of the root map.
- **Acceptance check:** each script prints a short pass line or the first actionable failure, not a wall of noise.

#### AH-14 (P1) Split vitest into projects and type the bridge stub

- **Principle:** isolate unit, bridge-contract and renderer tests; type the `window` stub against the real interface so a contract change breaks compilation and tests together.
- **Current state:** only the MCP adapter has a `vitest.config.ts`. The frontend workspace has jsdom installed but no config; `tests/electron` is a placeholder; `tests/frontend` holds the real suites.
- **Recommendation:** define `test.projects` for `electron` (node), `renderer` (jsdom) and `ipc-contract` (node, loading the real preload against a mocked `contextBridge`). Add a `renderer-bridge-stub.ts` typed against `CrawlForgeShellBridge`, never `any`.
- **Acceptance check:** `window.crawlForgeShell` shape changes break renderer typecheck and the ipc-contract suite.

#### AH-15 (P1) Built-bundle Playwright Electron E2E

- **Principle:** launch compiled output, not source; ephemeral user data per test; stub native dialogs; prefer accessibility snapshots over pixels; traces only on failure.
- **Current state:** UI probing is CDP-based against a copy of the launch script (documented in CLAUDE.md), the fixture site is solid, and .NET E2E/acceptance tests exist. No Playwright Electron harness was found.
- **Recommendation:** add a lean Playwright suite that launches the built shell with `--user-data-dir` pointing at a temp directory, stubs `dialog.showOpenDialog/showSaveDialog/showMessageBox` via `electronApp.evaluate()`, pipes renderer console to test logs, and asserts against the fixture site using `ariaSnapshot`/role-name locators. Do not duplicate the .NET acceptance coverage; target shell wiring, preload bridge and UI reachability.
- **Acceptance check:** the suite runs headless on Windows, and a broken preload bundle fails it while unit tests still pass.

#### AH-16 (P1) Anti-tampering hooks and integrity gates

- **Principle:** block suppression and bypass flags; lock governance files in the tool loop.
- **Current state:** [settings.builder.json](.claude/settings.builder.json) already implements the governance lock for builder sessions (architecture, buildplan, register, decisions log, fixture expectations). No git hooks and no CI exist.
- **Recommendation:** generalize the lock to default sessions with narrow exceptions, and block `--no-verify`, `HUSKY=0` and lint-suppression edits. Mirror the same checks in CI so a local bypass is caught at the gate.
- **Acceptance check:** a commit editing `architecture/` under a builder profile is rejected both locally and in CI.

### Layer 4 - Meta loop and parallel agents

#### AH-17 (P0) Add CI

- **Principle:** automated deterministic judges; the harness rots without maintenance.
- **Current state:** there is no `.github/` directory and no CI configuration anywhere in the repository.
- **Recommendation:** one workflow running: `dotnet build` + the accepted .NET test projects, `npm run typecheck`, `npm test`, dependency-cruiser, the vitest projects, and the doc-drift check (AH-19). Use the pinned SDK from `global.json` and a pinned Node version. Start advisory for flaky suites, then gate.
- **Reach caveat:** `origin` is GitHub, but agents never push (push is deny-listed, and [CLAUDE.md](CLAUDE.md) says never push) and there are no git hooks. CI alone therefore only gates what the owner pushes; pair it with a local gate entry point (AH-22) or builder-side work stays ungated.
- **Acceptance check:** a PR with a boundary violation, a failing typecheck or a stale doc path fails CI.

#### AH-18 (P1) Pin the Node toolchain

- **Principle:** reproducibility; the source document explicitly recommends a package-manager pin.
- **Current state:** `app/package.json` declares `engines.node >= 22.12.0` and has a `package-lock.json`, but no `packageManager` field or `.nvmrc`. The .NET side is already pinned via `global.json` (good).
- **Recommendation:** add `"packageManager": "npm@<exact>"` and a Node version file; make CI use it.
- **Acceptance check:** a fresh checkout installs with the same Node and npm versions as CI.

#### AH-19 (P1) Doc-drift check

- **Principle:** instruction files rot; fail the build when cited paths, scripts or versions no longer exist.
- **Current state:** the root map, [CODEMAP.md](app/CODEMAP.md) and the user guide cite paths, ports and commands. `CODEMAP.generated.md` exists, suggesting partial generation already.
- **Recommendation:** add a small script (or `ctxharness scan` / `ctxlint diff --fail-on-stale`) that extracts path-like and command-like references from the root map and CODEMAP, checks existence, and fails CI. Schedule a doc-gardening sweep for the larger architecture corpus rather than blocking on it.
- **Acceptance check:** removing a referenced file fails CI with the exact stale reference named.

#### AH-20 (P1) Worktree isolation for parallel builders

- **Principle:** per-worktree app data, ports, instance locks and window/artifact suffixes; a real incident wiped production keys via a test cleanup script.
- **Current state:** [.agents/worktrees](.agents/worktrees/) exists, per-agent `artifacts-cf-wp-*` / `runner-cf-wp-*` directories are gitignored, and builders already run in parallel. But app data is shared at `%APPDATA%\CrawlForge`, ports are fixed (47311, 9222/9223), and the backend port is handshake-discovered.
- **Recommendation:** add a `CRAWLFORGE_DATA_DIR` (and Electron `--user-data-dir`) override used by tests and parallel builders; allocate ports per worktree instead of fixed globals; suffix the single-instance lock per branch in dev/test; never let cleanup code resolve an un-overridden global path. The existing rule that the owner's real projects must never be touched is the human version of this; make it mechanical.
- **Acceptance check:** two worktrees can run the app and tests simultaneously without port, SQLite or userData collisions, and a cleanup script cannot resolve the real `%APPDATA%\CrawlForge` when the override is set.

#### AH-21 (P2) Demote repeated review comments and apply "parallelize last"

- **Principle:** every repeated correction becomes a permanent check; scale concurrency only after one loop is reliable.
- **Current state:** CrawlForge already runs many builders in parallel and records reports/reviews per phase.
- **Recommendation:** track repeated review findings and convert them into lint rules/types/tests at the earliest enforcing layer. Given parallelism is already high, explicitly assess whether the single-agent loop has deterministic judges and clean recovery before adding more concurrent builders.
- **Acceptance check:** each recurring finding has a corresponding automated check or a written reason it cannot be automated.

## 5. Priority summary

| ID | Recommendation | Priority | Effort |
|---|---|---|---|
| AH-17 | CI workflow | P0 | M |
| AH-13 | `agent:*` failure-only scripts | P0 | S |
| AH-07 | Per-zone tsconfig references + `tsc -b` | P0 | M |
| AH-08 | Boundary lint rules with fix messages | P0 | M |
| AH-09 | IPC single source of truth + parity test | P0 | M |
| AH-01 | Canonical AGENTS.md + shim | P0 | S |
| AH-05 | Remove barrels | P1 | M |
| AH-02 | Path-scoped rules | P1 | S |
| AH-03 | Skills for runbooks | P1 | S |
| AH-04 | Scoped precedence rule | P1 | S |
| AH-10 | Single-Door factories | P1 | M |
| AH-14 | Vitest projects + typed bridge stub | P1 | M |
| AH-15 | Playwright Electron E2E | P1 | L |
| AH-18 | Pin Node toolchain | P1 | S |
| AH-19 | Doc-drift check | P1 | S |
| AH-20 | Worktree isolation | P1 | M |
| AH-11 | `app://` + CSP + fuses | P2 | L |
| AH-12 | .NET architecture test | P1 | M |
| AH-16 | Anti-tampering gates | P1 | S |
| AH-21 | Review-comment demotion / parallelize-last | P2 | S |
| AH-06 | MCP budgeting | P2 | S |

Effort: S = under a day, M = a few days, L = a week or more.

## 6. What does not transfer

- **Electron four-zone/UtilityProcess advice.** CrawlForge's heavy work runs in the .NET backend, so the meaningful boundary is assembly + loopback HTTP/SignalR/MCP, not `process.parentPort`.
- **Native SQLite ABI clashes.** SQLite is on the .NET side (`Microsoft.Data.Sqlite`), not in the Electron process.
- **"AGENTS.md is canonical over the specification."** Directly conflicts with CrawlForge's source-of-truth loop. Keep architecture normative; apply code-precedence only to descriptive docs (AH-04).
- **oRPC/tRPC/EIPC comparisons.** The shell IPC surface is small. The transferable principle is single-source-of-truth contracts plus parity tests, which is already CrawlForge's strongest cultural asset on the .NET side.
- **LSP install advice.** C# tooling and Serena are already available here.

## 7. Suggested rollout

**Phase A (this week):** AH-17 CI skeleton, AH-13 scripts, AH-01 root map. These make every later change measurable.

**Phase B (next):** AH-07 and AH-08 (zone boundaries), AH-09 (IPC parity), AH-05 (barrels), AH-14 (vitest projects).

**Phase C:** AH-15 E2E, AH-20 worktree isolation, AH-19 doc drift, AH-10 factories.

**Phase D (compounding):** AH-11 CSP/fuses, AH-16 gates, AH-21 demotion loop, AH-06 MCP budget.

## 8. What CrawlForge already does well (protect these)

- [CLAUDE.md](CLAUDE.md) is 57 lines (41 non-blank) - already inside the recommended budget.
- Contract-conformance and acceptance test projects exist, which is the discipline the source document says most repos lack.
- The fixture site with reset/requests verification is exactly the deterministic judge needed for E2E.
- Builder permission deny-lists exist in [settings.builder.json](.claude/settings.builder.json) - useful, but they are permission lists rather than hooks, so they do not cover arbitrary Bash commands or MCP tools; see AH-16.
- Per-agent artifact directories show worktree-aware output hygiene already.
- The .NET SDK is pinned via `global.json`.

## 9. Addendum (2026-12-15): verification pass and additional items

Added after an independent review. Each claim was re-checked in the repository unless marked *reported*.

### 9.1 Corrections

| # | Correction | Affected |
|---|---|---|
| C1 | [CLAUDE.md](CLAUDE.md) is **57 lines** (41 non-blank), not 41. The earlier count came from `Measure-Object -Line`, which ignores empty lines. Still inside the 50-100 budget. | §2, AH-01, §8 |
| C2 | The builder locks are **permission deny-lists**, not hooks. They do not cover Bash (`grep -r`, custom scripts) or MCP tools. AH-16 is raised to P1. | §8, AH-16 |
| C3 | CI reach: `origin` is GitHub, but agents never push and there are no git hooks, so CI only gates what the owner pushes. Pair it with a local gate entry point. | AH-17 |

### 9.2 Additional recommendations

#### AH-22 (P0) CI must invoke the gates that already exist

- **Principle:** deterministic judges; do not build a weaker parallel gate next to the real one.
- **Current state:** [run-phase-gates.ps1](app/tools/gates/run-phase-gates.ps1) exists and executes the per-phase `orchestrator_gates` from the buildplan YAML - host build, frontend build, electron `tsc`, solution tests, contract conformance, `governance-analyzer`, [check_traceability.py](audit-work/register/check_traceability.py), [check_buildplan.py](audit-work/register/check_buildplan.py) and [run_fixture_acceptance.py](app/tests/fixture-acceptance/run_fixture_acceptance.py). AH-17's job list was a generic subset that omitted all of these, which would leave the strongest enforcement orchestrator-only.
- **Recommendation:** have CI call `run-phase-gates.ps1` (or the same command list) for the current phase, plus the new JS gates from AH-08 and AH-14. If a phase file is awkward in CI, add a non-phase "repo gate" mode to the script rather than duplicating its command list. Keep gate logs as CI artifacts.
- **Acceptance check:** a governance, traceability, buildplan or fixture-acceptance failure fails CI - not only `dotnet build` or `npm test`.

#### AH-23 (P0) Bench harness pins a stale pre-built Host DLL

- **Principle:** launch built output, never a stale artifact; a stale Host or preload build is the most frequent "passes unit, fails E2E" defect.
- **Current state:** [harness.ts](app/tests/frontend/grid/bench/harness.ts#L94) hard-codes `app/src/backend/CrawlForge.Host/bin/cf-wp-00-03/Debug/net10.0/CrawlForge.Host.dll` and never builds it; `CF_BENCH_HOST_DLL` is only an override. *Reported:* this has already produced a false "Host exited early" failure on an unrecognised WAF challenge class.
- **Recommendation:** build the Host before the bench in the gate, or fail when the DLL is older than the newest source file. Keep the env override for CI. Prefer a stable output path over an agent-scoped `bin/cf-wp-00-03`.
- **Acceptance check:** a clean checkout either builds automatically or fails with "Host DLL stale - run build", never a misleading runtime error.

#### AH-24 (P1) Conformance snapshots are a non-deterministic judge

- **Principle:** deterministic judges; unstable baselines train agents and reviewers to ignore diffs.
- **Current state:** `app/tests/CrawlForge.ContractConformance.Tests/captured/` holds 74 committed files that regenerate on every run. *Reported:* a fully green run rewrote 51 of them (~2,149 insertions / 2,769 deletions), mixing real contract changes with runtime counter drift, so every close needs manual triage.
- **Recommendation:** split contract-shape baselines (stable, committed, diff-reviewed) from runtime counters (normalise, mask volatile fields, or assert ranges). Require an explicit update mode; never auto-commit regenerated snapshots.
- **Acceptance check:** a green run produces zero diff; an intentional contract change produces a small, reviewable diff.

#### AH-25 (P1) Brittle count baselines

- **Principle:** ratchets instead of exact counts; derive from the catalog.
- **Current state:** hard-coded schema `LatestVersion` and finding-rule-key counts break on legitimate additive changes. [wiring-baseline.json](app/tests/governance/wiring-baseline.json) already demonstrates the ratchet pattern in this repo.
- **Recommendation:** derive the counts from the catalog at test time, or convert them to a ratchet (may not increase; an explicit baseline update is required to raise it).
- **Acceptance check:** adding a migration or a finding rule does not fail unrelated tests.

#### AH-26 (P1) The second instruction surface

- **Principle:** one canonical map; avoid context bloat and init fossilization.
- **Current state:** [buildplan/AGENT-INSTRUCTIONS.md](buildplan/AGENT-INSTRUCTIONS.md) is 407 lines, plus a frozen 313-line copy in `buildplan/v1.1/`. AH-01 fixes only the root file.
- **Recommendation:** decide its tier. If it is the orchestrator manual, treat it as Tier 2/3 (an on-demand skill or a path-scoped rule for `buildplan/`) and give it an annotated "when/why to read" pointer from the root map. If it is canonical, deduplicate it against the root map. Leave `v1.1/` alone as history.
- **Acceptance check:** the root map states when to read it, and no instructions are duplicated always-on.

#### AH-27 (P2) Operationalise cost per verified task

- **Principle:** measure cost per verified task; do not compress tool output lossily.
- **Current state:** §3 principle 4 has no metric behind it.
- **Recommendation:** record per closed WP - tokens/turns, gate retries, review latency, revert rate. Corollary: do not truncate gate logs or conformance output; the source document measured 38.4% fewer tool-output tokens yet +6.8% billed cost from recovery turns.
- **Acceptance check:** a small baseline table exists and is updated per wave.

> **AH-28 is folded into AH-12.** The .NET architecture-test item was assigned AH-28 in review, but AH-12 covers exactly the same recommendation; keeping one ID avoids two pointers to one thing. AH-12 is now P1 and rewritten as a namespace/type-level architecture test.

### 9.3 Revised priorities

| ID | Change |
|---|---|
| AH-12 | P2 / S -> **P1 / M**; retitled ".NET architecture test" |
| AH-16 | P2 -> **P1** |
| AH-17 | P0 unchanged, amended with the reach caveat |
| AH-22 | **new P0** |
| AH-23 | **new P0** |
| AH-24 | **new P1** |
| AH-25 | **new P1** |
| AH-26 | **new P1** |
| AH-27 | **new P2** |

### 9.4 What was verified in this pass

- [CLAUDE.md](CLAUDE.md): 57 total lines, 41 non-blank (the earlier "41" was `Measure-Object -Line`).
- [run-phase-gates.ps1](app/tools/gates/run-phase-gates.ps1) exists and drives the phase gates; its logs show host build, frontend build, electron `tsc`, solution tests, contract conformance, governance, traceability, buildplan and fixture acceptance.
- [harness.ts](app/tests/frontend/grid/bench/harness.ts#L94): `resolveHostDll()` hard-codes the `cf-wp-00-03` Host DLL; the env var is an override only.
- `captured/` contains 74 files.
- [AGENT-INSTRUCTIONS.md](buildplan/AGENT-INSTRUCTIONS.md) is 407 lines; the `v1.1` copy is 313 lines.
- Zero ArchUnitNET/NetArchTest references in `app/Directory.Packages.props`.
- `origin` is `https://github.com/lionelkrieger/crawlforge.git`.
- [run_fixture_acceptance.py](app/tests/fixture-acceptance/run_fixture_acceptance.py) and [wiring-baseline.json](app/tests/governance/wiring-baseline.json) exist.
- **Not independently verified (reported, not measured here):** the 51 rewritten snapshots with ~2,149 / 2,769 line changes, and the "Host exited early" false failure. Both are plausible given the stale-DLL pin and regenerating baselines, but they should be reproduced before being cited as measured.
