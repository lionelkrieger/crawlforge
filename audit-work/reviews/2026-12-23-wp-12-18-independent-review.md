# WP-12-18 independent review · 2026-12-23

**CHANGES-REQUESTED — The saved run demonstrates a real audit, two WAF rows and an empty non-GET log, but several required V2 views have no production click path, and the walker does not establish real data on all eleven surfaces.**

## Basis and notation

**Confirmed** throughout means observed in the source or named saved artifact, including the absence of a binding in the traced production paths; **suspected** explicitly labels inferences about runtime effects. Reachable = a user can reach the named function from the mounted shell, not that a live run succeeded. Partly = an entry/control exists but a named part is missing. Yes does not imply report-wide segment filtering; that contract has its own row. Static review only; no builds, tests, app or server runs. UI-21/V3 is not counted against V2.

References are repository-relative; aliases expand as follows:

- P = `buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml`, WP-12-18, especially :1962–69 and the dependency rows cited below; M = `architecture/06-frontend-shell-and-ui/04-ui-surface-map.md`:15,22–38,44–60 and feature bindings. Completion requires usable paths, not markers (`buildplan/AGENT-INSTRUCTIONS.md`:224–27,385–87).
- F = `app/src/frontend/src/`; frontend files below are relative to F. A = `shell/AuditViews.tsx`, J = `shell/ProjectViews.tsx`, K = `surfaces/project/editorPanels.tsx`, I = `surfaces/explorers/issues/IssueExplorer.tsx`, U = `surfaces/explorers/urls/UrlExplorer.tsx`. H, V, D = `surfaces/specialist/content/` + `SpecialistContentHub.tsx`, `contentViews.tsx`, `contentData.ts` respectively. T = `tools/ToolsWorkspace.tsx`, W = `graphs/VisualizationWorkbench.tsx`, L = `surfaces/logs/LogsSurface.tsx`.
- B = `app/src/backend/CrawlForge.` followed by project suffix and path. E = B`Host/Composition/EngineServicesModule.cs`; X = B`Host/Execution/AuditExecutionEngine.cs`; controllers below are B`Api/Controllers/` unless noted. R = `app/tests/fixture-acceptance/results/20261214T210107Z/`.

## Findings, in severity order

1. **Blocker — Extraction is not wired from definition to results.** P WP-12-18:1965 expressly requires the preview REST path, three result views, Finder handoff, dynamic URL columns and shared export parser; P WP-12-07:1123–30 and M:121,245–55 specify what a user must accomplish. K:1000–1005 supplies no tester; `surfaces/specialist/extraction/ExtractionConfigPanel.tsx`:476,535,695 makes that a disabled action. No production API caller of B`Audit/Custom/CustomRulePreview.cs`:22 was found. H:42–52,85–104 omits all three views. A:564–70 supplies no dynamic columns to U:115,229–59; T:60 likewise for `tools/QueryBuilderTool.tsx`:258,314. The Finder outputs local drafts, not a new editor rule. The engine does call the pipeline (X:2966,3050–64); this does not repair the missing ends.
2. **Blocker — The named export parser change is absent.** `surfaces/specialist/extraction/extractionPayload.ts`:435–45 emits a bare list only for extraction alone, otherwise an object with rules/searchItems/snippets. B`Export/Datasets/ExportDatasetReader.cs`:663–82 still deserializes a list and returns `[]` on JSON error, not `CustomDefinitionPayload.Parse` as required by P:1965. Lines 452–74 recover observed names as generic text/multiple rules. Configured types/order and rules with no observations are therefore not recovered by that fallback; this is not a claim that every export is empty.
3. **Blocker — Required reporting branches are disconnected.** P WP-12-05:968–73, WP-12-11:1431–38, WP-12-15:1657–58 and M:34,170,189,224–32,300–01 require Templates, AI search readiness and the visualization suite. A:587–608 selects H and `surfaces/dashboards/VisualizationSurface.tsx`:186,202, not GEO or W. The relationship graph is nested only in W. Template analysis defaults to URL-path fallback and groups issues, not the full DOM/entity/performance workflow. E:490–92,507–10 also leaves custom issues with an empty rule collection; no production evaluator call or corresponding UI-04 editor found. The exceptions below cannot redefine scope.
4. **High — A saved segment does not scope reports.** P WP-12-05:969,973 and M:24,264–65 require the saved rule/query to affect every report surface. A:424–32 shows a picker; only A:569 passes its tree, to U:212–26. Compare A:545–61,573–608. H:67–83,120–41 builds a separate path selector from D:108–24; V:198,340 ignore even that selector. Neither URL post-filtering nor a path substring is report-wide saved-query filtering.
5. **High — The closure test accepts less than `done_when`.** P WP-12-18:1969 requires real fixture data, no placeholders, WAF detections and `nonGet == []`. The walker accepts navigation and control presence, including an empty Issues grid and specialist markers without requiring WAF rows. R confirms actual WAF results but not the full condition. See proof analysis below.
6. **High — Several mounted actions do less than promised.** P WP-12-08:1209–14 and M:293–94: Scores → Recompute calls reload → `audits.scores` → stored-score read (V:374–83, D:231, `AuditExplorerController.cs`:625–43); Suppressed findings lists session additions (V:407–505); Matrix has no URL callback (V:559–85). P WP-12-09:1280–86: A:596–600 supplies no host map and `surfaces/comparison/comparisonData.ts`:166–67,230–42,253–61 defaults mapping/content comparison off. K:607–21,985–88,1018–27 still disables phase-12 scope, threshold and weight fields (M:222–24,264–65,284–88); a functioning codec is not a usable control.
7. **Medium — Priority sort is exposed; typed filter entry is missing in Issues.** P WP-12-A3:734–45, WP-12-18:1964. `surfaces/explorers/coreExplorers.tsx`:194–216 declares fields and I:297–314 uses them, but I:156–66,355–407,463–68 supplies neither priority selectors nor a query-builder toggle. `grid/DataGrid.tsx`:167–73,275–81,297–305 exposes header sorting and generic text search; `grid/useGridEngine.ts`:112–28 sends that text as `search`, not a typed filter. API support alone is insufficient.

