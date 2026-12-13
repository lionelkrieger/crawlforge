# WP-12-A1 retrospective review — robots resilience + crawl-input contract amendment (D-041/CR-032)

| Field | Value |
|---|---|
| Workpiece | WP-12-A1 (wave-12-V0, fast-track contract amendment, §11/D-025(c)) |
| Commits reviewed | `ac04fa3` (contract amendment, 65 files), `5e5f602` (fixture cases, 57 files), `3132370` (D-044 (6) harness trap-count follow-up, 2 files) |
| Builder | `subq / subq-savant-1.4` — ran as the **session model**, not a `subagent` (D-037 deviation, recorded in D-044 (4)) |
| Reviewer | lead, `alibaba / qwen4-max` (D-037/D-044 reviewer route) |
| Review date | 2026-12-13 (retrospective; no review took place at build time) |
| Authority | D-044 (4) remediation; AGENT-INSTRUCTIONS §5.3 review rule v2.1 (D-022): full diff + ownership check + spot re-runs; §10.5 |
| Verdict | **APPROVED (retrospective). Contracts re-locked as of this review.** |

## 1. Background

WP-12-A1 was built on 2026-12-12 by `subq / subq-savant-1.4` running as the session model rather than as a `subagent` under a qwen4-max orchestrator, so the §10.5 build-time review never happened. D-044 (4) records the deviation and the session-level bake-off figures; D-044 (5)/(6) retroactively grant the ruling-(6) fixture cases to WP-12-A1 and the two trap evaluators to WP-12-19 (precedent D-036). This review is the remediation: the lead reviewed the full diff of all three commits, enumerated every touched file against the D-044-amended `owned_paths`, and spot re-ran the recorded verification (D-022: 1–2 random commands plus anything suspicious — nothing looked suspicious, so the two contract suites were re-run in full).

## 2. Ownership and isolation — PASS

Every file in all three commits falls inside WP-12-A1's `owned_paths` as amended by D-044 (commit `4f2b0dc`), or is an orchestrator ledger write:

- `ac04fa3`: `CrawlForge.Contracts/` (7), `CrawlForge.Api/Controllers/` (8), `frontend/src/contracts/api/` (5), `tests/CrawlForge.Contracts.Tests/` (4), `tests/CrawlForge.ContractConformance.Tests/` (4 new suites + 36 refreshed captures) — all owned. `buildplan/index.yaml` + phase-12 YAML changes are **§5.4 orchestrator fields only** (status, assigned_agent, started_at/completed_at, counters, phase status); no structural field was touched.
- `5e5f602`: 47 refreshed conformance captures (owned), `fixture-site/` README + expected-results.json + pages.mjs + server.mjs and the `results/20261212T184516Z/` evidence run (granted by D-044 (5)).
- `3132370`: exactly the two granted self-test files (D-044 (6)).
- No write anywhere in `architecture/`, `audit-work/register/`, or any app code outside `owned_paths`. Wave-12-V0 ran alone; `seam_owners.wave-12-V0.contracts = WP-12-A1`; `check_buildplan.py` reports no ownership overlaps.

## 3. Contract amendment (`ac04fa3`) — PASS, additive-only

All six CR-032 contract follow-up members delivered, each append-only with C#↔TS parity:

| Member | Finding |
|---|---|
| `ContentArtifactKind.RobotsTxt = 6` | Appended after `NavigationInventory = 5`; wire `robotstxt` (lowercase, no hyphen — matches the frozen artifact-kind convention); TS mirror appended; parent values 0–5 asserted frozen. No migration (Int32 kind column, no CHECK). |
| `GovernanceVerdict.Unreachable = 3` | Appended after `Deny = 2`; TS mirror `['unspecified','allow','deny','unreachable']`. `GeoController.MatrixRow` gains additive `Verdict/Status/Error/Time`; an unreachable row sets `Allowed/CrawlDelay/MatchedGroup = null` — **no per-bot allow/deny prediction**, per ruling (5). |
| `RobotsUnreachablePolicy` | New enum `CrawlAndFlag = 0` (default), `SkipHost = 1`; locked hyphenated wire tokens `crawl-and-flag`/`skip-host`; unknown tokens rejected (field error), never silently coerced. |
| `robotsPolicy` + `sitemapSeeds` behavior members | Carried on configuration create/update/read via the **existing** `scope_rules_json` document; merged-document validation preserves stored values when a member is absent, explicit null restores the default/clears, empty seed array clears; seeds must be absolute http(s); sibling behavior keys survive every merge; malformed values smuggled through raw `scopeRules` are caught by the same merged validation and leave storage unchanged. |
| `FindingRuleKeys.IndexabilityRobotsUnreachable` | `"indexability.robots-unreachable"`, distinct from `robots-blocked`, indexability prefix; TS mirror + parity test. In-memory `AuditRuleCatalog.Register` is explicitly handed off (Audit is outside this amendment's owned_paths) — see F5. |
| `AuditSnapshotDocument.RunWithoutRobotsRules` / `ListBounded` | Additive members of the **existing** snapshot JSON column; `AuditStartRequest.ListBounded` is an init-only addition (positional record binding unchanged), requires a non-empty `urlList` (400 + `fieldErrors.urlList`), absent preserves the frozen list-only baseline; audit detail projects the marker through a fail-safe reader (malformed snapshot → null, baseline unchanged). |

Additive policy is machine-checked, not just asserted: `AdditivePolicyTests.AdditiveVocabularyMembersAreAppendedNeverInserted` (new members are the highest values, unique), `EnumVocabularyTests` (parent numbers frozen; vocabulary-count assertions legitimately grew 6→7 artifact kinds and 69→70 rule keys), `GovernanceVerdictVocabularyTests`, `FrontendMirrorParityTests` (C#↔TS array and wire-shape parity). No rename, renumber, removal, repurpose or schema migration anywhere in the diff.

The four new conformance suites are genuine **real-producer → real-consumer** tests over the live backend: real POST/PUT routes → real repository → existing columns → real GET routes (configuration round-trip, snapshot marker projection, listBounded persistence/validation, rule-key verbatim carriage with evidence details). This is exactly the cross-layer guard CLAUDE.md requires after the first-build wire-shape defects.

## 4. Fixture cases (`5e5f602`) — PASS, additive-only (D-041 ruling 6)

- `robots.txt`: first group (`User-agent: *` / `Disallow: /private/` / Sitemap line) **byte-identical**; a second `User-agent: *` group disallowing `/dup-group/` appended after a blank line — the RFC 9309 §2.2.1 merge case.
- New pages `/pages/dup-group.html` (sitemap-listed, links the blocked page) and `/dup-group/blocked.html`; no existing page changed. The sitemap gains only the new case's page.
- 503 control: `GET /__fixture/robots-status?code=503|200` (invalid code → 400); `/__fixture/reset` restores 200; `/robots.txt` serves the configured status with an empty body when non-200.
- `expected-results.json`: `robots-duplicate-group` and `robots-503-control` appended (CAP-A-006, criterion #49; the control flags `requires_robots_503`); **all 31 existing traps and expected results unchanged** (diff is pure insertion). README 31→33.
- Design strength: the existing `robots-blocked` trap catches a *last-group-wins* regression (it would unblock `/private/`), while the new `robots-duplicate-group` trap catches *first-group-wins* (the current `SelectGroup` behaviour). Both failure modes are pinned.
- Proof run `20261212T184516Z` (product HEAD `ac04fa3`, expected-results SHA recorded): exit 0, http bulk 19 pass / 0 partial / 0 fail / 14 not_testable, `nonGet == []`, UI entry through the real Start-audit button (CDP). **Independently re-compared** against the last green gate run `20261202T052232Z`: all 31 original trap verdicts identical; only the two new traps added, both `not_testable` ("no expectation logic"). They are a **pending proof obligation on WP-12-19**, not passed traps — the gate is not weakened: WP-12-19's `done_when` (as amended by D-044) requires both cases to pass through its evaluators.

## 5. Harness trap-count follow-up (`3132370`, D-044 (6)) — PASS

- `test_verdict_logic.py`: the probe-2 reproduction keeps the **frozen historical baseline** (4/5/10/12 over the original 31) and derives live expected counts from the trap document + `EVALUATORS` registry; every evaluator-less trap must report `not_testable` with the "no expectation logic" evidence. Dual/adaptive all-`not_testable` count is `len(TRAPS)`, not 31. No hardcoded live totals remain.
- `test_verdict_shape.py`: bad-enum doc counts computed, not hardcoded; committed verdict docs validate against the trap universe **in effect at their run** (`TRAP_ADDITIONS` generation registry, date-granularity convention documented), so pre-amendment evidence stays valid without rewriting history.
- No change to verdict logic, fixture, or expected-results — the two new traps already report `not_testable` in live runs via the evaluator fallback, exactly as D-044 (6) prescribes until WP-12-19 lands.
- Seam note: when WP-12-19 adds the evaluators, `UNEVALUATED_TRAPS` shrinks and the synthetic probe-2 data/self-tests must be extended by WP-12-19 — its amended `done_when` now requires the self-tests to pass with the new evaluators.
- Re-run: `python -m unittest discover -s tests` → **Ran 50 tests, OK** (was 4 failures, explicitly recorded as expected in the `5e5f602` commit message).

## 6. Verification spot re-runs (D-022) — all reproduced

| Command (recorded in WP-12-A1) | Recorded at build | Re-run 2026-12-13 (lead) |
|---|---|---|
| `dotnet test tests/CrawlForge.Contracts.Tests` | 88 passed | **88 passed / 0 failed** |
| `dotnet test tests/CrawlForge.ContractConformance.Tests` | 145 passed / 8 skipped | **145 passed / 8 skipped / 0 failed** (20 m 9 s) |
| `dotnet build CrawlForge.sln -c Debug` | green | backend chain (14 projects incl. Host) recompiled green during the conformance re-run; full solution build recorded green at build time |
| `cd src/frontend && npm run build` | green | recorded green at build time; C#↔TS mirror parity re-verified by `FrontendMirrorParityTests` in the Contracts re-run |
| `check_buildplan.py` / `check_traceability.py` | PASS | **PASS** (67 workpieces, no overlaps; 250 tagged / 25 untagged / 275 total; traceability regeneration content-identical, `architecture/` untouched) |
| harness self-tests | 4 failures recorded as expected | **50/50 OK** after `3132370` |

Environment note (not a workpiece defect): the first re-run attempt was blocked by Windows file permissions on `CrawlForge.Contracts\obj\` (missing rights for the signed-in user). Repaired via the approved ACL-diagnosis command (7 directory grants, all verified; backups + rollback commands in `E:\Crawlforge-acl-recovery`, report `acl-report-6a4b9e046e2741b39439017e808d7ab3.jsonl`); the session then ran unconfined. No file contents or owners were changed.

## 7. Findings and deviations

- **F1 — D-037 routing deviation (recorded, remediated).** Session-model build, no build-time review. Recorded in D-044 (4); remedied by this review. Bake-off figures are session-level, not isolated to the build (as D-044 states).
- **F2 — ledger written post-hoc (process note).** `pending → completed` in one commit; no `in_progress`/`verifying` transitions were recorded, and `assigned_agent: "lead"` denotes the session (actual builder attribution lives in D-044 (4)). Consequence of the session-model build; no corrective edit made. Future dispatches must record §5.4 transitions at dispatch time.
- **F3 — completion timing (note).** `completed_at` 14:27:54Z precedes the fixture commit `5e5f602` (18:48:30Z). The D-044 (5) grant is retroactive and is now reflected in `owned_paths`/`deliverables`; the fixture proof run used the amended contracts (HEAD `ac04fa3`).
- **F4 — harness self-test failures (resolved).** The 4 failures at fixture-commit time were explicitly recorded as expected; fixed by `3132370` per D-044 (6) and re-verified green.
- **F5 — Tier-2 handoff note for V1 dispatch.** The in-memory `AuditRuleCatalog.Register` of `indexability.robots-unreachable`, engine reads of `robotsPolicy`/`sitemapSeeds`/`listBounded`, the unreachable governance producer and the run-without-robots-rules marker writer are wave-12-V1/WP-12-17 obligations (recorded in the `ac04fa3` hand-off note; WP-12-17 deliverable 1 covers robots registration). CR-032 lists the catalogue registration under the amendment's contract follow-up, but WP-12-A1's `owned_paths` exclude `CrawlForge.Audit` — the hand-off is the correct resolution, no spec change. **Action:** name the rule-catalogue registration explicitly in the WP-12-17 dispatch brief.
- **F6 — cosmetic nit.** `FrontendMirrorParityTests.cs`: the opening brace of `ConsentSettingsWireShapeCarriesTheAdditiveBeaconPatterns` moved onto the signature line. No functional impact; may be tidied by any future contracts workpiece.
- **F7 — roster watch item (D-044 (2)).** `tencent / mimo-v2.6-flash` is absent from Tencent's live `/models` listing though accepted and billed; re-check before V1 dispatch (WP-12-01's bake-off model).

## 8. Bake-off record (D-042 (4) / D-043 / D-044 (4))

| Field | Value |
|---|---|
| Builder | `subq / subq-savant-1.4` (session model; standard tier) |
| Reviewer | `alibaba / qwen4-max` (lead, retrospective — this report) |
| Tokens | 1,765,828 fresh input + 26,360,192 cache-read; 109,206 output (session-level figures, not isolated to the build) |
| Wall time | 74.9 min (session-level) |
| Finish tier | standard |
| Review rounds | 0 at build time; 1 retrospective (this review, approved first pass) |

## 9. Disposition

**APPROVED (retrospective).** WP-12-A1's `done_when` is satisfied: contracts and conformance tests green including the additive policy (independently re-run), full solution and frontend build recorded green, and the **contracts are re-locked as of this review**. Wave-12-V1 may be dispatched per D-043/D-044 routing and §10.5 (LongCat → WP-12-02/03; `tencent / mimo-v2.6-flash` → WP-12-01, subject to F7; WP-12-19/20 join V1), with the wave-12-V1W owner cost gate before any V2 dispatch. **No wave-12-V1 workpiece was dispatched in this session** (owner instruction).

Pending obligations carried forward:

1. **WP-12-19**: deliver the `robots-duplicate-group` / `robots-503-control` evaluators (granted harness verdict files), drive the 503 control through the real fixture controls, extend the synthetic probe data/self-tests, and prove both cases end to end (until then both report `not_testable`).
2. **WP-12-17**: rule-catalogue registration + slice-V1 wiring; smoke walk includes the robots fixture cases (F5).
3. **Manual §10.5 sub-revision**: carry `subq / subq-savant-1.4` into the standard-tier list before any V1 dispatch (D-044 consequences).
4. **F7**: re-check mimo's `/models` listing before dispatching WP-12-01.
