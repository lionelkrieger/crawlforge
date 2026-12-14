# WP-12-05 handoff — Template Identification, Segments, Custom Issue Rules & Finding Prioritisation

| Field | Value |
|---|---|
| Workpiece | `WP-12-05` (phase-12, wave-12-V2) |
| Builder | `cf-wp-12-05` — `longcat / LongCat-2.5-Preview` (standard tier, D-051) |
| Status reported to lead | **verified** (engine + owned tests green; `done_when` is proven later at the wave-12-V2W slice gate, not by this builder) |
| Report date | 2026-12-14 |
| Architecture read | `04-audit-and-analysis-engine/01-pipeline-and-content-scoping.md` §7.5, §7.20 (context file), `06-frontend-shell-and-ui/02-virtualization-and-explorers.md` §8.2/§8.3 (context file), plus cross-references: `04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md` §7.13, `06-frontend-shell-and-ui/04-ui-surface-map.md` §1/§2, `app/CODEMAP.md` §3/§4/§9, `audit-work/register/capabilities.yaml`, `audit-work/decisions-log.md` D-051 |

---

## 1. What I completed

All four engine families were **absent** before this workpiece (no `Templates`, `Segmentation`,
`CustomRules` or `FindingPrioritizer` folder existed under `CrawlForge.Audit`). Everything below is
new code inside the five owned paths.

### 1.1 `CrawlForge.Audit/Templates/` — template identification (§7.20; CAP-E-128, CAP-I-197, CAP-B2-080, CAP-C-099)

| File | Contents |
|---|---|
| `TemplateModels.cs` | `TemplateRuleKeys` (`template.assignment`, `template.issue-group`, `template.structured-data-errors`, `template.performance`), fingerprint/group/assignment records, `TemplateIssueGroup`, `StructuredDataErrorGroup`, `TemplateMetricAggregate`, `TemplateIssueFact`, `TemplateIdentificationOptions`, `TemplateAggregationOptions`, `TemplateJson`. |
| `DomStructureSignature.cs` | `DomStructureSignatureBuilder.Compute` — canonical DOM structure signature (tag outline, depth, element count, class/id vocabulary hashes, SHA-256 structure hash). Structure only, never text, so two renders of one template hash identically. Iterative walk, bounded to `MaxNodes` = 20 000, outline bounded to 8 000 chars. |
| `UrlPathPattern.cs` | `UrlPathPattern.Extract` (first path segment literal, later segments collapsed to `*`), depth, query presence, query parameter names; `IsVariable` (guid/numeric/date/hex/20+ char identifier). |
| `TemplateIdentifier.cs` | `TemplateIdentifier.Identify` / `.Assign` — deterministic union-find over structural signature **and** URL path pattern; dominant-pattern template keys; user renames; singleton handling. |
| `TemplateAggregator.cs` | `GroupIssues` (§7.20 shared-problem grouping with affected URLs), `GroupStructuredDataErrors` (CAP-B2-080), `AggregatePerformance` (CAP-C-099 count/avg/min/max/median/worst). |
| `TemplateSiteAnalyzer.cs` | Audit-level pass reading `url_records` + `findings` only (never re-fetches), emitting one `template.issue-group` site-wide finding per (template, rule) plus a per-URL `template.assignment` annotation. |

### 1.2 `CrawlForge.Audit/Segmentation/` — segments (§8.7; CAP-H-171)

| File | Contents |
|---|---|
| `SegmentModels.cs` | `SegmentRuleKind` (path pattern, regex, host, query parameter, path depth, status class, indexable), `SegmentRule`, `SegmentDefinition`, `SegmentCandidate`, `SegmentMatch`, `SegmentAggregate`, `FindingTally`, `SegmentOptions`, `SegmentJson`, `SegmentRuleKeys`. |
| `SegmentEvaluator.cs` | include-OR + exclude-wins evaluation, wildcard/regex/host/query/depth/status/indexable matching, negation, case sensitivity, `Aggregate` (member/indexable/error/warning/notice/template counts), `Validate`/`ValidateRule` local diagnostics. |
| `SegmentCandidateFactory.cs` | `FromUrlRecord` + `ParseQuery` (query parsing rewritten without `GeneratedRegex`; the source-generated named-group regex silently produced empty keys — see §5). |
| `SegmentStore.cs` | local in-memory saved-segment CRUD (key/name/include/exclude). |
| `SegmentSiteAnalyzer.cs` | audit-level pass emitting per-URL `segment.membership` plus one `segment.summary` dashboard-count finding per segment. |

