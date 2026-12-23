# Pre-V3 gates and judges (AH-13, AH-22, AH-23, AH-24, AH-25)

Date: 2026-12-15. Repo: `E:\Crawlforge`. Pinned SDK: .NET 10.0.404 from `app/global.json`
(every dotnet command below ran with working directory `app/` and
`CF_AGENT_ID=pre-v3-gates` unless a canonical build is explicitly called out).

Inputs read: `AGENTS.md`; `audit-work/reviews/2026-12-15-agentic-harness-optimisation.md`
(AH-13, AH-22..AH-25); `app/tools/gates/run-phase-gates.ps1`; `app/package.json`;
`app/tests/frontend/grid/bench/harness.ts`; the contract-conformance project and its
`captured/` writer; D-066 in `audit-work/decisions-log.md`.

No product requirement, acceptance criterion or `done_when` was changed. `architecture/`,
`buildplan/` and the register were not edited.

## Commits

| Commit | Content |
|---|---|
| `8eaea8f` | AH-13 failure-only `agent:*` scripts |
| `29dc7b8` | AH-25 derive/ratchet catalog counts |
| `15c0cde` | AH-22 local gate entry point |
| `594cadf` | AH-23 bench harness stale-Host guard |
| `4afc254` | AH-24 deterministic captures (+ AH-25 conformance totals) |

## AH-13 - failure-only `agent:*` scripts

`app/package.json` gained five scripts; all are backed by one wrapper,
`app/tools/agent/run-agent-script.ps1`. The wrapper sets `NO_COLOR=1`,
`DOTNET_NOLOGO`, disables telemetry, tees the full output to
`app/tools/agent/logs/<task>-<timestamp>.log` (gitignored), prints exactly one
`PASS` line on success, and on failure prints the first actionable line
(file + message) plus the log path.

| Script | Command behind it |
|---|---|
| `agent:dotnet:build` | `dotnet build CrawlForge.sln -v q --nologo` from `app/` |
| `agent:dotnet:test` | `dotnet test CrawlForge.sln --nologo --logger console;verbosity=minimal` |
| `agent:typecheck` | `npm run typecheck` (workspace fan-out) |
| `agent:test:frontend` | `npm run test --workspace @crawlforge/frontend` (its vitest config discovers `src/frontend` and `tests/frontend`) |
| `agent:test:electron` | `npm run test --workspace @crawlforge/electron --workspace @crawlforge/tests-electron` |

Sample output (verbatim):

```
PASS agent:dotnet:build - solution built, 0 warnings, 0 errors (79s)  log: E:\Crawlforge\app\tools\agent\logs\dotnet-build-20261215-015125-152.log
PASS agent:typecheck - all workspaces typecheck clean (33s)  log: E:\Crawlforge\app\tools\agent\logs\typecheck-20261215-053748-096.log
PASS agent:test:electron - 66 tests passed in 7 test files, 0 failed (4s)  log: E:\Crawlforge\app\tools\agent\logs\test-electron-20261215-053827-994.log
FAIL agent:test:frontend - ../../tests/frontend/tools/queryBuilder.test.tsx: QueryBuilderTool UI > disables deeper grouping once the depth cap is reached - Error: Test timed out in 5000ms.
     full log: E:\Crawlforge\app\tools\agent\logs\test-frontend-20261215-053838-354.log
```

The `agent:test:frontend` failure is a load-induced timeout, not a defect: the same file
run alone passes 8/8 with that test at 2205 ms (5 s cap) while a concurrent
`dotnet build` was saturating the machine. No code was changed for it.

`agent:dotnet:test` was not run to completion: the full solution suite is ~50 min
(2990 s measured for the phase-08 gate on 2026-11-18). The script is wired to the same
solution command the phase gates use; its failure extractor was exercised by the
frontend failure above.

## AH-22 - one local gate entry point

`app/tools/gates/run-gates.ps1`:

