# Job 6 — Corrective: custom issue evaluator registration + template fingerprint fix (LongCat)

**Outcome:** the custom issue evaluator is registered with the REAL rules (not an empty array), and the template pass uses supplied fingerprints instead of guessing from URL paths. This is the "template fix" the Templates build (January) waits for. No NEW contract.

**Files you may change (locate by name under `app/src/backend`, confirm cited lines, edit ONLY these):** `EngineServicesModule.cs` (`:508-510` constructs `CustomRuleHost(Array.Empty<CustomIssueRule>())`; the real rule-host list `:259-273` omits it) and `TemplateSiteAnalyzer.cs` (`:164-176,246-251` uses URL-path signatures absent supplied fingerprints); plus focused tests in `app/tests/CrawlForge.Host.Tests/` and the Audit template tests. Nothing else.

**Confirmed facts (scout-confirmed, extras item 5):** `EngineServicesModule.cs:508-510` builds `CustomRuleHost` with an empty rule array; the actual rule-host list at `:259-273` omits the custom issue rules. `TemplateSiteAnalyzer.cs:164-176,246-251` falls back to URL-path signatures when supplied fingerprints are absent.

**Build:** (1) register the real custom issue rules into the `CustomRuleHost` (wire the actual rule list, not `Array.Empty`); ensure the rule-host list at `:259-273` includes it. (2) Make the template pass use the supplied template fingerprints/assignments; remove the URL-path-signature guess (or use it only as an explicit, disclosed fallback when no fingerprint exists — report which). Backend template findings already emit `template.issue-group` / `template.assignment` (`TemplateSiteAnalyzer.cs:80-131`).

**Tests:** real-producer→real-consumer: a fixture audit with custom issue rules produces non-empty custom issue findings; template grouping uses supplied fingerprints (assert real template keys/names + affected URLs, not URL-path guesses).

**Verify:** `dotnet test` Host.Tests + the Audit template tests, exit 0. `CF_AGENT_ID=cf-corrective-evaluator`; port-47312 guard.

**Finish check:** custom evaluator non-empty; template pass fingerprint-based. Checkpoint-commit (subject `Corrective evaluator/template ...`, only your files, trailer). Progress note `audit-work/progress/corrective-evaluator-progress.md`.

**Stop rule (D-072):** fault outside these files, or a needed contract change → stop + report; never cover with wording. Do NOT build the Templates UI (January, WP-12-16).

**Report ≤150 words:** fix, tests, commit hash, blockers.
