# CrawlForge live desk — 2026-12-23

Use `buildplan/ROSTER.md` for roles and `AGENTS.md` for contributor credit. Numbered prompts are background, not authority to launch, commit or edit. Workpiece status lives in the phase YAML. No new closures.

## Current assignments / returns

- WP-12-14 G7/G8: recovered `2031e7c`, **changes requested**. Prompt 17 line 7 grants the paths, not a waiver. Do NOT follow line 13: duplicate managed hook and native first-chance capture. See `audit-work/reviews/2026-12-23-wp-12-14-recovery.md`. Compiler repair preserved in `e0af7f8` (builder isolated run: 3 pass, 1 invalid content FK seed). Quarantined in `5fac6ed`; verified zero committed app diff vs parent of recovery. Rebuild before any host run. Full gate outstanding.
- WP-12-10 repository tests: SDK 10.0.404 cf-astra-recovery full Data.Repositories.Tests: 147 passed, 1 MySQL skipped, 2 SQLite FK failures for ProjectClientContextDto (SchemaMappingRegressionTests:105 and RepositoryCrudTests:31). cf-context-seed has backend slot, SampleFactory + TestDatabase only. Check ClientContextId maps to real seed, no weakened constraints. Earlier Host ContentStore filter supplied no pass count and is not evidence.
- WP-12-10 O3: (a) `cae3039`, re-lock `7093edb`, prompt 24. (b) apiClient.ts:128–147 handles ZIP Blob; verify client and response. (c) cf-wp10-archive owns new ArchiveSection and its test only; frontend slot; test transport, errors, user action; stop on contract gap. Mount → 16.
- WP-12-12 D-072: `00be1ae` + `4c0e3bd` Astra **changes requested**. Counts correct on inspection; Vitest 14/14. AnalyticsController:147–225 loads all DTOs per window: indexed aggregate required. Tags:93–105 still cap detections before filter; test second vendor and late-only ID after 10k detections. ContainerInventory:199–207 full-width percentage risks clipping count/badge; verify geometry in browser, not just DOM text. Review fixes together. Mount → 16.
- Flash historical test `7093edb`: found both population and cap defects; mistaken 3/3 example. Live scout correctly identified AuditViews:569 vs 585,671–681. Do not use a loaded-page join as proof across pages or rely on audit-time membership for new segments. Supervised flash-detection-test returned 10,002-row regression. Run after cf-context-seed. Verified separate §14.5 drift (04/06:132–133): inventory vs tags; vendor filters and inventory pagination missing from AnalyticsController and typed query. Do not silently rename tags or expand D-072; reconcile separately.

## Ready work / prerequisites

- D-070 corrective items (prompts 20–23) and frontend failures (25): check proposed IDs WP-12-22/21 against ledger and register before builder dispatch. WP-12-13 discovery/contract only (19); do not trust partial sandbox `2b0ae0b`.
- Await Lionel: CR-035 analytics and CR-036 preview/recompute drafts. No implementation before approval. WP-12-10 schedule/retention contract gaps need investigation. CR-033 re-lock done; don't repeat it.
- January: sandbox security and WP-12-16 integration after prerequisites incl corrective. See historical Dec 23 handover for other deferred issues. Review lineup December 28.
