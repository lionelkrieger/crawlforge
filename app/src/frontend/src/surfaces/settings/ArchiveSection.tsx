/**
 * Project archive settings section (WP-12-10 O3, CAP-L-X02; CR-033 REST rows).
 *
 * Exports the selected project as a self-contained ZIP (GET
 * `/api/projects/{id}/archive`, a non-enveloped `application/zip` download) and
 * imports a user-selected ZIP as a NEW project (POST
 * `/api/projects/archive/import`, an enveloped `{projectId, auditsImported,
 * urlsImported}` result). The archive doubles as the provider-migration
 * vehicle (§2.4): the import is explicit and confirmed, and nothing is
 * uploaded or downloaded without a user action.
 *
 * Progress is honest: the backend exposes no byte counters for either
 * operation, so the section reports the operation in flight and then the real
 * outcome — never a fabricated percentage. Mount (UI-07 vs UI-21) is WP-12-16.
 *
 * @module surfaces/settings/ArchiveSection
 */

import { useEffect, useRef, useState } from 'react';
import { Alert, Button, Group, Paper, Stack, Text, Title } from '@mantine/core';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { EntityId } from '../../contracts/common/primitives';

/** Props: the typed loopback client plus the project whose archive is exported. */
export interface ArchiveSectionProps {
  readonly api: LoopbackApiClient | null;
  /** Active project id, or null when no project is selected. */
  readonly projectId: EntityId | null;
}

/** Which long-running operation owns the busy flag. */
type Operation = 'export' | 'import' | null;

/** Result of a completed import, echoed back to the operator. */
interface ImportOutcome {
  readonly projectId: string;
  readonly auditsImported: number;
  readonly urlsImported: number;
}

/**
 * Download name for the archive. The frozen client returns the ZIP as a raw
 * `Blob` and discards the response headers (`store/apiClient.ts:147`), so the
 * backend's `Content-Disposition` filename is not observable here; the name is
 * derived from the project id, matching the backend's own naming.
 */
function archiveName(projectId: EntityId): string {
  return `crawlforge-project-${projectId}.zip`;
}

/** Pluralises a count without pulling in a formatting dependency. */
function countLabel(count: number, singular: string, plural: string): string {
  return `${count} ${count === 1 ? singular : plural}`;
}