## Production reachability by promised UI function — confirmed

Entry: `main.tsx`:12–15 → `App.tsx`:71 → `shell/CrawlForgeShell.tsx`:85–99. **Project** = Main hub → project row (`shell/HubDashboard.tsx`:326); **Editor** = Project → Configurations → edit (J:92–99,213–16); **Report** = Main hub → audit row (`shell/HubDashboard.tsx`:211 or Audits → row A:174), then A:434–543. **Content** = Report → Content & SEO specialists (A:507–15,588–93 → H:42–52,85–104). **Tools** = shell → Tools (`shell/ToolsView.tsx`:25 → T:52–60). “No” gives the nearest real click and the broken edge, not a hypothetical route.

| UI / promised view or action | Reachable | Click through and evidence |
|---|---|---|
| Hub / audit selection and paging | Yes | Main hub → project/audit row; pagers `shell/HubDashboard.tsx`:211,326,376,420; Audits A:174,185. |
| UI-04 extraction rules | Yes | Editor → Extraction; K:999–1005 → `surfaces/specialist/extraction/ExtractionConfigPanel.tsx`:180–201,576–695. |
| UI-04 custom search definitions | Yes | Same tab → search items; same panel :326,576–695; K:1005 persists the combined definition. |
| UI-04 JS snippet definitions | Yes | Same tab → snippets; same panel :576–695; `surfaces/specialist/extraction/extractionPayload.ts`:440–44. |
| UI-04 test rule on one URL | No | Same tab → tester disabled; K:1003–05 and same panel :476,535,695. |
| UI-04 content area scoping | No | Editor → include/exclude selectors disabled; K:607–21. |
| UI-04 custom issue rules | No | Editor → Rules / Thresholds; K:471,985–88, no custom issue authoring path; E:507–10. |
| UI-04 prioritisation thresholds | No | Editor → Thresholds; K:982–88 disabled. |
| UI-04 link-equity zone weights | Partly | Editor → zone weights; SERP setting present, numeric weights disabled K:1015–27. |
| UI-06 saved segments CRUD | Yes | Project → top Segments button J:119–21 → `shell/SegmentsView.tsx`:269,309–23,335–63. Use that button, not the overview section fallback J:92–99. |
| UI-11–16 saved-segment picker/filter | Partly | Report → segment picker `shell/SegmentPicker.tsx`:77–97, A:424–32; only URLs receives the saved tree A:569. |
| UI-07 history, retention and trend | Yes | Project → Audit history J:122–24,162–66 → `surfaces/comparison/AuditHistorySurface.tsx`:76–97,130–34; default retention slots, not proof of purge. |
| UI-12 importance and effort sort/filter | Partly | Report → Issues → column headers I:297–314; typed filtering gap above. |
| UI-12 issue grouping by template | No | Report → Issues I:156–66,355–407; category/rule/status/severity ≠ template grouping. |
| UI-13 inlinks/outlinks, anchors and zones | Yes | Report → URLs → row → `surfaces/explorers/urls/UrlDetailPanel.tsx`:122,396–416. |
| UI-13 rendered detail | Yes | Same detail :511–20; conditional on captured content, not demonstrated by the HTTP fixture. |
| UI-13 dynamic extraction/search/snippet columns | No | Report → URLs; absent prop A:564–70, empty default U:115,229–59. |
| UI-14 internal force graph, zone/orphan and drill | Partly | Report → Visualizations A:603–06 → `surfaces/dashboards/VisualizationSurface.tsx`:58,92–104,186–93; status/depth only despite `graphs/LinkGraphSurface.tsx`:29,71–81 supporting zone. Node selection opens URL; orphan display not verified. |
| UI-14 semantic network | Yes | Same → `surfaces/dashboards/VisualizationSurface.tsx`:202. |
| UI-14 site relationship graph | No | Visualizations mounts neither W nor its relationship child W:168. |
| UI-14 URL taxonomy | No | Same missing W → W:179–90. |
| UI-14 primary content sections | No | Same missing W → W:217–27. |
| UI-14 whole-graph aggregate display | No | Same missing W → W:126–32. Consuming aggregate data in another graph does not mount this display. |
| UI-14 health-trend chart | No | Same missing W → W:59,271; UI-07 history is a separate path. |
| UI-15 two-audit comparison, issue/structural/health changes | Yes | Report → Comparison → select other audit; A:596–600 → `surfaces/comparison/AuditComparisonSurface.tsx`:107,120,299–306,347–58. |
| UI-15 host mapping | No | Same page, no supplied mappings A:596–600; `surfaces/comparison/comparisonData.ts`:166–67,230–42. |
| UI-15 offline stored-content comparison | Partly | Comparison exists, `surfaces/comparison/comparisonData.ts`:253–61 defaults content off; actual stored-body workflow not established. |
| UI-16 Templates / shared issues and performance | No | Content has no Templates tab H:42–52; path-derived chips in Structured data are not DOM template reports. |
| UI-16 N-grams, cannibalization and gaps | Yes | Content → N-grams V:198–239; real three loaders D:139–47. |
| UI-16 Semantic linking, bands/opportunities/clusters | Yes | Content → Semantic linking V:249–89, D:169–75. Progress display A:347; this does not prove a seeded job ran. |
| UI-16 Structured data, entities and template errors | Partly | Content → Structured data V:299–331, D:191–201; findings with URL-derived groups (`surfaces/specialist/content/contentModel.ts`:141, `graphs/graphModel.ts`:352–55), not the promised entity/template analysis. |
| UI-16 Technology confidence | Yes | Content → Technology V:340–65, D:217. |
| UI-16 Scores and recomputation | Partly | Content → Scores V:374–95, D:231; read-only reload as above. |
| UI-16 Suppressed findings | Partly | Content → Suppressed findings V:407–505; create/delete works through API but list starts empty each session; separate Issues suppressed view I:434. |
| UI-16 Link equity | Yes | Content → Link equity V:517–50, D:248–58; per-target zone mix and drill. |
| UI-16 List mode & redirect matrix | Partly | Content → List mode & redirect matrix V:559–85, D:270; results loader, no drill; five-tier fixture output unproved. |
| UI-16 WAF detections and block rate | Yes | Content → WAF V:594–629, D:285,291; R`screenshots/UI-16-attempt.png` shows two actual URLs. |
| UI-16 Custom extraction results | No | Content lacks tab H:42–52; `surfaces/specialist/extraction/CustomExtractionExplorer.tsx`:82 has no shell path. |
| UI-16 Custom search results | No | Same break H:42–52 → `surfaces/specialist/extraction/CustomSearchExplorer.tsx`:63. |
| UI-16 Snippet results | No | Same break H:42–52 → `surfaces/specialist/extraction/SnippetResultsSurface.tsx`:72. |
| UI-16 offline re-extraction from stored bodies | No | No such user action in H:42–52,85–104; backend custom processing X:2966 is not a result-screen command. |
| UI-16 AI search readiness / AI-bot matrix | No | H:42–52 lacks `surfaces/geo/GeoReadinessSurface.tsx`:146,235; test mounts only (`surfaces/geo/geoReadinessSurface.test.tsx`:104,194). |
| UI-17 import, formats and management | Yes | Project → Logs J:92–99,147–51 → L:77–85,202–19,265–78. |
| UI-17 consent-gated DNS verification | Yes | Logs → Verify DNS → consent L:239–49,491–521. |
| UI-17 True orphans | Yes | Logs → True orphans L:162,399–462, `surfaces/logs/logsModel.ts`:25–26; needs project audit. |
| UI-17 Budget waste | Yes | Logs → Budget waste L:162,399–462, same model :30–31. |
| UI-17 Uncrawled indexable | Yes | Logs → Uncrawled indexable L:162,399–462, same model :35–36. |
| UI-19 query builder and saved queries | Partly | Tools → Query builder T:60, `tools/QueryBuilderTool.tsx`:258,272–314,345–46; CRUD present, extraction fields not supplied. |
| UI-19 Finder selector preview | Yes | Tools → Render tester / Scope preview T:52,55 → `tools/picker/SelectorPicker.tsx`:264–68; see handoff limitation below. |
| UI-19 send to extraction | Partly | Finder → send → local draft, not Editor; `tools/RenderTesterTool.tsx`:71–74,201–09, `surfaces/single-page/SinglePageAnalyzer.tsx`:352–57. |
| UI-19 send to scoping | Partly | Finder → CSS include draft `tools/ScopePreviewTool.tsx`:35,135–37; K:607–21 disabled. |
| UI-19 llms.txt generator | Yes | Tools → llms T:57, `tools/LlmsTool.tsx`:66 → `ToolsController.cs`:336–89. |
| UI-19 llms.txt validator | Yes | Same tool → validate `tools/LlmsTool.tsx`:151 → `ToolsController.cs`:336–89. |
| UI-20 custom columns in export | Partly | Report → Export A:538–41,611 → `surfaces/export/ExportDialog.tsx`:92–107; mixed definition parser defect above. |