### 1.3 `CrawlForge.Audit/CustomRules/` — custom issue rules (§7.5/§7.6; CAP-H-172)

| File | Contents |
|---|---|
| `CustomRuleModels.cs` | `CustomRuleKeys` (`custom.` prefix + `For`), `CustomRuleField` (19 fields), `CustomRuleOperator` (13 operators), `CustomRuleCondition`, `CustomRuleMatchMode`, `CustomRuleScope`, `CustomIssueRule`, `CustomRuleConditionResult`, `CustomRuleMatch`, `CustomRuleOptions`, `CustomRuleJson`. |
| `CustomRuleEvaluator.cs` | field resolution from the page context (URL facts, DOM traversal for title/meta/canonical/lang, scoped text word count, structured-data error count, tag counts) plus template/segment option maps; all operators; `Validate`. |
| `CustomRuleSiteEvaluator.cs` | site-scoped rules over aggregate value maps; `SiteValueKey` convention; `CustomRuleFinding.ForMatch` builds the finding with rule evidence (`ruleKey`, `ruleName`, `matchMode`, per-condition `field`/`op`/`actual`/`matched`). |
| `CustomRuleHost.cs` | `IAuditRuleAnalyzer` adapter so the existing per-URL rule pass runs user rules with no engine change. |

### 1.4 `CrawlForge.Audit/FindingPrioritizer/` — finding prioritisation (§7.5; CAP-I-194, CAP-I-196)

| File | Contents |
|---|---|
| `PrioritizationModels.cs` | `PrioritizationRuleKeys`, `PriorityBand`, `RemediationEffort`, `PrioritizationOptions` (severity weights, importance/reach/confidence weights, effort penalty, band thresholds), `PrioritizedFinding`, `PriorityQueueEntry`, `FindingPriorityQueue`, `PrioritizationInput`. |
| `FindingPrioritizer.cs` | `FindingPriorityScorer` — impact-weighted score (severity + business importance + log-scaled reach + confidence), effort-discounted priority score, impact-based band, `Rank` (suppressed findings excluded, deterministic tie-break), `EffortFromDifficulty`, `EffortHint`. |

**No contract member was added, renamed or removed.** Business importance and remediation effort are
derived inputs (rule catalog + finding evidence + affected-URL reach), per the dispatch packet's
explicit instruction to continue in `owned_paths` rather than amend `CrawlForge.Contracts`.

### 1.5 Tests — `app/tests/CrawlForge.Audit.Tests/Templates/`

Namespace `CrawlForge.Audit.Tests.Templates` (so both required filters match; the `CustomRules`
filter is satisfied by the class name `CustomRulesEngineTests` and the `CustomRulesConformance_*`
test names).

| File | Tests |
|---|---|
| `TemplateTestSupport.cs` | DOM builders, in-memory `IReadRepository<UrlRecordDto>` / `<FindingDto>` doubles, locked-DTO builders. |
| `TemplateConformanceTests.cs` | `TemplateConformanceTests` (packet name) — template row / issue group / performance aggregate / segment / custom-rule wire shapes + **group-stability invariant across re-audits** + `SegmentConformance_PickerContract` + `CustomRulesConformance_FindingCarriesRuleEvidence`. |
| `TemplateIdentificationTests.cs` | fingerprint stability, path patterns, grouping, renames, singletons, assignment stability, bounds. |
| `TemplateAggregationTests.cs` | issue grouping, structured-data grouping, performance aggregates, site pass behaviour, determinism. |
| `SegmentEvaluationTests.cs` | rule kinds, negation, exclude-wins, validation, aggregates, store CRUD, site pass. |
| `CustomRulesEngineTests.cs` | all operators, both match modes, template/segment option maps, validation, finding evidence, host, site evaluator. |
| `FindingPrioritisationTests.cs` | scoring, effort discount, reach, thresholds, queue ordering, suppression exclusion, determinism, hints. |

