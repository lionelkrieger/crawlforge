import { useEffect, useState, type FormEvent } from 'react';
import type { AnalyticsResponse } from '../../contracts/api/analytics';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { EntityId } from '../../contracts/common/primitives';

export interface AnalyticsTaggingSurfaceProps {
  readonly api: LoopbackApiClient;
  readonly auditId: EntityId;
}

const VIEWS = ['Tag inventory', 'Consent', 'Findings'] as const;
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
    {state.kind === 'loading' && <p role="status">Loading analytics…</p>}
    {state.kind === 'error' && <p role="alert">{state.message}</p>}
    {state.kind === 'ready' && <AnalyticsReport view={view} data={state.data} />}
  </section>;
}

function AnalyticsReport({ view, data }: { readonly view: View; readonly data: AnalyticsResponse }) {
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
      {finding.evidence?.details && <details><summary>Evidence</summary>
        <dl>{Object.entries(finding.evidence.details).map(([key, value]) => <div key={key}>
          <dt>{key}</dt><dd>{typeof value === 'string' ? value : JSON.stringify(value)}</dd>
        </div>)}</dl>
      </details>}
    </li>)}
  </ul>;
}
