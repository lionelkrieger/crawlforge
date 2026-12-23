import { useEffect, useState, type FormEvent } from 'react';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { Schedule, ScheduleRun } from '../../contracts/api/schedules';
import type { EntityId } from '../../contracts/common/primitives';
import type { ApiEnvelope } from '../../contracts/common/envelope';

export interface SchedulesSurfaceProps {
  readonly api: LoopbackApiClient;
  readonly projectId: EntityId;
  readonly configurations: readonly { readonly id: EntityId; readonly name: string }[];
}

const PAGE_SIZE = 25;

function requireData<T>(result: ApiEnvelope<T>): T {
  if (result.data === null || result.error) {
    throw new Error(result.error?.message ?? 'The server returned no data.');
  }
  return result.data;
}

function message(error: unknown): string {
  return error instanceof Error ? error.message : 'The schedule request failed.';
}

/** Key the editor by project so in-flight or unsaved state never crosses projects. */
export function SchedulesSurface(props: SchedulesSurfaceProps) {
  return <ProjectSchedules key={props.projectId} {...props} />;
}

function ProjectSchedules({ api, projectId, configurations }: SchedulesSurfaceProps) {
  const [offset, setOffset] = useState(0);
  const [total, setTotal] = useState(0);
  const [rows, setRows] = useState<readonly Schedule[]>([]);
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [working, setWorking] = useState(false);
  const [listError, setListError] = useState<string>();
  const [actionError, setActionError] = useState<string>();
  const [editing, setEditing] = useState<Schedule>();
  const [history, setHistory] = useState<Schedule>();

  useEffect(() => {
    let current = true;
    setLoading(true);
    setListError(undefined);
    void api.request('schedules.list', { params: { id: projectId }, query: { offset, limit: PAGE_SIZE } })
      .then(result => {
        if (!current) return;
        const data = requireData(result);
        setRows(data);
        setTotal(result.pagination?.total ?? data.length);
        if (data.length === 0 && offset > 0) setOffset(Math.max(0, offset - PAGE_SIZE));
      })
      .catch(error => { if (current) setListError(message(error)); })
      .finally(() => { if (current) setLoading(false); });
    return () => { current = false; };
  }, [api, projectId, offset, revision]);

  async function mutate(operation: () => Promise<ApiEnvelope<unknown>>, onSuccess?: () => void) {
    setWorking(true);
    setActionError(undefined);
    try {
      requireData(await operation());
      onSuccess?.();
      setRevision(value => value + 1);
    } catch (error) {
      setActionError(message(error));
    } finally {
      setWorking(false);
    }
  }

  function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (working) return;
    const form = event.currentTarget;
    const fields = new FormData(form);
    const configurationId = configurations.find(config => String(config.id) === fields.get('configuration'))?.id;
    if (configurationId === undefined) return;
    const body = {
      configurationId,
      name: String(fields.get('name') ?? '').trim(),
      recurrence: String(fields.get('recurrence') ?? '').trim(),
      enabled: fields.has('enabled')
    };
    void mutate(() => editing
      ? api.request('schedules.update', { params: { id: editing.id }, body })
      : api.request('schedules.create', { params: { id: projectId }, body }), () => {
        setEditing(undefined);
        form.reset();
      });
  }

  return <section aria-label="Schedules">
    <h2>Schedules</h2>
    {listError && <p role="alert">{listError}</p>}
    {actionError && <p role="alert">{actionError}</p>}
    <button type="button" onClick={() => setRevision(value => value + 1)}>Refresh schedules</button>
    {loading ? <p role="status">Loading schedules…</p> : !listError && (rows.length === 0
      ? <p>No schedules yet.</p>
      : <table>
          <thead><tr><th>Name</th><th>Recurrence</th><th>Status</th><th>Next due</th><th>Last run</th><th>Actions</th></tr></thead>
          <tbody>{rows.map(row => <tr key={row.id}>
            <td>{row.name}</td><td>{row.recurrence || 'Manual only'}</td><td>{row.enabled ? 'Enabled' : 'Disabled'}</td><td>{row.nextDueAt ?? '—'}</td><td>{row.lastRunAt ?? '—'}</td>
            <td>
              <button type="button" disabled={working || editing?.id === row.id} onClick={() => void mutate(() =>
                api.request(row.enabled ? 'schedules.disable' : 'schedules.enable', { params: { id: row.id } }),
              )}>{row.enabled ? 'Disable' : 'Enable'} {row.name}</button>{' '}
              <button type="button" disabled={working} onClick={() => setEditing(row)}>Edit {row.name}</button>{' '}
              <button type="button" disabled={working} onClick={() => setHistory(row)}>History for {row.name}</button>{' '}
              <button type="button" disabled={working} onClick={() => void mutate(() => api.request('schedules.runNow', { params: { id: row.id } }))}>Run {row.name} now</button>{' '}
              <button type="button" disabled={working} onClick={() => {
                if (!window.confirm(`Delete schedule “${row.name}”?`)) return;
                void mutate(async () => {
                  const result = await api.request('schedules.delete', { params: { id: row.id } });
                  if (!result.error && result.data !== null && history?.id === row.id) setHistory(undefined);
                  return result;
                });
              }}>Delete {row.name}</button>
            </td>
          </tr>)}</tbody>
        </table>)}
    <button type="button" disabled={loading || offset === 0} onClick={() => setOffset(offset - PAGE_SIZE)}>Previous schedules</button>{' '}
    <button type="button" disabled={loading || offset + PAGE_SIZE >= total} onClick={() => setOffset(offset + PAGE_SIZE)}>Next schedules</button>
    <form key={editing?.id ?? 'new'} onSubmit={save}>
      <fieldset disabled={working || configurations.length === 0}>
        <legend>{editing ? 'Edit schedule' : 'Create schedule'}</legend>
        <label>Name <input name="name" required defaultValue={editing?.name} /></label>{' '}
        <label>Configuration <select name="configuration" required defaultValue={editing?.configurationId}>
          {configurations.map(config => <option key={config.id} value={config.id}>{config.name}</option>)}
        </select></label>{' '}
        <label>Recurrence <input name="recurrence" defaultValue={editing?.recurrence ?? ''} placeholder="calendar:02:30" /></label>{' '}
        <label><input type="checkbox" name="enabled" defaultChecked={editing?.enabled ?? true} /> Enabled</label>{' '}
        <button type="submit">{editing ? 'Save schedule' : 'Create schedule'}</button>{' '}
        {editing && <button type="button" onClick={() => setEditing(undefined)}>Cancel editing</button>}
      </fieldset>
    </form>
    {configurations.length === 0 && <p>Create a project configuration before scheduling an audit.</p>}
    {history && <ScheduleHistory key={history.id} api={api} schedule={history} revision={revision} close={() => setHistory(undefined)} />}
  </section>;
}