---

## 2. Verification commands (run exactly as written, under `CF_AGENT_ID=cf-wp-12-05`, from `E:\Crawlforge\app`)

```
> dotnet --version
10.0.404
```

### Command 1 — `dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~Templates`

```
Test run for E:\Crawlforge\app\tests\CrawlForge.Audit.Tests\bin\cf-wp-12-05\Debug\net10.0\CrawlForge.Audit.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    81, Skipped:     0, Total:    81, Duration: 187 ms - CrawlForge.Audit.Tests.dll (net10.0)
EXIT1=0
```

### Command 2 — `dotnet test E:\Crawlforge\app\tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~CustomRules`

```
Test run for E:\Crawlforge\app\tests\CrawlForge.Audit.Tests\bin\cf-wp-12-05\Debug\net10.0\CrawlForge.Audit.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    19, Skipped:     0, Total:    19, Duration:  90 ms - CrawlForge.Audit.Tests.dll (net10.0)
EXIT2=0
```

Both commands exit **0**. Full logs: `verify-templates.log`, `verify-customrules.log` (same folder).

Also run as a cross-check of the plan-variant filter (not a required command):
`--filter "FullyQualifiedName~Templates|FullyQualifiedName~Segmentation"` → Passed 81, Failed 0, exit 0.

Engine build (`dotnet build CrawlForge.Audit.csproj -c Debug` under `CF_AGENT_ID`) → `Build succeeded. 0 Warning(s) 0 Error(s)`.

---

## 3. Wiring / registration / UI-mounting needs for WP-12-18 (wave-12-V2W)

All of the following are **outside my owned paths** and were not touched. Exact symbols and suggested
call sites:

### 3.1 DI registration — `Host/Composition/EngineServicesModule.cs` → `RegisterAudit` (≈ :161–226)

```csharp
// after the existing analyzer/repository registrations
services.AddSingleton<TemplateIdentifier>();
services.AddSingleton<TemplateAggregator>();
services.AddSingleton<TemplateSiteAnalyzer>(p => new TemplateSiteAnalyzer(
    p.GetRequiredService<IReadRepository<UrlRecordDto>>(),
    p.GetRequiredService<IReadRepository<FindingDto>>()));
services.AddSingleton<SegmentEvaluator>();
services.AddSingleton<SegmentStore>();
services.AddSingleton<SegmentSiteAnalyzer>(p => new SegmentSiteAnalyzer(
    p.GetRequiredService<IReadRepository<UrlRecordDto>>(),
    p.GetRequiredService<IReadRepository<FindingDto>>()));
services.AddSingleton<CustomRuleEvaluator>();
services.AddSingleton<CustomRuleSiteEvaluator>();
services.AddSingleton<CustomRuleHost>(p => new CustomRuleHost(
    /* user rules from the segment/rule store */, p.GetRequiredService<CustomRuleEvaluator>()));
services.AddSingleton<FindingPriorityScorer>();
```

Then include `CustomRuleHost` in the analyzer family passed to the `AuditRuleHost` factory
(`EngineServicesModule.cs:161–177`) so page-scoped custom rules run in the normal per-URL pass.

### 3.2 Execution wiring — `Host/Execution/AuditExecutionEngine.cs`

- `RunSitePassesAsync` (the D14 site-pass method that already calls duplicate metadata/content,
  URL structure, hreflang reciprocity, UA comparison — see `CODEMAP.md` §4 step 2): add
  `await TemplateSiteAnalyzer.AnalyzeSiteAsync(auditId, ct)` and
  `await SegmentSiteAnalyzer.AnalyzeSiteAsync(auditId, segments, templateKeys, ct)` and emit the
  returned drafts through `FindingEmitter.EmitAsync` (same pattern as the existing site passes).
- Template **fingerprints**: the analyzer accepts `TemplateSiteOptions.Fingerprints`
  (`IReadOnlyDictionary<long, string>` keyed by URL id). Build it in `BuildStoredContextAsync`
  (`AuditExecutionEngine.cs:2871–2889`) from `DomStructureSignatureBuilder.Compute(document).StructureHash`
  and pass it through; without it the analyzer falls back to the URL path pattern (§7.20 fallback).
