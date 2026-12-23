/**
 * UI-24 recovery screen (FS-CRAWL-001 §12; CAP-A-034 interruption recovery).
 *
 * Shown automatically after repeated backend failures (the window catalog
 * deep-links `?route=recovery`). Works while the backend is down: backend
 * state arrives over the shell status push, diagnostics are listed from the
 * local recovery report when the shell bridge exposes it (G2), and retry /
 * purge / open-directory are local shell duties. No remote content, no
 * automatic transmission — the dumps stay on this machine.
 *
 * @module shell/RecoveryView
 */

import { useCallback, useEffect, useState } from 'react';
import { Badge, Button, Group, Stack, Table, Text, Title } from '@mantine/core';
import { useShell } from './ShellContext';
import { IconBug, IconFolder, IconRefresh, IconWarning, IconX } from '../theme/icons';

/** Display kind shared by the local report and the REST fallback. */
type RecoveryArtifactKind = 'log' | 'crash-dump' | 'descriptor' | 'other';

/** Local diagnostic artifact as exposed by the shell recovery report. */
interface RecoveryArtifact {
  readonly name: string;
  readonly path: string;
  readonly kind: RecoveryArtifactKind;
  readonly sizeBytes: number | null;
}

/** One UI-24 artifact row, mapped from either the local report or REST. */
interface RecoveryArtifactRow {
  /** Row identity: the REST artifact id, or the local report path. */
  readonly id: string;
  readonly name: string;
  /** Local path; present only when the local report supplied it. */
  readonly path?: string;
  readonly kind: RecoveryArtifactKind;
  readonly sizeBytes: number | null;
}

/** Maps a local shell-report artifact to its display row, preserving the path. */
function rowFromLocalArtifact(artifact: RecoveryArtifact): RecoveryArtifactRow {
  return {
    id: artifact.path,
    name: artifact.name,
    path: artifact.path,
    kind: artifact.kind,
    sizeBytes: artifact.sizeBytes
  };
}

/** Result of validating an unknown REST artifact-list payload. */
type RestArtifactParse =
  | { readonly kind: 'rows'; readonly rows: readonly RecoveryArtifactRow[] }
  | { readonly kind: 'invalid' };

/**
 * Validates a REST artifact-list payload into display rows. A successful
 * response whose payload is not a valid artifact list is reported as invalid
 * instead of being rendered as an empty list; no field is defaulted, derived
 * or fabricated. REST metadata carries no filesystem path, so none is set.
 */
function parseRestArtifacts(payload: unknown): RestArtifactParse {
  if (!Array.isArray(payload)) {
    return { kind: 'invalid' };
  }

  const seen = new Set<string>();
  const rows: RecoveryArtifactRow[] = [];
  for (const entry of payload) {
    if (typeof entry !== 'object' || entry === null) {
      return { kind: 'invalid' };
    }
    const { id, fileName, kind, sizeBytes } = entry as Record<string, unknown>;
    if (typeof id !== 'string' || id.length === 0) return { kind: 'invalid' };
    if (typeof fileName !== 'string' || fileName.length === 0) return { kind: 'invalid' };
    if (kind !== 'log' && kind !== 'minidump') return { kind: 'invalid' };
    if (typeof sizeBytes !== 'number' || !Number.isFinite(sizeBytes)) return { kind: 'invalid' };
    if (seen.has(id)) return { kind: 'invalid' };
    seen.add(id);
    rows.push({ id, name: fileName, kind: kind === 'minidump' ? 'crash-dump' : 'log', sizeBytes });
  }
  return { kind: 'rows', rows };
}

/** Aggregated recovery view model (G2 IPC shape). */
interface RecoveryReport {
  readonly backendState: string;
  readonly lastError: string | null;
  readonly consecutiveFailures: number;
  readonly artifacts: readonly RecoveryArtifact[];
}

/** Backend status pushed by the main process (existing shell channel). */
interface BackendStatus {
  readonly state: string;
  readonly lastError?: string | null;
  readonly consecutiveFailures?: number;
}

/** The subset of the preload shell bridge this surface consumes. */
interface RecoveryShellBridge {
  onBackendStatus?: (listener: (status: unknown) => void) => () => void;
  restartBackend?: () => Promise<void>;
  purgeDiagnostics?: () => Promise<number>;
  getRecoveryReport?: () => Promise<RecoveryReport | null>;
  openDiagnosticsDirectory?: () => Promise<void> | void;
}

declare global {
  interface Window {
    crawlForgeShell?: RecoveryShellBridge;
  }
}

/** Reads the shell bridge once, tolerating an absent preload (tests/offline). */
function shellBridge(): RecoveryShellBridge {
  return typeof window !== 'undefined' ? (window.crawlForgeShell ?? {}) : {};
}

