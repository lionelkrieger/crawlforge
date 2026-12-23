# WP-12-12 coverage source fix + UI simplification — progress

Builder `cf-wp12-coverage-2` (LongCat), 2026-12-23. Brief:
`audit-work/coordination/prompt-18-wp12-coverage.md` (supersedes prompt-15).
Precondition met: re-lock `7093edb`; prior partial `00be1ae` was verified and
completed, not amended.

## Backend — `AnalyticsController.cs` coverage route

- Numerator now counts only distinct **indexable** URL ids carrying the
  container; denominator is every indexable URL of the audit. Both numbers cover
  the same pages. A container seen only on non-indexable pages keeps its row at
  `0` (never dropped, never > denominator).
- 10,000-row cap effect removed by `ReadAllAsync`: offset paging in 10,000-row
  windows until the repository's own `TotalCount` is reached, for both the URL
  and detection populations (`SqlRepository.ListAsync` clamps `limit` at
  `SqlRepository.cs:62`; `offset` is not clamped).
- Response shape unchanged: `ContainerCoverageWire` members untouched
  (`containerId`, `containerName`, `indexablePages`, `pagesWithContainer`,
  `coverage`); proven by `Analytics_Coverage_WireShapeIsUnchanged`.

## Tests — `AnalyticsGeoRouteTests.cs` (real controller + real SQLite repositories)

- `Analytics_Coverage_CountsOnlyIndexablePages`: one container on one indexable +
  one noindex page counts 1 of 1; a noindex-only container reports 0 of 1.
- `Analytics_Coverage_ReadsPastTheTenThousandRowCap`: 10,001 URL rows bulk-seeded
  in one transaction; denominator 10,001 and numerator counts detections in both
  the first and second 10,000-row windows.
- `Analytics_Coverage_WireShapeIsUnchanged`: raw JSON member set asserted.

## Frontend — `ContainerInventory.tsx`

- Coverage cell = percentage + `X of Y indexable pages`.
- Removed `API-reported` (header + cell), the `container-coverage-note`
  disclaimer, and the inconsistent-counts badge/helper.
- Kept `No indexable pages` (zero denominator, no percentage), the multi-vendor
  cell + `Shared ID` badge, and the container-filter miss wording.
- `containerInventory.test.tsx` updated; obsolete impossible-pair cases replaced
  by full-coverage and zero-indexable-coverage cases.

## Verification (`CF_AGENT_ID=cf-wp12-coverage`, .NET 10.0.404, port 47312 free)

| Command | Exit | Result |
|---|---|---|
| `dotnet test tests/CrawlForge.Api.Tests --filter FullyQualifiedName~AnalyticsGeoRouteTests` | 0 | 11/11 passed |
| `dotnet test tests/CrawlForge.Intelligence.Tests --filter FullyQualifiedName~MarTech` | 0 | 57/57 passed |
| `npm run build` (app/src/frontend) | 0 | 1688 modules, built in 1.04 s |
| `npx vitest run ../../tests/frontend/martech` | 0 | 2 files, 14/14 passed |

No LiveBackendFixture suite run; port 47312 untouched.

## Blockers

None. Note (not a blocker): `ReadAllAsync` materialises the audit's URL and
detection populations; the granted file exposes only `IReadRepository`, so the
bounded-memory `StreamAsync` path is not reachable here without a contract change.
