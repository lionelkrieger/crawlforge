// @vitest-environment jsdom
import { expect, it } from 'vitest';
import { UserDictionarySection } from '../../../src/frontend/src/surfaces/settings/UserDictionarySection';
import { click, fakeServices, fire, flush, ok, render, type } from '../shell/helpers';

it('adds and removes a word only for the chosen language', async () => {
  let entries = [{ word: 'CrawlForge', language: 'en' }];
  const { services, calls } = fakeServices({
    '/api/dictionary': call => {
      if (call.method === 'POST') {
        const entry = JSON.parse(call.body!);
        entries = [...entries, entry];
        return ok({ ...entry, added: true });
      }
      const query = new URL(call.url).searchParams;
      const language = query.get('language');
      if (call.method === 'DELETE') {
        const word = query.get('word');
        entries = entries.filter(row => row.word !== word || row.language !== language);
        return ok({ word, language, removed: true });
      }
      return ok(entries.filter(row => !language || row.language === language));
    },
  });
  const { container, unmount } = await render(<UserDictionarySection api={services.api!} />);
  const input = (name: string) => container.querySelector<HTMLInputElement>(`input[name=${name}]`)!;
  try {
    type(input('filter'), 'fr');
    fire(container.querySelectorAll('form')[0], 'submit');
    await flush();
    expect(container.textContent).toContain('No words found');
    type(input('word'), 'CrawlForge');
    type(input('language'), 'fr');
    fire(container.querySelectorAll('form')[1], 'submit');
    await flush();
    expect(container.textContent).toContain('Word added.');
    expect(JSON.parse(calls.find(call => call.method === 'POST')!.body!)).toEqual({ word: 'CrawlForge', language: 'fr' });
    const remove = [...container.querySelectorAll('button')].find(node => node.textContent === 'Remove CrawlForge (fr)')!;
    click(remove);
    await flush();
    const request = calls.find(call => call.method === 'DELETE')!;
    expect(request.body).toBeNull();
    expect(Object.fromEntries(new URL(request.url).searchParams)).toEqual({ word: 'CrawlForge', language: 'fr' });
    expect(container.textContent).toContain('Word removed.');
    expect(entries).toEqual([{ word: 'CrawlForge', language: 'en' }]);
  } finally {
    unmount();
  }
});
