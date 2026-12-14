/**
 * Custom definition payload codec + validation (WP-12-07, UI-04;
 * FS-CRAWL-001 §7.9/§7.16/§7.17). The TS codec must agree with the backend
 * CustomDefinitionPayload/CustomSelectorEncoding so a rule authored in the UI
 * is exactly the rule the engine runs.
 */

import { describe, expect, it } from 'vitest';
import {
  EMPTY_DEFINITION,
  addRule,
  decodeSelector,
  encodeSelector,
  isDefinitionValid,
  moveRule,
  newRule,
  parseDefinitionPayload,
  removeRule,
  ruleFromCapturedSelector,
  serializeDefinitionPayload,
  selectorMethodOf,
  updateRule,
  validateDefinitionPayload
} from '../../../src/frontend/src/surfaces/specialist/extraction';

describe('selector codec (mirror of CustomSelectorEncoding)', () => {
  it('round-trips source token + method + capture target', () => {
    const cases: ReadonlyArray<readonly [string, string, string, string | null, string]> = [
      ['.price', 'auto', 'text', null, '.price'],
      ['rendered:.price', 'rendered', 'text', null, '.price'],
      ['both:xpath://h1', 'both', 'text', null, 'xpath://h1'],
      ['raw:regex:<title>(.*)</title>', 'raw', 'text', null, 'regex:<title>(.*)</title>'],
      ['h1::outer', 'auto', 'outer-markup', null, 'h1'],
      ['.box ::markup', 'auto', 'inner-markup', null, '.box'],
      ['a @href', 'auto', 'attribute', 'href', 'a']
    ];

    for (const [selector, source, target, attributeName, body] of cases) {
      const decoded = decodeSelector(selector);
      expect(decoded.source).toBe(source);
      expect(decoded.target).toBe(target);
      expect(decoded.attributeName).toBe(attributeName);
      expect(decoded.body).toBe(body);
    }
  });

  it('degrades malformed tokens to the baseline without throwing', () => {
    expect(decodeSelector(null).source).toBe('auto');
    expect(decodeSelector('').target).toBe('text');
    expect(decodeSelector('   ').body).toBe('');
    // A bare source token is accepted by both codecs (backend parity): the
    // remainder is empty and the source is honoured.
    expect(decodeSelector('raw:').source).toBe('raw');
    expect(decodeSelector('raw:').body).toBe('');
  });

  it('encodes a typed form rule into the canonical selector string', () => {
    const rule = {
      ...newRule(),
      selector: '.price',
      source: 'rendered' as const,
      target: 'attribute' as const,
      attributeName: 'data-price'
    };
    expect(encodeSelector(rule)).toBe('rendered:.price @data-price');
    expect(decodeSelector(encodeSelector(rule)).attributeName).toBe('data-price');
  });

  it('detects the selector method from the body', () => {
    expect(selectorMethodOf('xpath://h1')).toBe('xpath');
    expect(selectorMethodOf('regex:Order (\\d+)')).toBe('regex');
    expect(selectorMethodOf('.price')).toBe('css');
  });
});

