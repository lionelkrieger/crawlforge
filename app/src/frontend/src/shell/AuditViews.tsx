/**
 * Audit workspace views: the audit list and the active-audit report frame.
 * The report frame renders LIVE hub telemetry (counters, throughput, ETA,
 * host-throttle AIMD state, WAF aggregates, matrix/embedding/log-import
 * progress) and real lifecycle controls (pause/resume/cancel). Detailed
 * grids/charts arrive with the sibling report workpieces and mount into
 * this frame's secondary pane.
 *
 * @module shell/AuditViews
 */

import { useCallback, useEffect, useState } from 'react';
import {
  Badge,
  Button,
  Group,
  Paper,
  Progress,
  SimpleGrid,
  Stack,
  Table,
  Text,
  Title
} from '@mantine/core';
import { useShell, useStoreSelector } from './ShellContext';
import { ListPager } from './ListPager';
import { useLiveProgress } from '../store/liveProgress';
import type { CaptureModeWire } from '../contracts/api/vocabulary';
import { selectActiveAudit, selectAudits, selectAuditsPage, selectHostStates } from '../store/selectors';
import { STATE_COLORS } from './HubDashboard';
import { formatMs } from './format';
import {
  IconSpider,
  IconPlay,
  IconPause,
  IconStop,
  IconGauge,
  IconShield,
  IconLink,
  IconDatabase
} from '../theme/icons';
import { formatBytes, formatCount, formatDuration, formatRate, formatDateTime } from './format';
import { ReportDashboard } from '../surfaces/dashboards/ReportDashboard';
import { IssueExplorer } from '../surfaces/explorers/issues/IssueExplorer';
import { UrlExplorer } from '../surfaces/explorers/urls/UrlExplorer';
import { CaptureModeIndicator, RenderedComparisonSurface } from '../surfaces/explorers/rendered';
import { NavigationInventoryPanel, SiteTypeFindingsPanel, loadNavigationInventory } from '../surfaces/sitetypes';
import { AccessibilitySurface, PerformanceSurface } from '../surfaces/specialist';
import { SpecialistContentHub } from '../surfaces/specialist/content';
import { AuditComparisonSurface } from '../surfaces/comparison';
import { VisualizationSurface } from '../surfaces/dashboards/VisualizationSurface';
import type { Finding, NavigationInventoryRow } from '../contracts/api/audits';
import { ExportDialog } from '../surfaces/export/ExportDialog';
import { applyChartCrossFilter, selectionToFindingQuery, type ChartSelection } from '../charts/crossFilter';
import { SegmentPicker } from './SegmentPicker';
import type { Segment } from '../contracts/api/segments';

/** Report workspace panes (WP-09-11 mounting; exact nav labels per UI map).
 * WP-11-05 G adds the standalone UI-12 navigation-inventory and UI-16
 * analytics-and-tagging specialist panes (D-028 R11: no ExplorerId change). */
type ReportPane =
  | 'dashboard'
  | 'issues'
  | 'urls'
  | 'rendered'
  | 'accessibility'
  | 'performance'
  | 'navigation'
  | 'analytics'
  | 'content'
  | 'comparison'
  | 'visualization';

/** Lifecycle control for the active audit (real API calls). */
function LifecycleControls({ auditId, state }: { auditId: string; state: string }) {
  const { services } = useShell();
  const [pending, setPending] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const act = useCallback(
    async (route: 'audits.pause' | 'audits.resume' | 'audits.cancel', label: string) => {
      if (!services.api) return;
      setPending(label);
      setError(null);
      try {
        const envelope = await services.api.request(route, { params: { id: auditId } });
        if (envelope.error) {
          setError(envelope.error.message);
        } else {
          await services.actions.loadAudits();
        }
      } catch {
        setError('Transport failure.');
      } finally {
        setPending(null);
      }
    },
    [services, auditId]
  );

  return (
    <Group gap={6}>
      {state === 'running' ? (
        <Button size="compact-xs" variant="light" color="yellow" leftSection={<IconPause size={12} />} loading={pending === 'pause'} onClick={() => void act('audits.pause', 'pause')} data-testid="audit-pause">
          Pause
        </Button>
      ) : null}
      {state === 'paused' ? (
        <Button size="compact-xs" variant="light" color="signal" leftSection={<IconPlay size={12} />} loading={pending === 'resume'} onClick={() => void act('audits.resume', 'resume')} data-testid="audit-resume">
          Resume
        </Button>
      ) : null}
      {state === 'running' || state === 'paused' || state === 'queued' ? (
        <Button size="compact-xs" variant="light" color="red" leftSection={<IconStop size={12} />} loading={pending === 'cancel'} onClick={() => void act('audits.cancel', 'cancel')} data-testid="audit-cancel">
          Cancel
        </Button>
      ) : null}
      {error ? <Text size="xs" c="var(--cf-danger)">{error}</Text> : null}
    </Group>
  );
}

