# WP-12-12: finish the Analytics and tagging explorer

You are builder `cf-wp-12-12` for CrawlForge, a desktop website crawler at `E:\Crawlforge` (.NET 10 backend, React 19, Mantine and ECharts frontend). Most of WP-12-12 is on disk. Finish the views that architecture section 14.6 requires and that are still missing.

## Read first

1. `AGENTS.md` and `buildplan/BUILDER-BRIEF.md`
2. The WP-12-12 entry in `buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml`
3. `architecture/04-audit-and-analysis-engine/06-ai-geo-and-martech-auditing.md`, sections 14.1, 14.2, 14.3 and 14.6
4. `app/src/frontend/src/surfaces/martech/AnalyticsTaggingSurface.tsx` and `app/src/frontend/src/contracts/api/analytics.ts`

## Where you may write

- `app/src/backend/CrawlForge.Intelligence/MarTech/`
- `app/src/frontend/src/surfaces/martech/`
- `app/tests/CrawlForge.Intelligence.Tests/MarTech/`
- `app/tests/frontend/martech/`

Nothing else. Contracts, charts, grid, shell and project folders are read-only. Files in your folders already hold uncommitted work: build on it, never revert it. Do not commit, and do not run `npm install`.

## Confirmed

- The surface has four views: Tag inventory, Consent, Findings, Data layer. Tag inventory is a plain table.
- Finding evidence carries `hit[n].url`, `hit[n].capturedAt` and `hit[n].gcs`.
- `analytics.coverage` returns coverage per container. It has no directory breakdown.
- A shared virtualized grid exists at `app/src/frontend/src/grid/DataGrid.tsx`.
- `analyticsCoverageOption` in `charts/chartTransforms.ts` draws a per-container treemap. Section 14.6 asks for one by directory.

## Check before building

- Does the persisted evidence hold consent defaults, consent updates and first tag fire with times for one URL? The timeline needs them.
- Can coverage by directory be produced correctly for a large audit from the existing routes? Do not build it from the first page of a paged list.

If the answer to either is no, build the other parts, leave that view out, and report the exact contract member needed. Never infer consent or coverage from totals, and never show invented or placeholder data.

## Build

1. Container inventory on the shared virtualized grid: vendor, ID, coverage and placement. Where the data has no value for a column, report it.
2. A per-URL tag and consent timeline on one axis: defaults, updates, first tag fire, and hit markers with `gcs`/`gcd`.
3. A coverage treemap by directory, using ECharts.

Keep the existing `/collect` hit table, the finding display and the data layer view working. Controls need labels and keyboard access.

Section 14.6 also asks for configuration forms (consent auditing, primary container, JSON schema, beacon patterns). They belong in the configuration editor, outside your folders. List in your report which exist there and which are missing. Do not build them.

## Verify

Set `CF_AGENT_ID=cf-wp-12-12` for every `dotnet` command, and run `dotnet` from `app/`.

- `dotnet test E:\Crawlforge\app\tests\CrawlForge.Intelligence.Tests --filter FullyQualifiedName~MarTech`
- `cd E:\Crawlforge\app\src\frontend && npm run build`
- `cd E:\Crawlforge\app\src\frontend && npx vitest run ../../tests/frontend/martech`

Add tests for each new view using the real evidence shape, including missing data and an empty audit.

## Done when

- Each of the three views works from real API data, or is reported as blocked with the exact missing contract member.
- All three commands exit 0, with output attached.
- `git status` shows no changes of yours outside the four folders.

The surface is not mounted yet. WP-12-16 does that and proves the workpiece's `done_when` in the running app, so do not claim it.

If the same check fails three times, or you make no progress for 30 minutes, stop and report what you tried, saw and suspect.

Write your report to `audit-work/reports/phase-12/WP-12-12-REPORT.md`: what was built, the answers to the two checks, blocked items, the configuration form list, command results, and what WP-12-16 needs to mount.
