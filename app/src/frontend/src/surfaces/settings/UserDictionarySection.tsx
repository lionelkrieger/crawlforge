import { useEffect, useState, type FormEvent } from 'react';
import type { LoopbackApiClient } from '../../contracts/api/client';
import type { DictionaryEntry } from '../../contracts/api/dictionary';

const PAGE_SIZE = 25;

function describe(error: unknown) {
  return error instanceof Error ? error.message : 'The dictionary request failed.';
}

/** UI-21 section for the local, language-scoped spelling dictionary. */
export function UserDictionarySection({ api }: { readonly api: LoopbackApiClient }) {
  const [language, setLanguage] = useState('');
  const [offset, setOffset] = useState(0);
  const [total, setTotal] = useState(0);
  const [rows, setRows] = useState<readonly DictionaryEntry[]>();
  const [loadError, setLoadError] = useState<string>();
  const [feedback, setFeedback] = useState<{ ok: boolean; text: string }>();
  const [working, setWorking] = useState(false);
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    let current = true;
    setRows(undefined);
    setLoadError(undefined);
    void api.request('dictionary.list', { query: { language: language || undefined, offset, limit: PAGE_SIZE } })
      .then(response => {
        if (!current) return;
        if (response.error || response.data === null) throw new Error(response.error?.message ?? 'No dictionary response.');
        if (response.data.length === 0 && offset > 0) setOffset(offset - PAGE_SIZE);
        setRows(response.data);
        setTotal(response.pagination?.total ?? response.data.length);
      }).catch(error => { if (current) setLoadError(describe(error)); });
    return () => { current = false; };
  }, [api, language, offset, revision]);

  async function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (working) return;
    const form = event.currentTarget;
    const fields = new FormData(form);
    const word = String(fields.get('word') ?? '').trim();
    const tag = String(fields.get('language') ?? '').trim();
    if (!word || !tag) return;
    setWorking(true);
    setFeedback(undefined);
    try {
      const response = await api.request('dictionary.add', { body: { word, language: tag } });
      if (response.error || !response.data?.added) throw new Error(response.error?.message ?? 'The word was not added.');
      setFeedback({ ok: true, text: 'Word added.' });
      form.reset();
      setRevision(value => value + 1);
    } catch (error) {
      setFeedback({ ok: false, text: describe(error) });
    } finally {
      setWorking(false);
    }
  }

  async function remove(row: DictionaryEntry) {
    if (working) return;
    setWorking(true);
    setFeedback(undefined);
    try {
      const response = await api.request('dictionary.remove', { query: { word: row.word, language: row.language } });
      if (response.error || !response.data?.removed) throw new Error(response.error?.message ?? 'The word was not removed.');
      setFeedback({ ok: true, text: 'Word removed.' });
      setRevision(value => value + 1);
    } catch (error) {
      setFeedback({ ok: false, text: describe(error) });
    } finally {
      setWorking(false);
    }
  }

  return <section aria-label="User dictionary">
    <h3>User dictionary</h3>
    <form onSubmit={event => {
      event.preventDefault();
      setLanguage(String(new FormData(event.currentTarget).get('filter') ?? '').trim());
      setOffset(0);
      setRevision(value => value + 1);
    }}>
      <label>Filter by language <input name="filter" placeholder="All languages" /></label>{' '}
      <button type="submit">Filter dictionary</button>
    </form>
    {loadError ? <p role="alert">{loadError}</p> : !rows ? <p role="status">Loading dictionary…</p> : rows.length === 0
      ? <p>No words found.</p> : <table>
        <thead><tr><th scope="col">Word</th><th scope="col">Language</th><th scope="col">Action</th></tr></thead>
        <tbody>{rows.map(row => <tr key={JSON.stringify([row.word, row.language])}>
          <td>{row.word}</td><td>{row.language}</td>
          <td><button type="button" disabled={working} onClick={() => void remove(row)}>Remove {row.word} ({row.language})</button></td>
        </tr>)}</tbody>
      </table>}
    <button type="button" disabled={!rows || offset === 0} onClick={() => setOffset(offset - PAGE_SIZE)}>Previous words</button>{' '}
    <button type="button" disabled={!rows || offset + PAGE_SIZE >= total} onClick={() => setOffset(offset + PAGE_SIZE)}>Next words</button>
    {feedback && <p role={feedback.ok ? 'status' : 'alert'}>{feedback.text}</p>}
    <form onSubmit={add}>
      <fieldset disabled={working}>
        <legend>Add a word</legend>
        <label>Word <input name="word" required /></label>{' '}
        <label>Language tag <input name="language" defaultValue="en" required /></label>{' '}
        <button type="submit">Add word</button>
      </fieldset>
    </form>
  </section>;
}
