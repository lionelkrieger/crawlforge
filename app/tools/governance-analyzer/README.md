# CrawlForge Governance Static Analyzer

**Workpiece WP-00-05 (phase-00, wave-0B)** — clean-room negative-requirement verifier and CI gate.

Enforces all **17 negative requirements** — FS-CRAWL-001 §3 rows 1–8 (`NR-01`…`NR-08`) and
FS-CRAWL-002 §1.6 E1–E9 (`NR-E1`…`NR-E9`) — plus the always-on **network boundary**
(`NET-01` non-loopback listeners, `NET-02` outbound call-site lint) and the **privacy-invariant
identity-dimension lint** (`ID-01`, FS-CRAWL-002 §1.4 precedence rule 8).

Source of truth: `architecture\01-foundation-and-governance\01-clean-room-and-exclusions.md`.

## CLI

```
dotnet run --project E:\Crawlforge\app\tools\governance-analyzer -- --root E:\Crawlforge\app\src --fail-on-violation
```

| Option | Meaning |
|---|---|
| `--root <dir>` | Source root to scan (required). |
| `--fail-on-violation` | Exit **1** when any violation is found (CI gate mode). |
| `--out <file>` | Write the JSON report to a file instead of stdout. |
| `--boundary-config <file>` | Override the approved network-boundary allowlist (see below). |
| `--rules <id,id,…>` | Only report the listed rule ids (debugging / focused gates). |
| `--inventory <file>` | Write a deterministic Markdown wiring inventory (see below). |
| `--wiring` | Enable the opt-in `WIRE-01`…`WIRE-06` rule family. |
| `--wiring-baseline <file>` | Suppress accepted WIRE findings from the JSON baseline (ratchet gate). |
| `--help` | Usage. |

Exit codes: **0** pass (or violations without `--fail-on-violation`), **1** violations with
`--fail-on-violation`, **2** usage/IO error. The JSON report goes to stdout (or `--out`); a
one-line human summary goes to stderr so stdout stays pipe-safe.

Without `--wiring`, the report contains only the 20 NR/NET/ID rules above — unchanged rule ids,
rule metadata, ordering and JSON shape. WIRE rules are appended to the `rules` array only when
`--wiring` is passed.

### Report shape (machine-readable, deterministic)

```json
{
  "tool": "crawlforge-governance-analyzer",
  "toolVersion": "1.0.0",
  "root": "E:\\Crawlforge\\app\\src",
  "filesScanned": 34,
  "rules": [ { "id": "NR-01", "title": "...", "specReference": "FS-CRAWL-001 §3 row 1",
               "severity": "error", "detectionBasis": "..." } ],
  "violations": [ { "ruleId": "NR-01", "severity": "error", "file": "backend/.../X.cs",
                    "line": 12, "column": 9, "evidence": "...", "message": "..." } ],
  "violationsByRule": { "NR-01": 1 },
  "passed": false
}
```

Violations are ordered by (file, line, column, ruleId, evidence); the report contains no
timestamps, so identical inputs produce byte-identical reports. Every rule's **detection
basis** (including heuristic limits) is embedded in the report.

## How detection works

- **C#** — Roslyn *syntax-only* analysis (`Microsoft.CodeAnalysis.CSharp`, pinned in this
  csproj with CPM disabled locally). No compilation, no semantic model: fast, and independent
  of sibling workpieces' in-progress code. Facts collected: usings, declarations, invocations,
  object creations, member accesses, string literals (with transmission/data context).
- **TS/JS** — comment-aware lexical scanner (comments are blanked with positions preserved
  before matching; strings are tracked). Facts: imports, calls with balanced arguments,
  declarations, literals, object keys, host configs.
- **Dependencies** — banned NuGet `PackageReference` entries (`.csproj`) and banned npm
  dependency keys (`package.json`). Build scripts/tooling settings are not inspected.
- **Never flagged**: comments; diagnostic declarations such as `remoteFlagResolution = false`;
  local toggles (`LocalFeatureAvailability`); loopback binds/clients (`IPAddress.Loopback`,
  `127.0.0.1`, `::1`, `localhost`, relative renderer URLs); local file I/O; BCL path-enum reads
  (`Environment.SpecialFolder.UserProfile/ApplicationData/LocalApplicationData` — directory
  locations, never identity reads; genuine `Environment.UserName/UserDomainName/MachineName/OSVersion`
  reads still fire); local structured
  logs and `MiniDumpWriteDump`-class local minidumps; pull-only Prometheus exposition; local
  assembly discovery (`Assembly.Load`); bundled-asset loads; the consented DNS check
  (`System.Net.Dns`, `dns` module); WAF/MarTech *detection* vocabulary and catalogue data
  (vendor hosts as pure data literals are exempt outside transmission context).

