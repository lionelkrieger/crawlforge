// @vitest-environment jsdom
/**
 * UI-19 Finder-style selector rule builder (WP-12-07; FS-CRAWL-001 §8.7 query
 * builder, criterion #42; reopens WP-06-05 "Finder selector picker has no
 * send-to-extraction/scoping path").
 *
 * Point-and-click capture: a resilient CSS selector plus its positional XPath
 * alternative, a live match-count preview, and both send handoffs.
 */

import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  captureSelection,
  previewSelector,
  selectionToRule,
  selectorForMethod
} from '../../../src/frontend/src/surfaces/specialist/extraction/selectorRule';
import { SelectorRuleBuilder } from '../../../src/frontend/src/surfaces/specialist/extraction/SelectorRuleBuilder';
import { click, flush, byTestId, renderWithMantine } from './helpers';

const HTML = `
  <main>
    <h2 class="post-title">Local-first crawling</h2>
    <p class="lead">Offline first</p>
    <p class="lead">Second lead</p>
  </main>
`;

function mountRoot(): HTMLElement {
  const wrap = document.createElement('div');
  wrap.innerHTML = HTML;
  document.body.appendChild(wrap);
  return wrap;
}

/** Picks a Mantine Select option by its visible label (portal-rendered). */
async function selectOption(container: HTMLElement, testId: string, optionLabel: string): Promise<void> {
  click(byTestId(container, testId)!);
  await flush(20);
  const option = Array.from(document.querySelectorAll<HTMLElement>('[role="option"]'))
    .find((node) => (node.textContent ?? '').trim() === optionLabel);
  if (!option) throw new Error(`Select option not found: ${optionLabel}`);
  click(option);
  await flush(20);
}

afterEach(() => {
  document.body.innerHTML = '';
});

describe('selector capture + preview helpers', () => {
  it('captures a resilient CSS selector with a unique match count', () => {
    const root = mountRoot();
    const title = root.querySelector('h2.post-title')!;
    const selection = captureSelection(title, root);

    expect(selection.css.length).toBeGreaterThan(0);
    expect(selection.matchCount).toBe(1);
    expect(root.querySelectorAll(selection.css)).toHaveLength(1);
    expect(selection.tag).toBe('h2');
    expect(selection.textPreview).toBe('Local-first crawling');
    expect(selection.xpath.startsWith('./')).toBe(true);
    expect(selection.xpathMatchCount).toBe(1);
  });

  it('previews CSS and XPath counts and surfaces syntax errors', () => {
    const root = mountRoot();
    expect(previewSelector(root, 'p.lead', 'css').count).toBe(2);
    expect(previewSelector(root, 'p[', 'css').error).not.toBeNull();
    expect(previewSelector(root, './main[1]/p[2]', 'xpath').count).toBe(1);
    expect(previewSelector(root, './[[[', 'xpath').error).not.toBeNull();
  });

  it('projects a captured selection onto a typed extraction rule', () => {
    const root = mountRoot();
    const selection = captureSelection(root.querySelector('h2')!, root);

    const cssRule = selectionToRule(selection, 'css', 'title');
    expect(cssRule.name).toBe('title');
    expect(selectorForMethod(selection, 'css')).toBe(selection.css);

    const xpathRule = selectionToRule(selection, 'xpath', 'title');
    expect(xpathRule.selector).toBe(`xpath:${selection.xpath}`);
    expect(xpathRule.target).toBe('text');
  });
});

describe('SelectorRuleBuilder — point and click', () => {
  it('captures on click, previews the match count and sends to extraction/scoping', async () => {
    const root = mountRoot();
    const onSendToExtraction = vi.fn();
    const onSendToScoping = vi.fn();

    const view = await renderWithMantine(
      <SelectorRuleBuilder root={root} onSendToExtraction={onSendToExtraction} onSendToScoping={onSendToScoping} />
    );

    click(byTestId(view.container, 'selector-rule-builder-pick')!);
    await flush(20);
    click(root.querySelector('h2.post-title')!);
    await flush(20);

    expect(byTestId(view.container, 'selector-rule-builder-tag')!.textContent).toContain('h2');
    expect(byTestId(view.container, 'selector-rule-builder-css')!.textContent).toContain('post-title');
    expect(byTestId(view.container, 'selector-rule-builder-xpath')!.textContent).toContain('./');
    expect(byTestId(view.container, 'selector-rule-builder-match-count')!.textContent).toContain('1 match');

    click(byTestId(view.container, 'selector-rule-builder-send-extraction')!);
    expect(onSendToExtraction).toHaveBeenCalledTimes(1);
    const rule = onSendToExtraction.mock.calls[0][0] as { name: string; selector: string };
    expect(rule.selector.length).toBeGreaterThan(0);
    expect(root.querySelectorAll(rule.selector)).toHaveLength(1);

    click(byTestId(view.container, 'selector-rule-builder-send-scoping')!);
    expect(onSendToScoping).toHaveBeenCalledTimes(1);
    const selection = onSendToScoping.mock.calls[0][0] as { css: string; xpath: string };
    expect(selection.css).toBe(rule.selector);

    view.unmount();
  });

  it('switches to the XPath alternative', async () => {
    const root = mountRoot();
    const view = await renderWithMantine(<SelectorRuleBuilder root={root} onSendToExtraction={vi.fn()} />);

    click(byTestId(view.container, 'selector-rule-builder-pick')!);
    await flush(20);
    click(root.querySelector('p.lead')!);
    await flush(20);

    await selectOption(view.container, 'selector-rule-builder-method', 'XPath alternative');

    expect((byTestId(view.container, 'selector-rule-builder-method') as HTMLInputElement).getAttribute('data-value')).toBe('xpath');
    expect(byTestId(view.container, 'selector-rule-builder-match-count')!.textContent).toContain('1 match');
    view.unmount();
  });

  it('clears the selection', async () => {
    const root = mountRoot();
    const view = await renderWithMantine(<SelectorRuleBuilder root={root} onSendToExtraction={vi.fn()} />);
    click(byTestId(view.container, 'selector-rule-builder-pick')!);
    await flush(20);
    click(root.querySelector('h2')!);
    await flush(20);
    expect(byTestId(view.container, 'selector-rule-builder-clear')).not.toBeNull();
    click(byTestId(view.container, 'selector-rule-builder-clear')!);
    await flush(20);
    expect(byTestId(view.container, 'selector-rule-builder-clear')).toBeNull();
    view.unmount();
  });
});