/** The audits list view. */
export function AuditsView() {
  const { navigation, services } = useShell();
  const audits = useStoreSelector(selectAudits);
  const auditsPage = useStoreSelector(selectAuditsPage);

  // The store keeps ONE list window, so refresh it on mount: a run started
  // after the shell bootstrap would otherwise not be in the list. Ordering
  // (newest first) is the store's default for this list.
  useEffect(() => {
    void services.actions.loadAudits();
  }, [services]);

  return (
    <Stack gap="md" data-testid="audits-view">
      <div>
        <Title order={3}>Audits</Title>
        <Text size="sm" c="dimmed">Crawl runs · live counters stream over the hub (≤1/s).</Text>
      </div>
      {audits.length === 0 ? (
        <Paper withBorder p="xl">
          <Text size="sm" c="dimmed" ta="center">
            No audits yet. Start one from a project configuration; progress, findings, and host
            throttle state stream here in real time.
          </Text>
        </Paper>
      ) : (
        <Paper withBorder p="md">
          <Table.ScrollContainer minWidth={720}>
            <Table verticalSpacing={8}>
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>ID</Table.Th>
                  <Table.Th>State</Table.Th>
                  <Table.Th>Phase</Table.Th>
                  <Table.Th>Fetched</Table.Th>
                  <Table.Th>Errors</Table.Th>
                  <Table.Th>Started</Table.Th>
                  <Table.Th />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {audits.map((audit) => (
                  <Table.Tr key={audit.id}>
                    <Table.Td><Text ff="monospace" size="sm" fw={600}>{audit.id}</Text></Table.Td>
                    <Table.Td><Badge size="sm" variant="light" color={STATE_COLORS[audit.state] ?? 'steel'}>{audit.state}</Badge></Table.Td>
                    <Table.Td><Text size="sm" c="dimmed">{audit.phase}</Text></Table.Td>
                    <Table.Td className="cf-compact-delta">{formatCount(audit.counters.fetched)}</Table.Td>
                    <Table.Td className="cf-compact-delta">{formatCount(audit.counters.error)}</Table.Td>
                    <Table.Td><Text size="xs" c="dimmed">{formatDateTime(audit.startedAt)}</Text></Table.Td>
                    <Table.Td>
                      <Button size="compact-xs" variant="subtle" color="signal" onClick={() => navigation.openAudit(audit.id)} data-testid={`open-audit-${audit.id}`}>
                        Open report
                      </Button>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Paper>
      )}
      <ListPager id="audits" page={auditsPage} onPage={(offset) => void services.actions.loadAudits({ offset })} />
    </Stack>
  );
}

/** The active-audit report frame with live telemetry. */
export function ReportView() {
  const { services, navigation } = useShell();
  const audit = useStoreSelector(selectActiveAudit);
  const hosts = useStoreSelector(selectHostStates);
  const crawl = useLiveProgress(services.live, (state) =>
    audit ? state.crawlByAudit[audit.id] : undefined
  );
  const wafCounts = useLiveProgress(services.live, (state) =>
    audit ? state.wafCountsByAudit[audit.id] : undefined
  );
  const matrix = useLiveProgress(services.live, (state) =>
    audit ? state.matrixByAudit[audit.id] : undefined
  );
  const embedding = useLiveProgress(services.live, (state) =>
    audit ? state.embeddingByAudit[audit.id] : undefined
  );
  // WP-09-11: the report workspace mounts the accepted report surfaces; the
  // suppression handoff bumps the dashboard refresh key, chart cross-filters
  // drive the accepted store loaders and switch to the matching explorer.
  const [pane, setPane] = useState<ReportPane>('dashboard');
  const [refreshKey, setRefreshKey] = useState(0);
  const [exportOpen, setExportOpen] = useState(false);
  const [openUrlId, setOpenUrlId] = useState<string | null>(null);
  const [openUrlKey, setOpenUrlKey] = useState(0);
  // UI-10 capture mode: undefined = configuration not loaded (loading or the
  // read failed) → NO indicator at all; null/known mode = loaded (below).
  const [captureMode, setCaptureMode] = useState<CaptureModeWire | null | undefined>(undefined);
  // UI-06 segment picker (WP-12-18): the selected segment's rule tree is
  // applied client-side by the mounted report surfaces.
  const [segment, setSegment] = useState<Segment | null>(null);

  // UI-16 drill-down (WP-10-04 mounting): hand the URL to the urls pane, which
  // opens its detail drawer through the same openDetail mechanism as row
  // activation (UrlExplorer openUrlId). The key token lets the same URL id be
  // requested again (e.g. re-activating the same comparison row).
  const openUrl = useCallback((urlId: string) => {
    setOpenUrlId(urlId);
    setOpenUrlKey((key) => key + 1);
    setPane('urls');
  }, []);

  // UI-10 (WP-10-03/WP-10-04): the run's capture mode. The audit wire carries
  // no configuration snapshot, so this reads the CURRENT capture mode of the
  // audit's configuration (locked `configurations.get`) — NOT a frozen
  // snapshot of the mode the run started with. The indicator renders only once
  // the configuration has loaded; while loading or when the read fails it
  // renders nothing, never a possibly-wrong mode. No contract fields added.
  const configurationId = audit?.configurationId ?? null;
  useEffect(() => {
    const api = services.api;
    if (!api || !configurationId) {
      setCaptureMode(undefined);
      return;
    }
    const controller = new AbortController();
    setCaptureMode(undefined);
    void (async () => {
      try {
        const envelope = await api.request('configurations.get', {
          params: { id: configurationId },
          signal: controller.signal
        });
        if (controller.signal.aborted) return;
        if (envelope.error || !envelope.data) {
          setCaptureMode(undefined);
        } else {
          setCaptureMode(envelope.data.captureMode ?? null);
        }
      } catch {
        if (!controller.signal.aborted) setCaptureMode(undefined);
      }
    })();
    return () => controller.abort();
  }, [services.api, configurationId]);

  const crossFilter = useCallback(
    (selection: ChartSelection) => {
      if (!audit) return;
      void applyChartCrossFilter(services.actions, audit.id, selection);
      setPane(selectionToFindingQuery(selection) ? 'issues' : 'urls');
    },
    [services, audit]
  );

  if (!audit) {
    return (
      <Paper withBorder p="xl" data-testid="report-empty">
        <Stack align="center" gap="sm">
          <IconSpider size={32} color="var(--mantine-color-night-3)" />
          <Text size="sm" c="dimmed" ta="center">
            No active audit. Open one from the hub or the audits list — its live report mounts here.
          </Text>
          <Button variant="light" color="ember" size="xs" onClick={() => navigation.setView('audits')}>
            Browse audits
          </Button>
        </Stack>
      </Paper>
    );
  }

  const fetched = crawl?.counters.fetched ?? audit.counters.fetched;
  const queued = crawl?.counters.queued ?? audit.counters.queued;
  const totalKnown = fetched + queued;
  const progress = totalKnown > 0 ? fetched / totalKnown : 0;

  return (
    <Stack gap="md" data-testid="report-view">
      <Group justify="space-between" wrap="wrap">
        <div>
          <Group gap={8}>
            <Title order={3}>Audit {audit.id}</Title>
            <Badge variant="light" color={STATE_COLORS[audit.state] ?? 'steel'} data-testid="report-state">
              {audit.state.toUpperCase()}
            </Badge>
            {/* UI-10: shown only once the configuration's mode is known
                (see the capture-mode effect above). */}
            {captureMode !== undefined ? <CaptureModeIndicator mode={captureMode} /> : null}
          </Group>
          <Text size="sm" c="dimmed">
            Phase {crawl?.phase ?? audit.phase} · started {formatDateTime(audit.startedAt)}
          </Text>
        </div>
        <LifecycleControls auditId={audit.id} state={audit.state} />
      </Group>

      <Paper withBorder p="md">
        <Group justify="space-between" mb={6}>
          <Text size="xs" fw={600} tt="uppercase" lts={0.6} c="dimmed">Crawl progress</Text>
          <Text size="xs" c="dimmed" className="cf-compact-delta">
            {formatCount(fetched)} fetched · {formatCount(queued)} queued
            {crawl ? ` · ${formatRate(crawl.throughputPerSecond)} · ETA ${formatDuration(crawl.estimatedRemainderSeconds)}` : ''}
          </Text>
        </Group>
        <Progress value={progress * 100} color="signal" size="lg" radius="xl" striped={audit.state === 'running'} animated={audit.state === 'running'} data-testid="report-progress" />
        <SimpleGrid cols={{ base: 2, md: 4 }} spacing="sm" mt="sm">
          <MiniStat label="Errors" value={formatCount(crawl?.counters.error ?? audit.counters.error)} />
          <MiniStat label="Blocked" value={formatCount(crawl?.counters.blocked ?? audit.counters.blocked)} />
          <MiniStat label="WAF blocked" value={formatCount(crawl?.counters.wafBlocked ?? audit.counters.wafBlocked ?? 0)} danger />
          <MiniStat label="Elapsed" value={formatDuration(crawl?.elapsedSeconds)} />
        </SimpleGrid>
      </Paper>

      {matrix ? (
        <Paper withBorder p="md" data-testid="matrix-progress">
          <Group gap={8} mb={6}>
            <IconLink size={15} color="var(--mantine-color-violet-4)" />
            <Text size="xs" fw={600} tt="uppercase" lts={0.6} c="dimmed">Redirect matrix</Text>
          </Group>
          <Text size="sm" className="cf-compact-delta">
            {formatCount(matrix.validated)} rows validated{matrix.total !== null ? ` of ${formatCount(matrix.total)}` : ''}
          </Text>
          {matrix.total ? <Progress value={(matrix.validated / matrix.total) * 100} color="violet" mt={6} radius="xl" /> : null}
        </Paper>
      ) : null}

      {embedding ? (
        <Paper withBorder p="md" data-testid="embedding-progress">
          <Group gap={8} mb={6}>
            <IconDatabase size={15} color="var(--mantine-color-pink-4)" />
            <Text size="xs" fw={600} tt="uppercase" lts={0.6} c="dimmed">
              Embeddings · {embedding.provider} {embedding.isFinal ? '· final' : `· ${embedding.phase}`}
            </Text>
          </Group>
          <Text size="sm" className="cf-compact-delta">
            {formatCount(embedding.embeddedCount)} / {formatCount(embedding.totalEligible)} embedded
            {embedding.skipped !== undefined ? ` · ${formatCount(embedding.skipped)} skipped` : ''}
          </Text>
          <Progress
            value={embedding.totalEligible > 0 ? (embedding.embeddedCount / embedding.totalEligible) * 100 : 0}
            color="pink"
            mt={6}
            radius="xl"
          />
        </Paper>
      ) : null}

      <Paper withBorder p="md">
        <Group gap={8} mb="sm">
          <IconGauge size={15} color="var(--mantine-color-yellow-4)" />
          <Text size="xs" fw={600} tt="uppercase" lts={0.6} c="dimmed">Host throttle (AIMD)</Text>
        </Group>
        {hosts.length === 0 ? (
          <Text size="sm" c="dimmed">No host state yet — adjustments stream as the crawler adapts per host.</Text>
        ) : (
          <Table.ScrollContainer minWidth={560}>
            <Table verticalSpacing={6} data-testid="hosts-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Host</Table.Th>
                  <Table.Th>Rate</Table.Th>
                  <Table.Th>Concurrency</Table.Th>
                  <Table.Th>TTFB EWMA</Table.Th>
                  <Table.Th>State</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {hosts.map((host) => (
                  <Table.Tr key={host.host}>
                    <Table.Td><Text size="sm" ff="monospace">{host.host}</Text></Table.Td>
                    <Table.Td className="cf-compact-delta">{typeof host.effectiveRate === 'number' && Number.isFinite(host.effectiveRate) ? formatRate(host.effectiveRate) : '—'}</Table.Td>
                    <Table.Td className="cf-compact-delta">{typeof host.concurrency === 'number' && Number.isFinite(host.concurrency) ? host.concurrency : '—'}</Table.Td>
                    <Table.Td className="cf-compact-delta">{formatMs(host.ttfbEwmaMs)}</Table.Td>
                    <Table.Td>
                      <Badge size="xs" variant="light" color={host.throttled ? 'yellow' : 'green'}>
                        {host.throttled ? 'throttled' : 'nominal'}
                      </Badge>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Paper>

      {wafCounts && Object.keys(wafCounts).length > 0 ? (
        <Paper withBorder p="md" data-testid="waf-summary">
          <Group gap={8} mb="sm">
            <IconShield size={15} color="var(--cf-danger)" />
            <Text size="xs" fw={600} tt="uppercase" lts={0.6} c="dimmed">WAF blocks by provider (live aggregate)</Text>
          </Group>
          <Group gap={6}>
            {Object.entries(wafCounts).map(([provider, count]) => (
              <Badge key={provider} color="red" variant="light" size="lg">
                {provider}: {formatCount(count)}
              </Badge>
            ))}
          </Group>
        </Paper>
      ) : null}

      <Paper withBorder p="md" data-testid="report-workspace">
        <Group gap="sm" mb="sm" wrap="wrap" justify="space-between">
          <SegmentPicker
            auditId={audit.id}
            api={services.api}
            value={segment?.id ?? null}
            onChange={setSegment}
          />
          <Text size="xs" c="dimmed">
            {segment ? 'Filtering loaded rows by the selected segment.' : 'All URLs.'}
          </Text>
        </Group>
        <Group gap={6} mb="sm" wrap="wrap">
          <Button
            size="compact-xs"
            variant={pane === 'dashboard' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('dashboard')}
            data-testid="report-nav-dashboard"
          >
            Dashboard
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'issues' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('issues')}
            data-testid="report-nav-issues"
          >
            Issue explorer
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'urls' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('urls')}
            data-testid="report-nav-urls"
          >
            URL explorer
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'rendered' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('rendered')}
            data-testid="report-nav-rendered"
          >
            Rendered comparison
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'accessibility' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('accessibility')}
            data-testid="report-nav-accessibility"
          >
            Accessibility
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'performance' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('performance')}
            data-testid="report-nav-performance"
          >
            Performance
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'navigation' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('navigation')}
            data-testid="report-nav-navigation"
          >
            Non-crawlable navigation
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'analytics' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('analytics')}
            data-testid="report-nav-analytics"
          >
            Analytics &amp; tagging
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'content' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('content')}
            data-testid="report-nav-content"
          >
            Content &amp; SEO specialists
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'comparison' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('comparison')}
            data-testid="report-nav-comparison"
          >
            Comparison
          </Button>
          <Button
            size="compact-xs"
            variant={pane === 'visualization' ? 'light' : 'subtle'}
            color="signal"
            onClick={() => setPane('visualization')}
            data-testid="report-nav-visualization"
          >
            Visualizations
          </Button>
          <Button
            size="compact-xs"
            variant="subtle"
            color="ember"
            onClick={() => setExportOpen(true)}
            data-testid="report-nav-export"
          >
            Export
          </Button>
        </Group>
        {pane === 'dashboard' ? (
          <ReportDashboard
            api={services.api}
            auditId={audit.id}
            liveCounters={crawl?.counters ?? audit.counters}
            refreshKey={refreshKey}
            onOpenUrl={openUrl}
            onCrossFilter={crossFilter}
          />
        ) : null}
        {pane === 'issues' ? (
          <IssueExplorer
            api={services.api}
            auditId={audit.id}
            projectId={audit.projectId}
            onOpenUrl={openUrl}
            onSuppressionsChanged={() => setRefreshKey((key) => key + 1)}
          />
        ) : null}
        {pane === 'urls' ? (
          <UrlExplorer
            auditId={audit.id}
            api={services.api}
            openUrlId={openUrlId}
            openUrlKey={openUrlKey}
            segmentRuleTree={segment?.ruleTree ?? null}
          />
        ) : null}
        {pane === 'rendered' ? (
          <RenderedComparisonSurface api={services.api} auditId={audit.id} onOpenUrl={openUrl} />
        ) : null}
        {pane === 'accessibility' ? (
          <AccessibilitySurface api={services.api} auditId={audit.id} onOpenUrl={openUrl} />
        ) : null}
        {pane === 'performance' ? (
          <PerformanceSurface api={services.api} auditId={audit.id} onOpenUrl={openUrl} />
        ) : null}
        {pane === 'navigation' ? (
          <NavigationInventoryPane auditId={audit.id} />
        ) : null}
        {pane === 'analytics' ? (
          <SiteTypeAnalyticsPane auditId={audit.id} onOpenUrl={openUrl} />
        ) : null}
        {pane === 'content' ? (
          <SpecialistContentHub
            api={services.api}
            auditId={audit.id}
            projectId={audit.projectId}
            onOpenUrl={openUrl}
          />
        ) : null}
        {pane === 'comparison' ? (
          <AuditComparisonSurface
            api={services.api}
            projectId={audit.projectId}
            baseAuditId={audit.id}
          />
        ) : null}
        {pane === 'visualization' ? (
          <VisualizationSurface
            api={services.api}
            auditId={audit.id}
            onNodeSelect={(nodeId) => openUrl(nodeId)}
          />
        ) : null}
      </Paper>

      <ExportDialog auditId={audit.id} open={exportOpen} onClose={() => setExportOpen(false)} />
    </Stack>
  );
}

