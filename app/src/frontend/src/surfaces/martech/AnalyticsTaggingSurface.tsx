import { useEffect, useState, type FormEvent } from 'react';
import type { AnalyticsDataLayer, AnalyticsResponse } from '../../contracts/api/analytics';
import type { UrlRecordSummary } from '../../contracts/api/audits';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { EntityId } from '../../contracts/common/primitives';
import { ContainerInventory } from './ContainerInventory';

export interface AnalyticsTaggingSurfaceProps {
  readonly api: LoopbackApiClient;
  readonly auditId: EntityId;
}

const VIEWS = ['Tag inventory', 'Consent', 'Findings', 'Data layer'] as const;
type View = (typeof VIEWS)[number];
type LoadState = { readonly kind: 'loading' } | { readonly kind: 'error'; readonly message: string }
  | { readonly kind: 'ready'; readonly data: AnalyticsResponse };

export function AnalyticsTaggingSurface(props: AnalyticsTaggingSurfaceProps) {
  return <AuditAnalytics key={props.auditId} {...props} />;
}

function AuditAnalytics({ api, auditId }: AnalyticsTaggingSurfaceProps) {
  const [view, setView] = useState<View>('Tag inventory');
  const [containerId, setContainerId] = useState('');
  const [revision, setRevision] = useState(0);
  const [state, setState] = useState<LoadState>({ kind: 'loading' });

  useEffect(() => {
    let current = true;
    setState({ kind: 'loading' });
    void api.request('analytics.list', { params: { id: auditId }, query: containerId ? { containerId } : {} })
      .then(result => {
        if (!current) return;
        if (result.error || result.data === null) {
          setState({ kind: 'error', message: result.error?.message ?? 'The audit returned no analytics report.' });
        } else {
          setState({ kind: 'ready', data: result.data });
        }
      })
      .catch((error: unknown) => {
        if (current) setState({ kind: 'error', message: error instanceof Error ? error.message : 'Could not load analytics.' });
      });
    return () => { current = false; };
  }, [api, auditId, containerId, revision]);

  function applyFilter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const field = new FormData(event.currentTarget).get('container');
    setContainerId(typeof field === 'string' ? field.trim() : '');
  }

  return <section aria-label="Analytics and tagging">
    <h2>Analytics and tagging</h2>
    <div role="group" aria-label="Analytics views">
      {VIEWS.map(item => <button key={item} type="button" aria-pressed={view === item} onClick={() => setView(item)}>{item}</button>)}
    </div>
    <button type="button" onClick={() => setRevision(value => value + 1)}>Refresh analytics</button>
    {view === 'Tag inventory' && <form onSubmit={applyFilter}>
      <label>Container ID <input name="container" defaultValue={containerId} /></label>{' '}
      <button type="submit">Filter tags</button>
    </form>}
    {view === 'Tag inventory' && state.kind === 'ready' && <ContainerInventory
      api={api}
      auditId={auditId}
      containerId={containerId}
      tags={state.data.tags}
      revision={revision}
    />}
    {view === 'Data layer' ? <DataLayerReport api={api} auditId={auditId} revision={revision} /> : <>
      {state.kind === 'loading' && <p role="status">Loading analytics…</p>}
      {state.kind === 'error' && <p role="alert">{state.message}</p>}
      {state.kind === 'ready' && <AnalyticsReport view={view} data={state.data} />}
    </>}
  </section>;
}

