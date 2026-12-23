/**
 * Plugin system activation glue (FS-CRAWL-002 §6.2/§6.7, WP-12-13).
 *
 * Composes the pieces of the local plugin system into one object the shell can
 * mount: the registry (scan candidates → validated entries), the lifecycle
 * manager (sandboxed frames bound to the Zustand plugin bus), and the startup
 * sequence (backend registry view → load enabled plugins).
 *
 * No remote channel, no marketplace, no licensing (E1/E6). All failures are
 * isolated inside the registry/manager and surfaced in the management UI.
 *
 * @module plugins/pluginSystem
 */

import type { LoopbackApiClient } from '../contracts/api/client';
import type { CrawlForgePluginBus } from '../store/pluginBus';
import { PluginManager, type PluginManagerOptions } from './pluginManager';
import { PluginRegistry, type PluginCandidate } from './pluginRegistry';

/** Inputs for {@link PluginSystem}; everything is injectable for tests. */
export interface PluginSystemOptions {
  readonly client: LoopbackApiClient;
  readonly bus: CrawlForgePluginBus;
  readonly appVersion: string;
  readonly manifestSource: (directory: string) => Promise<unknown | null>;
  readonly entrySource: (directory: string, entry: string) => Promise<string | null>;
  readonly stylesSource?: (directory: string, styles: string) => Promise<string | null>;
  readonly destinations?: PluginManagerOptions['destinations'];
  readonly doc?: Document;
  readonly container?: HTMLElement;
  readonly onContribution?: PluginManagerOptions['onContribution'];
}

/** Rescan summary mirrored from the registry REST route. */
export type PluginRescanOutcome =
  | { readonly ok: true; readonly added: number; readonly removed: number }
  | { readonly ok: false; readonly error: string };

/**
 * The activated plugin system: registry + manager + startup sequence. The
 * shell creates it once, mounts the management surface with `registry` and
 * `manager`, and calls `start()` after the main window hydrates (§6.2).
 */
export class PluginSystem {
  readonly registry: PluginRegistry;
  readonly manager: PluginManager;
  private readonly bus: CrawlForgePluginBus;

  constructor(options: PluginSystemOptions) {
    this.bus = options.bus;
    this.registry = new PluginRegistry({
      client: options.client,
      appVersion: options.appVersion,
      manifestSource: options.manifestSource,
      entrySource: options.entrySource,
      destinations: options.destinations ?? []
    });
    this.manager = new PluginManager({
      registry: this.registry,
      bus: options.bus,
      entrySource: options.entrySource,
      ...(options.stylesSource !== undefined ? { stylesSource: options.stylesSource } : {}),
      ...(options.destinations !== undefined ? { destinations: options.destinations } : {}),
      ...(options.doc !== undefined ? { doc: options.doc } : {}),
      ...(options.container !== undefined ? { container: options.container } : {}),
      ...(options.onContribution !== undefined ? { onContribution: options.onContribution } : {})
    });
  }

  /**
   * Startup sequence (§6.2): pull the backend registry view, then load every
   * enabled, trusted, compatible plugin. Never throws into the shell.
   */
  async start(): Promise<void> {
    await this.registry.syncFromBackend();
    await this.manager.loadEnabled();
  }

  /** Registers one scanned candidate and, when loadable, loads it. */
  async register(candidate: PluginCandidate): Promise<void> {
    await this.registry.register(candidate);
    await this.manager.loadPlugin(candidate.manifest.id);
  }

  /** Manual rescan (§6.2): refreshes the registry and loads new plugins. */
  async rescan(): Promise<PluginRescanOutcome> {
    const result = await this.registry.rescan();
    if (result.ok) {
      await this.manager.loadEnabled();
      return { ok: true, added: result.added, removed: result.removed };
    }
    return { ok: false, error: result.error };
  }

  /** Fires the plugin tab hooks when the user opens a contributed tab. */
  notifyTabActivate(pluginId: string, tabId: string, surface: string, activeAuditId: string | null): void {
    this.bus.notifyTabActivate({ pluginId, tabId, surface, activeAuditId });
  }

  /** Detaches relays when the plugin's last tab closes (§7.4). */
  notifyTabDeactivate(pluginId: string, tabId: string): void {
    this.bus.notifyTabDeactivate(pluginId, tabId);
  }

  /** Unloads every plugin frame and detaches the registry subscription. */
  dispose(): void {
    this.manager.dispose();
  }
}
