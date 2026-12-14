/**
 * Log File Analyzer surface (WP-12-11, UI-17; FS-CRAWL-002 §11.9;
 * CAP-H-X05).
 *
 * Import manager (local file path + format auto-detect/override, progress
 * counters from the hub-fed import list, purge, per-import DNS consent) and
 * the three §11.5 correlation tabs (true orphans / budget waste / uncrawled
 * indexable) over the paged read model, virtualized through the accepted grid.
 *
 * Clean-room (E8): parsing, classification and correlation are fully offline.
 * DNS verification is the only optional network action: user-triggered, off by
 * default, explicit per-import consent, system resolver only, results local.
 *
 * @module surfaces/logs/LogsSurface
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import {
  Alert,
  Badge,
  Button,
  Checkbox,
  Group,
  Modal,
  Paper,
  Select,
  Stack,
  Table,
  Tabs,
  Text,
  TextInput,
  Title
} from '@mantine/core';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { DnsVerifyResponse, LogCorrelationResponse, LogCorrelationRow, LogCorrelationView, LogImport } from '../../contracts/api/logs';
import type { ChartRendererFactory } from '../../charts/chartPorts';
import { EChart } from '../../charts/EChart';
import { histogramOption } from '../../charts/chartTransforms';
import { GRID_PAGE_SIZE, type GridDataSource, type GridFetchResult } from '../../grid/types';
import type { QueryFieldDef } from '../../grid/queryBuilder';
import { useGridEngine } from '../../grid/useGridEngine';
import { DataGrid } from '../../grid/DataGrid';
import { makeColumn } from '../explorers/columnUtils';
import { Badge as ToneBadge, NumberCell, TimestampCell, UrlCell } from '../explorers/cells';
import { LogIntelligencePanel } from '../dashboards/IntelligenceDashboards';
import { loadCorrelation, loadImports, purgeImport, startImport, verifyDns } from './logsData';
import {
  CORRELATION_TABS,
  formatCounters,
  hitDistribution,
  importStateTone,
  summaryChips,
  timelineFromRows
} from './logsModel';
import '../explorers/explorers.css';

/** Props for the log analyzer surface. */
export interface LogsSurfaceProps {
  readonly api: LoopbackApiClient | null;
  readonly projectId: string | null;
  /** Active audit for correlation; omitted hides the correlation tabs. */
  readonly auditId?: string | null;
  /** Drill-down handoff to the URL detail view. */
  readonly onOpenUrl?: (urlId: string) => void;
  /** Renderer port for charts (tests inject a mock; default = real canvas). */
  readonly chartFactory?: ChartRendererFactory;
  readonly height?: number;
}

/** Stable empty query-field list (grid cache identity). */
const NO_QUERY_FIELDS: readonly QueryFieldDef[] = [];

/** Stable empty row array: a fresh `[]` each render would re-sign the grid cache forever. */
const EMPTY_ROWS: readonly LogCorrelationRow[] = [];

/** Format choices accepted by the import route (auto = omit the override). */
const FORMAT_OPTIONS = [
  { value: 'auto', label: 'Auto-detect' },
  { value: 'combined', label: 'Apache / Nginx combined' },
  { value: 'common', label: 'Apache / Nginx common' },
  { value: 'w3c', label: 'IIS W3C' },
  { value: 'cloudflare', label: 'Cloudflare export' },
  { value: 'custom', label: 'Custom mapping' }
] as const;

/** Correlation columns over the locked wire row. */
function correlationColumns() {
  return [
    makeColumn<LogCorrelationRow, string>('url', 'Logged URL', (row) => row.url, {
      size: 340,
      cell: (value) => <UrlCell url={value} />
    }),
    makeColumn<LogCorrelationRow, string | null>('canonicalUrl', 'Crawl canonical', (row) => row.canonicalUrl, {
      size: 320,
      cell: (value) => <UrlCell url={value} muted />
    }),
    makeColumn<LogCorrelationRow, string | null>('urlId', 'Crawl match', (row) => row.urlId, {
      size: 160,
      cell: (value) => (value ? <Text size="xs" ff="monospace">{value}</Text> : <ToneBadge tone="warning">no match</ToneBadge>)
    }),
    makeColumn<LogCorrelationRow, number>('hits', 'Hits', (row) => row.hits, {
      size: 90,
      meta: { numeric: true },
      cell: (value) => <NumberCell value={value} />
    }),
    makeColumn<LogCorrelationRow, number>('botHits', 'Bot hits', (row) => row.botHits, {
      size: 100,
      meta: { numeric: true },
      cell: (value) => <NumberCell value={value} />
    }),
    makeColumn<LogCorrelationRow, string | null>('lastSeen', 'Last seen', (row) => row.lastSeen, {
      size: 160,
      cell: (value) => <TimestampCell value={value} />
    })
  ];
}