function DataLayerReport({ api, auditId, revision }: AnalyticsTaggingSurfaceProps & { readonly revision: number }) {
  const [search, setSearch] = useState('');
  const [urlId, setUrlId] = useState<EntityId>();
  const [urls, setUrls] = useState<readonly UrlRecordSummary[]>();
  const [truncated, setTruncated] = useState(false);
  const [evidence, setEvidence] = useState<AnalyticsDataLayer | null>();
  const [listError, setListError] = useState<string>();
  const [evidenceError, setEvidenceError] = useState<string>();
  const limit = 25;

  useEffect(() => {
    let current = true;
    setUrls(undefined);
    setListError(undefined);
    void api.request('audits.listUrls', { params: { id: auditId }, query: { search, offset: 0, limit } }).then(result => {
      if (!current) return;
      if (!result.data || result.error) throw new Error(result.error?.message ?? 'No page list returned.');
      setUrls(result.data);
      setTruncated((result.pagination?.total ?? result.data.length) > result.data.length);
    }).catch((error: unknown) => {
      if (current) setListError(error instanceof Error ? error.message : 'Could not load audited pages.');
    });
    return () => { current = false; };
  }, [api, auditId, search, revision]);

  useEffect(() => {
    let current = true;
    setEvidence(undefined);
    setEvidenceError(undefined);
    if (!urlId) return;
    void api.request('analytics.list', { params: { id: auditId }, query: { urlId } }).then(result => {
      if (!current) return;
      if (!result.data || result.error) throw new Error(result.error?.message ?? 'No analytics report returned.');
      setEvidence(result.data.dataLayer ?? null);
    }).catch((error: unknown) => {
      if (current) setEvidenceError(error instanceof Error ? error.message : 'Could not load data layer evidence.');
    });
    return () => { current = false; };
  }, [api, auditId, urlId, revision]);

  return <section aria-label="Data layer evidence">
    <form onSubmit={event => {
      event.preventDefault();
      const next = String(new FormData(event.currentTarget).get('page') ?? '').trim();
      if (next !== search) { setUrlId(undefined); setSearch(next); }
    }}>
      <label>Find an audited page <input name="page" placeholder="/pages/consent.html" /></label>{' '}
      <button type="submit">Find pages</button>
    </form>
    {listError ? <p role="alert">{listError}</p> : !urls ? <p role="status">Loading audited pages…</p> :
      urls.length === 0 ? <p>No matching pages.</p> : <>
        <label>Audited page <select value={urlId ?? ''} onChange={event => setUrlId(event.target.value || undefined)}>
          <option value="">Choose a page</option>
          {urls.map(url => <option key={url.id} value={url.id}>{url.canonicalUrl}</option>)}
        </select></label>
        {truncated && <p>Showing the first {limit} pages. Refine your search to see other matches.</p>}
      </>}
    {urlId && (evidenceError ? <p role="alert">{evidenceError}</p> : evidence === undefined ? <p role="status">Loading data layer evidence…</p> :
      evidence === null ? <p>No data layer snapshot was recorded for this page.</p> : <>
        <p>Source: {evidence.source}{evidence.truncated && ' (event limit reached)'}</p>
        {evidence.events.length === 0 ? <p>No events in this snapshot.</p> : <table>
          <caption>Recorded dataLayer events</caption>
          <thead><tr><th scope="col">Sequence</th><th scope="col">Event</th><th scope="col">Status</th><th scope="col">Excerpt</th></tr></thead>
          <tbody>{evidence.events.map(event => <tr key={event.sequence}>
            <td>{event.sequence}</td><td>{event.event ?? 'Unnamed'}</td><td>{event.wellFormed ? 'Valid' : 'Malformed'}</td><td><code>{event.excerpt}</code></td>
          </tr>)}</tbody>
        </table>}
      </>)}
  </section>;
}

function AnalyticsReport({ view, data }: { readonly view: Exclude<View, 'Data layer'>; readonly data: AnalyticsResponse }) {
  if (view === 'Tag inventory') {
    return data.tags.length === 0 ? <p>No tags were recorded for this selection.</p> : <table>
      <caption>Observed tags</caption>
      <thead><tr><th scope="col">Name</th><th scope="col">Container</th><th scope="col">Kind</th><th scope="col">Occurrences</th></tr></thead>
      <tbody>{data.tags.map(tag => <tr key={JSON.stringify([tag.name, tag.containerId, tag.kind, tag.urlId])}>
        <td>{tag.name}</td><td>{tag.containerId ?? '—'}</td><td>{tag.kind}</td><td>{tag.occurrences}</td>
      </tr>)}</tbody>
    </table>;
  }
  if (view === 'Consent') {
    return <dl>
      <dt>Consent Mode v2 detected</dt><dd>{data.consent.consentModeV2Present ? 'Yes' : 'No'}</dd>
      <dt>Beacon detected</dt><dd>{data.consent.beaconPresent ? 'Yes' : 'No'}</dd>
      <dt>Pages with consent</dt><dd>{data.consent.pagesWithConsent}</dd>
      <dt>Pages without consent</dt><dd>{data.consent.pagesWithoutConsent}</dd>
    </dl>;
  }
  return data.findings.length === 0 ? <p>No analytics findings were recorded.</p> : <ul aria-label="Analytics findings">
    {data.findings.map(finding => <li key={finding.id}>
      <p><strong>{finding.message}</strong> ({finding.severity})</p>
      <p>{finding.ruleKey}{finding.urlId !== null && ` · URL ${finding.urlId}`}</p>
      {finding.evidence?.snippet && <pre>{finding.evidence.snippet}</pre>}
      {finding.evidence?.details && <FindingEvidence details={finding.evidence.details} />}
    </li>)}
  </ul>;
}

function FindingEvidence({ details }: { readonly details: Readonly<Record<string, unknown>> }) {
  const entries = Object.entries(details);
  // Use the analyzer's persisted hit URLs; do not infer consent from the rollup.
  const hits = entries.flatMap(([key, value]) => {
    const match = /^hit\[(\d+)\]\.url$/.exec(key);
    return match && typeof value === 'string' ? [{ index: match[1], url: value }] : [];
  });
  return <>
    {hits.length > 0 && <table>
      <caption>Captured tag hits</caption>
      <thead><tr><th scope="col">Request URL</th><th scope="col">Captured at</th><th scope="col">gcs</th></tr></thead>
      <tbody>{hits.map(hit => <tr key={hit.index}>
        <td><code>{hit.url}</code></td>
        <td>{String(details[`hit[${hit.index}].capturedAt`] ?? '—')}</td>
        <td>{String(details[`hit[${hit.index}].gcs`] ?? '—')}</td>
      </tr>)}</tbody>
    </table>}
    <details><summary>Evidence</summary>
      <dl>{entries.map(([key, value]) => <div key={key}>
        <dt>{key}</dt><dd>{typeof value === 'string' ? value : JSON.stringify(value)}</dd>
      </div>)}</dl>
    </details>
  </>;
}