### Identifier matching

CamelCase/snake_case token sequences, not substrings: `industrial` never matches `trial`,
`Activator` never matches `activation`, `LogInformation` never matches `login`. Patterns match
declarations, invocations, type references and member accesses — never anonymous diagnostic
object members.

### Network boundary (`NET-02`)

Outbound client construction/usage is flagged unless the target is provably loopback /
same-origin, or the call site sits in an **approved boundary scope** per
[`boundary-allowlist.json`](boundary-allowlist.json):

- namespace prefixes: `CrawlForge.Crawler` (crawl targets / configured proxy),
  `CrawlForge.Export` (user destinations), `CrawlForge.Data.MySql` (user external DB),
  `CrawlForge.Intelligence.LogAnalyzer` (consented DNS);
- type-name patterns: `*CrawlTarget*`, `*TargetFetcher*`, `*Proxy*`, `*Destination*`,
  `*ExternalDb*`, `*Dns*`;
- path fragments: `crawler/fetching`, `crawler/proxy`, `crawlforge.export/`, `data.mysql/`,
  `loganalyzer/`, `plugins/` (user-granted plugin destinations).

Later workpieces that introduce a new approved boundary class can be accommodated without
touching analyzer code: the orchestrator passes `--boundary-config <file>` (or amends the
allowlist through the serialized dependency protocol). Everything outside these scopes must
stay loopback — ever.

### Scan exclusions

`obj/`, `bin/`, `node_modules/`, `dist/`, `build/`, `TestResults/`, `.git/`, `.vs/`,
`artifacts/`, `packages/`, `coverage/`, `.next/`, `.vite/`; generated files (`*.g.cs`,
`*.Designer.cs`, `*.AssemblyInfo.cs`, `*.min.js`, …); and the analyzer's **own** rule data and
fixture suites (`tools/governance-analyzer/`, `tests/governance/`) when a broader root is
scanned — they contain detection signatures and planted violations, not product behavior.

## Fixture suite (criterion #2 static evidence)

