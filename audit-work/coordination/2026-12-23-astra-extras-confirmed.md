# Astra WP-12-18 review — extra findings, scout-confirmed (2026-12-23)

Source review: `audit-work/reviews/2026-12-23-wp-12-18-independent-review.md` (Astra, CHANGES-REQUESTED; key comparison SOUND). Confirmed by read-only scout `scout-review-extras` (tencent / kimi-k3.1-pro), independent static inspection, no writes/builds/tests. All 10 confirmed.

## MOUNT/WIRING → CR-034 (WP-12-16 amendment)

1. **Single-URL rule test** — form exists, function unavailable: `editorPanels.tsx:1003-1007` omits `onTestRule`; `ExtractionConfigPanel.tsx:531-537` disables Run. Bound by `04-ui-surface-map.md:251`.
2. **Dynamic URL columns** — `AuditViews.tsx:564-570` supplies no `dynamicColumns`; `UrlExplorer.tsx:115` defaults empty despite rendering support at `:229-259`.
9. **UI-14 aggregate/health trend** — subsumed by the known workbench mount: implementations `VisualizationWorkbench.tsx:100-134,264-278`; production mounts `VisualizationSurface` (`AuditViews.tsx:602-608`, link/semantic only `VisualizationSurface.tsx:184-212`). No separate new group.

## WALKER/GATE → CR-034 walker requirement

10. **Walker zero-Issues/WAF weakness** — UI-12 records `row_count` but never gates on it (`ui_walker.py:479-490`); UI-16 succeeds when ANY marker exists (`:506-526`), positive WAF rows at `:518-521` optional. Amendment must require row-count gating and positive WAF rows, on top of open-every-surface + own-data assertions.

## PRODUCT-LOGIC → scout recommends a separate corrective workpiece (D-066(b) owner ruling required for any deferral; nothing deferred silently)

3. **Preview REST route/callback absent** — `CustomRulePreview.cs:19-22` leaves the REST seam to API wiring; no production caller/route; `editorPanels.tsx:1003-1007` supplies no callback.
4. **Mixed-definition export fallback** — `extractionPayload.ts:435-444` emits an object when search items/snippets exist; `ExportDatasetReader.cs:663-682` deserializes only `List<CustomExtractionRule>`, returns `[]` on `JsonException`; observed-name recovery `:466-473` loses configured types/order.
5. **Custom issues/template fallback** — `EngineServicesModule.cs:508-510` constructs `CustomRuleHost(Array.Empty<CustomIssueRule>())`; real rule-host list `:259-273` omits it; `TemplateSiteAnalyzer.cs:164-176,246-251` uses URL-path signatures absent supplied fingerprints.
6. **Saved segment reaches only URL explorer** — picker `AuditViews.tsx:424-432`; only URL mount receives `segmentRuleTree` (`:564-570`); sibling report mounts `:545-608` do not; surface map requires UI-11..UI-16 (`04-ui-surface-map.md:264`).
7. **Recompute merely reloads** — `contentViews.tsx:374-383` binds Recompute to `reload`; `contentData.ts:224-233` GETs `audits.scores`; controller reads stored rows (`AuditExplorerController.cs:625-643`).
8. **Typed-filter entry missing** — typed fields/columns exist (`coreExplorers.tsx:194-216`); `IssueExplorer.tsx:355-420,463-468` exposes only fixed filters + DataGrid without `onToggleQueryBuilder`; generic search is not typed filtering.

## Handling

- Items 1, 2, 9, 10 append to CR-034 when draft-cr034 returns (owner: do not interrupt in-flight agents; append after return, then present).
- Items 3–8 go to the owner with CR-034, in plain language: separate corrective workpiece (scout recommendation, may be grouped) vs folding into WP-12-16. D-066(b) ruling needed; until ruled they are NOT deferred.
- Present CR-034 + this confirmed list together to the owner when both are ready (owner instruction 2026-12-23).