/** UI-21 settings section: project archive export/import (CAP-L-X02). */
export function ArchiveSection({ api, projectId }: ArchiveSectionProps): React.JSX.Element {
  const [busy, setBusy] = useState<Operation>(null);
  const [status, setStatus] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<{ ok: boolean; text: string } | null>(null);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [outcome, setOutcome] = useState<ImportOutcome | null>(null);
  const fileInput = useRef<HTMLInputElement | null>(null);

  // Keep the picker control in step with state: clearing the selection (project
  // switch or completed import) also clears the DOM value, so the control never
  // displays a stale filename that would be re-imported by accident.
  useEffect(() => {
    if (!selectedFile && fileInput.current) fileInput.current.value = '';
  }, [selectedFile]);

  // Operation generation: every project switch (including A→B→A) and every
  // unmount invalidates in-flight work, so a late download/feedback can never
  // land on the new project or on an unmounted tree. The reset effect alone is
  // not enough — it clears state but cannot stop a pending promise.
  const generation = useRef(0);
  const activeProject = useRef<EntityId | null>(projectId);
  useEffect(() => {
    if (activeProject.current === projectId) return;
    activeProject.current = projectId;
    generation.current += 1;
    setBusy(null);
    setStatus(null);
    setFeedback(null);
    setSelectedFile(null);
    setConfirming(false);
    setOutcome(null);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [projectId]);

  // Unmount invalidates any work still in flight.
  useEffect(() => () => {
    generation.current += 1;
  }, []);

  /** True while this operation still owns the current project generation. */
  const isCurrent = (token: number): boolean => token === generation.current;

  /** Applies a busy change only for the generation that requested it. */
  const setBusyIfCurrent = (token: number, value: Operation): void => {
    if (isCurrent(token)) setBusy(value);
  };

  const exportArchive = async (): Promise<void> => {
    if (!api || !projectId || busy) return;
    const token = generation.current;
    setBusyIfCurrent(token, 'export');
    setStatus('Preparing the archive download…');
    setFeedback(null);
    try {
      const blob = (await api.request('projects.downloadArchive', { params: { id: projectId } })) as Blob;
      if (!isCurrent(token)) return;
      if (!(blob instanceof Blob)) throw new Error('The backend did not return an archive.');
      if (typeof URL.createObjectURL !== 'function') {
        throw new Error('This environment cannot save the downloaded archive.');
      }
      const name = archiveName(projectId);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = name;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(url);
      // The anchor click only starts a download; it cannot prove the file was
      // written, so the message states what actually happened.
      setFeedback({ ok: true, text: `Download started for ${name}.` });
      setStatus(null);
    } catch (error) {
      if (!isCurrent(token)) return;
      setFeedback({ ok: false, text: error instanceof Error ? error.message : 'The archive download failed.' });
      setStatus(null);
    } finally {
      if (isCurrent(token)) setBusy(null);
    }
  };

  const importArchive = async (): Promise<void> => {
    if (!api || !selectedFile || busy) return;
    const token = generation.current;
    setBusyIfCurrent(token, 'import');
    setStatus(`Importing ${selectedFile.name}…`);
    setFeedback(null);
    setOutcome(null);
    try {
      const response = await api.request('projects.importArchive', { body: selectedFile });
      if (!isCurrent(token)) return;
      // Envelope errors carry `error`; a missing payload is a failure too.
      if (response.error || response.data === null) {
        throw new Error(response.error?.message ?? 'The archive was not imported.');
      }
      const imported = response.data;
      setOutcome(imported);
      setFeedback({
        ok: true,
        text: `Imported ${countLabel(imported.auditsImported, 'audit', 'audits')} and ${countLabel(
          imported.urlsImported,
          'URL',
          'URLs'
        )} into the new project ${imported.projectId}.`
      });
      setSelectedFile(null);
      setConfirming(false);
      setStatus(null);
    } catch (error) {
      if (!isCurrent(token)) return;
      setFeedback({ ok: false, text: error instanceof Error ? error.message : 'The archive import failed.' });
      setStatus(null);
    } finally {
      if (isCurrent(token)) setBusy(null);
    }
  };

  const pickFile = (event: React.ChangeEvent<HTMLInputElement>): void => {
    const file = event.currentTarget.files?.[0] ?? null;
    if (!file) {
      setSelectedFile(null);
      setConfirming(false);
      return;
    }
    const isZip =
      file.type === 'application/zip' ||
      file.type === 'application/x-zip-compressed' ||
      /\.zip$/i.test(file.name);
    if (!isZip) {
      setSelectedFile(null);
      setConfirming(false);
      setFeedback({ ok: false, text: 'Choose a CrawlForge project archive (.zip).' });
      return;
    }
    setFeedback(null);
    setSelectedFile(file);
    setConfirming(false);
  };

  const exportDisabled = !api || !projectId || busy !== null;
  const importDisabled = !api || !selectedFile || busy !== null;

  return (
    <Paper withBorder p="md" data-testid="archive-section">
      <Stack gap="sm">
        <Title order={3}>Project archive</Title>
        <Text size="sm" c="dimmed">
          Export the selected project as a self-contained local ZIP, or import an archive as a new project. The same
          archive is the provider-migration vehicle: it never leaves this machine and is never transferred without
          your action.
        </Text>

        {!api ? (
          <Alert color="yellow" data-testid="archive-offline" title="Backend disconnected">
            Archive export and import need the local backend.
          </Alert>
        ) : null}

        {status ? (
          <Text size="sm" data-testid="archive-status" role="status">
            {status}
          </Text>
        ) : null}

        {feedback ? (
          <Text size="sm" data-testid={feedback.ok ? 'archive-success' : 'archive-error'} role={feedback.ok ? 'status' : 'alert'}>
            {feedback.text}
          </Text>
        ) : null}

        {outcome ? (
          <Text size="xs" c="dimmed" data-testid="archive-outcome">
            New project id {outcome.projectId}
          </Text>
        ) : null}

        <Group gap="sm" wrap="wrap">
          <Button
            size="xs"
            variant="light"
            color="signal"
            onClick={() => void exportArchive()}
            disabled={exportDisabled}
            data-testid="archive-export"
          >
            Export selected project
          </Button>
          {!projectId ? (
            <Text size="xs" c="dimmed" data-testid="archive-no-project">
              Select a project to export its archive.
            </Text>
          ) : null}
        </Group>

        <Stack gap="xs">
          <Text size="sm">Import an archive as a new project</Text>
          <input
            ref={fileInput}
            type="file"
            accept=".zip,application/zip"
            onChange={pickFile}
            disabled={!api || busy !== null}
            data-testid="archive-file"
            aria-label="Project archive file"
          />
          {selectedFile ? (
            <Text size="xs" c="dimmed" data-testid="archive-selected">
              Selected {selectedFile.name}
            </Text>
          ) : null}
          {confirming && selectedFile ? (
            <Group gap="xs" wrap="wrap">
              <Button
                size="xs"
                color="ember"
                onClick={() => void importArchive()}
                disabled={importDisabled}
                data-testid="archive-import-confirm"
              >
                Confirm import {selectedFile.name}
              </Button>
              <Button size="xs" variant="default" onClick={() => setConfirming(false)} disabled={busy !== null} data-testid="archive-import-cancel">
                Cancel import
              </Button>
            </Group>
          ) : (
            <Button
              size="xs"
              variant="light"
              color="ember"
              onClick={() => setConfirming(true)}
              disabled={importDisabled}
              data-testid="archive-import"
            >
              Choose archive to import
            </Button>
          )}
          <Text size="xs" c="dimmed">
            Importing creates a new project; the current project is left unchanged.
          </Text>
        </Stack>
      </Stack>
    </Paper>
  );
}
