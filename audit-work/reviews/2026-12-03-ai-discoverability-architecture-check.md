# AI Discoverability Architecture Check

Date: 2026-12-03. Repo state at review: HEAD `f081605` (phase-11 close, criteria #53/#54 closed).
Mode: read-only review. No code, architecture file, decisions log, build plan or git state was
changed. This file is the only artifact written.

Scope: 12 capabilities (AI-01 to AI-12) from the owner's request, checked against the living
architecture (v2.0), the build plan (v2.0, phases 12 to 16 pending), the decisions log, and the
actual code at HEAD. Status vocabulary used exactly as requested: SUPPORTED, PLANNED, ROOM-LEFT,
BLOCKED, UNCLEAR. Context decisions respected: JS and non-JS crawls via CDP directly; GSC plus GA4
integration required; AI analysis via the MCP adapter, not a built-in LLM; D-025(c) fast-track for
strictly additive contract amendments with no schema migration.

One calibration note: `buildplan/capability-baseline.yaml` is a 2026-11-17 snapshot taken before
phases 09 to 11 shipped. Where it disagrees with current code (for example CAP-A-005
"missing_engine"), the code at HEAD wins, and this review cites the code.

## 1. Files read

Architecture (living master v2.0):

- `architecture/README.md` (map, change protocol, traceability)
- `architecture/01-foundation-and-governance/03-network-boundary-and-security.md` (full, incl. §2.6 outbound classes, §9.1)
- `architecture/02-data-and-persistence/02-complete-schema-catalog.md` (full)
- `architecture/02-data-and-persistence/03-content-store-and-retention.md` (§9.5, §9.6)
- `architecture/03-crawl-engine/01-limits-and-aimd-politeness.md` (§4.4, AIMD triggers)
- `architecture/03-crawl-engine/02-frontier-fetching-and-waf.md` (full: §5.1, §5.4, §5.5, §5.7, §5.8, §5.11 to §5.15, FS-002 §2 WAF)
- `architecture/03-crawl-engine/03-rendering-and-proxy-routing.md` (§5.6 capture modes, §5.6.2 CDP capture, §5.6.3 browser identity)
- `architecture/04-audit-and-analysis-engine/01-pipeline-and-content-scoping.md` (§7.2, §7.3, §7.4)
- `architecture/04-audit-and-analysis-engine/02-core-seo-and-indexability-rules.md` (§7.13, §7.15, §7.18, FS-002 §15.5)
- `architecture/04-audit-and-analysis-engine/06-ai-geo-and-martech-auditing.md` (§13.1, §13.2, §14)
- `architecture/05-api-hub-and-mcp/03-local-mcp-server-and-agents.md` (full: §11.3 to §11.8, Appendix D)
- `architecture/06-frontend-shell-and-ui/02-virtualization-and-explorers.md` (§8.2, §8.7, §8.8)
- `architecture/06-frontend-shell-and-ui/04-ui-surface-map.md` (rows UI-05, UI-06, UI-15, UI-16, UI-19; capability bindings CAP-A-005, CAP-J-X01/X02, CAP-H-181/182)
- `architecture/07-quality-and-verification/02-open-scope-decisions.md` (items 1, 2, 3, 7; §15.1)
- `architecture/08-integrations/01-google-integrations.md` (full, CR-013)
- `architecture/changes/CR-013.md` (full, incl. owner resolutions); CR-017 excerpts (segments, §7.13/§7.15/§8.7)

Governance and plan:

- `audit-work/decisions-log.md` (D-001, D-002, D-005, D-008, D-009, D-014, D-017, D-023, D-025, D-028, D-029, D-039)
- `audit-work/SOURCE-OF-TRUTH-LOOP.md` (grep: authority flow)
- `buildplan/index.yaml` (full: phase statuses, criteria #56 closed, #57/#58 pending, amendment protocol)
- `buildplan/capability-baseline.yaml` (CAP-A-005/006/021/022/023/030/031, CAP-B2 family, CAP-H-171/178/179/180/181/182/183, CAP-J-209/210/212/213/X01/X02, segments row 1363)
- `buildplan/phases/phase-09-flow-1-http-audit-end-to-flow.yaml` (grep: line 166 UA delivery scope)
- `buildplan/phases/phase-12-flow-4-report-surfaces-and-specialist-analysis.yaml` (full: WP-12-05, WP-12-08, WP-12-09, WP-12-11, WP-12-16)
- `buildplan/phases/phase-13-flow-5-mcp-steering-and-agent-data-contract.yaml` (full: WP-13-01 to WP-13-04)
- `buildplan/phases/phase-14-flow-6-google-integrations.yaml` (full: WP-14-01 to WP-14-04)
- `buildplan/phases/phase-15-rebaselining-and-acceptance.yaml` (grep: fixture trap list)

App (code at HEAD):

- `app/CODEMAP.md` (full, incl. §13 known-unwired table and the WP-09-11, WP-10-04 resolution passes)
- `app/CODEMAP.generated.md` (§6 MCP inventory: 8 tools, 15 resources, 5 prompts; UI surface table)
- `app/src/backend/CrawlForge.Crawler/Politeness/RobotsTxtParser.cs` (full)
- `app/src/backend/CrawlForge.Crawler/Politeness/RobotsCache.cs` (full)
- `app/src/backend/CrawlForge.Crawler/Politeness/RobotsBlockFindingFactory.cs` (grep: evaluated UA, group, rule recorded)
- `app/src/backend/CrawlForge.Crawler/Canonicalization/UserAgentProfiles.cs` (full)
- `app/src/backend/CrawlForge.Crawler/Fetching/HttpFetcher.cs` (full)
- `app/src/backend/CrawlForge.Crawler/Fetching/RedirectChainPersistence.cs` (grep: IRedirectChainStore, persist hook)
- `app/src/backend/CrawlForge.Crawler/Waf/` (WafChallengeEvaluator, WafDetectionRecorder, WafAimdTrigger/RetryAfterParser, WafBlockRateDiagnostic, StageBExtractor, WafStoredBodyRedetector, WafMarker; grep-level)
- `app/src/backend/CrawlForge.Audit/Pipeline/AuditPipeline.cs` (full)
- `app/src/backend/CrawlForge.Audit/Pipeline/ElementInventoryExtractor.cs` (structured_data and headings extraction)
- `app/src/backend/CrawlForge.Audit/Indexability/ResponseRenderedComparer.cs` (full)
- `app/src/backend/CrawlForge.Audit/StructuredData/StructuredDataValidator.cs`, `RdfaExtractor.cs`, `TechnologyDetector.cs` (full)
- `app/src/backend/CrawlForge.Audit/Scoring/AuditComparisonReader.cs` (full)
- `app/src/backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs` (full)
- `app/src/backend/CrawlForge.Host/Composition/EngineServicesModule.cs` (grep: registrations incl. redirect-chain store :378)
- `app/src/backend/CrawlForge.Contracts/Entities/CrawlEntities.cs`, `CoreEntities.cs`, `AuditEntities.cs`, `WafEntities.cs`, `IntelligenceEntities.cs`
- `app/src/backend/CrawlForge.Contracts/Enums/PlatformEnums.cs`, `CrawlEnums.cs`, `WafEnums.cs`, `IntelligenceEnums.cs`
- `app/src/backend/CrawlForge.Contracts/Constants/FindingRuleKeys.cs` (full)
- `app/src/backend/CrawlForge.Contracts/Crawl/RenderingContracts.cs` (RenderedNetworkEntry)
- `app/src/backend/CrawlForge.Api/Controllers/AuditExplorerController.cs` (:739-768 header projection), `ContentExplorerController.cs` (:53-111 compare/content), `ToolsController.cs` (robots-test, structured-data-check, render-test, llms routes), `ProjectWireContracts.cs` (grep: userAgent wire), `RedirectMatrixController.cs` (grep)
- `app/src/backend/CrawlForge.Mcp/McpResourceSurface.cs` (grep: resource set)
- `app/src/backend/CrawlForge.Data.Migrations/Schema/SchemaCatalog.Baseline.cs` (technology_detections :307, finding_suppressions :337), `SchemaCatalog.Additive.cs` (governance_matrix :203, redirect_mappings :114, waf tables)
- `app/src/backend/CrawlForge.Intelligence/Geo/AiBotGovernanceMatrix.cs` (full), `GeoReadinessAnalyzer.cs` (grep)
- `app/assets/ai-agent-profiles/ai-agent-profiles.json` (full)
- `app/assets/tech-fingerprints/tech-catalogue.json` (full)
- `app/assets/waf-signatures/waf-catalogue.json` (full)

External reference (read-only, for RFC conformance notes): RFC 9309 text, §2.2.1 to §2.3.1.4
(rfc-editor.org/rfc/rfc9309).

## 2. Summary table

| ID | Capability | Status | One-line evidence |
|---|---|---|---|
| AI-01 | Configurable named user agent per audit, recorded per fetch | SUPPORTED | `UserAgentOptions`/`CrawlRequestProfile` per request (HttpFetcher.cs:367), frozen per audit in `audits.configuration_snapshot_json` (CoreEntities.cs:248-260); §5.15 UA comparison wired (engine :2372, rule `ua-comparison.material-difference`); no per-fetch UA column (UA uniform per audit, reconstructable) |
| AI-02 | robots.txt per bot for configurable UA token list, RFC 9309 | SUPPORTED | Token-agnostic `RobotsTxtParser.Evaluate` (group specificity, `*` fallback, wildcard+`$`, Allow tie-break); `AiBotGovernanceMatrix` wired over 14 bundled agents incl. all five named AI bots (engine :1965, table `governance_matrix`); `POST /api/tools/robots-test` takes any UA; caveats: duplicate-token groups not merged (RFC 9309 §2.2.1), 5xx robots falls permissive (§2.3.1.4 deviation), verdicts are Allow/Deny/Unspecified, catalogue not user-extensible |
| AI-03 | Raw evidence per fetch: status, full headers, redirect chain, raw HTML | BLOCKED | Status, chains (`UrlElementRedirectChainStore`), raw bodies (content store `Body`) all persisted, but full response headers are not: §5.4 records "selected headers" only; code keeps 7 directive headers (`AuditPipeline.cs:293-312`), `RenderedNetworkEntry` carries none; headers exist in memory at fetch (`HttpFetcher.cs:336-337`) then are discarded; unrecoverable for past audits |
| AI-04 | Non-rendered vs rendered DOM comparison | SUPPORTED | `ResponseRenderedComparer` wired per URL in dual/js modes (render.* family, 12 rule keys, evidence carries both sides); both documents stored (`Body` + `RenderedDom` artifacts) and replayed offline (`BuildStoredContextAsync` :3323-3398); rendered comparison surface mounted; gap: no headings-delta key (additive) |
| AI-05 | Structured data from raw and rendered, keeping source and URL | SUPPORTED | `StructuredDataValidator` (JSON-LD, Microdata, RDFa via `RdfaExtractor`) in the per-audit rule family; `structured_data` element group per URL; raw vs rendered signatures compared (`render.structured-data-delta` with responseValue/renderedValue); `CaptureSource` stamp per URL record; caveat: source is per-record (effective-document rule) not per-block |
| AI-06 | CDN/WAF detection distinct from ordinary errors and bot walls | SUPPORTED | Bundled catalogue covers `cf-mitigated`, "Just a moment", retry-after/429 signatures; `waf_detections` with evidence_json, block_reason `waf-challenge` distinct from `robots` and error classes; challenge classes separate bot-block from rate-limit-soft-block; Retry-After parsed into AIMD (`RetryAfterParser`); hard 403/429 stay errors with evidence annotation by design (§2.4.1) |
| AI-07 | Technology detection with evidence string | SUPPORTED | `TechnologyDetector` wired per URL (headers, cookies, meta generator, script src, HTML patterns; confidence sum) over bundled catalogue containing WordPress, WooCommerce, Shopify, Squarespace, Wix and ~23 more; gap: evidence string not captured (no carrier on `technology_detections`/DTO/spec); additive, room-left, re-derivable once AI-03 lands |
| AI-08 | User page groups/tags persisting across crawls | PLANNED | Segments [CR-017 §8.7]: saved queries/URL sets, segment picker filters every report surface, chart, export; CAP-H-171 missing_engine, delivered by WP-12-05 (phase 12, "segments persist across audits", UI-06); caveat: rule/query-based, not free manual tagging |
| AI-09 | Dated change/annotation log per project | ROOM-LEFT | Nothing in architecture, build plan or code; nothing prevents it: additive project-scoped table (finding_suppressions pattern, SchemaCatalog.Baseline.cs:337), attaches to UI-15 comparison (WP-12-09), dashboard, archive export, MCP projection; new table means migration, serialized per D-025(c) |
| AI-10 | External per-URL metrics: GSC, GA4, Bing Webmaster | PLANNED | Phase 14 (WP-14-01 to 04, criterion #58): GSC page/query performance plus URL inspection, GA4 sessions/engaged/key events by landing page, 28-day default, CSV fallback, normalised-URL joins, labelled by source (08-integrations §1-§7); AI Overviews/AI Mode dimension, GA4 referral sources and Bing are not in the contract: room-left, attach points named per sub-item |
| AI-11 | Crawl comparison over time (robots, status, rendered content, structured data) | PLANNED | WP-12-09 (phase 12): UI-15, issue trends across N audits, content deltas offline from stored bodies, host-mapped comparison; backend partial today (`AuditComparisonReader`, REST `/api/audits/compare[/content]`, MCP `audit-delta-briefing`); status diff spec'd in §8.2; cross-audit structured-data diff not explicitly named (additive) |
| AI-12 | All of the above exposed via MCP adapter | PLANNED | Today: 15 read-only resources (findings with evidence, url-detail with redirect chain/WAF/geo, waf-blocks, geo-readiness, analytics-coverage), 8 lifecycle tools, 5 prompts; phase 13 adds steering tools, paginated query tools, `export-agent-dataset` JSONL, read-only SQLite snapshot (WP-13-01 to 04, criterion #57); phase 14 adds integration datasets (§7); segments/annotations projection room-left |

## 3. Capability-by-capability findings

### AI-01: Configurable named user agent per audit, recorded per fetch - SUPPORTED

Evidence:

- Contract and code: `UserAgentOptions { CustomUserAgent, SimulateGooglebot }.Resolve()` and
  `CrawlRequestProfile.Apply` (app/src/backend/CrawlForge.Crawler/Canonicalization/UserAgentProfiles.cs)
  give three bundled profiles (CrawlForge default, Googlebot Smartphone, Chrome) plus any custom
  string, so any AI bot UA (OAI-SearchBot, GPTBot, PerplexityBot, ClaudeBot) can be set verbatim.
- Wiring: config wire carries `userAgent`/`simulateGooglebot` (ProjectWireContracts.cs:269);
  `CrawlScopeConfigParser` parses it; the fetcher sets the UA header per request
  (HttpFetcher.cs:367); rendered fetches go through the same profile. Delivered by phase 9
  (phase-09 yaml line 166: "configurable user agents incl. Googlebot simulation ... optional
  user-agent comparison (§5.15)"); capability CAP-A-005 bound to UI-04 "Crawl as and capture".
- Recorded per audit: the configuration is frozen into `audits.configuration_snapshot_json`
  (CoreEntities.cs:248-260), so every fetch's effective UA is reconstructable. Robots-blocked
  findings record the evaluated user agent, selected group and matched rule
  (RobotsBlockFindingFactory.cs:55).
- Bot-vs-browser comparison (§5.15): engine fetches sampled URLs with both profiles
  (AuditExecutionEngine.cs:2372-2373) and emits `ua-comparison.material-difference`
  (FindingRuleKeys.cs:125), the "served different content" signal.
- Spec: §5.1 audit inputs ("user-agent string"), §8.8 "Crawl as" presets bundling UA, viewport
  and capture mode.

Caveats (not blockers): there is no per-fetch UA column; UA is uniform per audit except the §5.15
comparison sample, whose observe-fetches are transient. If per-fetch UA attribution ever matters
beyond reconstruction, an additive member on fetch records would be a migration (serialized).
Named presets are the Googlebot/Chrome family plus free text; a library of named AI-bot presets
would be an additive UI/config concern.

### AI-02: robots.txt per bot for a configurable UA token list - SUPPORTED (with conformance caveats)

Evidence:

- Parser (app/src/backend/CrawlForge.Crawler/Politeness/RobotsTxtParser.cs): groups from
  consecutive user-agent lines, implicit `*` group, group selection by specificity
  (exact > prefix > `*`), longest path pattern wins with Allow breaking ties, `*` wildcard and
  `$` end anchor, tolerant of malformed lines. `Evaluate(document, url, userAgent)` accepts any
  token, so an arbitrary list can be evaluated against one cached document.
- Per-bot reporting is wired: `AiBotGovernanceMatrix` (Intelligence/Geo/) loads robots bodies
  from the stored `/robots.txt` artifact and emits prefix rows (robots only) and URL rows
  (robots plus X-Robots-Tag plus meta robots) per bundled agent; verdicts
  `Allow/Deny/Unspecified` (IntelligenceEnums `GovernanceVerdict`); invoked in
  `ScoreAndFinalizeAsync` (AuditExecutionEngine.cs:1965), persisted to `governance_matrix`
  (SchemaCatalog.Additive.cs:203). The bundled catalogue
  (app/assets/ai-agent-profiles/ai-agent-profiles.json) has 14 agents including Googlebot,
  OAI-SearchBot, GPTBot, PerplexityBot, ClaudeBot, Google-Extended, CCBot, Applebot-Extended,
  Bingbot. Spec: 06-ai-geo-and-martech-auditing.md §13.2.
- Ad-hoc checking with any token exists today: `POST /api/tools/robots-test` takes a robots body
  or URL plus `request.UserAgent` per URL (ToolsController.cs:93-126); UI-19 robots tester is the
  bound surface.
- Crawl-side obedience: `RobotsCache` per host with 24h TTL, virtual robots overrides (§5.1),
  404/410 treated as no restrictions (matches RFC 9309 §2.3.1.3); crawl-delay feeding AIMD
  (resolution pass G07).
- UI: the governance matrix surface is planned in phase 12 WP-12-11 (CAP-J-X02, UI-16 "AI search
  readiness"); recorder is already wired per capability baseline.

Caveats and conformance notes (implementation-level, no contract change needed to fix):

1. Multiple groups for the same token: RFC 9309 §2.2.1 says matching groups MUST be combined
   into one; `SelectGroup` picks a single group (first wins on equal specificity), so a second
   `GPTBot` group's rules would be ignored. Worth fixing before the WP-12-11 surface ships.
2. Unreachable robots: on 5xx/transport failure `RobotsCache` caches a permissive empty document
   for a 5-minute negative TTL ("local implementation choice", RobotsCache.cs:30-31, :120-131).
   RFC 9309 §2.3.1.4 says unreachable means the crawler MUST assume full disallow. The choice is
   deliberate and documented, but it diverges from the RFC the capability names, and it makes
   "unreachable" invisible to per-bot verdicts (matrix reports `Unspecified` on an empty
   document).
3. Verdict vocabulary: allowed/blocked map to Allow/Deny; "partial" (some paths blocked) and
   "unreachable" are derivable (per-scope rows; robots URL record status) but not first-class
   labels. Additive if wanted.
4. The agent list is a bundled catalogue, not user-configurable; arbitrary tokens work through
   robots-test and the crawl UA setting. A user-extensible profile list would be additive
   (precedent: `waf_user_signatures`).

### AI-03: Raw evidence per fetch (status, full headers, redirect chain, raw HTML) - BLOCKED

Supported pieces:

- Final status, content type, size, timing per URL record (`UrlRecordDto`: FinalStatusCode,
  ContentType, SizeBytes, TimingJson), failure classification (§5.4).
- Redirect chains: every hop persisted (`IRedirectChainStore`/`UrlElementRedirectChainStore`,
  RedirectChainPersistence.cs:162-285, wired at EngineServicesModule.cs:378; CODEMAP §13 row 20
  RESOLVED); list-mode matrix rows in `redirect_mappings` (SchemaCatalog.Additive.cs:114).
- Raw HTML: full response bodies in the content store (`ContentArtifactKind.Body`), Brotli plus
  SHA-256 dedup, keyed (audit, URL, kind), addressable across audits (§9.6), retained for the
  last 10 audits by default (§9.5), and replayed for offline re-audit
  (`BuildStoredContextAsync`, AuditExecutionEngine.cs:3323-3398).

Blocked piece: full response headers are not persisted anywhere.

- Spec choice: §5.4 records "selected headers (caching, security, redirection)" per response
  (architecture/03-crawl-engine/02-frontier-fetching-and-waf.md, §5.4 bullet 3).
- Code: `HttpFetcher.FlattenHeaders` holds the complete header map in memory
  (HttpFetcher.cs:336-337) and feeds WAF evaluation, but `AuditPipeline` persists only seven
  directive headers plus a headerCount into the `header_directives` element group
  (AuditPipeline.cs:293-312), and `ExtractResponseHeaders` projects just those seven
  (AuditExplorerController.cs:739-768). The rendered side stores no response headers at all
  (`RenderedNetworkEntry` has no headers field, RenderingContracts.cs:99-109).
- No workpiece in phases 12 to 16 plans full-header capture (grep over buildplan: only the
  phase-12 security rule family, which analyzes the already-persisted directive subset).
- Partial mitigations that exist today: `waf_detections.evidence_json` keeps matched header
  marker names and snippets for challenge responses (§2.4.2), and `host_throttle_events` records
  429/retry-after events. Neither is a general header record.

Smallest change (candidate amendment, see section 4): retain the flattened header map per fetch
in a new additive carrier, either a `response_headers` element group written where
`header_directives` is already written, or a new `ContentArtifactKind.ResponseHeaders` artifact
(the enum is explicitly append-only: PlatformEnums.cs "Additive kinds may be appended; existing
values are frozen"), plus a one-sentence additive CR to §5.4. No schema migration with either
carrier, so D-025(c) fast-track eligible.

Why it matters (risk of leaving): headers can only be captured at fetch time. Every audit run
before the change permanently lacks `cf-mitigated`, `Retry-After`, `Server`, CDN and cache
headers, weakening quotable evidence for AI-06 and AI-07 and for any AI agent reading findings
via MCP; recovering it later means re-crawling. Deadline logic: land before the phase-12
evidence surfaces (WP-12-08, WP-12-09) lock their payloads, and ideally immediately, since real
audits in the meantime lose the data.

### AI-04: Non-rendered vs rendered DOM comparison - SUPPORTED

Evidence:

- `ResponseRenderedComparer` (app/src/backend/CrawlForge.Audit/Indexability/) compares status,
  title, canonical, meta robots, hreflang, metadata (description, viewport, charset), directive
  sets, noindex in either direction (CRITICAL), text word counts on both sides, link sets
  (renderedOnly/rawOnly arrays), structured-data signatures, resources and service-worker state;
  evidence JSON carries both raw and rendered values for every delta.
- Rule family `render.*` (FindingRuleKeys.cs:223-268): status-delta, title-delta, metadata-delta,
  text-delta, links-delta ("links that only appear after JavaScript"), structured-data-delta,
  canonical-delta, meta-robots-delta, noindex-in-rendered, noindex-in-raw, resources-delta,
  service-worker-delta; plus `content.javascript-dependent-template`.
- Both documents are stored and re-usable: `Body` and `RenderedDom` artifacts (§9.6; D-023),
  capture modes Non-JS/JS/Dual/Adaptive (§5.6.1; Dual stores both and compares per URL, §7.18);
  re-audit replays stored documents offline (engine :3323-3398, comment cites §7.18 and treats
  the rendered tree as effective).
- Surfaces: rendered comparison is mounted (CODEMAP §13 WP-10-04: `RenderedComparisonSurface`,
  report-nav-rendered); content comparison across audits is WP-12-09; standalone render-test
  tool exists (ToolsController.cs:202).

Caveat: the heading outline is extracted per document (ElementInventoryExtractor.cs:261-267) and
the cross-audit content endpoint diffs headings (ContentExplorerController.cs:53-111), but the
raw-vs-rendered comparer has no headings-delta family (title and text deltas only). A
`render.headings-delta` key would be additive.

### AI-05: Structured data from raw and rendered, keeping source and URL - SUPPORTED

Evidence:

- Extraction: `StructuredDataValidator` parses JSON-LD, Microdata and RDFa (via `RdfaExtractor`,
  RDFa Lite subset, CAP-B2-071) into a normalized graph with errors and warnings; registered and
  invoked per audit (CODEMAP §13 row 11 G11 RESOLVED: `StructuredDataRuleAnalyzer` in the
  per-audit rule family). Inventory rows land in the `structured_data` element group per URL
  (ElementInventoryExtractor.cs:269-298; json-ld raw blocks with an 8192-char bound and
  truncation flag; microdata itemType plus properties), so URL attribution is inherent
  (url_elements belong to url_records).
- Formats: spec §7.13 (CR-017/D-017) names JSON-LD, Microdata, RDFa explicitly.
- Raw and rendered: in dual/js modes the comparer builds structured-data signatures for both
  documents and emits `render.structured-data-delta` with responseValue and renderedValue, i.e.
  raw-versus-rendered presence and count changes are captured with both values. Both source
  documents are stored (`Body`, `RenderedDom`) and can be re-parsed at any time.
- Source stamping: `UrlRecordDto.CaptureSource` (Raw/Rendered/Both, D-023) plus the pipeline's
  effective-document rule (rendered tree analyzed as effective when present) record which
  document the inventory came from.
- Tools and surfaces: `POST /api/tools/structured-data-check` (ToolsController.cs:170), UI-19
  structured-data checker, UI-16 "Structured data" surface planned in WP-12-08; MCP `url-detail`
  includes the element inventory.

Caveat: source is stamped per URL record (effective document), not per structured-data block; a
block-level raw/rendered origin field does not exist. Since both documents are stored, this is
re-derivable, and a per-block source member would be additive if the owner wants it explicit.

### AI-06: CDN/WAF detection distinct from ordinary errors and bot walls - SUPPORTED

Evidence:

- Bundled signature catalogue (app/assets/waf-signatures/waf-catalogue.json) covers exactly the
  signals named in the request: `cf-mitigated~challenge|block` header markers (confidence 0.9/
  0.85), the Cloudflare "Just a moment" body marker (0.5), cdn-cgi/chl-js script paths,
  `cloudflare-rate-limit` (HTTP 429 plus Retry-After header) and `generic-rate-limit-soft-block`
  (200 OK plus Retry-After or x-ratelimit-remaining). DataDome, Akamai, PerimeterX, Imperva
  providers included; user-extensible via `waf_user_signatures`.
- Classification: `WafChallengeClass` = Captcha, Interstitial, BotBlock (bot wall),
  ManagedChallenge, RateLimitSoftBlock; `WafProvider` enum; threshold 0.6.
- Recording: `WafChallengeEvaluator` plus `WafDetectionRecorder` persist `waf_detections`
  (provider, class, evidence_json with matched facets per §2.4.2, signature key,
  resolved_by_rendering) and insert findings; `url_records.block_reason` distinguishes
  `robots | waf-challenge | other` (UrlRecordDto BlockReason, additive member), and
  `CrawlStatusClass.Blocked` is separate from ClientError/ServerError.
- 429/Retry-After: `RetryAfterParser` feeds AIMD multiplicative decrease
  (Crawler/Waf/WafAimdTrigger.cs:43,129; resolution pass G07 RESOLVED), and
  `host_throttle_events` records throttle reasons per host.
- Site-level view: `WafBlockRateDiagnostic` emits a `waf-block-rate` Notice with per-host block
  rates.
- Design choice on hard statuses (FS-002 §2.4.1): a challenge signature on a non-2xx response is
  an evidence annotation only; the status class stays an error. So a hard 403/429 remains an
  error finding but carries WAF annotation plus throttle records. This is deliberate ("A hard
  HTTP 403 or 429 stays a fetch error with its status code"), not a gap.
- Surfaces: MCP `waf-blocks` resource and hub event shipped; UI-16 WAF explorer planned WP-12-08;
  render-resolution of raw-only matches (§2.4.3, opt-in) recorded via `resolved_by_rendering`.

### AI-07: Technology detection with evidence string - SUPPORTED (detection), evidence string absent

Evidence for detection:

- `TechnologyDetector` (app/src/backend/CrawlForge.Audit/StructuredData/TechnologyDetector.cs)
  matches response headers, cookies, meta generator, script src and HTML patterns; confidence is
  the capped weight sum; registered in `RegisterAudit` and invoked per URL in
  `AnalyzeOnePageAsync` (CODEMAP pipeline line :187).
- Bundled catalogue (app/assets/tech-fingerprints/tech-catalogue.json) includes every platform
  named in the request (wordpress, woocommerce, shopify, squarespace, wix) plus ~23 more
  (drupal, joomla, magento, nextjs, react, gatsby, hugo, ...). "None detected" is the absence of
  rows; per-URL confidence matches spec §7.15.
- Persistence: `technology_detections` (SchemaCatalog.Baseline.cs:307-319;
  TechnologyDetectionDto: key, category, confidence per URL).
- Surface: UI-16 "Technology" planned in WP-12-08 (CODEMAP: "technology ... wired in WP-12-08").

Gap: no evidence string. The detector knows which signatures matched (which header, cookie,
meta, script or HTML pattern) but emits only key, category and confidence; neither the table,
the DTO nor spec §7.15 has an evidence carrier. Nothing prevents adding one later:

- Attach point A (no migration): a `technology_evidence` element group written beside the
  detection, fast-track eligible.
- Attach point B (migration): an additive `evidence_json` column on `technology_detections`
  plus an additive DTO member; serialized per D-025(c), natural to fold into WP-12-08 so the
  Technology surface can quote evidence from day one.
- Note the dependency on AI-03: with full headers retained, header/cookie-based evidence is
  re-derivable offline from stored bodies plus headers; without it, that evidence is lost at
  fetch time.

### AI-08: User page groups/tags persisting across crawls - PLANNED

Evidence:

- Spec: §8.7 query builder plus segments [CR-017]: "a saved query can be applied as a named
  segment; the segment picker filters every report surface, chart and export"; saved URL sets by
  rule or query live at project level, so they persist across crawls.
- Plan: WP-12-05 "Template Identification, Segments, Custom Issue Rules" (phase 12),
  CAP-H-171 (baseline: missing_engine; "business-importance weighting (segments, CR-017) not
  implemented", baseline line 1363), contract test `SegmentConformanceTests` with payloads
  "segment picker filters every report surface" and "segments persist across audits";
  done_when includes "segment filters every report surface"; UI-06 "Project > Segments (also
  segment picker in every report surface)" (04-ui-surface-map.md:24).
- External-metrics joining: GSC/GA4 rows join crawl results by normalised URL
  (08-integrations §4, phase 14), and the segment picker is spec'd to filter every report
  surface, which includes the planned "Search performance" surface (UI-16).

Caveats: segments are rule/query-based saved sets, not free manual per-URL tagging; an
enumerated venue list can be expressed as an in-set query, but a hand-maintained tag per URL is
not spec'd as such (would be additive). The segment-times-external-metrics intersection is
implied by "every report surface" rather than explicitly contracted; worth confirming at
WP-14-02 (open question 6).

### AI-09: Dated change/annotation log per project - ROOM-LEFT

Evidence of absence: no annotation, note-log or change-journal concept exists in the
architecture files, the build plan (phases 12 to 16), the schema catalog, or the code (searched;
`finding_notes`/`finding_suppressions` are per-finding review state, not a dated project log; the
decisions log is a governance artifact, not a product feature). Nothing is planned.

Why it is room-left, not blocked:

- Data model: an additive project-scoped table (dated rows, project_id foreign key) follows the
  established Appendix A pattern; `finding_suppressions` (SchemaCatalog.Baseline.cs:337) shows
  project-scoped, soft-delete-compatible precedent. A new table requires a migration, so it
  would be a serialized amendment (WP-<phase>-D<n>), which is routine (v2 to v7 history).
- Surfaces: it would attach to UI-15 comparison (WP-12-09) and the dashboard as an annotation
  lane, to report/archive export (§8.5), and to MCP as a new read-only resource (§11.4 pattern).
- Timing: if annotation references should ride the comparison wire, deciding before WP-12-09
  locks `ComparisonConformanceTests` is cheapest; after that, an additive wire member still
  works (precedent: WP-10-04 A2c deferred exactly such a member to phase 12).

### AI-10: External per-URL metrics (GSC, GA4, Bing) - PLANNED (core), ROOM-LEFT (AI-specific dimensions)

Planned core (phase 14, criterion #58; architecture/08-integrations/01-google-integrations.md,
CR-013 with owner resolutions):

- GSC: page performance (clicks, impressions, CTR, average position, top queries per page) and
  query performance (top pages), URL inspection on demand for user-selected URLs. Source:
  Search Console API via the user's own OAuth client, BYO credentials, per-project property
  binding, user-initiated or scheduled sync, local cache with staleness flags, CSV fallback
  with identical row shapes (CAP-A-X08).
- GA4: sessions, engaged sessions, key events (conversions) by landing page; default last 28
  days vs previous period, range configurable. Source: GA4 Data API via the same OAuth pattern.
- PSI: field CrUX plus Lighthouse lab, labelled lab vs field.
- Joining and labelling: rows join crawl results by normalised URL; WP-14-02 conformance
  requires values "labelled by source"; every use degrades gracefully offline; per-integration
  and per-data-type toggles; synced data included in archive export.
- MCP/REST exposure: §7 "REST, hub and MCP additions for connection status, sync start, sync
  progress and synced datasets" (phase 14).

Room-left sub-items (none in any contract today; all additive):

1. GSC AI Overviews / AI Mode: zero hits for "AI Overview|AI Mode|searchAppearance" across
   architecture, build plan and code. The GSC contract fetches page/query performance without a
   search-appearance dimension. If the GSC API exposes AI appearance data for the property, it
   would attach as an additional GSC dataset row in 08-integrations §3 plus sync scope in
   WP-14-02. Cheapest to decide before the sync store is built; additive afterwards.
2. GA4 referral sources (chatgpt.com, perplexity.ai referrals): the GA4 contract is
   landing-page-only; a source/medium dimension (or an AI-referral source list) would attach at
   the same point (08-integrations §3 table plus WP-14-02). Same timing note.
3. Bing Webmaster AI citations: not planned, and the §2.6 network boundary enumerates outbound
   classes closed (Google only among search/analytics services). Two room-left paths: (a) CSV
   import through the existing A-X08 fallback pattern, which touches no boundary; (b) a live
   integration via its own change record amending §2.6 and extending 08-integrations, exactly
   the deferral pattern used for backlink providers (07-quality-and-verification/02
   open-scope item 3: "may be proposed later in its own change record"). The CR-013 provider
   abstraction was explicitly designed so new providers slot in. This is an owner scope
   decision, not a design dead end.

### AI-11: Crawl comparison over time - PLANNED (partial backend today)

Exists today:

- `AuditComparisonReader` (Audit/Scoring/): new/resolved findings keyed by (rule key, canonical
  URL), metric deltas, score deltas, fully offline.
- REST `/api/audits/compare` and `/api/audits/compare/content` (ContentExplorerController.cs:53-111:
  title, headings index-aligned, text word count, metadata changes; host mapping by path
  supported). Note: status is not in the current content diff payload.
- MCP `audit-delta-briefing` prompt (two audit references; new/resolved findings and metric
  deltas) is shipped.
- Cross-audit addressability: content-store artifacts keyed (audit, URL, kind), addressable
  across audits (§9.6); retention default keeps full documents for the last 10 audits (§9.5),
  which bounds the comparison horizon unless configured higher.

Planned (WP-12-09, phase 12, CAP-H-178 baseline "REST /compare exists; UI-15 absent"):

- UI-15 comparison surfaces; health trends, change detection, issue trends across N audits
  (resolved/remaining/new sets against independent recomputation), content regressions,
  structural changes; content deltas computed offline from stored bodies; host-mapped comparison
  (staging vs production). §8.2 names the content-comparison payload: "title, headings, and
  visible text, plus status and metadata changes", so the status diff lands with this
  workpiece.

Sub-item mapping for the owner's list:

- robots.txt changes over time: robots state per URL record plus `indexability.robots-blocked`
  findings per audit; diffs fall out of the finding comparison. Not a named deliverable; a
  robots-specific view would be additive.
- Status code changes: named in §8.2 and WP-12-09 (content deltas "plus status").
- Rendered content changes: RenderedDom stored per audit; rendered comparison surface shipped;
  cross-audit rendered content diff rides WP-12-09 content deltas.
- Structured data changes: within-audit raw-vs-rendered delta exists; cross-audit
  structured-data diff is not explicitly spec'd (element groups from both audits are stored and
  comparable), so it is room-left/additive on the comparison contract.

### AI-12: Everything exposed via the MCP adapter - PLANNED (substantial partial support today)

Shipped today (app/CODEMAP.generated.md §6; McpResourceSurface.cs):

- 8 tools: audit lifecycle (start, pause, resume, cancel, re-audit, analyze-single-page,
  get-audit-progress) plus run-schedule-now.
- 15 read-only resources: audit-summary, high-severity-findings (severity floor; evidence and
  recommendations), url-detail (full URL record, element inventory, findings, links, redirect
  chain; additive WAF, serp_metrics, semantic relations), audit-list, schedule-status,
  crawl-progress, extracted-content, ngram-analysis, waf-blocks, host-throttle,
  redirect-matrix-results, log-correlation, semantic-link-opportunities, geo-readiness (llms.txt
  validation plus governance summary), analytics-coverage.
- 5 prompts including audit-delta-briefing (comparisons).
- Guardrails: loopback stdio only, bearer token, read-only enforcement, automation action log.

Planned (phase 13, criterion #57, D-008):

- WP-13-01 steering tools: project/configuration CRUD, schedule management, export jobs
  (§11.3.1).
- WP-13-02: pagination on all list resources (§11.7; baseline CAP-J-213 notes
  `McpResourceSurface.cs` has no cursor/pageSize today) and query tools `query-findings`,
  `query-urls`, `query-links` with filters (severity, category, rule, status, depth, template,
  discovery source).
- WP-13-03: `export-agent-dataset` (JSONL one record per URL/finding with evidence, stable
  schema version) plus the read-only SQLite snapshot (§11.8), byte-identical to REST reads.
- WP-13-04 gate, criterion #57: "MCP creates a project and configuration, runs an audit, reads
  paginated findings with evidence, and stops cleanly mid-run." That is precisely the external-AI
  workflow this capability describes.
- Phase 14 §7 adds connection/sync/dataset surfaces for GSC/GA4/PSI.

Room-left within AI-12: MCP is spec'd as a semantic projection of the local API (§11.1), so
anything that exists on REST projects additively. Segment-filtered MCP queries are not in the
phase-13 filter list (a segment filter on query-urls would be additive after WP-12-05), and
annotations (AI-09) would project as a new resource if that feature is ever added. No conflict
with the MCP boundary (§11.6 bans settings management and destructive ops, not read projections).

## 4. Candidate amendments (BLOCKED items only, ordered by phase deadline)

### CA-1 (AI-03): Retain full response headers per fetch

- Status class: BLOCKED. Blocking artifacts: architecture/03-crawl-engine/02-frontier-fetching-and-waf.md
  §5.4 ("selected headers (caching, security, redirection)"); data model has no full-header
  carrier (UrlRecordDto fields; `header_directives` limited to 7 headers, AuditPipeline.cs:293-312;
  `RenderedNetworkEntry` headerless, RenderingContracts.cs:99-109).
- Smallest change: persist the already-flattened header map (HttpFetcher.cs:336-337) at the
  point where `header_directives` is written, into either a new `response_headers` element group
  or a new `ContentArtifactKind.ResponseHeaders` artifact (enum is append-only by contract),
  plus an additive sentence to §5.4 via CR, plus exposure as an additive field on url-detail
  (REST and MCP). Optionally extend the CDP waterfall entry with response headers for rendered
  fetches (secondary scope).
- Migration: none with either carrier, so D-025(c) fast-track eligible (additive contract
  amendment, validated by conformance at the next light gate).
- Phase deadline: before phase-12 evidence surfaces lock (WP-12-08 specialist evidence, WP-12-09
  content deltas); practically, as soon as possible, because headers cannot be backfilled for
  audits already run.
- Risk of leaving: permanent loss of quotable header evidence (cf-mitigated values, Retry-After,
  Server, CDN and cache headers) for every audit run before the change; weaker AI-06/AI-07
  evidence; re-crawl required to recover.

No other capability produced a true blocker. AI-07 (evidence string), AI-09 (annotation log),
the AI-10 sub-dimensions and the AI-12 segment projection are all additive room-left items and
are deliberately not listed as amendments.

## 5. Open questions for the owner

1. AI-03: approve the CA-1 fast-track amendment (full header retention) before phase-12 surfaces
   lock? Recommended yes; every audit in the meantime loses header evidence permanently.
2. AI-01: is the frozen per-audit UA snapshot plus per-finding UA recording sufficient for
   "recorded per fetch", or do you want an explicit per-fetch UA column (that one would need a
   migration)?
3. AI-02 conformance: fix before WP-12-11 ships the governance surface? (a) merge duplicate
   groups for the same token per RFC 9309 §2.2.1; (b) keep or change the permissive fallback on
   unreachable robots (RFC 9309 §2.3.1.4 says assume full disallow; current code allows for a
   5-minute negative TTL).
4. AI-02 vocabulary: do you want first-class "partial" and "unreachable" verdicts in the
   governance matrix (additive), or are derived views enough? And should the agent catalogue
   become user-extensible (precedent: `waf_user_signatures`)?
5. AI-04/AI-05 detail: add a `render.headings-delta` rule key and per-block source stamps for
   structured data (both additive), or leave as is?
6. AI-07: capture detection evidence strings in time for WP-12-08? Choose carrier: element group
   (no migration, fast-track) vs `evidence_json` column (migration, serialized). Interacts with
   CA-1: with full headers stored, most evidence is re-derivable offline.
7. AI-08: are rule/query-based segments sufficient for "venue" grouping, or do you want manual
   per-URL tagging as a distinct feature? Should segment filtering of GSC/GA4 surfaces be made
   explicit in the WP-14-02 contract?
8. AI-09: do you want the dated project annotation log at all? If yes, deciding before WP-12-09
   lets annotation references ride the original comparison contract instead of a later additive
   member.
9. AI-10 scope: add the GSC search-appearance (AI Overviews/AI Mode) dimension and a GA4
   referral-source dimension to WP-14-02 now (cheapest before the sync store exists)? For Bing
   Webmaster: CSV-import path (no boundary change) or a live-integration CR (§2.6 amendment)?
10. AI-11 horizon: the 10-audit full-document retention default bounds trend depth; raise the
    default or make the comparison retention-aware in WP-12-09?
11. AI-12: should phase-13 query tools include a segment filter (after WP-12-05) so external
    agents can consume user groups directly?

Review constraints observed: read-only throughout; the only filesystem change is this file and
its `reviews/` folder; git status at start and end shows no tracked modifications from this
review (pre-existing untracked `.serena/` is unrelated tooling state).
