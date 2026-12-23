# Job 8 — WP-12-22 corrective: IssueExplorer typed-filter entry + segment accept (LongCat)

**Outcome:** give IssueExplorer a typed-filter entry via QueryBuilderPanel, and accept the saved-segment prop. (IssueExplorer is in BOTH corrective items 6 and 8 — this brief owns it; Job 7 excludes it.)

**Files you may change:** `app/src/frontend/src/surfaces/explorers/issues/IssueExplorer.tsx`; `app/src/frontend/src/surfaces/explorers/coreExplorers.tsx` (seam-exception files, phase YAML `:1899-1900`). **Use read-only:** `grid/QueryBuilderPanel.tsx` (`:250`, props `:39-47`), `grid/DataGrid.tsx` (`:36-37`, button `:297-307`), `explorers/ExplorerHost.tsx:279-289` (pattern). Do NOT edit QueryBuilderPanel/DataGrid/ExplorerHost.

**Confirmed facts (scout-fc-2):** IssueExplorer fixed filters `:355-420`; DataGrid `:463-468` lacks `onToggleQueryBuilder`/`queryBuilderOpen`; typed fields exist `coreExplorers.tsx:194-208` columns, `:210-217` queryFields (businessImportance number, remediationEffort text); IssueExplorer fields `:303-306`; segment prop site `:65/:93`. D-070 annex lets the corrective use QueryBuilderPanel.

**Build:** add `queryBuilderOpen` state; pass `onToggleQueryBuilder`/`queryBuilderOpen` to DataGrid; render `QueryBuilderPanel` with `fields={queryFields}`, `explorerId="issues"`, `initialTree={engine.state.ruleTree}`, `api`, `onApply={engine.applyRuleTree}`, `onClose` (pattern ExplorerHost:279-289). Also accept `segmentRuleTree` prop (`:65/:93`, accept only).

**Commands:** `npm test -w @crawlforge/frontend -- tests/frontend/report/issueExplorer.test.tsx tests/frontend/grid/queryBuilder.test.ts`; `npm run typecheck -w @crawlforge/frontend`. `CF_AGENT_ID=cf-wp12-22-filter`; port-47312 guard.

**Finish check:** typed-filter entry opens/applies; segment accepted; tests + typecheck green. Checkpoint-commit (subject `WP-12-22 typed filter ...`, only your two files, trailer). Progress note `audit-work/progress/wp12-22-filter-progress.md`.

**Stop rule (D-072):** fault outside your files → stop + report. Do not edit QueryBuilderPanel/DataGrid (use only). Runs AFTER Job 7 if both touch shared types — they don't overlap files, so parallel is fine.

**Report ≤150 words:** wiring, tests, commit hash, blockers.
