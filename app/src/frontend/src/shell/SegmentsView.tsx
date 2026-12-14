/**
 * Project › Segments (UI-06) — CRUD over the saved-segment route group.
 *
 * Binds the locked `segments.list/create/update/delete` routes (WP-12-A4,
 * D-060) through the typed loopback client: list + name search, create, edit
 * and delete. PUT carries the identifier in the request body and DELETE in the
 * query string because the route group has no `{id}` path segment.
 *
 * The rule tree editor covers all seven engine rule kinds
 * (`SEGMENT_RULE_KIND_WIRE_VALUES`); include clauses combine with OR and
 * exclude clauses win (see `segmentMatcher` for the client-side mirror).
 *
 * @module shell/SegmentsView
 */

import { useCallback, useEffect, useMemo, useState } from 'react';
import { Button, Group, Stack, Text, Title } from '@mantine/core';
import { useShell } from './ShellContext';
import type { LoopbackApiClient } from '../contracts/api/client';
import {
  SEGMENT_RULE_KIND_WIRE_VALUES,
  isSegmentArray,
  type Segment,
  type SegmentRule,
  type SegmentRuleKindWire,
  type SegmentRuleTree
} from '../contracts/api/segments';

/** One editable rule row. */
interface RuleRow {
  readonly key: number;
  kind: SegmentRuleKindWire;
  value: string;
  negate: boolean;
  caseSensitive: boolean;
}

/** The create/edit draft. */
interface SegmentDraft {
  readonly id: string | null;
  name: string;
  include: RuleRow[];
  exclude: RuleRow[];
}

let nextRuleKey = 1;

/** Builds a fresh rule row. */
function newRule(kind: SegmentRuleKindWire = 'pathpattern'): RuleRow {
  return { key: nextRuleKey++, kind, value: '', negate: false, caseSensitive: false };
}

/** Maps the persisted wire rules onto editable rows. */
function toRows(rules: readonly SegmentRule[]): RuleRow[] {
  return rules.map((rule) => ({
    key: nextRuleKey++,
    kind: rule.kind,
    value: rule.value,
    negate: rule.negate === true,
    caseSensitive: rule.caseSensitive === true
  }));
}

/** Maps editable rows back onto the wire rule tree. */
function toTree(draft: SegmentDraft): SegmentRuleTree {
  const convert = (row: RuleRow): SegmentRule => ({
    kind: row.kind,
    value: row.value,
    negate: row.negate,
    caseSensitive: row.caseSensitive
  });
  return {
    include: draft.include.filter((row) => row.value.length > 0).map(convert),
    exclude: draft.exclude.filter((row) => row.value.length > 0).map(convert)
  };
}

/** The rule-list editor (shared by include and exclude). */
function RuleListEditor({
  label,
  testId,
  rows,
  onChange
}: {
  readonly label: string;
  readonly testId: string;
  readonly rows: readonly RuleRow[];
  readonly onChange: (rows: RuleRow[]) => void;
}) {
  const update = (key: number, patch: Partial<RuleRow>) =>
    onChange(rows.map((row) => (row.key === key ? { ...row, ...patch } : row)));

  return (
    <Stack gap={6} data-testid={testId}>
      <Group justify="space-between">
        <Text size="sm" fw={600}>{label}</Text>
        <Button size="compact-xs" variant="light" color="signal" onClick={() => onChange([...rows, newRule()])} data-testid={`${testId}-add`}>
          Add rule
        </Button>
      </Group>
      {rows.length === 0 ? (
        <Text size="xs" c="dimmed">No {label.toLowerCase()} clauses.</Text>
      ) : null}
      {rows.map((row) => (
        <Group gap={6} key={row.key} wrap="nowrap" data-testid={`${testId}-row`}>
          <select
            aria-label={`${label} kind`}
            value={row.kind}
            onChange={(event) => update(row.key, { kind: event.target.value as SegmentRuleKindWire })}
            data-testid={`${testId}-kind`}
          >
            {SEGMENT_RULE_KIND_WIRE_VALUES.map((kind) => <option key={kind} value={kind}>{kind}</option>)}
          </select>
          <input
            aria-label={`${label} value`}
            value={row.value}
            placeholder="value"
            onChange={(event) => update(row.key, { value: event.target.value })}
            data-testid={`${testId}-value`}
            style={{ flex: 1, minWidth: 120 }}
          />
          <label title="Invert this clause">
            <input type="checkbox" checked={row.negate} onChange={(event) => update(row.key, { negate: event.target.checked })} data-testid={`${testId}-negate`} /> not
          </label>
          <label title="Case-sensitive matching">
            <input type="checkbox" checked={row.caseSensitive} onChange={(event) => update(row.key, { caseSensitive: event.target.checked })} data-testid={`${testId}-case`} /> Aa
          </label>
          <Button size="compact-xs" variant="subtle" color="red" onClick={() => onChange(rows.filter((candidate) => candidate.key !== row.key))} data-testid={`${testId}-remove`}>
            ✕
          </Button>
        </Group>
      ))}
    </Stack>
  );
}