- Site-scoped custom rules: invoke `CustomRuleSiteEvaluator` over the audit's aggregate values
  during `ScoreAndFinalizeAsync`, or fold the values into the `CustomRuleOptions` used by the host.
- Priority ordering: `FindingPriorityScorer.Rank` feeds the issue explorer's ordering
  (`PrioritizationInput` from `FindingDto` + `AuditRuleCatalog` priority/difficulty + affected-URL
  counts). Wire in the REST read model or the `Scoring` folder.
- `SegmentStore` needs a persisted backing store; no `segments` table or DTO exists in
  `CrawlForge.Contracts`/`Data.Migrations`. The in-memory `SegmentStore` is the engine surface for
  now (see §4, Tier-2 item T1).

### 3.3 REST / hub / MCP

No REST route, hub event or MCP tool for templates/segments/custom rules/priorities exists. The
engine records in `Templates/Segmentation/CustomRules/FindingPrioritizer` are the payload shapes my
conformance tests assert (camelCase). Adding routes/controllers/DTOs is WP-12-18's call; the locked
contracts contain **no** template/segment/custom-rule/priority member (see §4, T2).

### 3.4 Frontend mounting (UI-06, UI-16; and the segment picker in UI-11…UI-16)

- **UI-06 Project › Segments** — `CODEMAP.md` §9 currently marks it `N` (no component). Mount a
  segments surface in `FE/shell/ProjectViews.tsx` (next to `ProjectView`/`ConfigurationsView`) with
  CRUD over `SegmentStore`, plus the segment picker in every report surface
  (`FE/shell/AuditViews.tsx` `ReportView` / `FE/surfaces/explorers/`), per `04-ui-surface-map.md`
  (UI-06 "also segment picker in every report surface"; CAP-H-171 view binding "segment picker in
  UI-11..UI-16").
- **UI-16 Report › Specialist surfaces — Templates** — `CODEMAP.md` §9 marks `templates` as `N`.
  Add a `report-nav-templates` button + pane in `ReportView` mounting a template-group surface
  (template rows, per-template issue groups, per-template performance).
- **UI-16 — Custom issue rules** — no component; add a specialist pane (rule editor + fired
  findings with rule evidence). The phase YAML also lists UI-12 (issue explorer) for the picker.
- The dispatch packet's `ui_surfaces` names **UI-05, UI-13, UI-16**; the phase YAML names
  **UI-06, UI-16, UI-12**. UI-05 is `Project › Integrations` (`CODEMAP.md` §9 = `N`) and has no
  relation to this workpiece's title/deliverables. See §4, T3.

---

## 4. Discoveries (Tier 2 — continued in owned paths; logged for the lead)

**T1 — no persisted segment store / custom-rule store; no locked contract type for either.**
`CrawlForge.Contracts` has no `SegmentDto`, `SegmentRuleDto`, `CustomIssueRuleDto`, `TemplateDto`
or prioritisation member (grep for `Segment|CustomRule|Template` across `Contracts/` returns only
unrelated canonicalization/`content.javascript-dependent-template` rule keys). The phase YAML's
`SegmentConformanceTests` / `CustomIssueRuleConformanceTests` imply wire contracts that do not
exist. I therefore defined the payload shapes inside my owned engine folders and asserted them in
`TemplateConformanceTests` (`SegmentConformance_PickerContract`, `CustomRulesConformance_*`).
**Not a Tier-1 stop** because the dispatch packet explicitly instructed me to continue in
`owned_paths` with baseline-preserving defaults and hand the wiring needs to WP-12-18. If WP-12-18
needs REST/hub/MCP members, that is a serialized contract amendment (`WP-12-A<n>`) or a decision to
expose the engine records directly.

**T2 — §7.5 vs the locked `FindingDto` (business importance / remediation effort).**
`04-audit-and-analysis-engine/01-pipeline-and-content-scoping.md` §7.5 (CR-020) states business
importance and remediation effort "are typed fields of the finding contract in storage, REST, hub
and MCP payloads. They are filterable and sortable in the issue explorer and in MCP queries; they
are not carried in free-form JSON." The locked `FindingDto`
(`Contracts/Entities/AuditEntities.cs:19-28`) has **no** such fields; `FindingEmitter` stamps them
into `EvidenceJson` (`priority`, `remediationDifficulty`). The phase YAML deliverable says to STOP
and raise a contract amendment if the locked finding-model contract lacks them; the dispatch packet
(deliverable 3) says to implement prioritisation and, if a contract change seems required, treat it
as Tier-1 and stop. I followed the packet's completion model: implemented prioritisation as
**derived** inputs (rule catalog + evidence + reach) so no contract change is required, and I did
not touch `CrawlForge.Contracts`. Flagging the spec/contract divergence explicitly so the lead can
rule: either (a) accept derived fields (what I built), or (b) raise `WP-12-A<n>` to add the typed
members and re-open this workpiece. No code was written on the assumption of either answer.

**T3 — dispatch packet vs phase YAML mismatch (WP-12-05).** The dispatch packet's `capabilities`,
`ui_surfaces`, `contract_tests` and `verification_commands` differ from the phase YAML entry:
- packet capabilities `CAP-E-133…CAP-E-141`, `CAP-E-X04` — **none of these IDs exist** in
  `audit-work/register/capabilities.yaml` (CAP-E-139/140/141 and CAP-E-X04 are absent; CAP-E-133…138
  are information-architecture rows owned by WP-12-04's area). The YAML's eight capabilities
  (`CAP-E-128`, `CAP-I-197`, `CAP-B2-080`, `CAP-C-099`, `CAP-H-171`, `CAP-H-172`, `CAP-I-194`,
  `CAP-I-196`) match the title and the architecture sections and are what I implemented against.
- packet `ui_surfaces` `UI-05, UI-13, UI-16` vs YAML `UI-06, UI-16, UI-12`.
- packet `verification_commands` split `~Templates` and `~CustomRules`; YAML has one combined
  `~Templates|~Segmentation` filter. I satisfied **both** (class/namespace naming makes both filters
  match; the combined filter also passes 81/0).
- packet `owned_paths` adds `CrawlForge.Audit/CustomRules/` and `CrawlForge.Audit/FindingPrioritizer/`
  and omits `tests/CrawlForge.Audit.Tests/Segmentation/`; the YAML is the reverse. I wrote only in
  the union of the two inside my boundary and did not touch any sibling agent's folder.
Plan/leadership ambiguity, no requirement change (§12.4 Tier 2). The lead may want a plan
correction so the ledger and the packet agree.

**T4 — `GeneratedRegex` named groups returned empty captures.** `SegmentCandidateFactory.ParseQuery`
originally used a source-generated regex with named groups; at runtime `match.Groups["name"].Value`
was empty for a plain `a=b` query (the segment query rule silently never matched). Replaced with
explicit `string.Split` parsing. Recorded because it is a non-obvious runtime trap for any future
builder using `GeneratedRegex` named groups in this codebase.

---

## 5. Boundaries respected

- Writes only inside: `CrawlForge.Audit/Templates/`, `CrawlForge.Audit/Segmentation/`,
  `CrawlForge.Audit/CustomRules/`, `CrawlForge.Audit/FindingPrioritizer/`,
  `tests/CrawlForge.Audit.Tests/Templates/` (plus the two verification logs inside `Templates/`).
- `git status --porcelain` shows only those five new directories; no sibling file, no shared config,
  no `buildplan/`/`architecture/`/register/decisions-log edit, no commit, no `npm install`, no app
  launch, no fixture harness run, no ports 9222/9223/47311 touched.
- `CF_AGENT_ID=cf-wp-12-05` set for every `dotnet` invocation; `dotnet --version` = **10.0.404**
  from `E:\Crawlforge\app`.
- No `owned_paths` overlap with `cf-wp-12-04` (`CrawlForge.Audit/LinkGraph/`); I never wrote there.
  (One transient observation: a `LinkGraph/AnchorTextAnalyzer.cs` compile error from the concurrent
  builder appeared in an early shared-project build and disappeared on the next build; it was not
  mine and I did not touch it.)
