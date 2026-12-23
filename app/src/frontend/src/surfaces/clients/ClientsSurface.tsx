import { useEffect, useState, type FormEvent } from 'react';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { ClientContext, ClientContextValues, ProjectClientContext } from '../../contracts/api/client-contexts';
import type { ApiEnvelope } from '../../contracts/common/envelope';
import type { EntityId } from '../../contracts/common/primitives';

const PAGE_SIZE = 25;
const LIST_FIELDS = [
  ['ga4MeasurementIds', 'GA4 measurement IDs'],
  ['gtmContainerIds', 'GTM container IDs'],
  ['brandNameVariants', 'Brand name variants'],
] as const;
const TEXT_FIELDS = [
  ['consentPlatform', 'Consent platform'],
  ['targetLocale', 'Target locale'],
  ['targetLanguage', 'Target language'],
  ['reportClientName', 'Report client name'],
  ['reportLogoFile', 'Local report logo file'],
] as const;

function requireData<T>(response: ApiEnvelope<T>): T {
  if (response.error || response.data === null) throw new Error(response.error?.message ?? 'The server returned no client context.');
  return response.data;
}

function errorMessage(error: unknown) {
  return error instanceof Error ? error.message : 'The client context request failed.';
}

function text(form: FormData, key: string) {
  return String(form.get(key) ?? '').trim();
}

function valuesFrom(form: FormData): ClientContextValues {
  const list = (key: string) => {
    const values = text(form, key).split(/\r?\n/).map(item => item.trim()).filter(Boolean);
    return values.length > 0 || form.has(`${key}-empty`) ? values : null;
  };
  return {
    ga4MeasurementIds: list('ga4MeasurementIds'),
    gtmContainerIds: list('gtmContainerIds'),
    brandNameVariants: list('brandNameVariants'),
    consentPlatform: text(form, 'consentPlatform') || null,
    targetLocale: text(form, 'targetLocale') || null,
    targetLanguage: text(form, 'targetLanguage') || null,
    reportClientName: text(form, 'reportClientName') || null,
    reportLogoFile: text(form, 'reportLogoFile') || null,
  };
}

function ContextFields({ values = {}, overrides = false }: { values?: ClientContextValues; overrides?: boolean }) {
  return <>
    <p>{overrides ? 'Blank fields inherit the selected client’s defaults. Enter one list value per line.' : 'Enter one list value per line.'}</p>
    {LIST_FIELDS.map(([key, label]) => <div key={key}>
      <label>{label} <textarea name={key} defaultValue={values[key]?.join('\n') ?? ''} /></label>
      {overrides && <label><input type="checkbox" name={`${key}-empty`} defaultChecked={values[key]?.length === 0} /> Use an empty list for {label} when blank</label>}
    </div>)}
    {TEXT_FIELDS.map(([key, label]) => <div key={key}>
      <label>{label} <input name={key} defaultValue={values[key] ?? ''} /></label>
    </div>)}
  </>;
}

/** UI-08: manage shared client defaults independently of project overrides. */
export function ClientsSurface({ api }: { readonly api: LoopbackApiClient }) {
  const [rows, setRows] = useState<readonly ClientContext[]>();
  const [total, setTotal] = useState(0);
  const [offset, setOffset] = useState(0);
  const [revision, setRevision] = useState(0);
  const [editing, setEditing] = useState<ClientContext>();
  const [loadError, setLoadError] = useState<string>();
  const [actionError, setActionError] = useState<string>();
  const [working, setWorking] = useState(false);

  useEffect(() => {
    let current = true;
    setRows(undefined);
    setLoadError(undefined);
    void api.request('clients.list', { query: { offset, limit: PAGE_SIZE } }).then(response => {
      if (!current) return;
      const data = requireData(response);
      if (data.length === 0 && offset > 0) setOffset(offset - PAGE_SIZE);
      setRows(data);
      setTotal(response.pagination?.total ?? data.length);
    }).catch(error => { if (current) setLoadError(errorMessage(error)); });
    return () => { current = false; };
  }, [api, offset, revision]);

  async function mutate(action: () => Promise<ApiEnvelope<unknown>>, done: () => void) {
    if (working) return;
    setWorking(true);
    setActionError(undefined);
    try {
      requireData(await action());
      done();
      setRevision(value => value + 1);
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setWorking(false);
    }
  }

  function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const fields = new FormData(form);
    const name = text(fields, 'name');
    if (!name) return;
    const body = { name, defaults: valuesFrom(fields) };
    void mutate(() => editing ? api.request('clients.update', { params: { id: editing.id }, body })
      : api.request('clients.create', { body }), () => { setEditing(undefined); form.reset(); });
  }

  return <section aria-label="Clients">
    <h2>Clients</h2>
    {loadError ? <p role="alert">{loadError}</p> : !rows ? <p role="status">Loading clients…</p> : rows.length === 0 ? <p>No clients yet.</p> : <ul>
      {rows.map(row => <li key={row.id}>{row.name}{' '}
        <button type="button" disabled={working} onClick={() => setEditing(row)}>Edit {row.name}</button>{' '}
        <button type="button" disabled={working} onClick={() => {
          if (window.confirm(`Delete client “${row.name}”?`)) {
            void mutate(() => api.request('clients.delete', { params: { id: row.id } }), () => {
              if (editing?.id === row.id) setEditing(undefined);
            });
          }
        }}>Delete {row.name}</button>
      </li>)}
    </ul>}
    <button type="button" disabled={working} onClick={() => setRevision(value => value + 1)}>Refresh clients</button>{' '}
    <button type="button" disabled={!rows || offset === 0} onClick={() => setOffset(offset - PAGE_SIZE)}>Previous clients</button>{' '}
    <button type="button" disabled={!rows || offset + PAGE_SIZE >= total} onClick={() => setOffset(offset + PAGE_SIZE)}>Next clients</button>
    {actionError && <p role="alert">{actionError}</p>}
    <form key={editing?.id ?? 'new'} onSubmit={save}>
      <fieldset disabled={working}>
        <legend>{editing ? 'Edit client defaults' : 'New client'}</legend>
        <label>Client name <input name="name" required defaultValue={editing?.name ?? ''} /></label>
        <ContextFields values={editing?.defaults} />
        <button type="submit">{editing ? 'Save client' : 'Create client'}</button>{' '}
        {editing && <button type="button" onClick={() => setEditing(undefined)}>Cancel editing</button>}
      </fieldset>
    </form>
  </section>;
}

