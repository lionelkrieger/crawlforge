/**
 * Bundled sample local plugin (FS-CRAWL-002 §6.2/§6.6, WP-12-13).
 *
 * The sample is a real local plugin directory checked into the source tree:
 * `samples/sample-report/plugin.json` + `samples/sample-report/index.js`.
 * It contributes one report tab, subscribes to the read-only data relay, and
 * records every `onCrawlComplete` summary it receives in the frame. The shell
 * binds these sources to the real filesystem readers; tests bind them directly.
 *
 * Zero network: the manifest declares no `permissions.network`, so the frame
 * CSP keeps `connect-src 'none'` and the network grant guard denies every
 * request.
 *
 * @module plugins/samplePlugin
 */

import manifestRaw from './samples/sample-report/plugin.json';
import entryCode from './samples/sample-report/index.js?raw';

/** Manifest id of the bundled sample plugin. */
export const SAMPLE_PLUGIN_ID = 'com.crawlforge.samplereport';

/** Default directory reported by the sample sources (workspace-relative). */
export const SAMPLE_PLUGIN_DIRECTORY = 'plugins/com.crawlforge.samplereport';

/** The raw §6.3 manifest payload of the sample plugin. */
export const SAMPLE_PLUGIN_MANIFEST: unknown = manifestRaw;

/** The sandboxed entry module of the sample plugin. */
export const SAMPLE_PLUGIN_ENTRY_CODE: string = entryCode;

/** File-reader ports the registry and manager consume. */
export interface SamplePluginSources {
  readonly directory: string;
  readonly manifestSource: (directory: string) => Promise<unknown | null>;
  readonly entrySource: (directory: string, entry: string) => Promise<string | null>;
  readonly stylesSource: (directory: string, styles: string) => Promise<string | null>;
}

/**
 * Creates in-memory readers for the bundled sample plugin. `directory`
 * defaults to {@link SAMPLE_PLUGIN_DIRECTORY}; pass the same value as the
 * candidate's directory so the registry and manager resolve the files.
 */
export function createSamplePluginSources(directory: string = SAMPLE_PLUGIN_DIRECTORY): SamplePluginSources {
  const normalized = directory.replace(/\\/g, '/').replace(/\/+$/, '');
  const at = (candidate: string): boolean => candidate.replace(/\\/g, '/').replace(/\/+$/, '') === normalized;
  return {
    directory: normalized,
    manifestSource: async (candidate) => (at(candidate) ? manifestRaw : null),
    entrySource: async (candidate, entry) =>
      at(candidate) && entry === manifestRaw.entry ? entryCode : null,
    stylesSource: async () => null
  };
}