- `-Mode repo` (default) runs the repo-wide gates that already exist in the phase gate
  lists and register tooling: Host build, frontend typecheck, governance analyzer
  `--fail-on-violation`, `check_traceability.py`, `check_buildplan.py`. Each command is
  annotated with the phase-gate line it mirrors; the optional full .NET and frontend
  test suites are off by default (`-IncludeDotnetTests`, `-IncludeFrontendTests`)
  because they are ~50 min / >5 min.
- `-Mode phase -Phase <id>` shells out to the existing
  `run-phase-gates.ps1 -Phase <id>` (plus `-ListOnly` when asked), so the phase command
  list stays single-sourced in `buildplan/phases/*.yaml`.
- `CF_AGENT_ID` is cleared for the gate run (canonical build surface, required by
  `run-phase-gates.ps1`) and restored on exit; this is logged.
- One-screen summary with a PASS/FAIL line and log path per gate; non-zero exit on any
  failure. Logs under `app/tools/gates/logs/run-gates-<mode>-<stamp>/` (gitignored).

Verified `-Mode repo` (all five gates, exit 0, 31 s):

```
PASS backend-build (5s) log: app\tools\gates\logs\run-gates-repo-20261215-060200\01-backend-build.log
PASS frontend-typecheck (12s) log: ...\02-frontend-typecheck.log
PASS governance (12s) log: ...\03-governance.log
PASS traceability (1s) log: ...\04-traceability.log
PASS buildplan (1s) log: ...\05-buildplan.log
REPO GATES: PASS - all 5 gates exit 0
```

Verified the phase pass-through and the failure path:

```
[01:50:11] Delegating to the existing phase gate machinery: pwsh -NoProfile -File ...\run-phase-gates.ps1 -Phase phase-12 -ListOnly
[01:50:14]   PASS phase-gates:phase-12 ...
PHASE GATES: PASS - run-phase-gates.ps1 -Phase phase-12 exited 0

[01:50:26]   FAIL phase-gates:phase-99 ...
PHASE GATES: FAIL - run-phase-gates.ps1 -Phase phase-99 exited 1
```

A full `-Mode phase -Phase phase-12` run was not executed: its after-wave list includes
the whole solution suite and three fixture-acceptance runs (hours). The delegation is
the same command string, verified by the `-ListOnly` and failing-phase runs.

## AH-23 - bench harness never runs a stale Host build

`app/tests/frontend/grid/bench/harness.ts`:

- `resolveHostDll()` no longer uses `bin/cf-wp-00-03/Debug/net10.0`; it uses the stable
  canonical output `app/src/backend/CrawlForge.Host/bin/Debug/net10.0/CrawlForge.Host.dll`
  (canonical = `CF_AGENT_ID` unset, per `app/Directory.Build.props`).
- Before use it fails with exactly `Host DLL stale or missing - run agent:dotnet:build`
  when the DLL is missing or older than the newest `.cs`/`.csproj` under the Host project
  (bin/obj excluded). It deliberately does not silently build: under a set
  `CF_AGENT_ID` a build would write an agent-scoped output the stable path never sees.
- `CF_BENCH_HOST_DLL` still overrides the location, but the override is freshness-checked
  too (an old CI artifact must not reopen the defect).

Verified with a temporary vitest file (3/3 passed, then deleted): canonical fresh DLL
resolves; a missing override throws the exact message; a copy of the DLL with a 2000-01-01
mtime throws the exact message. The canonical Host was built first
(`dotnet build src/backend/CrawlForge.Host -c Debug`, 12 s, 0 warnings/errors).
The full scroll benchmark was not run (it needs the 500k seeded data set and a long
browser run); the guard, not the benchmark, is the AH-23 acceptance surface.

## AH-24 - deterministic contract-conformance captures

Design (`Harness/CaptureNormalizer.cs`, `Harness/LiveBackendFixture.SaveCaptureAsync`,
`Harness/RepoPaths.RuntimeCapturedDir`):

