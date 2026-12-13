# WP-12-20 HANDOFF — Crawl inputs in UI-04 (sitemap seeds, List Mode panel, robots policy)

Builder: cf-wp-12-20 · subq/subq-savant-1.4 · wave-12-V1 · 2026-12-13
Owned paths only: `app/src/frontend/src/surfaces/project/` and `app/tests/frontend/project/`.
Nothing shared was edited; contracts, shell, App.tsx, store, specialist indexes untouched.

## 1. Delivered

| Deliverable | Where |
|---|---|
| Sitemap-seeds field (add/edit/remove, absolute http(s) validation, persisted via the `sitemapSeeds` behaviour-document wire member) | `editorPanels.tsx` Directives tab → `editorFields.tsx` `SitemapSeedsEditor`; model in `configurationModel.ts` |
| List Mode panel (§10.2: .txt/.csv file picker, header detection, configurable URL column, clipboard paste, preview with bounded per-line diagnostics, list-only/list-bounded selector) | `ListModePanel.tsx` mounted in the Scope tab; ingestion/builder in `listMode.ts` |
| Robots policy selector (crawl-and-flag default / skip-host strict) | `editorPanels.tsx` Crawl as and capture tab → "Robots handling" |
| Wire mapping to the amended contracts | `configurationToCreateRequest`/`configurationToUpdateRequest` emit top-level `robotsPolicy`/`sitemapSeeds`; `buildAuditStartRequest` emits `urlList`/`listMode`/`listBounded` |

New exports (barrel `surfaces/project/index.ts`): `ListModePanel`, the `listMode.ts` API, and
`ROBOTS_POLICY_OPTIONS`, `robotsPolicyFromWire`, `validateSitemapSeed`, `sitemapSeedErrors`,
`addSitemapSeed`, `updateSitemapSeed`, `removeSitemapSeed`.

Semantics carried by the form model:
- `robotsPolicy: token | null` — null = untouched/default (the stored member is preserved); a token
  always emits, so choosing crawl-and-flag after skip-host really overrides it.
- `sitemapSeeds: string[] | null` — null = untouched (preserve); `[]` = explicit clear (the backend
  removes the member); non-empty replaces.
- `listMode` is session-only panel state carried on the form value for wiring; it is NEVER emitted
  into a configuration payload.

## 2. Wiring needs (WP-12-17)

1. **Audit start call sites** use `buildAuditStartRequest(configurationId, form.listMode)` instead of
   `{ configurationId }`: `shell/ProjectViews.tsx:62-71` and `shell/HubDashboard.tsx:230-248`.
   The List Mode panel state lives on `ConfigurationFormValue.listMode` (Scope tab of UI-04).
2. **Engine sitemap call site:** `Host/Execution/AuditExecutionEngine.cs:1119-1121` constructs
   `new SitemapIngestionRequest(auditId, seedUrls)` without `ConfiguredSitemapSeeds`; pass the
   configuration behaviour-document member `sitemapSeeds` (read from `ScopeRulesJson` like
   `respectRobotsTxt` at :797).
3. **Engine robots policy:** `AuditExecutionEngine.cs:937-941` (RobotsCache creation) and
   :1195-1214 (fetch/evaluate/catch). Today an unreachable robots.txt is swallowed as permissive
   (`treating as permissive`, :1213) with no policy read, no bounded back-off, no Critical finding.
   §4.4.1 requires the `robotsPolicy` member to drive crawl-and-flag (bounded 1/2/4 s retries,
   `indexability.robots-unreachable` Critical finding, last-good copy ≤30 days) vs skip-host.
4. **File picker:** the panel uses a native `<input type="file">` (Chromium's native OS dialog in
   Electron). If the gate requires the preload `window.crawlForgeShell.showFileDialog` bridge instead,
   that bridge is not declared in the renderer today (shared shell wiring).

## 3. Slice-gate obligations (done_when UI proof)

Walk through the real UI against the fixture site (`node app/tests/fixture-site/server.mjs`,
`GET /__fixture/reset` before, `GET /__fixture/requests` after; `nonGet` must stay empty):

1. **Sitemap seed (orphan trap):** UI-04 Directives → add `http://127.0.0.1:47311/sitemap.xml`,
   save, reopen → the field round-trips (also assert `GET /api/configurations/{id}` returns the
   member). Discriminating proof: set `GET /__fixture/robots-status?code=503` so no robots-declared
   sitemap is available, start the audit (crawl-and-flag), and assert `/pages/orphan.html` is
   fetched. Reset robots to 200 afterwards.
2. **List mode:** paste a list containing one valid fixture URL and one malformed line → the
   preview shows the per-line diagnostic; start list-only → only the valid URL is requested
   (`/__fixture/requests`). Repeat with list-bounded → assert the persisted snapshot carries
   `listBounded: true` (backend conformance test shape:
   `app/tests/CrawlForge.ContractConformance.Tests/CrawlInputWireConformanceTests.cs`) and that
   off-list discoveries are skipped. Uploading a .csv via the file picker must produce the same
   entries as pasting the same text.
3. **Robots policy (503 control):** `GET /__fixture/robots-status?code=503`; audit A with
   crawl-and-flag → host still crawled + Critical `indexability.robots-unreachable` finding; audit B
   with skip-host → host not crawled. Reset to 200 after. (Requires wiring item 3.)
4. **Round-trip:** create and update a configuration through the UI; the read path shows the same
   `robotsPolicy`/`sitemapSeeds`, and the stored `scope_rules_json` carries the members.

## 4. Verification

Recorded in the lead report: typecheck passes; production build passes; the owned suite passes
87/87 (63 baseline + 24 new). The exact YAML verification commands fail in this sandbox for
pre-existing environment reasons (npm PowerShell shim pipe denial, node_modules/.vite-temp write
denial, and the root `npm run test -- --run …` argument parsing); the equivalent invocations and
their exit codes are in the report.

## 5. Assumptions / deferrals

- `listBounded` is OMITTED for list-only (the frozen baseline; the backend persists nothing).
- `.txt` has no header row; header detection and URL-column selection are .csv-only.
- Exact-duplicate URLs are suppressed in the preview (first occurrence wins) and reported as
  diagnostics; engine canonicalization remains authoritative.
- The diagnostics list is bounded at 200 stored entries (total counted), the preview at 25 rows.
- Cross-layer live conformance (UI → REST → engine) is the slice gate's job, not this suite's.
