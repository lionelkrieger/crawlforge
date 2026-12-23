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

/** Local diagnostic artifact as exposed by the shell recovery report. */
interface RecoveryArtifact {
  readonly name: string;
  readonly path: string;
  readonly kind: 'log' | 'crash-dump' | 'descriptor' | 'other';
  readonly sizeBytes: number | null;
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
  const [artifacts, setArtifacts] = useState<readonly RecoveryArtifact[]>([]);
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);

  const loadArtifacts = useCallback(async () => {
    const bridge = shellBridge();
    if (bridge.getRecoveryReport) {
      try {
        const report = await bridge.getRecoveryReport();
        if (report) {
          setArtifacts(report.artifacts);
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
        if (!envelope.error && envelope.data) {
          const rows = (envelope.data as readonly (RecoveryArtifact & { fileName?: string })[]).map((row) => ({
            name: row.name ?? row.fileName ?? 'artifact',
            path: row.path,
            kind: row.kind,
            sizeBytes: row.sizeBytes
          }));
          setArtifacts(rows);
          return;
        }
      } catch {
        // Backend offline — the local report is the authoritative source.
      }
    }

    setArtifacts([]);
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
          {artifacts.length === 0 ? (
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
              <Table.Tr key={artifact.path}>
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
                  <Text size="xs" c="dimmed" ff="monospace">
                    {artifact.path}
                  </Text>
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