`E:\Crawlforge\app\tests\governance\Fixtures\<rule>\` holds, for **every** rule:

- `violation.*` — planted violation that must fire the rule (C# and TS where both surfaces exist);
- `clean.*` — clean code that must pass **all** rules (loopback clients, local toggles,
  bundled-asset loads, consented DNS, detection-only WAF vocabulary, boundary classes, …).

Fixtures are data (excluded from compilation) and are never planted under `app\src`.

Run: `dotnet test E:\Crawlforge\app\tests\governance` (under `CF_AGENT_ID`, protocol §10.2).

## Wiring as a verification gate (every later workpiece)

```
dotnet run --project E:\Crawlforge\app\tools\governance-analyzer -- --root E:\Crawlforge\app\src --fail-on-violation
```

Exit 0 required. The orchestrator adds both projects to `CrawlForge.sln` at the wave-0B gate;
until then, verification uses direct project paths. The tool builds with the shared
`Directory.Build.props` (net10.0, nullable, warnings-as-errors) and honors `CF_AGENT_ID`
output isolation.

## Generated wiring inventory (`--inventory`)

```
dotnet run --project E:\Crawlforge\app\tools\governance-analyzer -- --root E:\Crawlforge\app\src --inventory E:\Crawlforge\app\CODEMAP.generated.md
```

Writes `app\CODEMAP.generated.md`: a deterministic Markdown inventory headed with the
source HEAD commit (`git rev-parse HEAD` of the repository containing the scan root), with
`file:line` references for host modules (and every DI registration in their `ConfigureServices`
paths, including helper methods such as `RegisterAudit` and `AddRepository<TDto>`),
`IBackendLifecycle` participants, effective REST routes, `API_ROUTES` rows, MCP
tool/resource/prompt names, hub events with producer/contract/demux columns, and the
rail / `ShellView` / `ViewContent` / `ReportPane` mounts. No timestamps and stable
ordering: identical input gives byte-identical output. The last table compares generated
counts with CODEMAP's hand-written claims (§3/§5/§6/§7/§9/§13) and names the stale side.
`app/tests/governance/WiringTests.Generated_inventory_is_up_to_date` fails if the checked-in
file drifts.

## WIRE-xx wiring rules (`--wiring`)

These rules answer "does the code exist but never become reachable?". Each rule's
**detection basis and heuristic limits** are embedded in its `GovernanceRule.DetectionBasis`
and therefore in every `--wiring` JSON report.

| Rule | Detection basis (summary) | Principal heuristic limits |
|---|---|---|
| `WIRE-01` Registered but never consumed | Explicit service types of `AddSingleton`/`AddScoped`/`AddTransient`/`AddRepository` in concrete `IHostModule` files (including helpers) versus parameter/variable types and `GetService<T>` type arguments outside the registration file. | No semantic model; factory-only registrations without a generic service type are inventoried but not treated as service identities; consumption through reflection or untyped factory arguments is invisible. |
| `WIRE-02` Dead production class | Concrete backend classes whose identifier token appears in no other production C# file. | DTOs, records, framework-discovered controllers/converters/exceptions, DI implementation types and classes implementing registered interfaces are excluded; reflection/string/base-class reachability can still be missed or misread. |
| `WIRE-03` REST/frontend route drift | Class `[Route]` + action `[Http*]` templates versus lexical `API_ROUTES` rows; constraints `{id:long}` reduced to `{id}`, case/slashes ignored. | Minimal APIs, convention routing and client-only routes are out of scope; intentionally non-UI backend actions need an allowlist entry. |
| `WIRE-04` Hub event drift | `HubEventCatalog` string constants versus `new HubEvent(...)` in `PublishAsync` or direct hub `Send*` calls, frontend `HUB_SERVER_EVENT_NAMES`, and demux `handlers` keys. | Indirect publishers, dynamically composed event names and generated handlers are unresolved. |
| `WIRE-05` Unmounted surface | Static relative import graph from frontend `main.tsx` (including dynamic imports and re-exports); PascalCase exports under `surfaces/`, `graphs/`, `grid/`, `plugins/` outside the reachable set. | File-level reachability (a reachable barrel makes its exports reachable); aliases, runtime mounts, type-only `import()` lookalikes and tests are outside the graph. |
| `WIRE-06` MCP definition without dispatcher | `Definitions` collection expressions versus string cases in `InvokeToolAsync`, `GetPromptAsync` and `ReadResourceAsync` (URI tail segments). | Helper-indirected handlers are not followed; URI segment matching is lexical. |

### Baseline ratchet

`app\tests\governance\wiring-baseline.json` lists every current WIRE finding as an accepted
entry (`ruleId`, stable `key` = `ruleId|evidence`, `reason`, optional CODEMAP §13 row / gap id)
plus an explicit `WIRE-03` allowlist of intentionally non-UI backend routes. Findings never
include line numbers in their key, so moving code does not invalidate an entry. The tests:
fail on a new unwired finding, fail when a baseline entry no longer occurs (the message names
the entry to delete), verify the allowlist, and verify the generated inventory. To accept a
fixed gap, regenerate the inventory and **delete** the corresponding baseline entries; never
add a suppression for new code without a documented reason.

For a one-off CLI gate that honours the current baseline:

```
dotnet run --project E:\Crawlforge\app\tools\governance-analyzer -- --root E:\Crawlforge\app\src --wiring --wiring-baseline E:\Crawlforge\app\tests\governance\wiring-baseline.json --fail-on-violation
```

WIRE fixtures (`app\tests\governance\Fixtures\WIRE-01\` … `WIRE-06\`) follow the existing
`violation.*` / `clean.*` pattern with minimal `src/backend` and `src/frontend` trees.

### Gate-time tests (opt-in, D-025)

The live ratchet, allowlist and inventory-staleness tests carry the xUnit trait
`Category=WiringGate`. The governance csproj sets a default `VSTestTestCaseFilter` of
`Category!=WiringGate`, so the default `dotnet test` runs only the NR/NET/ID suite plus the
WIRE fixture proofs — never the live wiring checks. The orchestrator opts in at wave gates:

```
dotnet test E:\Crawlforge\app\tests\governance\CrawlForge.Tests.Governance.csproj --filter "Category=WiringGate"
```

(an explicit `--filter` overrides the csproj default). Exit 0 required.

### Orchestrator procedure at a wave gate

1. Run the default governance suite and the original NR/NET/ID CLI gate (both unchanged).
2. Regenerate the inventory: `--inventory app\CODEMAP.generated.md` (command above). The
   header records the HEAD commit it was generated against; commit the regenerated file with
   the gate commit so the staleness test stays green.
3. Run the gate-time tests (`--filter "Category=WiringGate"`).
4. On a NEW WIRE finding: the builder wires the code, or the orchestrator accepts the finding
   by adding a baseline entry with a documented reason (and CODEMAP §13 row / gap id when it
   matches a known gap). Never suppress new code silently.
5. On a FIXED gap (baseline entry no longer occurs): delete the named entries from
   `wiring-baseline.json` (and any stale `WIRE-03` allowlist entry), then re-run the gate.
6. `CODEMAP.generated.md` and `wiring-baseline.json` are orchestrator-owned; builders never
   edit them.
