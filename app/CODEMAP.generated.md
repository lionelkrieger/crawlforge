# CrawlForge generated wiring inventory

Source HEAD commit: `31a77121f22d1ba0cb135b1cabff5a0f6f664979` (git rev-parse HEAD of the repository containing the scan root; the working tree may carry uncommitted changes on top).

Generated from source by `tools/governance-analyzer --inventory` (syntax-only C#, comment-aware TS). No timestamps. Paths are relative to the scan root `src`.

Scan root label: `src`; source files scanned: 894.

## Host modules

Discovered like `HostModuleDiscovery.Discover()`: concrete classes whose base list includes `IHostModule`.

| Module | Order | Name | Source |
|---|---:|---|---|
| CoreServicesModule | 0 | core-services | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:24` |
| EngineServicesModule | 10 | engine-services | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:63` |
| ExecutionModule | 20 | execution | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:18` |
| ApiSurfaceModule | 30 | api-surface | `backend/CrawlForge.Host/Composition/ApiSurfaceModule.cs:19` |
| McpModule | 40 | mcp | `backend/CrawlForge.Host/Composition/McpModule.cs:23` |

### Service registrations in ConfigureServices paths

Includes type-arg and factory `AddSingleton`/`AddScoped`/`AddTransient`, `AddRepository<TDto>`, and registrations in private helper methods reached from `ConfigureServices`.

| Module | Service type | Implementation type | Lifetime | Source |
|---|---|---|---|---|
| CoreServicesModule | `SqliteDbProvider (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:35` |
| CoreServicesModule | `IDbProvider` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:43` |
| CoreServicesModule | `ISchemaMigrator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:44` |
| CoreServicesModule | `EntropyKeyStore (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:50` |
| CoreServicesModule | `ISecretProtector` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:55` |
| CoreServicesModule | `DiagnosticsOptions (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:59` |
| CoreServicesModule | `DiagnosticArtifactRegistry (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:64` |
| CoreServicesModule | `ICrashDumpHandler` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:66` |
| CoreServicesModule | `LocalStructuredLogSink (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:73` |
| CoreServicesModule | `Microsoft.Extensions.Logging.ILoggerProvider` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:75` |
| CoreServicesModule | `CompressedContentStore (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:79` |
| CoreServicesModule | `IContentStore` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:86` |
| CoreServicesModule | `IArtifactFileStore` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:87` |
| CoreServicesModule | `IReadRepository<ProjectDto>` | `SqlRepository<ProjectDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:92` |
| CoreServicesModule | `IReadRepository<CrawlConfigurationDto>` | `SqlRepository<CrawlConfigurationDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:93` |
| CoreServicesModule | `IReadRepository<AuditDto>` | `SqlRepository<AuditDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:94` |
| CoreServicesModule | `IReadRepository<UrlRecordDto>` | `SqlRepository<UrlRecordDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:95` |
| CoreServicesModule | `IReadRepository<LinkEdgeDto>` | `SqlRepository<LinkEdgeDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:96` |
| CoreServicesModule | `IReadRepository<FindingDto>` | `SqlRepository<FindingDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:97` |
| CoreServicesModule | `IReadRepository<FindingSuppressionDto>` | `SqlRepository<FindingSuppressionDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:98` |
| CoreServicesModule | `IReadRepository<UrlElementDto>` | `SqlRepository<UrlElementDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:99` |
| CoreServicesModule | `IReadRepository<MetricSummaryDto>` | `SqlRepository<MetricSummaryDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:100` |
| CoreServicesModule | `IReadRepository<AuditScoreDto>` | `SqlRepository<AuditScoreDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:101` |
| CoreServicesModule | `IReadRepository<ContentArtifactDto>` | `SqlRepository<ContentArtifactDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:102` |
| CoreServicesModule | `IReadRepository<CrawlCheckpointDto>` | `SqlRepository<CrawlCheckpointDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:103` |
| CoreServicesModule | `IReadRepository<ScheduleDefinitionDto>` | `SqlRepository<ScheduleDefinitionDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:104` |
| CoreServicesModule | `IReadRepository<ScheduleRunDto>` | `SqlRepository<ScheduleRunDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:105` |
| CoreServicesModule | `IReadRepository<ExportDestinationDto>` | `SqlRepository<ExportDestinationDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:106` |
| CoreServicesModule | `IReadRepository<ApplicationSettingsDto>` | `SqlRepository<ApplicationSettingsDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:107` |
| CoreServicesModule | `IReadRepository<UserDictionaryEntryDto>` | `SqlRepository<UserDictionaryEntryDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:108` |
| CoreServicesModule | `IReadRepository<UserStopwordDto>` | `SqlRepository<UserStopwordDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:109` |
| CoreServicesModule | `IReadRepository<SavedViewDto>` | `SqlRepository<SavedViewDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:110` |
| CoreServicesModule | `IReadRepository<UiPluginDto>` | `SqlRepository<UiPluginDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:111` |
| CoreServicesModule | `IReadRepository<RedirectMappingDto>` | `SqlRepository<RedirectMappingDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:112` |
| CoreServicesModule | `IReadRepository<HostThrottleEventDto>` | `SqlRepository<HostThrottleEventDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:113` |
| CoreServicesModule | `IReadRepository<WafDetectionDto>` | `SqlRepository<WafDetectionDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:114` |
| CoreServicesModule | `IReadRepository<WafUserSignatureDto>` | `SqlRepository<WafUserSignatureDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:115` |
| CoreServicesModule | `IReadRepository<TechnologyDetectionDto>` | `SqlRepository<TechnologyDetectionDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:116` |
| CoreServicesModule | `IReadRepository<AnalyticsDetectionDto>` | `SqlRepository<AnalyticsDetectionDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:117` |
| CoreServicesModule | `IReadRepository<ExtractedContentDto>` | `SqlRepository<ExtractedContentDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:118` |
| CoreServicesModule | `IReadRepository<ContentSearchResultDto>` | `SqlRepository<ContentSearchResultDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:121` |
| CoreServicesModule | `IReadRepository<SnippetResultDto>` | `SqlRepository<SnippetResultDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:122` |
| CoreServicesModule | `IReadRepository<ContentScopeProfileDto>` | `SqlRepository<ContentScopeProfileDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:123` |
| CoreServicesModule | `IReadRepository<NgramFrequencyDto>` | `SqlRepository<NgramFrequencyDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:124` |
| CoreServicesModule | `IReadRepository<NgramSiteSummaryDto>` | `SqlRepository<NgramSiteSummaryDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:125` |
| CoreServicesModule | `IReadRepository<UrlEmbeddingDto>` | `SqlRepository<UrlEmbeddingDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:126` |
| CoreServicesModule | `IReadRepository<SemanticLinkOpportunityDto>` | `SqlRepository<SemanticLinkOpportunityDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:127` |
| CoreServicesModule | `IReadRepository<SemanticClusterDto>` | `SqlRepository<SemanticClusterDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:128` |
| CoreServicesModule | `IReadRepository<LogImportDto>` | `SqlRepository<LogImportDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:129` |
| CoreServicesModule | `IReadRepository<LogUrlAggregateDto>` | `SqlRepository<LogUrlAggregateDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:130` |
| CoreServicesModule | `IReadRepository<GovernanceMatrixRowDto>` | `SqlRepository<GovernanceMatrixRowDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:131` |
| CoreServicesModule | `IReadRepository<AutomationActionLogDto>` | `SqlRepository<AutomationActionLogDto> (+ IWriteRepository)` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:132` |
| CoreServicesModule | `IReadRepository<TDto>` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:138` |
| CoreServicesModule | `IWriteRepository<TDto>` | `factory` | singleton | `backend/CrawlForge.Host/Composition/CoreServicesModule.cs:140` |
| EngineServicesModule | `UrlRewriteEngine` | `UrlRewriteEngine` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:84` |
| EngineServicesModule | `IUrlRewriteEngine` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:85` |
| EngineServicesModule | `IUrlCanonicalizer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:86` |
| EngineServicesModule | `IRedirectChainRecorder` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:87` |
| EngineServicesModule | `ISignedRequestHandler` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:88` |
| EngineServicesModule | `HttpFetcherOptions (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:89` |
| EngineServicesModule | `?` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:90` |
| EngineServicesModule | `IHttpFetcher` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:92` |
| EngineServicesModule | `IWafSignatureCatalogue` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:96` |
| EngineServicesModule | `WafChallengeEvaluator (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:99` |
| EngineServicesModule | `IWafChallengeEvaluator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:101` |
| EngineServicesModule | `WafDetectionRecorder (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:105` |
| EngineServicesModule | `WafBlockRateDiagnostic (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:106` |
| EngineServicesModule | `IBackendLifecycle` | `WafCatalogueInitializationParticipant` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:107` |
| EngineServicesModule | `IRenderingPool` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:108` |
| EngineServicesModule | `Crawler.Capture.ICaptureSnippetExecutor` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:114` |
| EngineServicesModule | `Crawler.Capture.ICaptureModeCoordinatorFactory` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:116` |
| EngineServicesModule | `IPreCrawlValidator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:133` |
| EngineServicesModule | `ICrawlCheckpointService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:136` |
| EngineServicesModule | `IRobotsTxtParser` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:138` |
| EngineServicesModule | `IListModeIngestor` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:139` |
| EngineServicesModule | `IHostThrottleEventStore` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:148` |
| EngineServicesModule | `AimdMetricSummarizer` | `AimdMetricSummarizer` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:151` |
| EngineServicesModule | `IAimdPolitenessController` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:154` |
| EngineServicesModule | `IRedirectMatrixValidator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:155` |
| EngineServicesModule | `ITolerantDomParser` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:164` |
| EngineServicesModule | `IElementInventoryExtractor` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:165` |
| EngineServicesModule | `ContentScopeResolver (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:166` |
| EngineServicesModule | `IContentScopeResolver` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:167` |
| EngineServicesModule | `ScopePreviewService (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:170` |
| EngineServicesModule | `ContentScopeProfileStore (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:171` |
| EngineServicesModule | `ISoft404Detector` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:174` |
| EngineServicesModule | `IIndexabilityAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:175` |
| EngineServicesModule | `IHeaderHtmlEquivalencyAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:177` |
| EngineServicesModule | `IResponseRenderedComparer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:178` |
| EngineServicesModule | `ContentQualityAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:184` |
| EngineServicesModule | `NGramRuleAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:188` |
| EngineServicesModule | `HreflangReciprocityRuleAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:198` |
| EngineServicesModule | `UrlStructureAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:201` |
| EngineServicesModule | `SiteTypeRuleAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:207` |
| EngineServicesModule | `SecurityRuleAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:213` |
| EngineServicesModule | `SecuritySiteAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:214` |
| EngineServicesModule | `LabRenderingProbe (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:216` |
| EngineServicesModule | `LabVitalsSampleCache (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:217` |
| EngineServicesModule | `PerformanceAnalysisPipeline (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:218` |
| EngineServicesModule | `IPerformanceAnalysisPipeline` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:224` |
| EngineServicesModule | `PerformanceRuleAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:226` |
| EngineServicesModule | `IAuditRuleAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:228` |
| EngineServicesModule | `UserDictionaryLiveSync (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:280` |
| EngineServicesModule | `IWriteRepository<UserDictionaryEntryDto>` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:283` |
| EngineServicesModule | `IBackendLifecycle` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:287` |
| EngineServicesModule | `IAuditPipeline` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:290` |
| EngineServicesModule | `ISinglePageAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:301` |
| EngineServicesModule | `AuditScoringService (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:309` |
| EngineServicesModule | `IAuditScoringService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:310` |
| EngineServicesModule | `AuditScoreRecorder (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:311` |
| EngineServicesModule | `ScoringRecomputeCoordinator (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:312` |
| EngineServicesModule | `IFindingSuppressionService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:316` |
| EngineServicesModule | `FindingEmitter (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:322` |
| EngineServicesModule | `AuditRuleCatalog (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:326` |
| EngineServicesModule | `AuditCrawlComponents (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:407` |
| EngineServicesModule | `OfflinePageContextBuilder (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:433` |
| EngineServicesModule | `ILinkGraphAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:437` |
| EngineServicesModule | `ILinkGraphReadModel` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:439` |
| EngineServicesModule | `ILinkZoneClassifier` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:446` |
| EngineServicesModule | `LinkZoneInventoryService (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:447` |
| EngineServicesModule | `WeightedLinkEquityCalculator (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:450` |
| EngineServicesModule | `IWeightedLinkEquityCalculator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:452` |
| EngineServicesModule | `IAnchorTextAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:456` |
| EngineServicesModule | `ILinkStructureAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:458` |
| EngineServicesModule | `LinkGraphEnrichmentPass (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:460` |
| EngineServicesModule | `?` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:466` |
| EngineServicesModule | `ITechnologyDetector` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:468` |
| EngineServicesModule | `StructuredDataValidator (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:471` |
| EngineServicesModule | `IStructuredDataValidator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:473` |
| EngineServicesModule | `ICustomContentExtractor` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:478` |
| EngineServicesModule | `ICustomContentSearch` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:479` |
| EngineServicesModule | `IJsSnippetRunner` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:480` |
| EngineServicesModule | `CustomContentPipeline (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:484` |
| EngineServicesModule | `TemplateIdentifier` | `TemplateIdentifier` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:488` |
| EngineServicesModule | `TemplateAggregator` | `TemplateAggregator` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:489` |
| EngineServicesModule | `TemplateSiteAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:490` |
| EngineServicesModule | `SegmentEvaluator` | `SegmentEvaluator` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:493` |
| EngineServicesModule | `SegmentStore` | `SegmentStore` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:494` |
| EngineServicesModule | `SavedViewSegmentStore (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:498` |
| EngineServicesModule | `SegmentSiteAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:503` |
| EngineServicesModule | `CustomRuleEvaluator` | `CustomRuleEvaluator` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:506` |
| EngineServicesModule | `CustomRuleSiteEvaluator` | `CustomRuleSiteEvaluator` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:507` |
| EngineServicesModule | `CustomRuleHost (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:508` |
| EngineServicesModule | `FindingPriorityScorer` | `FindingPriorityScorer` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:511` |
| EngineServicesModule | `NGramReadModel (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:516` |
| EngineServicesModule | `AuditComparisonReader (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:517` |
| EngineServicesModule | `AuditHistoryReader (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:520` |
| EngineServicesModule | `AuditChangeDetectionReader (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:521` |
| EngineServicesModule | `IStopWordFilter` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:522` |
| EngineServicesModule | `NGramAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:525` |
| EngineServicesModule | `ILocalEmbeddingProvider` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:530` |
| EngineServicesModule | `SemanticPersistence (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:532` |
| EngineServicesModule | `IVectorSimilarityStore` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:550` |
| EngineServicesModule | `SemanticJobProgressRelay` | `SemanticJobProgressRelay` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:554` |
| EngineServicesModule | `ISemanticLinkAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:555` |
| EngineServicesModule | `GeoReadinessAnalyzer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:563` |
| EngineServicesModule | `IGeoReadinessAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:567` |
| EngineServicesModule | `?` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:568` |
| EngineServicesModule | `AiBotGovernanceMatrix (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:570` |
| EngineServicesModule | `IAiBotGovernanceMatrix` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:576` |
| EngineServicesModule | `GovernanceMatrixRecorder (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:580` |
| EngineServicesModule | `GeoAggregateRecorder (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:581` |
| EngineServicesModule | `ILlmsTxtGenerator` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:582` |
| EngineServicesModule | `IStreamingLogFileParser` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:588` |
| EngineServicesModule | `?` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:589` |
| EngineServicesModule | `IBotVerifier` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:591` |
| EngineServicesModule | `ILogImportService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:593` |
| EngineServicesModule | `LogCorrelationEngine (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:603` |
| EngineServicesModule | `ILogCorrelationEngine` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:604` |
| EngineServicesModule | `ILogCorrelationReadModel` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:605` |
| EngineServicesModule | `ILogDnsVerificationTool` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:606` |
| EngineServicesModule | `IMarTechAuditor` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:609` |
| EngineServicesModule | `IConsentModeAnalyzer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:615` |
| EngineServicesModule | `ExportJobRegistry` | `ExportJobRegistry` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:622` |
| EngineServicesModule | `ExportEventPublisher (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:623` |
| EngineServicesModule | `?` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:624` |
| EngineServicesModule | `IExportEngine` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:632` |
| EngineServicesModule | `IExportDestinationDelivery` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:638` |
| EngineServicesModule | `ExportDatasetReader (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:644` |
| EngineServicesModule | `ISchedulerClock` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:649` |
| EngineServicesModule | `SchedulingOptions (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:650` |
| EngineServicesModule | `ScheduleEventPublisher (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:651` |
| EngineServicesModule | `ILocalNotificationSink` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:652` |
| EngineServicesModule | `INotificationEndpointClient` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:654` |
| EngineServicesModule | `ICompletionActionExecutor` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:656` |
| EngineServicesModule | `IRetentionPruner` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:663` |
| EngineServicesModule | `IScheduledAuditService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:666` |
| EngineServicesModule | `SystemHealthSampler (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:687` |
| EngineServicesModule | `ISystemHealthSampler` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:690` |
| EngineServicesModule | `ISystemHealthService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:691` |
| EngineServicesModule | `IWalCheckpointer` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:692` |
| EngineServicesModule | `ICompactService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:694` |
| EngineServicesModule | `IMetricsExposition` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:698` |
| EngineServicesModule | `IHubClientChannel` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:700` |
| EngineServicesModule | `RealtimeHubService (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:702` |
| EngineServicesModule | `IRealtimeHub` | `factory` | singleton | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:706` |
| ExecutionModule | `AuditExecutionEngine` | `AuditExecutionEngine` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:29` |
| ExecutionModule | `IAuditExecutionService` | `factory` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:30` |
| ExecutionModule | `IAuditLifecyclePort` | `factory` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:31` |
| ExecutionModule | `CrawlForge.Api.Controllers.IReAuditExecutionPort` | `factory` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:32` |
| ExecutionModule | `CrawlForge.Api.Controllers.IListAuditStartPort` | `factory` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:34` |
| ExecutionModule | `IBackendLifecycle` | `factory` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:35` |
| ExecutionModule | `IBackendLifecycle` | `MigrationLifecycleParticipant` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:37` |
| ExecutionModule | `IBackendLifecycle` | `SchedulerLifecycleParticipant` | singleton | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:38` |
| McpModule | `IMcpTokenStore` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:34` |
| McpModule | `McpTokenService (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:39` |
| McpModule | `IAutomationActionLog` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:42` |
| McpModule | `McpToolSurface (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:46` |
| McpModule | `McpResourcePorts (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:52` |
| McpModule | `McpResourceSurface (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:77` |
| McpModule | `McpPromptSurface (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:78` |
| McpModule | `McpJsonRpcDispatcher (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:81` |
| McpModule | `McpLoopbackServer (inferred from factory)` | `factory` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:86` |
| McpModule | `IBackendLifecycle` | `McpLifecycleParticipant` | singleton | `backend/CrawlForge.Host/Composition/McpModule.cs:89` |

## Backend lifecycle participants

| Order | Participant | Source |
|---:|---|---|
| -100 | MigrationLifecycleParticipant | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:48` |
| -50 | UserDictionaryLifecycleParticipant | `backend/CrawlForge.Host/Execution/UserDictionaryLiveSync.cs:96` |
| 5 | WafCatalogueInitializationParticipant | `backend/CrawlForge.Host/Composition/EngineServicesModule.cs:715` |
| 20 | AuditExecutionEngine | `backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:58` |
| 30 | SchedulerLifecycleParticipant | `backend/CrawlForge.Host/Composition/ExecutionModule.cs:82` |
| 40 | McpLifecycleParticipant | `backend/CrawlForge.Host/Composition/McpModule.cs:99` |

## REST routes

Class `[Route]` combined with action `[HttpGet]`/`[HttpPost]`/`[HttpPut]`/`[HttpDelete]`/`[HttpPatch]`; absolute action templates override the class prefix.

| Controller | Method | Effective path | Source |
|---|---|---|---|
| AnalysisController | POST | `/api/analysis/single-page` | `backend/CrawlForge.Api/Controllers/AnalysisController.cs:28` |
| AnalyticsController | GET | `/api/audits/{id:long}/analytics` | `backend/CrawlForge.Api/Controllers/AnalyticsController.cs:45` |
| AnalyticsController | GET | `/api/audits/{id:long}/analytics/coverage` | `backend/CrawlForge.Api/Controllers/AnalyticsController.cs:96` |
| AuditArtifactsController | GET | `/api/audits/{id:long}/navigation-inventory` | `backend/CrawlForge.Api/Controllers/AuditArtifactsController.cs:133` |
| AuditArtifactsController | GET | `/api/audits/{id:long}/urls/{urlId:long}/artifacts` | `backend/CrawlForge.Api/Controllers/AuditArtifactsController.cs:57` |
| AuditExplorerController | GET | `/api/audits/{id:long}/charts/{metric}` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:521` |
| AuditExplorerController | GET | `/api/audits/{id:long}/findings` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:366` |
| AuditExplorerController | GET | `/api/audits/{id:long}/graph` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:551` |
| AuditExplorerController | GET | `/api/audits/{id:long}/links` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:287` |
| AuditExplorerController | GET | `/api/audits/{id:long}/scores` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:625` |
| AuditExplorerController | GET | `/api/audits/{id:long}/summary` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:452` |
| AuditExplorerController | GET | `/api/audits/{id:long}/urls` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:90` |
| AuditExplorerController | GET | `/api/audits/{id:long}/urls/{urlId:long}` | `backend/CrawlForge.Api/Controllers/AuditExplorerController.cs:191` |
| AuditsController | GET | `/api/audits/` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:353` |
| AuditsController | POST | `/api/audits/` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:212` |
| AuditsController | GET | `/api/audits/compare` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:513` |
| AuditsController | GET | `/api/audits/{id:long}` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:404` |
| AuditsController | POST | `/api/audits/{id:long}/cancel` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:436` |
| AuditsController | POST | `/api/audits/{id:long}/pause` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:420` |
| AuditsController | POST | `/api/audits/{id:long}/reaudit` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:476` |
| AuditsController | POST | `/api/audits/{id:long}/resume` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:428` |
| ConfigurationsController | DELETE | `/api/configurations/{id:long}` | `backend/CrawlForge.Api/Controllers/ConfigurationsController.cs:384` |
| ConfigurationsController | GET | `/api/configurations/{id:long}` | `backend/CrawlForge.Api/Controllers/ConfigurationsController.cs:185` |
| ConfigurationsController | PUT | `/api/configurations/{id:long}` | `backend/CrawlForge.Api/Controllers/ConfigurationsController.cs:202` |
| ConfigurationsController | GET | `/api/projects/{id:long}/configurations` | `backend/CrawlForge.Api/Controllers/ConfigurationsController.cs:56` |
| ConfigurationsController | POST | `/api/projects/{id:long}/configurations` | `backend/CrawlForge.Api/Controllers/ConfigurationsController.cs:87` |
| ContentExplorerController | GET | `/api/audits/compare/content` | `backend/CrawlForge.Api/Controllers/ContentExplorerController.cs:60` |
| ContentExplorerController | GET | `/api/audits/{id:long}/extracted-content` | `backend/CrawlForge.Api/Controllers/ContentExplorerController.cs:122` |
| ContentExplorerController | GET | `/api/audits/{id:long}/extracted-content/summary` | `backend/CrawlForge.Api/Controllers/ContentExplorerController.cs:181` |
| ContentExplorerController | GET | `/api/audits/{id:long}/search-results` | `backend/CrawlForge.Api/Controllers/ContentExplorerController.cs:211` |
| ContentExplorerController | GET | `/api/audits/{id:long}/snippet-results` | `backend/CrawlForge.Api/Controllers/ContentExplorerController.cs:266` |
| ContentExplorerController | GET | `/api/audits/{id:long}/technologies` | `backend/CrawlForge.Api/Controllers/ContentExplorerController.cs:323` |
| DestinationsController | GET | `/api/destinations/` | `backend/CrawlForge.Api/Controllers/DestinationsController.cs:67` |
| DestinationsController | POST | `/api/destinations/` | `backend/CrawlForge.Api/Controllers/DestinationsController.cs:90` |
| DestinationsController | DELETE | `/api/destinations/{id:long}` | `backend/CrawlForge.Api/Controllers/DestinationsController.cs:204` |
| DestinationsController | PUT | `/api/destinations/{id:long}` | `backend/CrawlForge.Api/Controllers/DestinationsController.cs:131` |
| DestinationsController | POST | `/api/destinations/{id:long}/deliver` | `backend/CrawlForge.Api/Controllers/DestinationsController.cs:240` |
| DestinationsController | POST | `/api/destinations/{id:long}/test` | `backend/CrawlForge.Api/Controllers/DestinationsController.cs:223` |
| DiagnosticsController | DELETE | `/api/diagnostics/artifacts/` | `backend/CrawlForge.Api/Controllers/DiagnosticsController.cs:61` |
| DiagnosticsController | GET | `/api/diagnostics/artifacts/` | `backend/CrawlForge.Api/Controllers/DiagnosticsController.cs:37` |
| DictionaryController | DELETE | `/api/dictionary/` | `backend/CrawlForge.Api/Controllers/DictionaryController.cs:97` |
| DictionaryController | GET | `/api/dictionary/` | `backend/CrawlForge.Api/Controllers/DictionaryController.cs:37` |
| DictionaryController | POST | `/api/dictionary/` | `backend/CrawlForge.Api/Controllers/DictionaryController.cs:64` |
| ExportsController | POST | `/api/exports/` | `backend/CrawlForge.Api/Controllers/ExportsController.cs:45` |
| ExportsController | GET | `/api/exports/{id:long}` | `backend/CrawlForge.Api/Controllers/ExportsController.cs:131` |
| ExportsController | GET | `/api/exports/{id:long}/file` | `backend/CrawlForge.Api/Controllers/ExportsController.cs:156` |
| GeoController | GET | `/api/audits/{id:long}/geo/governance` | `backend/CrawlForge.Api/Controllers/GeoController.cs:80` |
| GeoController | GET | `/api/audits/{id:long}/geo/llms-txt` | `backend/CrawlForge.Api/Controllers/GeoController.cs:41` |
| HealthController | GET | `/api/health` | `backend/CrawlForge.Api/Controllers/HealthController.cs:36` |
| HealthController | GET | `/api/version` | `backend/CrawlForge.Api/Controllers/HealthController.cs:46` |
| HostsController | GET | `/api/audits/{id:long}/hosts` | `backend/CrawlForge.Api/Controllers/HostsController.cs:43` |
| HostsController | POST | `/api/audits/{id:long}/hosts/{host}/override` | `backend/CrawlForge.Api/Controllers/HostsController.cs:77` |
| LogsController | GET | `/api/audits/{id:long}/logs/correlation` | `backend/CrawlForge.Api/Controllers/LogsController.cs:137` |
| LogsController | DELETE | `/api/logs/{id:long}` | `backend/CrawlForge.Api/Controllers/LogsController.cs:117` |
| LogsController | POST | `/api/logs/{id:long}/verify-dns` | `backend/CrawlForge.Api/Controllers/LogsController.cs:179` |
| LogsController | GET | `/api/projects/{id:long}/logs` | `backend/CrawlForge.Api/Controllers/LogsController.cs:100` |
| LogsController | POST | `/api/projects/{id:long}/logs/import` | `backend/CrawlForge.Api/Controllers/LogsController.cs:63` |
| MetricsController | GET | `/metrics` | `backend/CrawlForge.Api/Controllers/HealthController.cs:70` |
| NgramsController | GET | `/api/audits/{id:long}/ngrams` | `backend/CrawlForge.Api/Controllers/NgramsController.cs:43` |
| NgramsController | GET | `/api/audits/{id:long}/ngrams/cannibalization` | `backend/CrawlForge.Api/Controllers/NgramsController.cs:107` |
| NgramsController | GET | `/api/audits/{id:long}/ngrams/gaps` | `backend/CrawlForge.Api/Controllers/NgramsController.cs:154` |
| PluginsController | GET | `/api/plugins/` | `backend/CrawlForge.Api/Controllers/PluginsController.cs:41` |
| PluginsController | POST | `/api/plugins/rescan` | `backend/CrawlForge.Api/Controllers/PluginsController.cs:95` |
| PluginsController | DELETE | `/api/plugins/{id:long}` | `backend/CrawlForge.Api/Controllers/PluginsController.cs:163` |
| PluginsController | PUT | `/api/plugins/{id:long}` | `backend/CrawlForge.Api/Controllers/PluginsController.cs:53` |
| ProjectsController | GET | `/api/projects/` | `backend/CrawlForge.Api/Controllers/ProjectsController.cs:46` |
| ProjectsController | POST | `/api/projects/` | `backend/CrawlForge.Api/Controllers/ProjectsController.cs:83` |
| ProjectsController | DELETE | `/api/projects/{id:long}` | `backend/CrawlForge.Api/Controllers/ProjectsController.cs:189` |
| ProjectsController | GET | `/api/projects/{id:long}` | `backend/CrawlForge.Api/Controllers/ProjectsController.cs:109` |
| ProjectsController | PUT | `/api/projects/{id:long}` | `backend/CrawlForge.Api/Controllers/ProjectsController.cs:126` |
| QueriesController | DELETE | `/api/queries/` | `backend/CrawlForge.Api/Controllers/QueriesController.cs:167` |
| QueriesController | GET | `/api/queries/` | `backend/CrawlForge.Api/Controllers/QueriesController.cs:56` |
| QueriesController | POST | `/api/queries/` | `backend/CrawlForge.Api/Controllers/QueriesController.cs:89` |
| QueriesController | PUT | `/api/queries/` | `backend/CrawlForge.Api/Controllers/QueriesController.cs:117` |
| RedirectMatrixController | POST | `/api/audits/{id:long}/redirect-matrix` | `backend/CrawlForge.Api/Controllers/RedirectMatrixController.cs:59` |
| RedirectMatrixController | GET | `/api/audits/{id:long}/redirect-matrix/results` | `backend/CrawlForge.Api/Controllers/RedirectMatrixController.cs:110` |
| SchedulesController | GET | `/api/projects/{id:long}/schedules` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:71` |
| SchedulesController | POST | `/api/projects/{id:long}/schedules` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:114` |
| SchedulesController | GET | `/api/schedules` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:95` |
| SchedulesController | DELETE | `/api/schedules/{id:long}` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:242` |
| SchedulesController | GET | `/api/schedules/{id:long}` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:161` |
| SchedulesController | PUT | `/api/schedules/{id:long}` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:179` |
| SchedulesController | POST | `/api/schedules/{id:long}/disable` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:274` |
| SchedulesController | POST | `/api/schedules/{id:long}/enable` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:267` |
| SchedulesController | POST | `/api/schedules/{id:long}/run-now` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:281` |
| SchedulesController | GET | `/api/schedules/{id:long}/runs` | `backend/CrawlForge.Api/Controllers/SchedulesController.cs:306` |
| SegmentsController | DELETE | `/api/segments/` | `backend/CrawlForge.Api/Controllers/SegmentsController.cs:244` |
| SegmentsController | GET | `/api/segments/` | `backend/CrawlForge.Api/Controllers/SegmentsController.cs:63` |
| SegmentsController | POST | `/api/segments/` | `backend/CrawlForge.Api/Controllers/SegmentsController.cs:114` |
| SegmentsController | PUT | `/api/segments/` | `backend/CrawlForge.Api/Controllers/SegmentsController.cs:170` |
| SemanticsController | GET | `/api/audits/{id:long}/semantics/clusters` | `backend/CrawlForge.Api/Controllers/SemanticsController.cs:217` |
| SemanticsController | GET | `/api/audits/{id:long}/semantics/link-opportunities` | `backend/CrawlForge.Api/Controllers/SemanticsController.cs:172` |
| SemanticsController | POST | `/api/audits/{id:long}/semantics/run` | `backend/CrawlForge.Api/Controllers/SemanticsController.cs:58` |
| SemanticsController | GET | `/api/audits/{id:long}/semantics/similar` | `backend/CrawlForge.Api/Controllers/SemanticsController.cs:96` |
| SettingsController | GET | `/api/settings/` | `backend/CrawlForge.Api/Controllers/SettingsController.cs:208` |
| SettingsController | PUT | `/api/settings/` | `backend/CrawlForge.Api/Controllers/SettingsController.cs:219` |
| SettingsController | GET | `/api/settings/browser` | `backend/CrawlForge.Api/Controllers/SettingsController.cs:382` |
| SettingsController | POST | `/api/settings/database/test` | `backend/CrawlForge.Api/Controllers/SettingsController.cs:280` |
| SettingsController | POST | `/api/settings/embedding/test` | `backend/CrawlForge.Api/Controllers/SettingsController.cs:352` |
| SuppressionsController | POST | `/api/projects/{id:long}/suppressions/` | `backend/CrawlForge.Api/Controllers/SuppressionsController.cs:34` |
| SuppressionsController | DELETE | `/api/projects/{id:long}/suppressions/{key}` | `backend/CrawlForge.Api/Controllers/SuppressionsController.cs:71` |
| SystemController | POST | `/api/system/compact` | `backend/CrawlForge.Api/Controllers/SystemController.cs:78` |
| SystemController | GET | `/api/system/health` | `backend/CrawlForge.Api/Controllers/SystemController.cs:64` |
| ToolsController | POST | `/api/tools/llms-generate` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:340` |
| ToolsController | POST | `/api/tools/llms-validate` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:374` |
| ToolsController | POST | `/api/tools/render-test` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:202` |
| ToolsController | POST | `/api/tools/rewrite-preview` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:306` |
| ToolsController | POST | `/api/tools/robots-test` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:93` |
| ToolsController | POST | `/api/tools/scope-preview` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:272` |
| ToolsController | POST | `/api/tools/sitemap-generate` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:244` |
| ToolsController | POST | `/api/tools/structured-data-check` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:170` |
| ToolsController | POST | `/api/tools/url-check` | `backend/CrawlForge.Api/Controllers/ToolsController.cs:137` |
| WafController | GET | `/api/audits/{id:long}/waf-blocks` | `backend/CrawlForge.Api/Controllers/WafController.cs:61` |
| WafController | GET | `/api/audits/{id:long}/waf-blocks/summary` | `backend/CrawlForge.Api/Controllers/WafController.cs:125` |
| WafController | GET | `/api/waf-signatures` | `backend/CrawlForge.Api/Controllers/WafController.cs:156` |
| WafController | POST | `/api/waf-signatures` | `backend/CrawlForge.Api/Controllers/WafController.cs:185` |
| WafController | DELETE | `/api/waf-signatures/{key}` | `backend/CrawlForge.Api/Controllers/WafController.cs:257` |
| WafController | PUT | `/api/waf-signatures/{key}` | `backend/CrawlForge.Api/Controllers/WafController.cs:217` |

## Frontend API catalogue

| Key | Method | Path | Source |
|---|---|---|---|
| `analysis.singlePage` | POST | `/api/analysis/single-page` | `frontend/src/contracts/api/routes.ts:71` |
| `analytics.coverage` | GET | `/api/audits/{id}/analytics/coverage` | `frontend/src/contracts/api/routes.ts:148` |
| `analytics.list` | GET | `/api/audits/{id}/analytics` | `frontend/src/contracts/api/routes.ts:147` |
| `audits.cancel` | POST | `/api/audits/{id}/cancel` | `frontend/src/contracts/api/routes.ts:61` |
| `audits.chartSeries` | GET | `/api/audits/{id}/charts/{metric}` | `frontend/src/contracts/api/routes.ts:68` |
| `audits.compare` | GET | `/api/audits/compare` | `frontend/src/contracts/api/routes.ts:70` |
| `audits.compareContent` | GET | `/api/audits/compare/content` | `frontend/src/contracts/api/routes.ts:91` |
| `audits.extractionSummary` | GET | `/api/audits/{id}/extracted-content/summary` | `frontend/src/contracts/api/routes.ts:93` |
| `audits.get` | GET | `/api/audits/{id}` | `frontend/src/contracts/api/routes.ts:58` |
| `audits.getNavigationInventory` | GET | `/api/audits/{id}/navigation-inventory` | `frontend/src/contracts/api/routes.ts:151` |
| `audits.getUrl` | GET | `/api/audits/{id}/urls/{urlId}` | `frontend/src/contracts/api/routes.ts:64` |
| `audits.getUrlArtifacts` | GET | `/api/audits/{id}/urls/{urlId}/artifacts` | `frontend/src/contracts/api/routes.ts:149` |
| `audits.graph` | GET | `/api/audits/{id}/graph` | `frontend/src/contracts/api/routes.ts:69` |
| `audits.list` | GET | `/api/audits` | `frontend/src/contracts/api/routes.ts:57` |
| `audits.listExtractedContent` | GET | `/api/audits/{id}/extracted-content` | `frontend/src/contracts/api/routes.ts:92` |
| `audits.listFindings` | GET | `/api/audits/{id}/findings` | `frontend/src/contracts/api/routes.ts:66` |
| `audits.listLinks` | GET | `/api/audits/{id}/links` | `frontend/src/contracts/api/routes.ts:65` |
| `audits.listSearchResults` | GET | `/api/audits/{id}/search-results` | `frontend/src/contracts/api/routes.ts:94` |
| `audits.listSnippetResults` | GET | `/api/audits/{id}/snippet-results` | `frontend/src/contracts/api/routes.ts:95` |
| `audits.listTechnologies` | GET | `/api/audits/{id}/technologies` | `frontend/src/contracts/api/routes.ts:96` |
| `audits.listUrls` | GET | `/api/audits/{id}/urls` | `frontend/src/contracts/api/routes.ts:63` |
| `audits.pause` | POST | `/api/audits/{id}/pause` | `frontend/src/contracts/api/routes.ts:59` |
| `audits.reaudit` | POST | `/api/audits/{id}/reaudit` | `frontend/src/contracts/api/routes.ts:62` |
| `audits.resume` | POST | `/api/audits/{id}/resume` | `frontend/src/contracts/api/routes.ts:60` |
| `audits.scores` | GET | `/api/audits/{id}/scores` | `frontend/src/contracts/api/routes.ts:97` |
| `audits.start` | POST | `/api/audits` | `frontend/src/contracts/api/routes.ts:56` |
| `audits.summary` | GET | `/api/audits/{id}/summary` | `frontend/src/contracts/api/routes.ts:67` |
| `configurations.create` | POST | `/api/projects/{id}/configurations` | `frontend/src/contracts/api/routes.ts:52` |
| `configurations.delete` | DELETE | `/api/configurations/{id}` | `frontend/src/contracts/api/routes.ts:55` |
| `configurations.get` | GET | `/api/configurations/{id}` | `frontend/src/contracts/api/routes.ts:53` |
| `configurations.list` | GET | `/api/projects/{id}/configurations` | `frontend/src/contracts/api/routes.ts:51` |
| `configurations.update` | PUT | `/api/configurations/{id}` | `frontend/src/contracts/api/routes.ts:54` |
| `destinations.create` | POST | `/api/destinations` | `frontend/src/contracts/api/routes.ts:84` |
| `destinations.delete` | DELETE | `/api/destinations/{id}` | `frontend/src/contracts/api/routes.ts:86` |
| `destinations.list` | GET | `/api/destinations` | `frontend/src/contracts/api/routes.ts:83` |
| `destinations.test` | POST | `/api/destinations/{id}/test` | `frontend/src/contracts/api/routes.ts:87` |
| `destinations.update` | PUT | `/api/destinations/{id}` | `frontend/src/contracts/api/routes.ts:85` |
| `diagnostics.listArtifacts` | GET | `/api/diagnostics/artifacts` | `frontend/src/contracts/api/routes.ts:44` |
| `diagnostics.purgeArtifacts` | DELETE | `/api/diagnostics/artifacts` | `frontend/src/contracts/api/routes.ts:45` |
| `dictionary.add` | POST | `/api/dictionary` | `frontend/src/contracts/api/routes.ts:89` |
| `dictionary.list` | GET | `/api/dictionary` | `frontend/src/contracts/api/routes.ts:88` |
| `dictionary.remove` | DELETE | `/api/dictionary` | `frontend/src/contracts/api/routes.ts:90` |
| `exports.create` | POST | `/api/exports` | `frontend/src/contracts/api/routes.ts:72` |
| `exports.download` | GET | `/api/exports/{id}/file` | `frontend/src/contracts/api/routes.ts:73` |
| `geo.governance` | GET | `/api/audits/{id}/geo/governance` | `frontend/src/contracts/api/routes.ts:144` |
| `geo.llmsTxt` | GET | `/api/audits/{id}/geo/llms-txt` | `frontend/src/contracts/api/routes.ts:143` |
| `health.get` | GET | `/api/health` | `frontend/src/contracts/api/routes.ts:36` |
| `hosts.list` | GET | `/api/audits/{id}/hosts` | `frontend/src/contracts/api/routes.ts:117` |
| `hosts.override` | POST | `/api/audits/{id}/hosts/{host}/override` | `frontend/src/contracts/api/routes.ts:118` |
| `logs.correlation` | GET | `/api/audits/{id}/logs/correlation` | `frontend/src/contracts/api/routes.ts:135` |
| `logs.delete` | DELETE | `/api/logs/{id}` | `frontend/src/contracts/api/routes.ts:134` |
| `logs.import` | POST | `/api/projects/{id}/logs/import` | `frontend/src/contracts/api/routes.ts:132` |
| `logs.list` | GET | `/api/projects/{id}/logs` | `frontend/src/contracts/api/routes.ts:133` |
| `logs.verifyDns` | POST | `/api/logs/{id}/verify-dns` | `frontend/src/contracts/api/routes.ts:136` |
| `matrix.results` | GET | `/api/audits/{id}/redirect-matrix/results` | `frontend/src/contracts/api/routes.ts:130` |
| `matrix.upload` | POST | `/api/audits/{id}/redirect-matrix` | `frontend/src/contracts/api/routes.ts:129` |
| `metrics.get` | GET | `/metrics` | `frontend/src/contracts/api/routes.ts:40` |
| `ngrams.cannibalization` | GET | `/api/audits/{id}/ngrams/cannibalization` | `frontend/src/contracts/api/routes.ts:120` |
| `ngrams.gaps` | GET | `/api/audits/{id}/ngrams/gaps` | `frontend/src/contracts/api/routes.ts:121` |
| `ngrams.list` | GET | `/api/audits/{id}/ngrams` | `frontend/src/contracts/api/routes.ts:119` |
| `plugins.delete` | DELETE | `/api/plugins/{id}` | `frontend/src/contracts/api/routes.ts:126` |
| `plugins.list` | GET | `/api/plugins` | `frontend/src/contracts/api/routes.ts:123` |
| `plugins.rescan` | POST | `/api/plugins/rescan` | `frontend/src/contracts/api/routes.ts:125` |
| `plugins.update` | PUT | `/api/plugins/{id}` | `frontend/src/contracts/api/routes.ts:124` |
| `projects.create` | POST | `/api/projects` | `frontend/src/contracts/api/routes.ts:47` |
| `projects.delete` | DELETE | `/api/projects/{id}` | `frontend/src/contracts/api/routes.ts:50` |
| `projects.get` | GET | `/api/projects/{id}` | `frontend/src/contracts/api/routes.ts:48` |
| `projects.list` | GET | `/api/projects` | `frontend/src/contracts/api/routes.ts:46` |
| `projects.update` | PUT | `/api/projects/{id}` | `frontend/src/contracts/api/routes.ts:49` |
| `queries.create` | POST | `/api/queries` | `frontend/src/contracts/api/routes.ts:106` |
| `queries.delete` | DELETE | `/api/queries` | `frontend/src/contracts/api/routes.ts:108` |
| `queries.list` | GET | `/api/queries` | `frontend/src/contracts/api/routes.ts:105` |
| `queries.update` | PUT | `/api/queries` | `frontend/src/contracts/api/routes.ts:107` |
| `schedules.create` | POST | `/api/projects/{id}/schedules` | `frontend/src/contracts/api/routes.ts:75` |
| `schedules.delete` | DELETE | `/api/schedules/{id}` | `frontend/src/contracts/api/routes.ts:78` |
| `schedules.disable` | POST | `/api/schedules/{id}/disable` | `frontend/src/contracts/api/routes.ts:80` |
| `schedules.enable` | POST | `/api/schedules/{id}/enable` | `frontend/src/contracts/api/routes.ts:79` |
| `schedules.get` | GET | `/api/schedules/{id}` | `frontend/src/contracts/api/routes.ts:76` |
| `schedules.list` | GET | `/api/projects/{id}/schedules` | `frontend/src/contracts/api/routes.ts:74` |
| `schedules.listRuns` | GET | `/api/schedules/{id}/runs` | `frontend/src/contracts/api/routes.ts:82` |
| `schedules.runNow` | POST | `/api/schedules/{id}/run-now` | `frontend/src/contracts/api/routes.ts:81` |
| `schedules.update` | PUT | `/api/schedules/{id}` | `frontend/src/contracts/api/routes.ts:77` |
| `segments.create` | POST | `/api/segments` | `frontend/src/contracts/api/routes.ts:155` |
| `segments.delete` | DELETE | `/api/segments` | `frontend/src/contracts/api/routes.ts:157` |
| `segments.list` | GET | `/api/segments` | `frontend/src/contracts/api/routes.ts:153` |
| `segments.update` | PUT | `/api/segments` | `frontend/src/contracts/api/routes.ts:156` |
| `semantics.clusters` | GET | `/api/audits/{id}/semantics/clusters` | `frontend/src/contracts/api/routes.ts:140` |
| `semantics.linkOpportunities` | GET | `/api/audits/{id}/semantics/link-opportunities` | `frontend/src/contracts/api/routes.ts:139` |
| `semantics.run` | POST | `/api/audits/{id}/semantics/run` | `frontend/src/contracts/api/routes.ts:137` |
| `semantics.similar` | GET | `/api/audits/{id}/semantics/similar` | `frontend/src/contracts/api/routes.ts:138` |
| `settings.browser` | GET | `/api/settings/browser` | `frontend/src/contracts/api/routes.ts:142` |
| `settings.databaseTest` | POST | `/api/settings/database/test` | `frontend/src/contracts/api/routes.ts:43` |
| `settings.embeddingTest` | POST | `/api/settings/embedding/test` | `frontend/src/contracts/api/routes.ts:141` |
| `settings.get` | GET | `/api/settings` | `frontend/src/contracts/api/routes.ts:41` |
| `settings.update` | PUT | `/api/settings` | `frontend/src/contracts/api/routes.ts:42` |
| `suppressions.create` | POST | `/api/projects/{id}/suppressions` | `frontend/src/contracts/api/routes.ts:98` |
| `suppressions.delete` | DELETE | `/api/projects/{id}/suppressions/{key}` | `frontend/src/contracts/api/routes.ts:99` |
| `system.compact` | POST | `/api/system/compact` | `frontend/src/contracts/api/routes.ts:128` |
| `system.health` | GET | `/api/system/health` | `frontend/src/contracts/api/routes.ts:127` |
| `tools.llmsGenerate` | POST | `/api/tools/llms-generate` | `frontend/src/contracts/api/routes.ts:145` |
| `tools.llmsValidate` | POST | `/api/tools/llms-validate` | `frontend/src/contracts/api/routes.ts:146` |
| `tools.renderTest` | POST | `/api/tools/render-test` | `frontend/src/contracts/api/routes.ts:103` |
| `tools.rewritePreview` | POST | `/api/tools/rewrite-preview` | `frontend/src/contracts/api/routes.ts:131` |
| `tools.robotsTest` | POST | `/api/tools/robots-test` | `frontend/src/contracts/api/routes.ts:100` |
| `tools.scopePreview` | POST | `/api/tools/scope-preview` | `frontend/src/contracts/api/routes.ts:122` |
| `tools.sitemapGenerate` | POST | `/api/tools/sitemap-generate` | `frontend/src/contracts/api/routes.ts:104` |
| `tools.structuredDataCheck` | POST | `/api/tools/structured-data-check` | `frontend/src/contracts/api/routes.ts:102` |
| `tools.urlCheck` | POST | `/api/tools/url-check` | `frontend/src/contracts/api/routes.ts:101` |
| `version.get` | GET | `/api/version` | `frontend/src/contracts/api/routes.ts:39` |
| `waf.blocksSummary` | GET | `/api/audits/{id}/waf-blocks/summary` | `frontend/src/contracts/api/routes.ts:112` |
| `waf.createSignature` | POST | `/api/waf-signatures` | `frontend/src/contracts/api/routes.ts:114` |
| `waf.deleteSignature` | DELETE | `/api/waf-signatures/{key}` | `frontend/src/contracts/api/routes.ts:116` |
| `waf.listBlocks` | GET | `/api/audits/{id}/waf-blocks` | `frontend/src/contracts/api/routes.ts:109` |
| `waf.listSignatures` | GET | `/api/waf-signatures` | `frontend/src/contracts/api/routes.ts:113` |
| `waf.updateSignature` | PUT | `/api/waf-signatures/{key}` | `frontend/src/contracts/api/routes.ts:115` |

## MCP surfaces

### Tools
| Name | Definition | Source |
|---|---|---|
| `start-audit` | `start-audit` | `backend/CrawlForge.Mcp/McpToolSurface.cs:89` |
| `pause-audit` | `pause-audit` | `backend/CrawlForge.Mcp/McpToolSurface.cs:92` |
| `resume-audit` | `resume-audit` | `backend/CrawlForge.Mcp/McpToolSurface.cs:95` |
| `cancel-audit` | `cancel-audit` | `backend/CrawlForge.Mcp/McpToolSurface.cs:98` |
| `re-audit` | `re-audit` | `backend/CrawlForge.Mcp/McpToolSurface.cs:101` |
| `analyze-single-page` | `analyze-single-page` | `backend/CrawlForge.Mcp/McpToolSurface.cs:104` |
| `run-schedule-now` | `run-schedule-now` | `backend/CrawlForge.Mcp/McpToolSurface.cs:107` |
| `get-audit-progress` | `get-audit-progress` | `backend/CrawlForge.Mcp/McpToolSurface.cs:110` |

### Resources
| Name | Definition | Source |
|---|---|---|
| `audit-summary` | `crawlforge://audits/{auditId}/summary` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:167` |
| `high-severity-findings` | `crawlforge://audits/{auditId}/high-severity-findings` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:168` |
| `url-detail` | `crawlforge://audits/{auditId}/urls/{urlId}` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:169` |
| `audit-list` | `crawlforge://audits` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:170` |
| `schedule-status` | `crawlforge://schedules` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:171` |
| `crawl-progress` | `crawlforge://audits/{auditId}/progress` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:172` |
| `extracted-content` | `crawlforge://audits/{auditId}/urls/{urlId}/content` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:173` |
| `ngram-analysis` | `crawlforge://audits/{auditId}/ngrams` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:174` |
| `waf-blocks` | `crawlforge://audits/{auditId}/waf-blocks` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:175` |
| `host-throttle` | `crawlforge://audits/{auditId}/host-throttle` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:176` |
| `redirect-matrix-results` | `crawlforge://audits/{auditId}/redirect-matrix` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:177` |
| `log-correlation` | `crawlforge://audits/{auditId}/log-correlation?import={logImportId}` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:178` |
| `semantic-link-opportunities` | `crawlforge://audits/{auditId}/semantic-links` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:179` |
| `geo-readiness` | `crawlforge://audits/{auditId}/geo-readiness` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:180` |
| `analytics-coverage` | `crawlforge://audits/{auditId}/analytics-coverage` | `backend/CrawlForge.Mcp/McpResourceSurface.cs:181` |

### Prompts
| Name | Definition | Source |
|---|---|---|
| `audit-health-briefing` | `audit-health-briefing` | `backend/CrawlForge.Mcp/McpPromptSurface.cs:107` |
| `high-severity-triage` | `high-severity-triage` | `backend/CrawlForge.Mcp/McpPromptSurface.cs:109` |
| `audit-delta-briefing` | `audit-delta-briefing` | `backend/CrawlForge.Mcp/McpPromptSurface.cs:111` |
| `ngram-topical-briefing` | `ngram-topical-briefing` | `backend/CrawlForge.Mcp/McpPromptSurface.cs:114` |
| `semantic-topical-briefing` | `semantic-topical-briefing` | `backend/CrawlForge.Mcp/McpPromptSurface.cs:116` |

## Hub events

| Event | Producer call site | Backend declaration | Frontend contract | Demux handler |
|---|---|---|---|---|
| `audit-completed` | `backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:3186` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:28` | `frontend/src/contracts/hub/events.ts:375` | `frontend/src/store/hubDemux.ts:166` |
| `audit-failed` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:617` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:31` | `frontend/src/contracts/hub/events.ts:376` | `frontend/src/store/hubDemux.ts:198` |
| `backend-lifecycle` | `backend/CrawlForge.Host/CrawlForgeBackend.cs:225` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:34` | `frontend/src/contracts/hub/events.ts:377` | `frontend/src/store/hubDemux.ts:227` |
| `crawl-progress` | `backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:3871` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:16` | `frontend/src/contracts/hub/events.ts:370` | `frontend/src/store/hubDemux.ts:115` |
| `embedding-completed` | `backend/CrawlForge.Host/Composition/SemanticJobProgressRelay.cs:57` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:69` | `frontend/src/contracts/hub/events.ts:388` | `frontend/src/store/hubDemux.ts:314` |
| `embedding-progress` | `backend/CrawlForge.Host/Composition/SemanticJobProgressRelay.cs:73` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:66` | `frontend/src/contracts/hub/events.ts:387` | `frontend/src/store/hubDemux.ts:308` |
| `export-delivery` | `backend/CrawlForge.Export/ExportModels.cs:232` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:43` | `frontend/src/contracts/hub/events.ts:380` | `frontend/src/store/hubDemux.ts:243` |
| `export-progress` | `backend/CrawlForge.Export/ExportModels.cs:216` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:82` | `frontend/src/contracts/hub/events.ts:390` | `frontend/src/store/hubDemux.ts:335` |
| `findings-updated` | `backend/CrawlForge.Api/Hubs/AuditRunEventPublisher.cs:127` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:25` | `frontend/src/contracts/hub/events.ts:374` | `frontend/src/store/hubDemux.ts:160` |
| `host-throttle` | `backend/CrawlForge.Host/Execution/HostThrottleSinks.cs:89` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:51` | `frontend/src/contracts/hub/events.ts:382` | `frontend/src/store/hubDemux.ts:254` |
| `local-notification` | `backend/CrawlForge.Crawler/Scheduling/ScheduleHubEvents.cs:111` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:75` | `frontend/src/contracts/hub/events.ts:389` | `frontend/src/store/hubDemux.ts:320` |
| `log-import-completed` | `backend/CrawlForge.Intelligence/LogAnalyzer/LogImportService.cs:503` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:63` | `frontend/src/contracts/hub/events.ts:386` | `frontend/src/store/hubDemux.ts:302` |
| `log-import-progress` | `backend/CrawlForge.Intelligence/LogAnalyzer/LogImportService.cs:440` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:60` | `frontend/src/contracts/hub/events.ts:385` | `frontend/src/store/hubDemux.ts:296` |
| `matrix-row-validated` | `backend/CrawlForge.Crawler/ListMode/RedirectMatrixValidator.cs:292` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:57` | `frontend/src/contracts/hub/events.ts:384` | `frontend/src/store/hubDemux.ts:290` |
| `schedule-fired` | `backend/CrawlForge.Crawler/Scheduling/ScheduleHubEvents.cs:90` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:37` | `frontend/src/contracts/hub/events.ts:378` | `frontend/src/store/hubDemux.ts:233` |
| `schedule-run-completed` | `backend/CrawlForge.Crawler/Scheduling/ScheduleHubEvents.cs:100` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:40` | `frontend/src/contracts/hub/events.ts:379` | `frontend/src/store/hubDemux.ts:238` |
| `stage-changed` | `backend/CrawlForge.Api/Controllers/AuditsController.cs:601` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:22` | `frontend/src/contracts/hub/events.ts:373` | `frontend/src/store/hubDemux.ts:145` |
| `system-health` | `backend/CrawlForge.Api/Hubs/RealtimeHubService.cs:277` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:54` | `frontend/src/contracts/hub/events.ts:383` | `frontend/src/store/hubDemux.ts:278` |
| `url-batch` | `backend/CrawlForge.Api/Hubs/AuditRunEventPublisher.cs:93` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:19` | `frontend/src/contracts/hub/events.ts:372` | `frontend/src/store/hubDemux.ts:138` |
| `waf-blocks` | `backend/CrawlForge.Host/Execution/AuditExecutionEngine.cs:3923` | `backend/CrawlForge.Api/Hubs/HubEventCatalog.cs:48` | `frontend/src/contracts/hub/events.ts:381` | `frontend/src/store/hubDemux.ts:248` |

## Frontend views

### Navigation rail entries

| View | Source |
|---|---|
| `hub` | `frontend/src/shell/NavigationRail.tsx:27` |
| `audits` | `frontend/src/shell/NavigationRail.tsx:28` |
| `report` | `frontend/src/shell/NavigationRail.tsx:29` |
| `tools` | `frontend/src/shell/NavigationRail.tsx:30` |
| `settings` | `frontend/src/shell/NavigationRail.tsx:31` |

### ShellView union

| View | Source |
|---|---|
| `hub` | `frontend/src/shell/windowState.ts:10` |
| `audits` | `frontend/src/shell/windowState.ts:10` |
| `report` | `frontend/src/shell/windowState.ts:10` |
| `tools` | `frontend/src/shell/windowState.ts:10` |
| `settings` | `frontend/src/shell/windowState.ts:10` |
| `project` | `frontend/src/shell/windowState.ts:10` |
| `configurations` | `frontend/src/shell/windowState.ts:10` |
| `project-logs` | `frontend/src/shell/windowState.ts:10` |
| `project-history` | `frontend/src/shell/windowState.ts:10` |
| `project-segments` | `frontend/src/shell/windowState.ts:10` |

### ViewContent switch targets

| View | Component | Source |
|---|---|---|
| `hub` | `HubDashboard` | `frontend/src/shell/CrawlForgeShell.tsx:82` |
| `audits` | `AuditsView` | `frontend/src/shell/CrawlForgeShell.tsx:84` |
| `report` | `ReportView` | `frontend/src/shell/CrawlForgeShell.tsx:86` |
| `project` | `ProjectView` | `frontend/src/shell/CrawlForgeShell.tsx:88` |
| `configurations` | `ConfigurationsView` | `frontend/src/shell/CrawlForgeShell.tsx:90` |
| `project-logs` | `ProjectLogsView` | `frontend/src/shell/CrawlForgeShell.tsx:92` |
| `project-history` | `ProjectHistoryView` | `frontend/src/shell/CrawlForgeShell.tsx:94` |
| `project-segments` | `SegmentsView` | `frontend/src/shell/CrawlForgeShell.tsx:96` |
| `tools` | `ToolsView` | `frontend/src/shell/CrawlForgeShell.tsx:98` |
| `settings` | `SettingsSurface` | `frontend/src/shell/CrawlForgeShell.tsx:100` |

### ReportView / ReportPane mounts

| Pane | Component | Source |
|---|---|---|
| `dashboard` | `ReportDashboard` | `frontend/src/shell/AuditViews.tsx:544` |
| `issues` | `IssueExplorer` | `frontend/src/shell/AuditViews.tsx:554` |
| `urls` | `UrlExplorer` | `frontend/src/shell/AuditViews.tsx:563` |
| `rendered` | `RenderedComparisonSurface` | `frontend/src/shell/AuditViews.tsx:572` |
| `accessibility` | `AccessibilitySurface` | `frontend/src/shell/AuditViews.tsx:575` |
| `performance` | `PerformanceSurface` | `frontend/src/shell/AuditViews.tsx:578` |
| `navigation` | `NavigationInventoryPane` | `frontend/src/shell/AuditViews.tsx:581` |
| `analytics` | `SiteTypeAnalyticsPane` | `frontend/src/shell/AuditViews.tsx:584` |
| `content` | `SpecialistContentHub` | `frontend/src/shell/AuditViews.tsx:587` |
| `comparison` | `AuditComparisonSurface` | `frontend/src/shell/AuditViews.tsx:595` |
| `visualization` | `VisualizationSurface` | `frontend/src/shell/AuditViews.tsx:602` |

## CODEMAP.md hand-written counts (sanity check)

Stated counts are the hand-written claims in `CODEMAP.md` §3/§5/§6/§7/§9/§13. Generated counts come from source above.

| Measure | CODEMAP stated | Generated | Verdict |
|---|---:|---:|---|
| MCP tools | 8 | 8 | match |
| MCP resources | 15 | 15 | match |
| MCP prompts | 5 | 5 | match |
| Repositories via AddRepository<TDto> | 39 | 39 | match |
| Rail views | 5 | 5 | match |
| API_ROUTES rows | 89 | 115 | CODEMAP stale (source has more rows) |
| API_ROUTES method+path operations | 109 | 115 | CODEMAP stale (source has more operations) |
| Backend hub events | 19 | 20 | CODEMAP stale (§13 row 23; §6 already says 20) |
| Frontend hub events | 18 | 20 | CODEMAP stale (§13 row 23; §6 already says 20) |

