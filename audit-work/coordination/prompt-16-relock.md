# Job 1 — Contract re-lock + CR-033 commit (LongCat gate run)

**Outcome:** commit the already-verified four-capture re-lock together with approved CR-033. The IPC conformance tests now pass (`13de270`), so the full suite should be green.

**Precondition:** backend sources stable (WP-12-14 G7/G8 NOT started). If another session is editing backend, wait.

**Files you may change:** `app/tests/CrawlForge.ContractConformance.Tests/captured/{trap-noindex-url-detail.json, trap-noindex-findings.json, trap-noindex-summary.json, trap-redirect-chain-summary.json}`; commit also `architecture/changes/CR-033.md` (approved D-071, untracked) + `architecture/changes/INDEX.md` (CR-033 row already present). Nothing else.

**Confirmed facts:** the only contract delta is WP-12-12's §14.2 dataLayer `requires-rendering` notice (producer `DataLayerInspector.cs:53-61`), emitted per URL when rendering is off. Reviewed candidate dir: `C:\Users\lione\AppData\Local\Temp\cf-relock-candidate-20261223-112510` (regeneration passed 20/20, 124 ops/96 groups/0 violations). Per-file deltas (rule 6 / D-071): url-detail +22 lines (one notice, nothing removed); findings +22 (same notice); summary `notice` 1967→2098 and `analyticstagging` 134→265 (+131 each); redirect-chain-summary identical two counters.

**Steps:**
1. Copy the four candidate files over the committed baselines. `git status` must show ONLY those four under `captured/`.
2. **Per-file justification (D-071 rule 6):** confirm each file's diff matches the facts above and is explained by approved work. Any difference NOT explained → `git checkout --` the four, STOP, report.
3. Final NORMAL comparison from `E:\Crawlforge\app`: `Remove-Item Env:CF_UPDATE_SNAPSHOTS,Env:CF_CONFORMANCE_CAPTURE_UPDATE_DIR -ErrorAction SilentlyContinue; $env:CF_AGENT_ID='cf-relock-longcat'; dotnet test tests/CrawlForge.ContractConformance.Tests --disable-build-servers --filter "FullyQualifiedName~RestEnvelopeConformanceTests|FullyQualifiedName~PayloadInventoryTests" --logger console`.
4. Must exit 0, 20/20, 124 ops/96 groups/0 violations. If the ONLY mismatch is a contention-truncated `main-audit-urls.json` (row count < 138, depth 3–6 trap rows missing), wait 60–120 s and retry ≤5× for a quiet full crawl. **NEVER relax `main-audit-urls.json`.** Any genuine contract delta → revert, stop.

**Finish check:** green normal pass; commit the four captures + CR-033.md + INDEX.md in ONE commit. Subject: `CR-033 Re-lock dataLayer requires-rendering captures; record dictionary query + archive routes`. Body: the per-file justification + regeneration evidence. Trailer required. No push, nothing else staged.

**Stop rule:** unexplained delta, non-green after retries, or backend changed by another session → revert all four, do NOT commit, report.

**Report ≤150 words:** per-file justification, final pass numbers, commit hash, evidence paths (`%TEMP%\crawlforge-conformance-captured`; `%LOCALAPPDATA%\CrawlForge-conformance-wp0803\run-*`). Leave ports free.
