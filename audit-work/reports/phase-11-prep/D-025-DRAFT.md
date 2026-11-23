# D-025 draft — process changes for the owner to approve

This is a **draft for decision only**. Nothing here has been applied to `buildplan/AGENT-INSTRUCTIONS.md`
or `buildplan/index.yaml`. Each item gives the exact current text (quoted verbatim with its source
line) and the exact replacement, followed by a status: **SAFE NOW** (process-only text; no existing
artifact is invalidated) or **NEEDS PRECONDITION** (requires an owner decision, a phase-YAML amendment
under §11, or a ledger re-owning that changes recorded evidence).

Order of recommendation: (c) → (e) → (a) → (b) → (d). (c) and (e) unblock phase 11 itself; (a)–(d)
mostly accelerate phases 12–15.

---

## (a) Workpiece-level cross-phase dependencies + one owner per shared seam per wave

**Status: NEEDS PRECONDITION.** The dependency examples require re-owning `depends_on_phases` /
`depends_on_workpieces` in the phase-12/13/14 YAMLs (orchestrator amendment, §11), and the seam-owner
rule needs the dispatch packet to name owners that no phase YAML currently names (see READINESS §6).
The current text remains binding until the owner approves.

### A1 — `buildplan/index.yaml`, add to the `orchestration` block after `amendment_protocol:` (currently `index.yaml:37`)

Current (`index.yaml:37`):

```yaml
    amendment_protocol: "serialized contract/dependency workpieces WP-<phase>-A<n> / WP-<phase>-D<n> (§11)"
```

Replacement (keep the existing line, append two lines):

```yaml
    amendment_protocol: "serialized contract/dependency workpieces WP-<phase>-A<n> / WP-<phase>-D<n> (§11)"
    cross_phase_dependencies: "A later phase may name individual earlier workpieces as dispatch prerequisites instead of waiting for the whole earlier phase, recorded per workpiece as depends_on_workpieces_cross_phase in the phase YAML (orchestrator amendment §11). Phase-level depends_on_phases remains the outer gate."
    seam_ownership: "For every wave the dispatch packet names exactly one owner for each shared seam (Host/Execution, Host/Composition, Audit/Pipeline, frontend App.tsx/store/shell, CrawlForge.Contracts + frontend contracts, Data.Migrations, Crawler/Rendering, Crawler/Capture, surfaces/project, surfaces/explorers/UrlDetailPanel). Other builders in that wave hand off; they never edit a seam they do not own."
```

### A2 — `buildplan/index.yaml`, replace the phase-14 entry (`index.yaml:113-120`)

Current:

```yaml
  - phase_id: "phase-14"
    name: "Flow 6 — Google Integrations"
    file: "phases/phase-14-flow-6-google-integrations.yaml"
    status: "pending"
    depends_on_phases: ["phase-08", "phase-09", "phase-12"]
    max_parallel_agents: 3
    workpiece_ids: ["WP-14-01", "WP-14-02", "WP-14-03", "WP-14-04"]
    gated_acceptance_criteria: [58]
```

Replacement (same block plus a note; the phase YAML must then be amended to match):

```yaml
  - phase_id: "phase-14"
    name: "Flow 6 — Google Integrations"
    file: "phases/phase-14-flow-6-google-integrations.yaml"
    status: "pending"
    depends_on_phases: ["phase-08", "phase-09", "phase-12"]
    max_parallel_agents: 3
    workpiece_ids: ["WP-14-01", "WP-14-02", "WP-14-03", "WP-14-04"]
    gated_acceptance_criteria: [58]
    cross_phase_dependency_note: "Approved slice: WP-14-01 (OAuth/connections) and the recorded test double need only the settings/configuration surface (WP-12-10) and the phase-10/phase-11 contract baseline, not WP-12-16 serial wiring; WP-14-02/03 may run beside phase-12 UI slices. WP-14-04 and criterion #58 still wait for the full phase-12 surface set. Exact depends_on_* values to be written in the phase-14 YAML by orchestrator amendment §11."
```

This is an example only: the owner must confirm which earlier workpiece actually supplies the
settings surface before the phase-14 YAML is amended.

### A3 — `buildplan/AGENT-INSTRUCTIONS.md`, replace §4 item 2 (`AGENT-INSTRUCTIONS.md:147`)

Current:

> 2. Workpieces in the same `parallel_group` (wave) are guaranteed to have **zero `owned_paths` overlap**. If you discover an overlap, treat it as a plan defect: report a blocker (§7) and stop; never "coordinate" by writing into the other agent's tree.

Replacement:

> 2. Workpieces in the same `parallel_group` (wave) are guaranteed to have **zero `owned_paths` overlap**. If you discover an overlap, treat it as a plan defect: report a blocker (§7) and stop; never "coordinate" by writing into the other agent's tree. Unowned shared seams are the mirror-image defect: before dispatch the orchestrator names **one owner per shared seam per wave** in the dispatch packet (Host/Execution, Host/Composition, Audit/Pipeline, frontend `App.tsx`/`store`/`shell`, `CrawlForge.Contracts` + frontend contracts, `Data.Migrations`, `Crawler/Rendering`, `Crawler/Capture`, `surfaces/project`, `surfaces/explorers/UrlDetailPanel`). A builder needing another wave's seam reports a wiring need in its handoff instead of writing there.

### A4 — `buildplan/AGENT-INSTRUCTIONS.md`, replace §5.1 item 1 (`AGENT-INSTRUCTIONS.md:166`)

Current:

> 1. The orchestrator reads `index.yaml`. A phase is dispatchable when its `depends_on_phases` are all `completed` (Phase 00 has none). Within a phase, a workpiece is dispatchable when `status: pending` **and** every entry in `depends_on_workpieces` is `completed`.

Replacement:

> 1. The orchestrator reads `index.yaml`. A phase is dispatchable when its `depends_on_phases` are all `completed` (Phase 00 has none). Within a phase, a workpiece is dispatchable when `status: pending` **and** every entry in `depends_on_workpieces` is `completed`, **and** every `depends_on_workpieces_cross_phase` entry recorded in its phase YAML is `completed`. Cross-phase workpiece dependencies are created only by orchestrator amendment (§11) and never by a builder.

---

## (b) Phase 12 as three vertical slices, each with a small wiring step and a smoke test

**Status: NEEDS PRECONDITION.** This restructures `phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml`
(currently 12A engines → 12B surfaces → 12C one serial wiring, `index.yaml:95-102`;
`phase-12...yaml:13-17,39-807`) and changes its wave gates. It requires the owner's approval and an
orchestrator amendment (§11) before any dispatch. The 16 existing workpieces and their `owned_paths`
do not change; only grouping, the wiring cadence and the smoke tests change.

### B1 — `buildplan/AGENT-INSTRUCTIONS.md`, replace the phase-12 row of the §9 table (`AGENT-INSTRUCTIONS.md:266`)

Current:

> | phase-12 | `phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml` | 12A: specialist engines (7) → 12B: surfaces, shell, plugins, visualizations (8) → 12C: serial wiring | 7 |

Replacement:

> | phase-12 | `phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml` | Three vertical slices: 12-V1 performance/accessibility/security (WP-12-01/02/03 + their surfaces) → 12-V2 content intelligence, link graph and report surfaces (WP-12-04/05/06/07/08/09/11/15) → 12-V3 platform, plugins, visualizations and shell (WP-12-10/12/13/14 + WP-12-16 wiring). Each slice has its own small wiring step and a fixture/UI-walker smoke test before the next slice is dispatched | 7 |

### B2 — `buildplan/AGENT-INSTRUCTIONS.md`, append to §5.5 after the D-022 rhythm paragraph (`AGENT-INSTRUCTIONS.md:197`)

Current (last sentence of that paragraph):

> A wave containing a contract amendment (`WP-<phase>-A<n>`) still runs the full block. A failure first seen at the phase gate is triaged to the workpiece that caused it, exactly as a wave-gate failure would.

Replacement (keep the existing two sentences, append):

> A wave containing a contract amendment (`WP-<phase>-A<n>`) still runs the full block. A failure first seen at the phase gate is triaged to the workpiece that caused it, exactly as a wave-gate failure would. In phase 12 the light inter-wave gate is applied **per vertical slice** and is followed by one slice smoke test: a fixture run naming that slice's traps, or `run_fixture_acceptance.py --surfaces ...` over the slice's surfaces. A slice is not dispatched until the previous slice's smoke test passes; the phase gate still runs the full block plus the complete #49–#58 surface matrix.

### B3 — `buildplan/index.yaml`, replace the phase-12 entry (`index.yaml:95-102`)

