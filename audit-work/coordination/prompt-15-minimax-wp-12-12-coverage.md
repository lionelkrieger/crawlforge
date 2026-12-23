# Prompt 15 — WP-12-12 coverage source fix (tencent / minimax-m4, session cf-wp-12-12-coverage)

**Dispatch only AFTER the contract re-lock is committed** (owner D-072). Read `AGENTS.md` first, then this brief. PowerShell; .NET 10.0.x from `app`; never the 11 preview.

## Context
Astra approved `b1f76f6`'s UI change, but the owner ruled (D-072) it is a **workaround, not a fix**. Correct the number at its source. **General rule (D-072): if the real fault is outside your files, STOP and report it (exact file:line); do NOT cover it with interface wording.**

## Grant
Narrow backend grant: `app/src/backend/CrawlForge.Api/Controllers/AnalyticsController.cs` + its focused API tests (`app/tests/CrawlForge.Api.Tests/Controllers/` analytics-coverage tests). PLUS the existing WP-12-12 martech owned_paths (`app/src/frontend/src/surfaces/martech/`, `app/tests/frontend/martech/`) for the frontend simplification. Nothing else.

## Backend (item 2)
In the coverage route (`AnalyticsController.cs:120-156`): count only **distinct detected URLs that are indexable**, so the detected and indexable numbers cover the same pages. Remove the effect of the **10,000-row cap** on the counts (`analytics.list` cap `:86`; coverage inputs independently capped) — or report EXACTLY why that cannot be done here, with file:line. **Keep the response shape UNCHANGED** (same wire members; corrected semantics only).

## Tests (item 3)
- A tag on one indexable + one noindex page → detected counts only the indexable page.
- An audit of **more than 10,000 URLs** → counts are not truncated by the cap.
Real-producer→real-consumer conformance; focused API tests.

## Frontend (item 4, after the source is correct)
Simplify `ContainerInventory.tsx` Coverage column to a **percentage + "X of Y indexable pages"**. REMOVE "API-reported", the coverage disclaimer note, and the inconsistent-counts badge. KEEP "No indexable pages" (zero denominator), the multi-vendor display, and the filter-miss wording. Update martech tests accordingly.

## Verify / report
Focused API tests + MarTech dotnet filter + frontend build + scoped vitest — all exit 0. `CF_AGENT_ID=cf-wp-12-12-coverage`; port-47312 guard before any LiveBackendFixture suite. Progress note each step (`audit-work/progress/WP-12-12-coverage-progress.md`). Checkpoint-commit your own work (subject starts "WP-12-12", only granted/owned files, trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`); no push, no npm install. Report ≤300 words: backend counting fix + cap handling (or why not), the two test scenarios, frontend simplification, commit hashes, blockers. **Both parts go to Astra together.**
