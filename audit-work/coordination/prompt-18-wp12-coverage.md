# Job 3 — WP-12-12 coverage: fix at source, then simplify UI (LongCat) — supersedes prompt-15

**Outcome:** correct the coverage number at its source (owner D-072: the `b1f76f6` UI change was a workaround), then simplify the UI back to an honest ratio. Both parts go to Astra together.

**Precondition:** Job 1 (re-lock) committed.

**Files you may change:** narrow backend grant `app/src/backend/CrawlForge.Api/Controllers/AnalyticsController.cs` + its focused API tests in `app/tests/CrawlForge.Api.Tests/Controllers/`; PLUS WP-12-12 martech owned paths `app/src/frontend/src/surfaces/martech/` and `app/tests/frontend/martech/`. Nothing else.

**Confirmed facts:** coverage route `AnalyticsController.cs:120-156` counts distinct detected URLs regardless of indexability against indexable URLs over independently capped inputs (`analytics.list` 10,000-row cap `:86`), permitting false 100% or "2 of 1". Astra review `reviews/2026-12-23-wp-12-12-review.md`; builder report `reports/phase-12/WP-12-12-REPORT.md`.

**Build:**
1. **Backend:** in the coverage route count only distinct detected URLs that ARE indexable, so both numbers cover the same pages. Remove the effect of the 10,000-row cap on the counts — or report EXACTLY why that cannot be done here (file:line). **Keep the response shape UNCHANGED** (same wire members, corrected semantics).
2. **Tests:** a tag on one indexable + one noindex page (detected counts only the indexable); an audit >10,000 URLs (counts not truncated). Real-producer→real-consumer conformance.
3. **Frontend (after source is correct):** simplify `ContainerInventory.tsx` Coverage column to a percentage + "X of Y indexable pages". REMOVE "API-reported", the disclaimer note, the inconsistent-counts badge. KEEP "No indexable pages" (zero denominator), multi-vendor display, filter-miss wording. Update martech tests.

**Verify:** focused API tests + `dotnet test --filter FullyQualifiedName~MarTech` + frontend `npm run build` + scoped vitest martech, all exit 0. `CF_AGENT_ID=cf-wp12-coverage`; port-47312 guard.

**Finish check:** indexable-only counting proven by the two test scenarios; UI simplified; response shape unchanged. Checkpoint-commit (subject `WP-12-12 ...`, granted/owned files only, trailer). Progress note `audit-work/progress/wp12-coverage-progress.md`.

**Stop rule (D-072):** if the real fault is outside these files, stop + report; never cover with interface wording. If the cap cannot be removed, report why and still fix indexable-only counting.

**Report ≤200 words:** counting fix + cap handling (or why not), the two scenarios, UI simplification, commit hash, blockers. Both parts → Astra together.
