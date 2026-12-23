# Job 7 — WP-12-22 corrective: report surfaces ACCEPT saved segment (LongCat)

**Outcome:** each report surface accepts a `segmentRuleTree` prop. The shell CONNECTION is WP-12-16 (held for January) — accept only, do not wire the shell.

**Files you may change (add the prop to interface + signature):** `ReportDashboard.tsx` (`:44/:96`, UI-11); `RenderedComparisonSurface.tsx` (`:32/:89`); `AccessibilitySurface.tsx` (`:29/:136`); `PerformanceSurface.tsx` (`:30/:159`); `SpecialistContentHub.tsx` (`:55/:65`); `AuditComparisonSurface.tsx` (`:30/:57`, UI-15); `VisualizationSurface.tsx` (`:21/:48`, UI-14). Locate each under `app/src/frontend/src/surfaces/`. **EXCLUDE IssueExplorer** (Job 8 handles it). **Do NOT edit** `AuditViews.tsx` (shell, WP-12-16), `ExplorerHost.tsx`/`UrlExplorer.tsx` (already accept, WP-12-18), `specialist/index.ts` (WP-12-16).

**Confirmed facts (scout-fc-2):** picker `AuditViews.tsx:424-432`; only UrlExplorer mount receives `segmentRuleTree` (`:569`); ExplorerHost/UrlExplorer already accept; surface map CAP-H-171 "segment picker in UI-11..UI-16" (`04-ui-surface-map.md:264`, `:29-34`). **"ACCEPT" = declare the prop** (item text says accept only; row-filtering via segmentMatcher is unconfirmed — accept only, and report if filtering is actually required).

**Build:** add `segmentRuleTree` to each surface's props interface and function signature (accept/pass through where natural; no row filtering unless specified). Keep existing behavior unchanged when no segment is supplied.

**Commands:** `npm run typecheck -w @crawlforge/frontend`; scoped `npm test -w @crawlforge/frontend`. `CF_AGENT_ID=cf-wp12-22-segment`.

**Finish check:** all listed surfaces accept the prop; typecheck green. Checkpoint-commit (subject `WP-12-22 segment accept ...`, only your files, trailer). Progress note `audit-work/progress/wp12-22-segment-progress.md`.

**Stop rule (D-072):** shell connection + inline panes in AuditViews.tsx (SiteTypeAnalyticsPane `:671`, NavigationInventoryPane `:623`) are WP-12-16 (January) → report hand-off, don't edit. Fault outside your files → stop + report.

**Report ≤150 words:** surfaces updated, typecheck/test results, commit hash, WP-12-16 hand-off, blockers.