- Every live capture is normalised (shape preserved, volatile values replaced) and
  written to `%TEMP%\crawlforge-conformance-captured` (this run).
- On a normal run the committed `captured/` file is loaded, normalised with the same
  rules, and compared; a mismatch fails the test with the first differing line and tells
  the operator to inspect it and re-run with `CF_UPDATE_SNAPSHOTS=1`.
- `CF_UPDATE_SNAPSHOTS=1` is the only mode that rewrites the committed baselines.
- The two gitignored one-time-token artifacts (`loopback-handshake.json`,
  `mcp-endpoint.json`) remain runtime-only, and eight captures that are live event
  streams or embed live audit results are regenerate-only (update mode writes them; a
  normal run neither rewrites nor compares them): `hub-events.json`,
  `hub-crawl-progress.json`, `hub-findings-updated.json`, `hub-host-throttle.json`,
  `hub-url-batch.json`, `mcp-prompt-ngram-topical-briefing.json`,
  `mcp-prompt-semantic-topical-briefing.json`, `mcp-resource-audits-1-host-throttle.json`.
  Reason: which hub events fire, their order/count and the embedded live result lists
  change between runs (the engine itself discovered 136-138 URLs on the same fixture).

No shape assertion was weakened: every live `Assert` in the conformance tests still runs
against the real producer payloads; the baselines keep every key, JSON kind, nesting and
array element shape.

### Masked-field list

Property-name rules (case-insensitive; scalars only, the JSON kind is preserved: string
-> placeholder string, number -> `0`):

| Property name rule | Mask | Reason |
|---|---|---|
| contains `token`, `session`, `guid`; ends `Id`/`ID`; exactly `id` | `<id>` / `0` | entity, audit, run, job and session ids come from the scratch database |
| contains `path`, `directory`; exactly `dir`, `folder` | `<path>` | data/scratch paths embed the run timestamp and id |
| contains `port` | `<port>` / `0` | the backend port is OS-assigned |
| matches `[a-z]At$`, `[a-z]Date$`; exactly `date`; contains `timestamp`, `lastSeen`, `expires` | `<timestamp>` | wall-clock values |
| (numbers) contains `count`, `seconds`, `duration`, `elapsed`, `throughput`, `rate`, `ttfb`, `baseline`, `bytes`, `memory`, `heap`, `attempt`, `retry`, `seed`; exactly `pid`, `processId`, `queued`, `discovered`, `fetched`, `analyzed`, `failed`, `blocked`, `wafBlocked` | `0` | runtime counters, rates and measurements |
| contains `counters` | number members -> `0`; JSON-string map -> `"{}"` | runtime counter map; which keys exist depends on audit state (the wire keys are asserted live) |

Value-pattern rules (any property name):

| Pattern | Mask | Reason |
|---|---|---|
| GUID | `<guid>` | generated ids |
| ISO-8601 timestamp | `<timestamp>` | wall clock, also inside free text |
| 32+ hex characters | `<token>` | one-time tokens |
| `C:\...` / UNC path | `<path>` | local paths |
| `http://127.0.0.1:<port>` (any loopback host) | keep origin, `<port>` | OS-assigned port |

Structural normalisation:

| Rule | Reason |
|---|---|
| array keeps one instance of each distinct normalised element | multiplicity is runtime, not contract |
| `hub-events.json` keeps the first normalised payload per event name | the event log repeats each contract many times |
| embedded JSON strings (evidence, `*Json` columns, MCP text with an optional prose prefix) are normalised recursively with every number zeroed | evidence values are live measurements; keys and kinds are the shape |

The 65 committed baselines were regenerated once in update mode
(`CF_UPDATE_SNAPSHOTS=1`, 158 passed / 6 skipped / 0 failed): 2063 insertions,
6544 deletions net of the previous baselines. Exact mirror checks that own a
catalog (e.g. `FrontendMirrorParityTests`) still assert values, not just shapes.