/**
 * UI-12 audit-wide non-crawlable navigation (WP-11-05 G; CAP-A-X17). Standalone
 * specialist pane: loads the locked navigation-inventory read route through the
 * real API and renders the audit-wide panel (showPage). Degrades honestly when
 * the client is absent or the read fails. Mounted from the sitetypes barrel —
 * no ExplorerId union change (D-028 R11).
 */
function NavigationInventoryPane({ auditId }: { auditId: string }) {
  const { services } = useShell();
  const [rows, setRows] = useState<readonly NavigationInventoryRow[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const api = services.api;
    if (!api) {
      setLoading(false);
      setRows(null);
      return;
    }
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    void (async () => {
      try {
        const loaded = await loadNavigationInventory(api, auditId, controller.signal);
        if (controller.signal.aborted) return;
        setRows(loaded);
      } catch {
        if (!controller.signal.aborted) setError('Navigation inventory unavailable.');
      } finally {
        if (!controller.signal.aborted) setLoading(false);
      }
    })();
    return () => controller.abort();
  }, [services.api, auditId]);

  return (
    <NavigationInventoryPanel
      rows={rows ?? []}
      loading={loading}
      error={error}
      showPage
      title="Non-crawlable navigation"
    />
  );
}

/**
 * UI-16 Analytics & tagging consent view (WP-11-05 G; CAP-H-X06 / CAP-A-X19).
 * Standalone specialist pane: fetches the audit findings through the real
 * listFindings route and renders the focused site-type & consent findings panel
 * (the default site-type filter keeps analytics.consent-mode-missing). The
 * affected-URL drill-down hands the URL to the urls pane via the shared openUrl.
 */