describe('payload parse/serialize round-trip', () => {
  it('parses typed values, bounds, source, capture target and path scoping', () => {
    const json = JSON.stringify({
      rules: [
        {
          name: 'price',
          selector: 'rendered:.price @data-price',
          valueType: 1,
          allowMultiple: false,
          maxLength: 32,
          required: true
        },
        { name: 'tags', selector: 'both:li.tag', valueType: 0, allowMultiple: true }
      ],
      searchItems: [
        {
          key: 'deal',
          pattern: 'deal',
          isRegex: false,
          negativeTerms: ['sold out'],
          rawMarkup: false,
          pathInclude: ['/products'],
          pathExclude: ['/drafts']
        }
      ],
      snippets: [
        { key: 's1', name: 'Snippet', javascript: "cf.submit('v', 1);", maxRows: 25, timeoutMs: 1500 }
      ]
    });

    const parsed = parseDefinitionPayload(json);
    expect(parsed.rules).toHaveLength(2);
    expect(parsed.rules[0]).toMatchObject({
      name: 'price',
      selector: '.price',
      source: 'rendered',
      target: 'attribute',
      attributeName: 'data-price',
      valueType: 'number',
      maxLength: 32,
      required: true
    });
    expect(parsed.rules[1].source).toBe('both');
    expect(parsed.rules[1].allowMultiple).toBe(true);
    expect(parsed.searchItems[0].negativeTerms).toEqual(['sold out']);
    expect(parsed.searchItems[0].pathInclude).toEqual(['/products']);
    expect(parsed.snippets[0].timeoutMs).toBe(1500);

    const reparsed = parseDefinitionPayload(serializeDefinitionPayload(parsed));
    expect(reparsed.rules).toEqual(parsed.rules);
    expect(reparsed.searchItems).toEqual(parsed.searchItems);
    expect(reparsed.snippets).toEqual(parsed.snippets);
  });

  it('emits the baseline bare array for a rules-only payload', () => {
    const value = addRule(EMPTY_DEFINITION, { ...newRule(), name: 'price', selector: '.price' });
    const json = serializeDefinitionPayload(value);
    expect(Array.isArray(JSON.parse(json))).toBe(true);
    expect(JSON.parse(json)[0]).toMatchObject({ name: 'price', selector: '.price', valueType: 0 });
  });

  it('emits the object document when search items or snippets exist', () => {
    const value = addRule(EMPTY_DEFINITION, { ...newRule(), name: 'price', selector: '.price' });
    const withSnippet = { ...value, snippets: [{ key: 's', name: 'S', javascript: '1', maxRows: 10, timeoutMs: null, pathInclude: [], pathExclude: [], isolated: true }] };
    const parsed = JSON.parse(serializeDefinitionPayload(withSnippet));
    expect(parsed.rules).toHaveLength(1);
    expect(parsed.searchItems).toEqual([]);
    expect(parsed.snippets).toHaveLength(1);
  });

  it('tolerates malformed JSON and malformed members', () => {
    expect(parseDefinitionPayload(null)).toEqual(EMPTY_DEFINITION);
    expect(parseDefinitionPayload('not-json')).toEqual(EMPTY_DEFINITION);
    const partial = parseDefinitionPayload('{"rules":[{"name":""},{"name":"ok","valueType":99}]}');
    expect(partial.rules).toHaveLength(1);
    expect(partial.rules[0].valueType).toBe('text');
  });
});

describe('validation + immutable row operations', () => {
  it('flags missing names, selectors, attribute names and bounds', () => {
    const value = addRule(EMPTY_DEFINITION, { ...newRule(), name: '', selector: '' });
    const errors = validateDefinitionPayload(value);
    expect(errors['rules[0].name']).toBeTruthy();
    expect(errors['rules[0].selector']).toBeTruthy();

    const attribute = addRule(EMPTY_DEFINITION, { ...newRule(), name: 'a', selector: 'a', target: 'attribute', attributeName: null });
    expect(validateDefinitionPayload(attribute)['rules[0].attributeName']).toBeTruthy();

    const badLength = addRule(EMPTY_DEFINITION, { ...newRule(), name: 'a', selector: 'a', maxLength: 0 });
    expect(validateDefinitionPayload(badLength)['rules[0].maxLength']).toBeTruthy();

    expect(isDefinitionValid(addRule(EMPTY_DEFINITION, { ...newRule(), name: 'a', selector: 'a' }))).toBe(true);
  });

  it('adds, updates, removes and reorders rules immutably', () => {
    const first = addRule(EMPTY_DEFINITION, { ...newRule(), name: 'a', selector: 'a' });
    const second = addRule(first, { ...newRule(), name: 'b', selector: 'b' });
    expect(second.rules.map((rule) => rule.name)).toEqual(['a', 'b']);

    expect(updateRule(second, 0, { required: true }).rules[0].required).toBe(true);
    expect(moveRule(second, 0, 1).rules.map((rule) => rule.name)).toEqual(['b', 'a']);
    expect(moveRule(second, 0, -1).rules.map((rule) => rule.name)).toEqual(['a', 'b']);
    expect(removeRule(second, 0).rules.map((rule) => rule.name)).toEqual(['b']);
  });
});

describe('Finder capture → rule (UI-19 send target)', () => {
  it('projects a captured selector onto a typed rule', () => {
    const rule = ruleFromCapturedSelector('./main[1]/article[1]/p[2]', { method: 'xpath', name: 'lead' });
    expect(rule.name).toBe('lead');
    expect(rule.selector).toBe('xpath:./main[1]/article[1]/p[2]');
    expect(rule.source).toBe('auto');
    expect(rule.target).toBe('text');
    expect(encodeSelector(rule)).toBe('xpath:./main[1]/article[1]/p[2]');
  });

  it('keeps a CSS capture as CSS', () => {
    const rule = ruleFromCapturedSelector('h2.post-title');
    expect(rule.selector).toBe('h2.post-title');
    expect(selectorMethodOf(rule.selector)).toBe('css');
  });
});