### Twice-run clean status

Final normal runs (no `CF_UPDATE_SNAPSHOTS`, `--filter KnownGap!=WP-09-06`):

| Run | Result | `git status -- captured` |
|---|---|---|
| 3 | Passed: 158, Skipped: 6, Failed: 0 (5 m 37 s) | 0 changed |
| 4 | Passed: 158, Skipped: 6, Failed: 0 (4 m 45 s) | 0 changed |

Earlier in the iteration, a normal run failed on captures whose live state varies
(audit list, schedule status) and once on `SystemHealth_LivePayload_Heartbeat`
(a timing assertion: 1500-4000 ms heartbeat gap). Those two captures are now
regenerate-only; the heartbeat test did not recur and no change was made to it
(its cadence window is a real §7.2 requirement - widening it would weaken the test).
One run was killed externally (exit -1) with no result and is not counted.


## AH-25 - count inventory (keep / derive / ratchet)

Scope: catalog-level counts in tests and harness self-tests (the classes named in the
review plus duplicate copies of the same catalogs). Per-test row counts (how many fixture
rows a test builds) are test input, not catalog inventory, and are not listed.

| Location | Count | Decision | Evidence |
|---|---|---|---|
| `vocabulary.test.ts` `AUDIT_CATEGORY_MEMBERS/WIRE_VALUES` | 14 | derive | §7.4 taxonomy is the requirement; the test now mirrors the explicit taxonomy list |
| `vocabulary.test.ts` `FINDING_RULE_KEY_VALUES` | 70 | ratchet | was stale (actual 78); min ratchet 78, uniqueness + key format kept; exact mirror owned by `FrontendMirrorParityTests` |
| `tests/frontend/contracts/routes.test.ts` operations | 115 | derive | catalog must equal the union of the two transcribed spec tables (set equality) |
| same, per-table operation counts | 71 / 44 | derive | the set equality already pins them |
| same, spec rows | 51 / 41 / 92 | keep | the architecture REST table is the requirement (92 rows = FS-CRAWL-001 §10.2's 51 + FS-CRAWL-002 Appendix B's 41; counted in `architecture/05-api-hub-and-mcp/01-rest-api-contract.md`) |
| `tests/frontend/grid/explorers.test.tsx` explorers | 11 | derive | registry membership list is pinned; counts now derive from it |
| `tests/frontend/shell/hubDemux.test.ts` server events | 20 | derive | now derived from `HUB_EVENT_CATALOG` |
| Migration tests `LatestVersion` | 9 (x3) | ratchet | `SchemaVersionRatchet.Baseline = 9`, asserts `>=`; migrations are append-only so a legitimate new migration never fails it, a removed one does |
| `RestEnvelopeConformanceTests` route total | 115 | derive | the sweep iterates the catalog; `PayloadInventoryTests` owns the exact count |
| `PayloadInventoryTests` REST/hub/IPC/storage totals | 115/92/20/20/9/11/40 | derive | every literal was immediately followed by a comparison with the generated `PayloadInventory`; the literals were removed and the stale method name `RestCatalog_Has89GroupsAnd109Operations` renamed |
| `fixture-acceptance/tests/test_verdict_logic.py` `PROBE2_COUNTS` | 4/5/10/12 | keep | frozen probe-2 measurement, already combined with the live trap document and evaluator registry (derived, documented in the file, D-044(6)) |
| `governance/WiringTests.cs` wiring rules / analyzer rules | 6 / 20 | keep | owning test of the internal analyzer catalog: adding a rule is expected to update it |
| `Contracts.Tests/EnumVocabularyTests.cs` finding keys / audit categories | 78 / 14 | keep | backend master catalog's own test; the frontend mirrors are the copies that derive/ratchet |
| `Data.Migrations.Tests/SchemaCoverageTests.cs` tables | 40/25/14 | keep | schema master catalog test; a new table is a deliberate change reviewed here |