/** Project settings: assign a client (or detach it) and edit per-project overrides. */
export function ProjectClientContextSurface(props: { readonly api: LoopbackApiClient; readonly projectId: EntityId }) {
  return <ProjectContextEditor key={props.projectId} {...props} />;
}

function ProjectContextEditor({ api, projectId }: { api: LoopbackApiClient; projectId: EntityId }) {
  const [context, setContext] = useState<ProjectClientContext>();
  const [clients, setClients] = useState<readonly ClientContext[]>([]);
  const [linkedClient, setLinkedClient] = useState<ClientContext>();
  const [clientId, setClientId] = useState('');
  const [offset, setOffset] = useState(0);
  const [total, setTotal] = useState(0);
  const [clientsLoading, setClientsLoading] = useState(true);
  const [working, setWorking] = useState(false);
  const [saved, setSaved] = useState(false);
  const [loadError, setLoadError] = useState<string>();
  const [listError, setListError] = useState<string>();
  const [actionError, setActionError] = useState<string>();

  useEffect(() => {
    let current = true;
    void api.request('projects.getClientContext', { params: { id: projectId } }).then(response => {
      if (!current) return;
      const data = requireData(response);
      setContext(data);
      setClientId(data.clientContextId ?? '');
    }).catch(error => { if (current) setLoadError(errorMessage(error)); });
    return () => { current = false; };
  }, [api, projectId]);

  useEffect(() => {
    if (!context?.clientContextId) return;
    let current = true;
    void api.request('clients.get', { params: { id: context.clientContextId } }).then(response => {
      if (current) setLinkedClient(requireData(response));
    }).catch(error => { if (current) setListError(errorMessage(error)); });
    return () => { current = false; };
  }, [api, context?.clientContextId]);

  useEffect(() => {
    let current = true;
    setClientsLoading(true);
    setListError(undefined);
    void api.request('clients.list', { query: { offset, limit: PAGE_SIZE } }).then(response => {
      if (!current) return;
      const data = requireData(response);
      setClients(data);
      setTotal(response.pagination?.total ?? data.length);
    }).catch(error => { if (current) setListError(errorMessage(error)); })
      .finally(() => { if (current) setClientsLoading(false); });
    return () => { current = false; };
  }, [api, offset]);

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (working) return;
    const overrides = valuesFrom(new FormData(event.currentTarget));
    setWorking(true);
    setActionError(undefined);
    setSaved(false);
    try {
      const response = await api.request('projects.setClientContext', {
        params: { id: projectId }, body: { clientContextId: clientId || null, overrides },
      });
      setContext(requireData(response));
      setSaved(true);
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setWorking(false);
    }
  }

  return <section aria-label="Project client context">
    <h2>Project client context</h2>
    {loadError ? <p role="alert">{loadError}</p> : !context ? <p role="status">Loading project client context…</p> : <>
      {listError && <p role="alert">{listError}</p>}
      {actionError && <p role="alert">{actionError}</p>}
      {saved && <p role="status">Project client context saved.</p>}
      <form onSubmit={save}>
        <fieldset disabled={working}>
          <legend>Client and overrides</legend>
          <label>Shared client <select value={clientId} onChange={event => { setClientId(event.target.value); setSaved(false); }}>
            <option value="">None</option>
            {clientId && !clients.some(row => row.id === clientId) && <option value={clientId}>
              {linkedClient?.id === clientId ? linkedClient.name : `Client ${clientId}`}
            </option>}
            {clients.map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
          </select></label>{' '}
          <button type="button" disabled={clientsLoading || offset === 0} onClick={() => setOffset(offset - PAGE_SIZE)}>Previous clients</button>{' '}
          <button type="button" disabled={clientsLoading || offset + PAGE_SIZE >= total} onClick={() => setOffset(offset + PAGE_SIZE)}>Next clients</button>
          <ContextFields values={context.overrides} overrides />
          <button type="submit">Save project client context</button>
        </fieldset>
      </form>
      <h3>Effective values</h3>
      <dl>
        {LIST_FIELDS.map(([key, label]) => <div key={key}><dt>{label}</dt><dd>{context.effective[key]?.join(', ') || '—'}</dd></div>)}
        {TEXT_FIELDS.map(([key, label]) => <div key={key}><dt>{label}</dt><dd>{context.effective[key] ?? '—'}</dd></div>)}
      </dl>
    </>}
  </section>;
}