## What the saved gate actually proves — confirmed

R`summary.md`:4,6,13,26–28,55–62 records its own revision, exit 0, HTTP 20 passes / 13 not testable / 0 failures, Project 58, configuration 68, Audit 77 completed (122 URLs, 2,557 findings), rendering off. R`ui-entry.json`:2–33,54,420 records UI creation/start with REST limit bounding and polling, not an all-UI configuration exercise. R`surfaces.json`:146–47 supports the recorded one-click selection; R`fixture-request-log.json`:3–7 records `nonGet=[]` for the fixture, not the absence of normal API writes. R`summary.md`:66–80 records 11/11 walker classifications. R`screenshots/UI-16-attempt.png` independently shows Cloudflare managed-challenge and rate-limit rows, blocked 2, block rate 1.7%. This is meaningful positive WAF evidence for that run.

The assertions in `app/tests/fixture-acceptance/harness/ui_walker.py` are narrower:

- :203–14,245–307,313–29: UI-04 tabs, UI-06 marker and UI-07 render, not a saved definition, CRUD, cross-report filtering or retention exercise.
- :409–17,479–99: UI-12 category checks (both recorded row counts zero), UI-13/14/15 entry markers, not dynamic values, graph interaction or two-audit comparison.
- :506–26: UI-16 accepts specialist presence without making positive WAF rows a success precondition; :518 counts grid rows outside a WAF-specific scope. The screenshot confirms the rows this time. Other Content tabs are not walked individually.
- :531–34,563–98: UI-17 marker, UI-19 tool controls and UI-20 export entry, not imported correlations, sent selectors, or an inspected export.