### Vocabulary count 70 vs 78 - test defect

`FINDING_RULE_KEY_VALUES` has 78 entries (the C# `FindingRuleKeys` mirror is locked
field-by-field by `FrontendMirrorParityTests.FindingRuleKeysMirrorMatchesTheLockedCatalog`,
which passes). The taxonomy is open (§7.4 rule taxonomy: "generic, industry-standard"), so
70 was never a requirement - it was an inventory count left stale by additive rules
(WP-12-A2 promoted the `security.*` keys per D-048). Fixed as a ratchet (min 78) plus
uniqueness and key-format checks; no product change.

### Explorers sort-whitelist guard - test defect

`explorers.test.tsx` expected the issues explorer to offer only
`category, ruleKey, severity`. The backend findings route accepts
`id, ruleKey, severity, category, businessImportance, remediationEffort`
(`AuditExplorerController.cs`, findings route `TryBindSort`), and the explorer offers sort
buttons for both priority fields (added by WP-12-A3, documented in its handoff). The UI
sort is therefore server-accepted and the guard's expected list was stale. Fixed by adding
the two fields to `EXPECTED_SORTABLE.issues`; no product change.

## Changes needing hy4 review (D-066)

1. **Vocabulary count 70 -> 78 (failing check now passing).** Justification: the taxonomy
   is open and additive (D-048); the exact mirror is locked against the backend in
   `FrontendMirrorParityTests`, which passes. The new assertion is a min ratchet plus
   uniqueness/format, so a removed key still fails.
2. **Issues sort whitelist (failing check now passing).** Justification: the backend
   `TryBindSort` whitelist accepts both fields and the explorer was intentionally given
   them by WP-12-A3; the guard was the only stale copy. No UI behaviour changed.
3. **AH-24 capture basis (harness / verdict logic).** The conformance evidence files are
   no longer rewritten on every run: a normal run compares them and fails on a shape
   change; `CF_UPDATE_SNAPSHOTS=1` is the only regeneration path; 65 baselines were
   regenerated; eight live event-stream / embedded-live-result captures are
   regenerate-only; runtime counter maps and all numbers inside embedded evidence JSON
   are masked. Justification: the review's acceptance is "a green run produces zero
   diff; an intentional contract change produces a small, reviewable diff". No `Assert`
   in the suite was removed or relaxed.
4. **AH-23 bench harness.** The Host DLL resolution moved from an agent-scoped path to
   the stable canonical path and a stale/missing DLL now fails with the required
   message instead of a misleading runtime error; `CF_BENCH_HOST_DLL` no longer bypasses
   the freshness check. Justification: the review's acceptance line, and the reported
   false "Host exited early" failure.
5. **AH-22 gate entry point.** Adds a local judge wiring the existing gates; no gate was
   removed or weakened. Phase mode delegates to `run-phase-gates.ps1`; repo mode runs the
   established repo-wide checks. Justification: AH-22's acceptance is that governance,
   traceability, buildplan or fixture failures fail the local entry point, not only
   `dotnet build`/`npm test`.
6. **AH-13 wrappers.** Output-only: they summarise existing commands and never change an
   exit code (a failing command still exits non-zero). Listed for completeness.

## Deviations and not verified

- `CF_AGENT_ID=pre-v3-gates` was used for this session's dotnet commands. The gate entry
  point deliberately clears it (canonical gate surface), and the canonical Host build
  for the bench was run with it unset because the stable DLL path is the canonical
  output (documented in the harness).
- `-Mode repo` of `run-gates.ps1` mirrors five command strings from the phase gate lists
  instead of reading them from a phase YAML; phase mode delegates. The strings are cited
  per gate in the script.
- Not run: the full `agent:dotnet:test` solution suite (~50 min), a full
  `-Mode phase -Phase phase-12` gate (hours), and the full scroll benchmark (seeded
  500k data + long browser run). Their wiring is verified by the smaller runs above.

