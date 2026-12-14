This brief is a compact restatement for builders. AGENT-INSTRUCTIONS.md is the manual and wins on any difference.

## 1. Context isolation

- Load every `context_files` entry before writing code; they are exact paths under `architecture\`. (§3 item 1)
- You may read other living architecture domain files (anything outside `architecture\baseline\`) for cross-references or neighbouring capabilities; record each extra file and the reason in your builder report. (§3 item 1)
- Never open `architecture\baseline\functional-specification.md` or `architecture\baseline\crawlforge-extensions-and-ui-stack.md`. (§3 item 2)
- Reading a living file outside `context_files` is not a blocker; acting on a contradiction is. If one changes your understanding, cite it in the handoff and get orchestrator confirmation before writing code that depends on it. (§3 item 3)
- Use `architecture\README.md` only to resolve a path ambiguity, never as a substitute for the domain files. (§3 item 4)
- A domain file that conflicts with a locked contract is a discovery: stop and report, never pick a side yourself. (§3 item 5)
- Load nothing beyond the dispatch packet, this brief, your `context_files`, and living architecture files consulted for cross-references (recorded in your report). (§3 item 6)

## 2. owned_paths and the contract lock

- `owned_paths` is your only write boundary inside `app\`: create, modify and delete nothing elsewhere. (§4 item 1)
- Never write under `buildplan\` or `architecture\`; you have zero write access there. (§5.4)
- Wave peers are guaranteed zero `owned_paths` overlap. If you find an overlap, report a blocker and stop; never "coordinate" by writing into the other agent's tree. (§4 item 2)
- Shared seams have one named owner per wave. If you need another wave's seam, report a wiring need in your handoff instead of writing there. (§4 item 2)
- Contracts in `src\backend\CrawlForge.Contracts\` and `src\frontend\src\contracts\` are locked: code against them, implement them, never edit them. (§4 item 3)
- A missing, wrong or insufficient contract is a blocker naming the exact member and required change; mid-phase mutation is forbidden. (§4 item 3)
- Contract evolution is additive only: new optional fields may be proposed; parent fields are never renamed or repurposed. (§4 item 3)
- `.csproj` files in your owned project folder are yours; the solution, `Directory.Build.props`, root `package.json` and workspace configs are not. New project references go in your own `.csproj`. (§4 item 4)
- Mid-phase package or dependency additions go through a serialized amendment; never run `npm install`. (§4 item 4; §10.3)
- Use your dedicated test subfolder and the `verification_commands` filter so parallel agents never run each other's tests. (§4 item 5)
- Bundled assets live in your assigned `assets\` subfolder; never add a runtime download path. (§4 item 6)

## 3. CF_AGENT_ID

- Set `CF_AGENT_ID=<your-teammate-name>` for every `dotnet` invocation (build, test, run). (§5.2 item 3; §10.2)
- It scopes MSBuild output to `obj\<CF_AGENT_ID>\` and `bin\<CF_AGENT_ID>\`, so concurrent agents never share restore, build or test artifacts. (§10.2)
- Teammate names follow `cf-wp-xx-yy`, matching the workpiece id. (§10.2)
- Orchestrator wave gates run with `CF_AGENT_ID` unset (canonical surface); that surface is not yours. (§10.2)

## 4. Executing and verifying (including the stop rule)

- Load `context_files`, then the locked contracts relevant to your `interfaces_implemented`. (§5.2 item 1)
- Implement every item in `deliverables` inside `owned_paths`; write unit tests alongside the implementation in your owned test folder. (§5.2 item 2)
- Keep the §6 guardrails in force at all times; run the governance analyzer locally before reporting ready-to-verify. (§5.2 item 4)
- When implementation is done, report ready-to-verify to the orchestrator; it sets `status: verifying`. (§5.3 item 1)
- Run every command in `verification_commands` exactly as written; all must exit 0. Do not additionally build the full solution or run canonical workspace typechecks. (§5.3 item 2)
- Report verified with each command's exit code and a test-summary excerpt, or failed with diagnostics; fix inside `owned_paths` and re-verify. (§5.3 item 3)
- Stop rule: after three failed attempts at the same check, or 30 minutes without measurable progress, stop and report what you tried, observed and suspect instead of retrying. (§5.3 item 3)
- If the failure originates outside your boundary (contract defect, missing dependency, plan error), report a blocker and stop. (§5.3 item 3)
- Attach each verification command's output; the reviewer re-runs one or two commands at random plus any with suspicious output, and always checks `git status` / `git diff --stat` for writes outside `owned_paths`. (§5.3 item 4)
- `done_when` is the completion gate: green unit tests, typechecks or code reading never suffice; without an executed harness run and UI path walk the workpiece stays `verifying`. (§5.6 item 1)
- A failing `done_when` is a defect in the owning workpiece or a discovery; the condition is never relaxed. (§5.6 item 4)
- Product truth: never suppress a symptom to make a report pass; if the instrument and observed product behaviour disagree, investigate it as a discovery. (§5.3)
- Any change to the fixture harness, UI walker or verdict logic that turns a check from failing to passing is listed separately with justification and gets a second review. (§5.3 a)
- Classifying a user-visible defect as Tier-2, deferred or outside the criteria requires an owner ruling; the orchestrator may not make that call alone. (§5.3 b)
- Backend: owned tests green via the exact filter plus the governance analyzer; frontend: `npm run typecheck` against locked contracts, owned vitest suites green, no `any` escape hatches around contract DTOs. (§8)
- Every workpiece: no new outbound traffic classes, no identity dimensions, bundled assets only, deterministic seeded defaults where specified, and a contract-conformance test for every cross-layer payload it adds or changes. (§8; §12.2)

## 5. Blocker reporting

- Stop writing and send the orchestrator one paragraph: exact file or contract member, expected vs actual, proposed minimal fix. (§7 item 1)
- Do not edit the ledger; the orchestrator records `blocked` with `blocker_reason` and `blocked_at`. (§7 item 1; §7 item 2)
- Never resolve a blocker by editing shared contracts mid-wave, writing outside `owned_paths`, reading forbidden context, weakening a negative requirement or skipping a verification command. (§7 item 3)
- Resume only when the orchestrator resets the workpiece to `pending` and re-dispatches. (§7 item 4)

## 6. Negative-requirement guardrails (compact)

- The 17 exclusions prevail over every other requirement; the governance analyzer enforces them on every build and a violation fails the workpiece. (§6)
- No machine identity or OS fingerprinting. (§6 item 1)
- No licensing, subscription, trial, seat or entitlement state. (§6 item 2)
- No account system (sign-in, registration, profiles). (§6 item 3)
- No remote control plane, relay, enrollment or heartbeat; the loopback-only local MCP server is permitted. (§6 item 4)
- No remote feature flags; toggles are local-only. (§6 item 5)
- No telemetry or remote diagnostics; local logs and minidumps are permitted. (§6 item 6)
- No server-gated functionality or vendor cloud logging. (§6 item 7)
- No entitlement-based limits: no limit, feature or report varies with license, account or remote input. (§6 item 8)
- No remote plugin registry, marketplace, download or auto-update; plugins are local user-authored artifacts. (§6 E1)
- No runtime fetch of WAF signatures, stop-words or fingerprints; they are bundled assets and user additions are local. (§6 E2)
- No challenge solving or bypass; detection and reporting only. (§6 E3)
- No cloud reputation or blocklist services; WAF verdicts derive only from the local catalogue and observed response. (§6 E4)
- Plugins get read-only data and UI contribution rights, never crawl lifecycle or configuration mutation. (§6 E5)
- No plugin licensing, accounts or feature gating. (§6 E6)
- No remote embedding, vector or LLM APIs; bundled offline ONNX or a user-configured loopback-only daemon only, and non-loopback endpoints are rejected at configuration. (§6 E7)
- No remote log enrichment or bot verification; CIDR ranges and profiles are bundled, and the DNS check is the only optional network action (user-triggered, off by default, per-import consent, locally logged). (§6 E8)
- No remote GEO/llms.txt registry, auto-publishing or AI-vendor submission; generation writes local files only. (§6 E9)
- Network boundary: loopback binding only; outbound only to user-configured crawl targets/proxy, export destinations, the external database and the consented DNS check. (§6)
- Precedence invariants: exclusions prevail, boundary unchanged, additive contract evolution, baseline-preserving defaults, limits resolution unchanged, provider agnosticism, scale invariant, privacy invariant, loopback-local services and offline ingestion. (§6)

## 7. Proof rules that bind builders

### 12.1 Fixture acceptance

- Done means the living architecture proven against the fixture site (31 traps), through the bound UI surface (or MCP/API for exempt capabilities). (§12.1)
- `done_when` names the harness run and UI path walk that prove it; the harness runs through the normal entry points. (§12.1)
- Diagnostic workarounds, direct engine calls with hand-fed inputs and seeded databases are not acceptance evidence. (§12.1)
- After every fixture audit, `GET /__fixture/requests` must show `nonGet == []`; never click or submit the `never-place-bet` trap. (§12.1)
- If the product and `expected-results.json` disagree, report a discovery; never edit the expectations. (§12.1)

### 12.2 Contract conformance

- Every cross-layer payload (REST, hub event, Electron IPC, MCP tool/resource/prompt shape, storage-to-engine row) needs a conformance test in `app\tests\CrawlForge.ContractConformance.Tests` asserting the exact wire shape against the locked contracts, both directions where applicable. (§12.2)
- A workpiece that adds or changes a payload lists it in `contract_tests` and delivers the test in the same workpiece. (§12.2)
- Unit tests that construct their own inputs prove logic, not integration; they never substitute for a conformance test or a harness run. (§12.2)

### 12.3 UI reachability

- A surface is reachable only when a navigation path from the main window leads to it, and functional only when its bound capabilities can be configured, triggered and viewed with real data; placeholder or empty-state-only content is not complete. (§12.3)
- UI builders test navigation, not just rendering; if you need a route, nav entry or store slice owned by the wiring workpiece, deliver the component and report the wiring need instead of editing shared shell files. (§12.3)

### 12.4 Discovery protocol

- Tier 1 (stop work): the living spec contradicts itself or a locked contract, an expectation in `expected-results.json` mismatches the product, or a negative requirement or safety gate would be weakened. Stop the affected item, write nothing outside `owned_paths`, report exact citations and evidence. (§12.4)
- Tier 2 (continue and log): a missing field, unowned seam, stale register note, wiring/UI-mounting decision or plan ambiguity that does not change a requirement. Continue only in `owned_paths`, use baseline-preserving defaults where the spec already defines them, and raise it in the handoff. (§12.4)
- Never guess a Tier 1 answer; the orchestrator logs every discovery the same working day and routes changes. (§12.4)
- Concealing a discovery (working around it, guessing, weakening a test or expectation) invalidates the workpiece. (§12.4)
