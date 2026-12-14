/**
 * Log analyzer data access (WP-12-11, UI-17).
 *
 * Thin typed wrappers over the five locked log routes:
 *  - `logs.import` / `logs.list` / `logs.delete` (import management);
 *  - `logs.correlation` (paged read model);
 *  - `logs.verifyDns` (the ONLY optional network action: user-triggered,
 *    explicit per-import consent, off by default).
 * Errors are values (never thrown); callers render them honestly.
 *
 * @module surfaces/logs/logsData
 */

import type { LoopbackApiClient } from '../../contracts/api/client';
import type {
  DnsVerifyRequest,
  DnsVerifyResponse,
  LogCorrelationResponse,
  LogCorrelationView,
  LogImport,
  LogImportRequest,
  LogImportStartResponse
} from '../../contracts/api/logs';

/** Listed imports plus an optional envelope/transport error. */
export interface LogsImportsResult {
  readonly imports: readonly LogImport[];
  readonly error: string | null;
}

/** Correlation page plus an optional envelope/transport error. */
export interface LogsCorrelationResult {
  readonly response: LogCorrelationResponse | null;
  readonly error: string | null;
}

/** One-line error text from an unknown thrown value. */
function errorText(error: unknown): string {
  return error instanceof Error ? error.message : 'Backend unreachable';
}

/** Lists a project's log imports (newest first), drained through pagination. */
export async function loadImports(
  api: LoopbackApiClient | null,
  projectId: string | null,
  signal?: AbortSignal
): Promise<LogsImportsResult> {
  if (!api || !projectId) {
    return { imports: [], error: api ? null : 'Backend disconnected — the log analyzer is unavailable offline.' };
  }
  const imports: LogImport[] = [];
  let offset = 0;
  for (let page = 0; page < 5000; page += 1) {
    if (signal?.aborted) return { imports, error: null };
    try {
      const envelope = await api.request('logs.list', {
        params: { id: projectId },
        query: { offset, limit: 200 },
        ...(signal ? { signal } : {})
      });
      if (envelope.error) return { imports, error: envelope.error.message };
      const batch = envelope.data ?? [];
      imports.push(...batch);
      offset += batch.length;
      const total = envelope.pagination?.total;
      if (batch.length === 0) break;
      if (typeof total === 'number' && offset >= total) break;
      if (batch.length < 200 && total === undefined) break;
    } catch (error) {
      return { imports, error: errorText(error) };
    }
  }
  return { imports, error: null };
}

/** Reads one correlation view for an audit (optionally a specific import). */
export async function loadCorrelation(
  api: LoopbackApiClient | null,
  auditId: string | null,
  view: LogCorrelationView,
  importId?: string | null,
  signal?: AbortSignal
): Promise<LogsCorrelationResult> {
  if (!api || !auditId) {
    return { response: null, error: api ? null : 'Backend disconnected — correlation is unavailable offline.' };
  }
  try {
    const envelope = await api.request('logs.correlation', {
      params: { id: auditId },
      query: { view, offset: 0, limit: 200, ...(importId ? { importId } : {}) },
      ...(signal ? { signal } : {})
    });
    if (envelope.error) return { response: null, error: envelope.error.message };
    return { response: envelope.data, error: null };
  } catch (error) {
    return { response: null, error: errorText(error) };
  }
}

/** Starts a local-file import; returns the immediate identifier or the error. */
export async function startImport(
  api: LoopbackApiClient | null,
  projectId: string | null,
  request: LogImportRequest
): Promise<{ start: LogImportStartResponse | null; error: string | null }> {
  if (!api || !projectId) {
    return { start: null, error: 'Backend disconnected — cannot start an import.' };
  }
  try {
    const envelope = await api.request('logs.import', { params: { id: projectId }, body: request });
    if (envelope.error) return { start: null, error: envelope.error.message };
    return { start: envelope.data, error: null };
  } catch (error) {
    return { start: null, error: errorText(error) };
  }
}

/** Purges one import and its aggregates; returns the error, if any. */
export async function purgeImport(api: LoopbackApiClient | null, importId: string): Promise<string | null> {
  if (!api) return 'Backend disconnected — cannot purge.';
  try {
    const envelope = await api.request('logs.delete', { params: { id: importId } });
    return envelope.error ? envelope.error.message : null;
  } catch (error) {
    return errorText(error);
  }
}

/**
 * Runs the consented DNS verification. The caller MUST collect explicit
 * consent first; this wrapper only forwards the flag and renders the verdict.
 */
export async function verifyDns(
  api: LoopbackApiClient | null,
  importId: string,
  consent: boolean
): Promise<{ response: DnsVerifyResponse | null; error: string | null }> {
  if (!api) return { response: null, error: 'Backend disconnected — cannot verify.' };
  const body: DnsVerifyRequest = { consent };
  try {
    const envelope = await api.request('logs.verifyDns', { params: { id: importId }, body });
    if (envelope.error) return { response: null, error: envelope.error.message };
    return { response: envelope.data, error: null };
  } catch (error) {
    return { response: null, error: errorText(error) };
  }
}