/** The UI-17 log analyzer surface. */
export function LogsSurface({ api, projectId, auditId, onOpenUrl, chartFactory, height = 420 }: LogsSurfaceProps) {
  const [imports, setImports] = useState<readonly LogImport[]>([]);
  const [importsError, setImportsError] = useState<string | null>(null);
  const [selectedImportId, setSelectedImportId] = useState<string | null>(null);
  const [tab, setTab] = useState<LogCorrelationView>('orphans');
  const [correlation, setCorrelation] = useState<LogCorrelationResponse | null>(null);
  const [correlationError, setCorrelationError] = useState<string | null>(null);

  const [filePath, setFilePath] = useState('');
  const [format, setFormat] = useState<string>('auto');
  const [busy, setBusy] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const [purgeTarget, setPurgeTarget] = useState<LogImport | null>(null);
  const [dnsTarget, setDnsTarget] = useState<LogImport | null>(null);
  const [dnsConsent, setDnsConsent] = useState(false);
  const [dnsResult, setDnsResult] = useState<DnsVerifyResponse | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void (async () => {
      const loaded = await loadImports(api, projectId, controller.signal);
      if (controller.signal.aborted) return;
      setImports(loaded.imports);
      setImportsError(loaded.error);
      setSelectedImportId((current) => {
        if (current && loaded.imports.some((item) => item.id === current)) return current;
        return loaded.imports[0]?.id ?? null;
      });
    })();
    return () => controller.abort();
  }, [api, projectId, reloadKey]);

  useEffect(() => {
    if (!auditId) {
      setCorrelation(null);
      setCorrelationError(null);
      return;
    }
    const controller = new AbortController();
    void (async () => {
      const loaded = await loadCorrelation(api, auditId, tab, selectedImportId, controller.signal);
      if (controller.signal.aborted) return;
      setCorrelation(loaded.response);
      setCorrelationError(loaded.error);
    })();
    return () => controller.abort();
  }, [api, auditId, tab, selectedImportId, reloadKey]);

  const rows = correlation?.rows ?? EMPTY_ROWS;
  const columns = useMemo(() => correlationColumns(), []);
  const rowsRef = useRef<readonly LogCorrelationRow[]>([]);
  rowsRef.current = rows;
  const source = useMemo<GridDataSource<LogCorrelationRow>>(
    () => ({
      sourceKey: 'logs-correlation',
      async fetchPage(query): Promise<GridFetchResult<LogCorrelationRow>> {
        const all = rowsRef.current;
        const offset = query.offset ?? 0;
        const limit = query.limit ?? GRID_PAGE_SIZE;
        return {
          ok: true,
          page: { offset, limit, total: all.length, rows: all.slice(offset, offset + limit), fetchedAt: Date.now() }
        };
      }
    }),
    []
  );
  const engine = useGridEngine<LogCorrelationRow>({
    source,
    columns,
    rowKey: (row) => `${row.url}|${row.canonicalUrl ?? ''}`,
    queryFields: NO_QUERY_FIELDS,
    explorerId: 'logs-correlation',
    onActivateRow: (row) => row.urlId && onOpenUrl?.(row.urlId)
  });
  const refresh = engine.refresh;
  useEffect(() => {
    refresh();
  }, [rows, refresh]);

  const handleImport = async () => {
    if (!filePath.trim()) {
      setActionError('Enter the path of a local log file first.');
      return;
    }
    setBusy('import');
    setActionError(null);
    setNotice(null);
    const result = await startImport(api, projectId, {
      filePath: filePath.trim(),
      ...(format === 'auto' ? {} : { format })
    });
    setBusy(null);
    if (result.error) {
      setActionError(result.error);
      return;
    }
    setNotice(`Import ${result.start?.importId ?? ''} ${result.start?.state ?? 'queued'}. Progress streams over the hub.`);
    setFilePath('');
    setReloadKey((key) => key + 1);
  };

  const handlePurge = async () => {
    if (!purgeTarget) return;
    setBusy('purge');
    setActionError(null);
    const error = await purgeImport(api, purgeTarget.id);
    setBusy(null);
    setPurgeTarget(null);
    if (error) {
      setActionError(error);
      return;
    }
    setNotice('Import purged with its aggregates.');
    setReloadKey((key) => key + 1);
  };

  const handleVerifyDns = async () => {
    if (!dnsTarget) return;
    setBusy('dns');
    setActionError(null);
    const result = await verifyDns(api, dnsTarget.id, dnsConsent);
    setBusy(null);
    if (result.error) {
      setActionError(result.error);
      return;
    }
    setDnsResult(result.response);
  };

  if (!api) {
    return (
      <div className="cf-explorer-empty" data-testid="logs-offline">
        Backend disconnected — the log analyzer is unavailable offline.
      </div>
    );
  }

  return (
    <Stack gap="md" data-testid="logs-surface">
      <div>
        <Title order={4}>Log file analyzer</Title>
        <Text size="sm" c="dimmed">
          Offline import and correlation of local server logs. Nothing leaves this machine; DNS bot verification is
          optional, consented per import, and off by default.
        </Text>
      </div>

      <Paper withBorder p="sm" data-testid="logs-import-form">
        <Stack gap="xs">
          <Group align="flex-end" gap="xs" wrap="wrap">
            <TextInput
              label="Local log file"
              placeholder="C:\logs\access.log or access.log.gz"
              value={filePath}
              onChange={(event) => setFilePath(event.currentTarget.value)}
              data-testid="logs-file-path"
              style={{ flex: '1 1 320px' }}
            />
            <Select
              label="Format"
              data={[...FORMAT_OPTIONS]}
              value={format}
              onChange={(value) => setFormat(value ?? 'auto')}
              allowDeselect={false}
              data-testid="logs-format"
              style={{ width: 220 }}
            />
            <Button
              color="ember"
              onClick={() => void handleImport()}
              loading={busy === 'import'}
              disabled={!projectId}
              data-testid="logs-import"
            >
              Import
            </Button>
            <Button variant="light" onClick={() => setReloadKey((key) => key + 1)} data-testid="logs-refresh">
              Refresh
            </Button>
          </Group>
          <Text size="xs" c="dimmed">
            Plain or gzip files are streamed with bounded memory. Malformed lines are counted and skipped.
          </Text>
          {!projectId ? <Text size="xs" c="dimmed">Open a project to import logs.</Text> : null}
          {notice ? <Alert color="green" data-testid="logs-notice">{notice}</Alert> : null}
          {actionError ? <Alert color="red" data-testid="logs-action-error">{actionError}</Alert> : null}
          {importsError ? <Alert color="red" data-testid="logs-imports-error">{importsError}</Alert> : null}
        </Stack>
      </Paper>

      <Stack gap="xs">
        <Group justify="space-between">
          <Text fw={600} size="sm">Imports</Text>
          <Text size="xs" c="dimmed" data-testid="logs-imports-count">{imports.length} import{imports.length === 1 ? '' : 's'}</Text>
        </Group>
        {imports.length === 0 ? (
          <div className="cf-explorer-empty" data-testid="logs-imports-empty">
            No imports yet. Choose a local log file above to start one.
          </div>
        ) : (
          <Table verticalSpacing={6} data-testid="logs-imports-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>File</Table.Th>
                <Table.Th>Format</Table.Th>
                <Table.Th>State</Table.Th>
                <Table.Th>Counters</Table.Th>
                <Table.Th>Started</Table.Th>
                <Table.Th>Completed</Table.Th>
                <Table.Th>DNS</Table.Th>
                <Table.Th aria-label="Actions" />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {imports.map((item) => (
                <Table.Tr
                  key={item.id}
                  data-testid={`logs-import-row-${item.id}`}
                  data-selected={selectedImportId === item.id}
                  style={{ cursor: 'pointer' }}
                  onClick={() => setSelectedImportId(item.id)}
                >
                  <Table.Td><Text size="xs" ff="monospace">{item.fileName}</Text></Table.Td>
                  <Table.Td><Text size="xs">{item.format ?? 'auto'}</Text></Table.Td>
                  <Table.Td>
                    <Badge color={importStateTone(item.state)} variant="light" data-testid={`logs-import-state-${item.id}`}>
                      {item.state}
                    </Badge>
                  </Table.Td>
                  <Table.Td><Text size="xs" c="dimmed">{formatCounters(item.counters)}</Text></Table.Td>
                  <Table.Td><TimestampCell value={item.startedAt} /></Table.Td>
                  <Table.Td><TimestampCell value={item.completedAt} /></Table.Td>
                  <Table.Td>
                    <Text size="xs" c="dimmed" data-testid={`logs-import-dns-${item.id}`}>
                      {item.dnsVerificationConsented ? 'consented' : 'off'}
                    </Text>
                  </Table.Td>
                  <Table.Td>
                    <Group gap={4} wrap="nowrap">
                      <Button
                        size="compact-xs"
                        variant="light"
                        onClick={(event) => {
                          event.stopPropagation();
                          setDnsConsent(false);
                          setDnsResult(null);
                          setDnsTarget(item);
                        }}
                        data-testid={`logs-verify-dns-${item.id}`}
                      >
                        Verify DNS
                      </Button>
                      <Button
                        size="compact-xs"
                        variant="subtle"
                        color="red"
                        onClick={(event) => {
                          event.stopPropagation();
                          setPurgeTarget(item);
                        }}
                        data-testid={`logs-purge-${item.id}`}
                      >
                        Purge
                      </Button>
                    </Group>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
      </Stack>

      {auditId ? (
        <Stack gap="xs">
          <Group justify="space-between" align="flex-end">
            <Text fw={600} size="sm">Crawl-vs-log correlation</Text>
            <Text size="xs" c="dimmed" data-testid="logs-correlation-import">
              {selectedImportId ? `import ${selectedImportId}` : 'latest import'}
            </Text>
          </Group>
          <Tabs
            value={tab}
            onChange={(value) => {
              const next = CORRELATION_TABS.find((candidate) => candidate.id === value);
              if (next) setTab(next.id);
            }}
            data-testid="logs-correlation-tabs"
          >
            <Tabs.List>
              {CORRELATION_TABS.map((candidate) => (
                <Tabs.Tab key={candidate.id} value={candidate.id} data-testid={`logs-tab-${candidate.id}`}>
                  {candidate.label}
                </Tabs.Tab>
              ))}
            </Tabs.List>
            {CORRELATION_TABS.map((candidate) => (
              <Tabs.Panel key={candidate.id} value={candidate.id} pt="xs">
                <Text size="xs" c="dimmed">{candidate.description}</Text>
              </Tabs.Panel>
            ))}
          </Tabs>

          <Group gap="md" wrap="wrap">
            {summaryChips(correlation?.summary).map((chip) => (
              <span key={chip.label} className="cf-explorer-count" data-testid={`logs-summary-${chip.label.toLowerCase().replaceAll(' ', '-')}`}>
                {chip.label}: {chip.value}
              </span>
            ))}
            {correlationError ? <span className="cf-explorer-error" data-testid="logs-correlation-error">{correlationError}</span> : null}
          </Group>

          {correlation ? (
            <LogIntelligencePanel
              correlation={correlation.summary}
              botCounts={null}
              timeline={timelineFromRows(correlation.rows)}
              factory={chartFactory}
            />
          ) : null}

          {correlation && correlation.rows.length > 0 ? (
            <EChart
              factory={chartFactory}
              option={histogramOption(hitDistribution(correlation.rows), 'Hit distribution', 'rows')}
              ariaLabel="Log hit-count distribution"
              exportName="log-hit-distribution"
              height={220}
            />
          ) : null}

          {correlation && correlation.rows.length === 0 && !correlationError ? (
            <div className="cf-explorer-empty" data-testid="logs-correlation-empty">
              No rows for this view. Import a log for this project and pick a window that covers the audit.
            </div>
          ) : null}

          <DataGrid
            engine={engine}
            label="Log correlation rows"
            onActivateRow={(row) => row.urlId && onOpenUrl?.(row.urlId)}
            height={height}
          />
        </Stack>
      ) : (
        <Text size="xs" c="dimmed" data-testid="logs-no-audit">
          Select an audit to correlate imported logs with crawl coverage.
        </Text>
      )}

      <Modal opened={purgeTarget !== null} onClose={() => setPurgeTarget(null)} title="Purge log import?" data-testid="logs-purge-modal">
        <Stack gap="sm">
          <Text size="sm">
            Purging <Text span ff="monospace">{purgeTarget?.fileName}</Text> removes the import and all of its URL
            aggregates transactionally. Correlation rows for this import disappear.
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setPurgeTarget(null)}>Cancel</Button>
            <Button color="red" loading={busy === 'purge'} onClick={() => void handlePurge()} data-testid="logs-purge-confirm">
              Purge import
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal
        opened={dnsTarget !== null}
        onClose={() => setDnsTarget(null)}
        title="DNS bot verification"
        data-testid="logs-dns-modal"
      >
        <Stack gap="sm">
          <Text size="sm">
            This is the only optional network action in the log analyzer. With your consent, a bounded sample (up to 20)
            of the bot IP addresses recorded for import <Text span ff="monospace">{dnsTarget?.id}</Text> will be
            reverse-resolved and then forward-resolved using this machine&apos;s configured DNS resolver. Results are
            stored locally with the import. Nothing is sent without this consent, and cancelling sends nothing.
          </Text>
          <Checkbox
            checked={dnsConsent}
            onChange={(event) => setDnsConsent(event.currentTarget.checked)}
            label="I consent to DNS queries for this import"
            data-testid="logs-dns-consent"
          />
          {dnsResult ? (
            <Alert color={dnsResult.started ? 'green' : 'gray'} data-testid="logs-dns-result">
              {dnsResult.message ?? (dnsResult.started ? 'Verification started.' : 'Nothing was sent.')}
            </Alert>
          ) : null}
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setDnsTarget(null)}>Close</Button>
            <Button
              color="ember"
              disabled={!dnsConsent}
              loading={busy === 'dns'}
              onClick={() => void handleVerifyDns()}
              data-testid="logs-dns-submit"
            >
              Verify DNS
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
