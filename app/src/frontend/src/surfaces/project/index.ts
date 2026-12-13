/**
 * Project surfaces barrel (WP-09-07): UI-02 project overview, UI-03
 * configurations list, UI-04 configuration editor. The lead mounts these
 * components (shell is lead-owned); see WP-09-07-HANDOFF.md.
 *
 * @module surfaces/project
 */

export { ProjectOverview } from './ProjectOverview';
export type { ProjectOverviewProps, OverviewSection, OverviewStorage, OverviewRetention } from './ProjectOverview';

export { ConfigurationsList } from './ConfigurationsList';
export type { ConfigurationsListProps } from './ConfigurationsList';

export { ConfigurationEditor } from './ConfigurationEditor';
export type { ConfigurationEditorProps } from './ConfigurationEditor';

export { ListModePanel } from './ListModePanel';
export type { ListModePanelProps } from './ListModePanel';

export {
  DEFAULT_LIST_MODE,
  LIST_PREVIEW_LIMIT,
  MAX_LIST_DIAGNOSTICS,
  buildAuditStartRequest,
  detectHeaderRow,
  formatFromFileName,
  isAbsoluteHttpUrl,
  listModeStartErrors,
  listPreview,
  parseDelimitedLine,
  parseUrlList,
  resolveUrlColumn
} from './listMode';
export type {
  ListColumn,
  ListDiagnostic,
  ListDiscoveryMode,
  ListEntry,
  ListFileFormat,
  ListHeaderMode,
  ListModeFormValue,
  ListPreviewRow,
  ParsedUrlList
} from './listMode';

export {
  ANALYSIS_CATEGORIES,
  CONFIGURATION_TABS,
  CRAWL_AS_PRESETS,
  DEFAULT_AIMD,
  DEFAULT_LIMITS,
  DEFAULT_SCOPE_RULES,
  ROBOTS_POLICY_OPTIONS,
  TAB_IDS,
  UA_STRINGS,
  addSitemapSeed,
  configurationFormErrors,
  configurationFromWire,
  configurationToCreateRequest,
  configurationToUpdateRequest,
  defaultConfigurationForm,
  presetFromUserAgent,
  removeSitemapSeed,
  robotsPolicyFromWire,
  sitemapSeedErrors,
  toggleCategory,
  updateSitemapSeed,
  userAgentForPreset,
  validateAimd,
  validateLimit,
  validateSitemapSeed
} from './configurationModel';
export type {
  CanonicalizationRules,
  ConfigurationFormValue,
  ConfigurationTab,
  ConfigurationWireDto,
  CookieJarRules,
  CrawlAsPreset,
  DirectiveRules,
  ResourceRules,
  ScopeRules,
  ScopeRulesDocument,
  UserAgentComparisonRules,
  UserAgentRules
} from './configurationModel';