function SiteTypeAnalyticsPane({ auditId, onOpenUrl }: { auditId: string; onOpenUrl: (urlId: string) => void }) {
  const { services } = useShell();
  const [findings, setFindings] = useState<readonly Finding[]>([]);

  useEffect(() => {
    const api = services.api;
    if (!api) return;
    const controller = new AbortController();
    void (async () => {
      try {
        const envelope = await api.request('audits.listFindings', {
          params: { id: auditId },
          query: { limit: 1000 },
          signal: controller.signal
        });
        if (controller.signal.aborted || envelope.error || !envelope.data) return;
        setFindings(envelope.data);
      } catch {
        // Honest empty state when the read fails.
      }
    })();
    return () => controller.abort();
  }, [services.api, auditId]);

  return (
    <SiteTypeFindingsPanel findings={findings} onOpenUrl={onOpenUrl} title="Consent & tagging" />
  );
}

/** Small telemetry stat. */
function MiniStat({ label, value, danger }: { label: string; value: string; danger?: boolean }) {
  return (
    <div>
      <div className="cf-stat-label">{label}</div>
      <div className="cf-stat-value" style={{ fontSize: 18, color: danger ? 'var(--cf-danger)' : undefined }}>
        {value}
      </div>
    </div>
  );
}

/** Re-exported for tests. */
export { formatBytes };