/** The UI-24 recovery screen. */
export function RecoveryView() {
  const { services } = useShell();
  const [status, setStatus] = useState<BackendStatus | null>(null);
  const [artifacts, setArtifacts] = useState<readonly RecoveryArtifactRow[]>([]);
  const [loadNotice, setLoadNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);

  const loadArtifacts = useCallback(async () => {
    const bridge = shellBridge();
    if (bridge.getRecoveryReport) {
      try {
        const report = await bridge.getRecoveryReport();
        if (report) {
          setArtifacts(report.artifacts.map(rowFromLocalArtifact));
          setLoadNotice(null);
          setStatus((current) => current ?? {
            state: report.backendState,
            lastError: report.lastError,
            consecutiveFailures: report.consecutiveFailures
          });
          return;
        }
      } catch {
        // Fall through to the REST path / empty state.
      }
    }

    if (services.api) {
      try {
        const envelope = await services.api.request('diagnostics.listArtifacts', { query: {} });
        if (!envelope.error) {
          const parsed = parseRestArtifacts(envelope.data);
          if (parsed.kind === 'invalid') {
            setArtifacts([]);
            setLoadNotice('The local backend returned an unreadable diagnostic artifact list.');
            return;
          }
          setArtifacts(parsed.rows);
          setLoadNotice(null);
          return;
        }
        // A backend error envelope is not a malformed success; keep the
        // existing empty/offline presentation.
        setArtifacts([]);
        setLoadNotice(null);
        return;
      } catch {
        // Backend offline — the local report is the authoritative source.
        setArtifacts([]);
        setLoadNotice(null);
        return;
      }
    }

    setArtifacts([]);
    setLoadNotice(null);
  }, [services.api]);

  useEffect(() => {
    const bridge = shellBridge();
    const unsubscribe = bridge.onBackendStatus?.((raw) => setStatus(raw as BackendStatus));
    void loadArtifacts();
    return unsubscribe;
  }, [loadArtifacts]);

  const retry = useCallback(async () => {
    setBusy(true);
    setFeedback(null);
    try {
      await shellBridge().restartBackend?.();
      setFeedback('Backend retry requested — this window will hand off to the hub when it is ready.');
      await loadArtifacts();
    } catch {
      setFeedback('Retry failed. The backend still cannot start.');
    } finally {
      setBusy(false);
    }
  }, [loadArtifacts]);

  const purge = useCallback(async () => {
    setBusy(true);
    setFeedback(null);
    try {
      const purged = (await shellBridge().purgeDiagnostics?.()) ?? 0;
      setFeedback(`Purged ${purged} local diagnostic artifact${purged === 1 ? '' : 's'}. Nothing was transmitted.`);
      await loadArtifacts();
    } catch {
      setFeedback('Purge failed — artifacts remain local.');
    } finally {
      setBusy(false);
    }
  }, [loadArtifacts]);

  const openDirectory = useCallback(() => {
    void shellBridge().openDiagnosticsDirectory?.();
  }, []);

  const state = status?.state ?? 'recovering';
  const failures = status?.consecutiveFailures ?? 0;

  return (
    <Stack gap="md" data-testid="recovery-view">
      <Group gap="sm">
        <IconBug size={22} color="var(--cf-danger)" />
        <Title order={3}>Backend recovery</Title>
        <Badge color={state === 'ready' ? 'green' : 'red'} variant="light" data-testid="recovery-state">
          {state}
        </Badge>
      </Group>

      <Text size="sm" c="dimmed">
        CrawlForge could not start its local backend after {failures} consecutive attempt
        {failures === 1 ? '' : 's'}. Your projects and crawl data are untouched on this machine.
      </Text>

      {status?.lastError ? (
        <Text size="sm" c="var(--cf-danger)" data-testid="recovery-last-error" ff="monospace">
          {status.lastError}
        </Text>
      ) : null}

      <Group gap="sm">
        <Button
          leftSection={<IconRefresh size={14} />}
          onClick={() => void retry()}
          loading={busy}
          data-testid="recovery-retry"
        >
          Retry startup
        </Button>
        <Button
          leftSection={<IconFolder size={14} />}
          variant="light"
          onClick={openDirectory}
          data-testid="recovery-open-directory"
        >
          Open diagnostics folder
        </Button>
        <Button
          leftSection={<IconX size={14} />}
          color="red"
          variant="light"
          onClick={() => void purge()}
          loading={busy}
          data-testid="recovery-purge"
        >
          Purge diagnostics
        </Button>
      </Group>

      {feedback ? (
        <Text size="sm" c="dimmed" data-testid="recovery-feedback">
          {feedback}
        </Text>
      ) : null}

      <Table verticalSpacing={4} data-testid="recovery-artifacts">
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Kind</Table.Th>
            <Table.Th>Artifact</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {loadNotice ? (
            <Table.Tr>
              <Table.Td>
                <Text size="sm" c="var(--cf-warning)" data-testid="recovery-load-notice">
                  {loadNotice}
                </Text>
              </Table.Td>
            </Table.Tr>
          ) : artifacts.length === 0 ? (
            <Table.Tr>
              <Table.Td>
                <Text size="sm" c="dimmed">
                  No local diagnostic artifacts. Dumps and logs are written here only if a crash or
                  structured logging produced them.
                </Text>
              </Table.Td>
            </Table.Tr>
          ) : (
            artifacts.map((artifact) => (
              <Table.Tr key={artifact.id}>
                <Table.Td>
                  <Badge
                    size="xs"
                    variant="light"
                    color={artifact.kind === 'crash-dump' ? 'red' : artifact.kind === 'log' ? 'steel' : 'gray'}
                  >
                    {artifact.kind}
                  </Badge>
                </Table.Td>
                <Table.Td>
                  <Text size="xs" ff="monospace">
                    {artifact.name}
                  </Text>
                  {artifact.path ? (
                    <Text size="xs" c="dimmed" ff="monospace" data-testid="recovery-artifact-path">
                      {artifact.path}
                    </Text>
                  ) : null}
                </Table.Td>
              </Table.Tr>
            ))
          )}
        </Table.Tbody>
      </Table>

      <Group gap="xs">
        <IconWarning size={14} color="var(--cf-warning)" />
        <Text size="xs" c="dimmed">
          Diagnostics are local-only: structured logs and native minidumps stay on this machine and
          are never transmitted automatically.
        </Text>
      </Group>
    </Stack>
  );
}