/** Loads segments for the project segments view. */
function useSegments(api: LoopbackApiClient | null, search: string, refreshKey: number) {
  const [segments, setSegments] = useState<readonly Segment[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    if (!api) {
      setSegments([]);
      setLoading(false);
      return;
    }
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    const query: Record<string, unknown> = { offset: 0, limit: 200 };
    if (search.trim().length > 0) query.search = search.trim();
    void api.request('segments.list', { query, signal: controller.signal })
      .then((envelope) => {
        if (cancelled || controller.signal.aborted) return;
        if (envelope.error || !envelope.data) {
          setError(envelope.error?.message ?? 'Segment list was empty.');
          return;
        }
        setSegments(isSegmentArray(envelope.data) ? envelope.data : []);
      })
      .catch(() => {
        if (!cancelled && !controller.signal.aborted) setError('Segment list unavailable.');
      })
      .finally(() => {
        if (!cancelled && !controller.signal.aborted) setLoading(false);
      });
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [api, search, refreshKey]);

  return { segments, loading, error };
}

/** Project › Segments (UI-06). */
export function SegmentsView() {
  const { services, navigation } = useShell();
  const api = services.api;
  const [search, setSearch] = useState('');
  const [refreshKey, setRefreshKey] = useState(0);
  const [draft, setDraft] = useState<SegmentDraft | null>(null);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [deleteError, setDeleteError] = useState<string | null>(null);
  const { segments, loading, error } = useSegments(api, search, refreshKey);

  const openCreate = useCallback(() => {
    setSaveError(null);
    setDraft({ id: null, name: '', include: [newRule()], exclude: [] });
  }, []);

  const openEdit = useCallback((segment: Segment) => {
    setSaveError(null);
    setDraft({
      id: segment.id,
      name: segment.name,
      include: toRows(segment.ruleTree.include),
      exclude: toRows(segment.ruleTree.exclude)
    });
  }, []);

  const save = useCallback(async () => {
    if (!api || !draft) return;
    if (draft.name.trim().length === 0) {
      setSaveError('A segment name is required.');
      return;
    }
    setSaving(true);
    setSaveError(null);
    try {
      const tree = toTree(draft);
      const envelope = draft.id
        ? await api.request('segments.update', { body: { id: draft.id, name: draft.name.trim(), ruleTree: tree } })
        : await api.request('segments.create', { body: { name: draft.name.trim(), ruleTree: tree } });
      if (envelope.error || !envelope.data) {
        setSaveError(envelope.error?.message ?? 'The segment could not be saved.');
        return;
      }
      setDraft(null);
      setRefreshKey((key) => key + 1);
    } catch {
      setSaveError('Transport failure — is the backend running?');
    } finally {
      setSaving(false);
    }
  }, [api, draft]);

  const remove = useCallback(async (segment: Segment) => {
    if (!api) return;
    setDeleteError(null);
    try {
      // DELETE carries the identifier in the query string (no {id} path segment).
      const envelope = await api.request('segments.delete', { query: { id: segment.id } });
      if (envelope.error) {
        setDeleteError(envelope.error.message);
        return;
      }
      setRefreshKey((key) => key + 1);
    } catch {
      setDeleteError('Transport failure — the segment was not deleted.');
    }
  }, [api]);

  const counts = useMemo(
    () => ({
      total: segments.length,
      withRules: segments.filter((segment) => segment.ruleTree.include.length + segment.ruleTree.exclude.length > 0).length
    }),
    [segments]
  );

  return (
    <Stack gap="sm" data-testid="segments-view">
      <Group justify="space-between">
        <div>
          <Title order={4}>Segments</Title>
          <Text size="sm" c="dimmed">
            Named URL subsets that filter every report surface · {counts.total} saved ({counts.withRules} with rules)
          </Text>
        </div>
        <Group gap="xs">
          <Button variant="subtle" color="steel" size="compact-sm" onClick={() => navigation.setView('project')} data-testid="segments-back">
            ← Project
          </Button>
          <Button size="compact-sm" color="signal" onClick={openCreate} data-testid="segments-create">
            New segment
          </Button>
        </Group>
      </Group>

      <input
        type="search"
        aria-label="Search segments"
        placeholder="Search by name…"
        value={search}
        onChange={(event) => setSearch(event.target.value)}
        data-testid="segments-search"
        style={{ maxWidth: 320 }}
      />

      {!api ? <Text size="sm" c="dimmed" data-testid="segments-offline">Backend disconnected — segments are unavailable offline.</Text> : null}
      {loading ? <Text size="sm" c="dimmed" data-testid="segments-loading">Loading segments…</Text> : null}
      {error ? <Text size="sm" c="var(--cf-danger)" data-testid="segments-error">{error}</Text> : null}
      {deleteError ? <Text size="sm" c="var(--cf-danger)" data-testid="segments-delete-error">{deleteError}</Text> : null}

      {!loading && !error && segments.length === 0 ? (
        <Text size="sm" c="dimmed" data-testid="segments-empty">
          {search.trim().length > 0 ? 'No segments match the search.' : 'No saved segments yet. Create one to filter the report surfaces.'}
        </Text>
      ) : null}

      {segments.length > 0 ? (
        <table data-testid="segments-table" style={{ width: '100%', borderCollapse: 'collapse' }}>
          <thead>
            <tr>
              <th align="left">Name</th>
              <th align="left">Source</th>
              <th align="left">Rules</th>
              <th align="right">Members</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {segments.map((segment) => (
              <tr key={segment.id} data-testid={`segments-row-${segment.id}`}>
                <td>{segment.name}</td>
                <td><Text size="xs" c="dimmed">{segment.sourceKind}</Text></td>
                <td>
                  <Text size="xs" c="dimmed">
                    {segment.ruleTree.include.length} include · {segment.ruleTree.exclude.length} exclude
                  </Text>
                </td>
                <td align="right">{segment.count}</td>
                <td>
                  <Group gap={4} justify="flex-end">
                    <Button size="compact-xs" variant="light" color="signal" onClick={() => openEdit(segment)} data-testid={`segments-edit-${segment.id}`}>
                      Edit
                    </Button>
                    <Button size="compact-xs" variant="subtle" color="red" onClick={() => void remove(segment)} data-testid={`segments-delete-${segment.id}`}>
                      Delete
                    </Button>
                  </Group>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : null}

      {draft ? (
        <Stack gap="sm" p="md" data-testid="segment-editor" style={{ border: '1px solid var(--cf-border, #333)', borderRadius: 6 }}>
          <Group justify="space-between">
            <Title order={5}>{draft.id ? 'Edit segment' : 'New segment'}</Title>
            <Button size="compact-xs" variant="subtle" color="steel" onClick={() => setDraft(null)} data-testid="segment-editor-cancel">
              Cancel
            </Button>
          </Group>
          <input
            aria-label="Segment name"
            placeholder="Segment name"
            value={draft.name}
            onChange={(event) => setDraft({ ...draft, name: event.target.value })}
            data-testid="segment-editor-name"
          />
          <RuleListEditor
            label="Include (OR)"
            testId="segment-editor-include"
            rows={draft.include}
            onChange={(include) => setDraft({ ...draft, include })}
          />
          <RuleListEditor
            label="Exclude (wins)"
            testId="segment-editor-exclude"
            rows={draft.exclude}
            onChange={(exclude) => setDraft({ ...draft, exclude })}
          />
          {saveError ? <Text size="sm" c="var(--cf-danger)" data-testid="segment-editor-error">{saveError}</Text> : null}
          <Group>
            <Button size="compact-sm" color="signal" loading={saving} onClick={() => void save()} data-testid="segment-editor-save">
              {draft.id ? 'Save changes' : 'Create segment'}
            </Button>
          </Group>
        </Stack>
      ) : null}
    </Stack>
  );
}
