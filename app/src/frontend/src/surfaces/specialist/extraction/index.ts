/**
 * Custom extraction, search and JavaScript snippet surfaces (WP-12-07,
 * UI-04/UI-13/UI-16/UI-19; FS-CRAWL-001 §7.9/§7.16/§7.17, §8.2/§8.4/§8.7).
 *
 * Single mount point for the custom content family:
 *  - `ExtractionConfigPanel` — the UI-04 configuration tab (rules, search,
 *    snippets, single-URL test);
 *  - `CustomExtractionExplorer` / `CustomSearchExplorer` /
 *    `SnippetResultsSurface` — the UI-16 result surfaces with counts, snippets
 *    and typed dynamic columns;
 *  - `SelectorRuleBuilder` — the UI-19 Finder-style selector builder that
 *    sends a captured selector into a new extraction rule or into scoping.
 *
 * Wiring (specialist index registration, configuration-editor tab swap,
 * report-surface nav) is the slice wiring workpiece's seam (WP-12-18).
 *
 * @module surfaces/specialist/extraction
 */

export * from './extractionKeys';
export * from './extractionPayload';
export * from './extractionModel';
export * from './dynamicColumns';
export * from './extractionData';
export * from './selectorRule';
export * from './ExtractionConfigPanel';
export * from './CustomExtractionExplorer';
export * from './CustomSearchExplorer';
export * from './SnippetResultsSurface';
export * from './SelectorRuleBuilder';
