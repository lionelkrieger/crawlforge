// @vitest-environment jsdom
/**
 * UI-04 Extraction and search configuration tab (WP-12-07; FS-CRAWL-001
 * §7.9/§7.16/§7.17). Proves the typed rule/search/snippet editors, validation,
 * the single-URL test affordance and the serialized configuration document.
 */

import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  EMPTY_DEFINITION,
  ExtractionConfigPanel,
  type CustomDefinitionFormValue,
  type RuleTestRequest,
  type RuleTestResult
} from '../../../src/frontend/src/surfaces/specialist/extraction';
import { click, flush, byTestId, renderWithMantine, type Mounted } from './helpers';
import { useState } from 'react';

afterEach(() => {
  document.body.innerHTML = '';
});

/** Controlled harness owning the form value. */
function Harness({ onTestRule }: { readonly onTestRule?: (request: RuleTestRequest) => RuleTestResult }) {
  const [value, setValue] = useState<CustomDefinitionFormValue>(EMPTY_DEFINITION);
  return <ExtractionConfigPanel value={value} onChange={setValue} onTestRule={onTestRule} />;
}

async function mountPanel(onTestRule?: (request: RuleTestRequest) => RuleTestResult): Promise<Mounted> {
  const view = await renderWithMantine(<Harness onTestRule={onTestRule} />);
  await flush(20);
  return view;
}

describe('ExtractionConfigPanel — rule editors', () => {
  it('adds a rule and edits its name and selector', async () => {
    const view = await mountPanel();
    click(byTestId(view.container, 'config-panel-extraction-add-rule')!);
    await flush(20);

    expect(byTestId(view.container, 'extraction-rule-0')).not.toBeNull();
    const name = byTestId(view.container, 'extraction-rule-name-0') as HTMLInputElement;
    const selector = byTestId(view.container, 'extraction-rule-selector-0') as HTMLInputElement;

    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!;
    setter.call(name, 'price');
    name.dispatchEvent(new Event('input', { bubbles: true }));
    await flush(20);
    setter.call(selector, '.price');
    selector.dispatchEvent(new Event('input', { bubbles: true }));
    await flush(20);

    // The serialized configuration document carries the typed rule.
    expect(byTestId(view.container, 'config-panel-extraction-payload')!.textContent).toContain('"name":"price"');
    expect(byTestId(view.container, 'config-panel-extraction-payload')!.textContent).toContain('"selector":".price"');
    view.unmount();
  });

  it('flags a missing rule name and selector', async () => {
    const view = await mountPanel();
    click(byTestId(view.container, 'config-panel-extraction-add-rule')!);
    await flush(20);
    const text = view.container.textContent ?? '';
    expect(text).toContain('Rule name is required.');
    expect(text).toContain('Selector is required.');
    view.unmount();
  });

  it('adds search items and snippets', async () => {
    const view = await mountPanel();
    click(byTestId(view.container, 'config-panel-extraction-add-search')!);
    click(byTestId(view.container, 'config-panel-extraction-add-snippet')!);
    await flush(20);

    expect(byTestId(view.container, 'search-item-0')).not.toBeNull();
    expect(byTestId(view.container, 'snippet-0')).not.toBeNull();
    expect(byTestId(view.container, 'snippet-isolated-0')).not.toBeNull();
    expect(byTestId(view.container, 'config-panel-extraction-payload')!.textContent).toContain('"searchItems"');
    expect(byTestId(view.container, 'config-panel-extraction-payload')!.textContent).toContain('"snippets"');
    view.unmount();
  });
});

describe('ExtractionConfigPanel — single-URL test', () => {
  it('calls the injected tester with the selected definition and renders the result', async () => {
    const onTestRule = vi.fn((_request: RuleTestRequest) => ({
      values: ['19.99'],
      diagnostics: [{ itemKey: 'price', kind: 'invalid', message: 'coercion failed', count: 1 }],
      error: null
    } as RuleTestResult));

    const view = await mountPanel(onTestRule);
    click(byTestId(view.container, 'config-panel-extraction-add-rule')!);
    await flush(20);

    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!;
    setter.call(byTestId(view.container, 'extraction-rule-name-0') as HTMLInputElement, 'price');
    (byTestId(view.container, 'extraction-rule-name-0') as HTMLInputElement).dispatchEvent(new Event('input', { bubbles: true }));
    setter.call(byTestId(view.container, 'extraction-rule-selector-0') as HTMLInputElement, '.price');
    (byTestId(view.container, 'extraction-rule-selector-0') as HTMLInputElement).dispatchEvent(new Event('input', { bubbles: true }));
    setter.call(byTestId(view.container, 'config-panel-extraction-test-url') as HTMLInputElement, 'https://example.com/p');
    (byTestId(view.container, 'config-panel-extraction-test-url') as HTMLInputElement).dispatchEvent(new Event('input', { bubbles: true }));
    await flush(20);

    click(byTestId(view.container, 'config-panel-extraction-test-run')!);
    await flush(30);

    expect(onTestRule).toHaveBeenCalledTimes(1);
    const request = onTestRule.mock.calls[0][0] as unknown as { kind: string; url: string; render: boolean };
    expect(request.kind).toBe('rule');
    expect(request.url).toBe('https://example.com/p');
    expect(request.render).toBe(true);

    expect(byTestId(view.container, 'config-panel-extraction-test-values')!.textContent).toContain('19.99');
    expect(byTestId(view.container, 'config-panel-extraction-test-diagnostic-0')).not.toBeNull();
    view.unmount();
  });

  it('disables the test button without a tester', async () => {
    const view = await mountPanel();
    click(byTestId(view.container, 'config-panel-extraction-add-rule')!);
    await flush(20);
    expect((byTestId(view.container, 'config-panel-extraction-test-run') as HTMLButtonElement).disabled).toBe(true);
    view.unmount();
  });
});
