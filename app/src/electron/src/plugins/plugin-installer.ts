/**
 * Local plugin installer (FS-CRAWL-002 §6.2/§6.7, WP-12-13).
 *
 * Installs a local plugin folder into the per-user plugin directory
 * (`%APPDATA%\CrawlForge\plugins` on Windows, platform equivalents elsewhere).
 * The user picks a folder; this module validates its `plugin.json` with the
 * same insertion-point validator the startup scanner uses, refuses to
 * overwrite an existing plugin id, and copies the folder through the
 * Electron filesystem port. Nothing is downloaded (E1) and no code is
 * executed here.
 *
 * Plugin artifacts are local text files (JS entry, CSS, HTML, JSON); binary
 * assets are not part of the §6.3 contract and are skipped with a diagnostic.
 *
 * @module plugins/plugin-installer
 */

import { joinPath } from '../handshake/port-discovery';
import { FileSystemPort, ShellLogger } from '../types';
import { PLUGIN_MANIFEST_FILE, validateManifest } from './plugin-scanner';

/** Outcome of one local install attempt. */
export type PluginInstallResult =
  | { readonly ok: true; readonly pluginId: string; readonly directory: string }
  | { readonly ok: false; readonly reason: string };

/** Files copied by one install (text artifacts only), in deterministic order. */
export interface PluginInstallCopyReport {
  readonly files: readonly string[];
  readonly skipped: readonly string[];
}

/** Installs local plugin folders and resolves their on-disk locations. */
export class PluginInstaller {
  private readonly fs: FileSystemPort;
  private readonly logger: ShellLogger;

  constructor(fs: FileSystemPort, logger: ShellLogger) {
    this.fs = fs;
    this.logger = logger;
  }

  /** The directory a plugin with `pluginId` occupies under the user plugins root. */
  directoryFor(userPluginsDirectory: string, pluginId: string): string {
    return joinPath(userPluginsDirectory, pluginId);
  }

  /**
   * Validates and copies one local plugin folder. The manifest is validated
   * before any file is written; an existing plugin id is never overwritten
   * (remove it first, so the user's files stay under their control).
   */
  async install(
    sourceDirectory: string,
    userPluginsDirectory: string
  ): Promise<PluginInstallResult & { readonly copy?: PluginInstallCopyReport }> {
    const manifestPath = joinPath(sourceDirectory, PLUGIN_MANIFEST_FILE);
    let manifestText: string | null;
    try {
      manifestText = await this.fs.readTextFile(manifestPath);
    } catch (error) {
      return { ok: false, reason: `cannot read ${manifestPath}: ${errorText(error)}` };
    }
    if (manifestText === null) {
      return { ok: false, reason: `no ${PLUGIN_MANIFEST_FILE} in ${sourceDirectory}` };
    }

    let parsed: unknown;
    try {
      parsed = JSON.parse(manifestText);
    } catch {
      return { ok: false, reason: `${PLUGIN_MANIFEST_FILE} is not valid JSON` };
    }

    const validation = validateManifest(parsed);
    if (!validation.ok) {
      return { ok: false, reason: `invalid manifest: ${validation.reason}` };
    }

    const pluginId = validation.manifest.id;
    const target = this.directoryFor(userPluginsDirectory, pluginId);
    if (await this.fs.exists(target)) {
      return { ok: false, reason: `plugin "${pluginId}" is already installed at ${target}` };
    }

    const copy: { files: string[]; skipped: string[] } = { files: [], skipped: [] };
    try {
      await this.copyTree(sourceDirectory, target, '', copy);
    } catch (error) {
      return { ok: false, reason: `copy failed: ${errorText(error)}` };
    }

    this.logger.info(`Installed local plugin "${pluginId}" into ${target}.`);
    return { ok: true, pluginId, directory: target, copy: { files: [...copy.files], skipped: [...copy.skipped] } };
  }

  /** Recursively copies text artifacts; returns nothing, records the report. */
  private async copyTree(
    source: string,
    target: string,
    relative: string,
    report: { files: string[]; skipped: string[] }
  ): Promise<void> {
    await this.fs.ensureDirectory(target);
    const entries = [...(await this.fs.listDirectory(source))].sort();
    for (const entry of entries) {
      const sourcePath = joinPath(source, entry);
      const targetPath = joinPath(target, entry);
      const relativePath = relative.length === 0 ? entry : `${relative}/${entry}`;

      let text: string | null = null;
      try {
        text = await this.fs.readTextFile(sourcePath);
      } catch {
        text = null;
      }
      if (text !== null) {
        await this.fs.writeTextFile(targetPath, text);
        report.files.push(relativePath);
        continue;
      }

      try {
        await this.fs.listDirectory(sourcePath);
      } catch {
        report.skipped.push(relativePath);
        this.logger.warn(`Skipped non-text plugin artifact ${relativePath}.`);
        continue;
      }
      await this.copyTree(sourcePath, targetPath, relativePath, report);
    }
  }
}

function errorText(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}