Current:

```yaml
  - phase_id: "phase-12"
    name: "Flow 4 — Report Surfaces and Specialist Analysis"
    file: "phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml"
    status: "pending"
    depends_on_phases: ["phase-08", "phase-09", "phase-10", "phase-11"]
    max_parallel_agents: 7
    workpiece_ids: ["WP-12-01", ..., "WP-12-16"]
    gated_acceptance_criteria: []   # re-delivers the v1.1 surfaces; criteria re-verified in phase-15
```

Replacement (add the final line; the elided `workpiece_ids` list stays verbatim as in the file):

```yaml
    gated_acceptance_criteria: []   # re-delivers the v1.1 surfaces; criteria re-verified in phase-15
    vertical_slices:
      - { slice: "12-V1", workpieces: ["WP-12-01", "WP-12-02", "WP-12-03"], smoke: "fixture run for the slice's traps + --surfaces UI-10,UI-11,UI-12" }
      - { slice: "12-V2", workpieces: ["WP-12-04", "WP-12-05", "WP-12-06", "WP-12-07", "WP-12-08", "WP-12-09", "WP-12-11", "WP-12-15"], smoke: "fixture run + --surfaces UI-12,UI-13,UI-16" }
      - { slice: "12-V3", workpieces: ["WP-12-10", "WP-12-12", "WP-12-13", "WP-12-14", "WP-12-16"], smoke: "--surfaces UI-04,UI-09,UI-14,UI-17,UI-21,UI-22,UI-24" }
```

(The exact surface IDs per slice must be taken from the phase-12 YAML `ui_surfaces` fields when the
amendment is written; the lists above are illustrative and must not be treated as settled.)

---

## (c) Fast track for strictly additive contract amendments with no schema migration

**Status: SAFE NOW as a process rule.** It changes no stored workpiece and does not weaken §11's
additive-only or re-lock requirements. Each individual fast-track amendment still needs the owner's
decision that the change is additive and migration-free; anything touching
`CrawlForge.Data.Migrations/` keeps the full serialized path.

### C1 — `buildplan/AGENT-INSTRUCTIONS.md`, replace §11 item 1 (`AGENT-INSTRUCTIONS.md:318`)

Current:

> 1. Amendments are dedicated serialized workpieces created by orchestrator amendment: `WP-<phase>-A<n>` (contract) or `WP-<phase>-D<n>` (dependency), with `owned_paths` limited to the shared surface being changed (e.g. `CrawlForge.Contracts\` + its test folder) and explicit deliverables and `verification_commands`.

Replacement:

> 1. Amendments are dedicated serialized workpieces created by orchestrator amendment: `WP-<phase>-A<n>` (contract) or `WP-<phase>-D<n>` (dependency), with `owned_paths` limited to the shared surface being changed (e.g. `CrawlForge.Contracts\` + its test folder) and explicit deliverables and `verification_commands`. **Fast track:** an amendment that adds only new optional enum members, DTO properties or wire fields, with **no schema migration and no rename/renumber/removal**, may run as a single-wave `WP-<phase>-A<n>` with the light inter-wave gate plus the ContractConformance suite, instead of holding all dispatch in the phase. The orchestrator must record `additive_only: true, schema_migration: false` in the workpiece; any migration, wire-token change or parent-member change disqualifies it and the full serialized block (items 2–4) applies. Migrations are always serialized.

### C2 — `buildplan/index.yaml`, replace `amendment_protocol` (`index.yaml:37`)

Current:

```yaml
    amendment_protocol: "serialized contract/dependency workpieces WP-<phase>-A<n> / WP-<phase>-D<n> (§11)"
```

Replacement:

```yaml
    amendment_protocol: "serialized contract/dependency workpieces WP-<phase>-A<n> / WP-<phase>-D<n> (§11); fast track for additive-only amendments with schema_migration: false (light gate + ContractConformance), migrations always serialized"
```

**Phase-11 relevance:** READINESS Q11-01-2, Q11-02-1 and Q11-04-3 need new rule keys, a click
discovery source and config fields; if the owner puts them in existing JSON payload columns, this fast
track could carry a `WP-11-A1` without a migration. If a column is needed, it stays serialized.

---

## (d) Close criteria #1–#48 when their surface's gate passes; split phase 15 into parallel tracks

**Status: NEEDS PRECONDITION.** Re-owning ledger criteria changes recorded acceptance evidence
(`index.yaml:143-191`) and the phase-15 YAML waves (`phase-15...yaml:12-16,38-139`). Approval must name
which gate evidence closes which criterion; criterion #18 is deferred by D-020
(`audit-work/decisions-log.md:26`) and the phase-15 YAML already omits it (`phase-15...yaml:18`) while
`index.yaml:129,161` still lists it.

### D1 — `buildplan/AGENT-INSTRUCTIONS.md`, replace §8's acceptance-gates sentence (`AGENT-INSTRUCTIONS.md:252`)

Current:

> Criteria #1–#48 are re-verified in phase-15 (the v1.1 claims are reopened); #49–#58 are the v2.0 end-to-end criteria gated in their flow phases.

Replacement:

> Criteria #1–#48 are reopened v1.1 claims: a criterion is marked `completed` in the ledger as soon as the phase gate covering its surface passes with UI/MCP fixture evidence, and the owning phase/workpiece is recorded in the criterion ledger at that moment. Unproven criteria remain `pending` for phase-15. #49–#58 are the v2.0 end-to-end criteria gated in their flow phases and are re-verified in phase-15. Phase 15 then runs parallel verification tracks rather than one serial pass: **air-gap** (#2, #3, #6, #8, #14, #21, #41), **scale/performance** (#40 composite gate, #4, #20), **MySQL/provider parity** (#18 only if the owner lifts the D-020 deferral; otherwise recorded as deferred), and **the remaining criteria**; each track records its own evidence and reports into the final acceptance workpiece.

### D2 — `buildplan/index.yaml`, replace the criteria note (`index.yaml:140-142`)

Current:

```yaml
# Criteria #1-#48 were declared complete by v1.1 without runtime verification; they are
# re-owned by the phase-15 re-baselining pass. #49-#58 (CR-015) are owned by the flow
# that first proves them and re-verified in phase-15.
```

Replacement:

```yaml
# Criteria #1-#48 were declared complete by v1.1 without runtime verification and are reopened.
# A criterion is closed at the earliest phase gate whose UI/MCP fixture evidence proves its surface;
# the ledger row's phase_id/workpiece_id/status is updated at that point by the orchestrator (§5.4).
# Anything still pending enters phase-15, which runs parallel tracks (air-gap, scale/performance,
# MySQL parity if un-deferred, remaining) before the final acceptance report.
# #49-#58 (CR-015) are owned by the flow that first proves them and re-verified in phase-15.
# Criterion #18 remains deferred per D-020 until the owner lifts the deferral.
```

### D3 — `buildplan/index.yaml`, apply mechanically to all 48 rows `index.yaml:144-191`

Current (representative row, `index.yaml:144`):

```yaml
  - { criterion_id: 1,  title: "Offline first launch completes initialization and opens main hub", phase_id: "phase-15", workpiece_id: "WP-15-01", status: "pending" }
```

Replacement pattern (not applied here — the owner must name the gate for each row):

```yaml
  - { criterion_id: 1,  title: "Offline first launch completes initialization and opens main hub", phase_id: "<gate phase>", workpiece_id: "<gate workpiece>", status: "pending" }  # close when <gate evidence> passes
```

No row is changed in this draft; `check_buildplan.py` must continue to see consistent ownership.

---

## (e) Allow broader architecture reading; tier discoveries; same-day ruling log

**Status: NEEDS PRECONDITION.** §3 is marked mandatory (`AGENT-INSTRUCTIONS.md:13`) and the same-day
decision log implies a write to `audit-work/decisions-log.md`, which builders must never edit. The
owner must approve the change and name the logging agent (the orchestrator records; builders report).
The `SOURCE-OF-TRUTH-LOOP.md` §8 wording also needs an owner change, which is outside this draft's
two target files.

### E1 — `buildplan/AGENT-INSTRUCTIONS.md`, replace §3 items 1 and 3 (`AGENT-INSTRUCTIONS.md:135,137`)

Current item 1:

> 1. Before writing any code, load **only** the files listed in your workpiece's `context_files` array. Every entry is an exact path inside `E:\Crawlforge\architecture\`. Workpieces list 1–3 files; that is the complete specification surface for your task.

Replacement item 1:

> 1. Before writing any code, load the files listed in your workpiece's `context_files` array; every entry is an exact path inside `E:\Crawlforge\architecture\`. Builders may also read other **living** architecture domain files (anything outside `architecture\baseline\`) when a cross-reference or a neighbouring capability needs checking; record the extra file and the reason in the builder report. Baseline masters remain forbidden (item 2).

Current item 3:

> 3. Do not read architecture folders or domain files outside your `context_files`. If you believe a task needs an additional file, **stop and raise a blocker** (§7) — do not self-expand context.

Replacement item 3:

> 3. Reading a living architecture file outside `context_files` is not a blocker; acting on a contradiction is. If a file outside your context changes your understanding of the requirement, report the citation in your handoff and ask the orchestrator to confirm before writing code that depends on it.

### E2 — `buildplan/AGENT-INSTRUCTIONS.md`, replace §12.4 (`AGENT-INSTRUCTIONS.md:350-352`)

Current:

> - When a builder finds that the spec is ambiguous, the spec conflicts with a locked contract, a trap expectation is wrong, or reality differs from the plan: **stop, write nothing outside owned_paths, and report a discovery** to the orchestrator with exact file/section citations and observed evidence.
> - The orchestrator records it in `audit-work\decisions-log.md` workflow: discoveries that change the specification become **change records** (`architecture\changes\CR-xxx`) approved by the product owner and applied to the living architecture **before** building continues; plan corrections go through orchestrator amendments (§11). Builders never edit the architecture, the register, the baseline, or the plan.
> - A discovery is not a failure. Concealing one (working around it, guessing, weakening a test) invalidates the workpiece.

Replacement:

> - Discoveries are tiered. **Tier 1 (stop work):** the living spec contradicts itself or a locked contract, a `fixture-site/expected-results.json` expectation mismatches the product, or a negative requirement or safety gate would be weakened. Stop the affected item, write nothing outside `owned_paths`, report with exact citations and evidence.
> - **Tier 2 (continue and log):** a missing field, an unowned seam, a stale register note, a wiring/UI-mounting decision or a plan/leadership ambiguity that does not change a requirement. Continue only in `owned_paths`, use baseline-preserving defaults where the spec already defines them, and raise the item in the handoff. No builder may guess at a Tier 1 answer.
> - The orchestrator logs **every** in-flight discovery — both tiers — in `audit-work\decisions-log.md` workflow **the same working day**, with its tier, citations, interim ruling and owner. Tier 1 items that change the specification become **change records** (`architecture\changes\CR-xxx`) approved by the product owner and applied to the living architecture **before** building continues; plan corrections go through orchestrator amendments (§11). Builders never edit the architecture, the register, the baseline, the decisions log or the plan.
> - A discovery is not a failure. Concealing one (working around it, guessing, weakening a test or an expectation) invalidates the workpiece.

### E3 — `buildplan/index.yaml`, replace `discovery_protocol` (`index.yaml:39`)

Current:

```yaml
    discovery_protocol: "builders stop the affected item and raise a discovery per audit-work/SOURCE-OF-TRUTH-LOOP.md §8; never edit architecture or buildplan files"
```

Replacement:

```yaml
    discovery_protocol: "tiered — Tier 1 (spec/spec, spec/contract or expected-results mismatch, negative requirement) stops the affected item; Tier 2 (missing field, unowned seam, stale note, wiring decision) continues in owned_paths and is handed off; the orchestrator logs every in-flight discovery in audit-work/decisions-log.md the same working day (§12.4); builders never edit architecture, register, decisions log or buildplan files"
```

---

## (f) Housekeeping corrections found while drafting (both SAFE NOW, orchestrator-only)

1. `buildplan/index.yaml:106` names `phases/phase-13-flow-5-mcp-steering-and-agent-data.yaml`; the file
   on disk is `phases/phase-13-flow-5-mcp-steering-and-agent-data-contract.yaml`. Fix the `file:` value.
2. `buildplan/index.yaml:124` names `phases/phase-15-re-baselining-and-acceptance.yaml`; the file on
   disk is `phases/phase-15-rebaselining-and-acceptance.yaml`. Fix the `file:` value.
3. `buildplan/index.yaml:129` lists criterion #18 in phase-15's `gated_acceptance_criteria`, but
   `phases/phase-15-rebaselining-and-acceptance.yaml:18` omits it and D-020 defers it
   (`audit-work/decisions-log.md:26`). Record the deferral in the ledger row rather than leaving the
   two files disagreeing.