function ScheduleHistory({ api, schedule, revision, close }: {
  api: LoopbackApiClient; schedule: Schedule; revision: number; close: () => void;
}) {
  const [runs, setRuns] = useState<readonly ScheduleRun[]>();
  const [offset, setOffset] = useState(0);
  const [total, setTotal] = useState(0);
  const [error, setError] = useState<string>();
  useEffect(() => {
    let current = true;
    setRuns(undefined);
    setError(undefined);
    void api.request('schedules.listRuns', { params: { id: schedule.id }, query: { offset, limit: PAGE_SIZE } })
      .then(result => {
        if (!current) return;
        const data = requireData(result);
        setRuns(data);
        setTotal(result.pagination?.total ?? data.length);
      })
      .catch(cause => { if (current) setError(message(cause)); });
    return () => { current = false; };
  }, [api, schedule.id, revision, offset]);

  return <section aria-label={`Run history for ${schedule.name}`}>
    <h3>Run history for {schedule.name}</h3>
    <button type="button" onClick={close}>Close run history</button>
    {error ? <p role="alert">{error}</p> : !runs ? <p role="status">Loading run history…</p> : runs.length === 0
      ? <p>No runs recorded.</p>
      : <table><thead><tr><th>Audit</th><th>Trigger</th><th>Started</th><th>Finished</th><th>Outcome</th><th>Completion actions</th></tr></thead>
        <tbody>{runs.map(run => <tr key={run.id}>
          <td>{run.auditId || '—'}</td><td>{run.triggerType}</td><td>{run.startedAt}</td><td>{run.completedAt ?? '—'}</td><td>{run.outcome}</td>
          <td>{run.completionActionResults?.length ? <ul>{run.completionActionResults.map((result, index) =>
            <li key={index}>{result.kind}: {result.succeeded ? 'Succeeded' : 'Failed'}{result.detail ? ` — ${result.detail}` : ''}</li>,
          )}</ul> : '—'}</td>
        </tr>)}</tbody></table>}
    <button type="button" disabled={!runs || offset === 0} onClick={() => setOffset(offset - PAGE_SIZE)}>Previous runs</button>{' '}
    <button type="button" disabled={!runs || offset + PAGE_SIZE >= total} onClick={() => setOffset(offset + PAGE_SIZE)}>Next runs</button>
  </section>;
}