**Conclusion:** historical marker count, WAF rows and fixture safety are supported. Eleven functional data-bearing surfaces with no placeholders are not. The HTTP run cannot prove the rendered `/pages/js-content.html` requirement (P:1130), list-mode matrix or seeded semantic workflows. A passing classification is not proof of today's checkout.

## Backend wiring and all WP-12-18 baseline exceptions — confirmed

There is genuine production work. E:166–85,245–65,309–19,450–62,563–93 and X:678,2128–49,2449–68,2966,3064,3107,3123 connect substantial graph, scoping, n-gram, site, extraction, score and GEO work. `ConfigurationsController.cs`:161,172–74,361,371–73 and `ProjectsController.cs`:171 show validation/wire handling; `surfaces/project/configurationModel.ts`:369,491,530,572 carries custom definitions. `SemanticsController.cs`:23,68–86,125 and B`Intelligence/Embeddings/SemanticJobProgress.cs`:20 support the asynchronous job and Similar floor; `NgramsController.cs`:137–42 maps clusters. None of those observations proves UI operation.

Line numbers in the first column refer to `app/tests/governance/wiring-baseline.json`. “Benign” concerns the specific symbol only, not the whole feature.

| Line / exception | Independent disposition and evidence |
|---|---|
| 561 ICustomContentExtractor | Benign interface gap: concrete extraction runs in B`Audit/Custom/CustomContentPipeline.cs`:88,103–05 via X:3064. |
| 566 ICustomContentSearch | Benign interface gap: same pipeline :113–15 runs search; :123–27 handles snippets conditionally. |
| 571 SegmentStore | Benign alternative: E:494–505, X:2464–68 and `SegmentsController.cs`:51,87 use SavedViewSegmentStore, not this test store. |
| 576 CustomRuleSiteEvaluator | Reject as closure evidence: registration with `Array.Empty<CustomIssueRule>` E:507–10; no production execution found. P:969 requires executed rules with evidence. |
| 581 FindingPriorityScorer | Unused registration E:511, but B`Audit/Pipeline/FindingEmitter.cs`:58,69–70,140–44 resolves draft/catalogue fields separately. Not proof of missing fields nor of working filters. |
| 586 SemanticJobProgressRelay | Benign false positive: E:554,561 and B`Host/Composition/SemanticJobProgressRelay.cs`:57,74 wire progress. |
| 591 CustomRulePreview | Reject: B`Audit/Custom/CustomRulePreview.cs`:22 definition without required controller path; disabled UI tester. P:1965 explicitly names this adapter. |
| 596 PrioritizationRuleKeys | Unused constants B`Audit/FindingPrioritizer/PrioritizationModels.cs`:12; no independent requirement for this symbol. |
| 601 SegmentJson | Alternative serializer B`Audit/Segmentation/SavedViewSegmentStore.cs`:109,130,193–202; unused helper B`Audit/Segmentation/SegmentModels.cs`:173 is not the filtering defect. |
| 606 DomStructureSignatureBuilder | Reject functional deferral: B`Audit/Templates/DomStructureSignature.cs`:30 lacks production caller. E:490–92 and B`Audit/Templates/TemplateSiteAnalyzer.cs`:65–68,84–89,165–68,246–50 show default fallback/issue-only aggregation, contrary to P:968. |
| 611 TupleComparer | In-file use, B`Audit/Templates/TemplateAggregator.cs`:81,214–25; not a missing DI service. |
| 616 Bucket | In-file grouping helper, same file :81,95; benign symbol exception. |
| 621 ErrorBucket | In-file helper, same file :158,173; site pass above does not call the corresponding grouping method. |
| 626 MetricBucket | In-file helper, same file :214–25; same missing site-level performance integration. |
| 631 TemplateJson | Unused B`Audit/Templates/TemplateModels.cs`:296 helper; no separate requirement to use that serializer. |
| 636 LlmsProbePlanner | Deferral does not satisfy P WP-12-11:1438. No production caller found for B`Intelligence/Geo/LlmsProbePlanner.cs`:21. X:3123 and B`Intelligence/Geo/GeoReadinessAnalyzer.cs`:89–128,378–409 validate stored URLs, not evidence of active two-file discovery. |
| 641 RelationshipGraphSurface | Reject out-of-scope rationale: W:168 is its only parent; P:1657, M:226–32 bind this to UI-14. |
| 646 VisualizationWorkbench | Reject: W:57–59,126–32,168–271 implements required views; A:603 mounts another surface. P:1657–58. |
| 651 GeoReadinessSurface | Reject: test mounts only, missing from H:42–52. P:1431–38 and M:300–01 explicitly bind UI-16; UI-19 is not a substitute. |

## Limits and closure evidence needed

**Suspected / not established from source alone:** runtime correctness of all otherwise reachable API responses, whether any independent path obtains both llms files on every host, actual performance/worker behavior and ≤50 DOM rows during scrolling, log parser coverage and bot classification, exact exported files, and current fixture results. No live failure is inferred solely from missing historical coverage.

**Recommendation:** restore the missing production paths and correct the parser, then require scoped data and action assertions per promised view. Include a mixed rule/search/snippet rendered audit and export, a saved segment checked across reports, actual template groups, a second audit, list-mode results, seeded semantics, logs, and both GEO files. Retain the direct WAF screenshot/data check and fixture request log. Do not close on 11 navigation labels alone.
