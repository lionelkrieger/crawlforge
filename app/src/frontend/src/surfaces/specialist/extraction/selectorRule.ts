/**
 * Selector capture + preview helpers for the UI-19 Finder-style rule builder
 * (WP-12-07; FS-CRAWL-001 §8.7 query builder, criterion #42; reopens WP-06-05
 * "Finder picker has no send-to-extraction/scoping path").
 *
 * The resilient CSS engine and the positional XPath alternative come from the
 * bundled Finder picker (`tools/picker/selectorEngine`, `@medv/finder` —
 * offline, no network). This module adds the extraction/scoping projection:
 * a captured selector becomes a typed extraction rule, and the match-count
 * preview is the count the crawl will actually see.
 *
 * @module surfaces/specialist/extraction/selectorRule
 */

import { captureSelector, countCssMatches, type SelectorCapture } from '../../../tools/picker/selectorEngine';
import { countXPathMatches } from '../../../tools/picker/xpath';
import type { ExtractionRuleFormValue } from './extractionPayload';
import { ruleFromCapturedSelector } from './extractionPayload';

/** One captured selector with both syntaxes and their match previews. */
export type SelectorSelection = SelectorCapture;

/** Result of previewing a selector against the capture root. */
export interface SelectorPreview {
  readonly count: number;
  readonly error: string | null;
}

/** Captures a resilient selector for an element within the capture root. */
export function captureSelection(element: Element, root: Element): SelectorSelection {
  return captureSelector(element, root);
}

/** Previews a CSS or XPath selector against the capture root. */
export function previewSelector(root: Element, selector: string, method: 'css' | 'xpath'): SelectorPreview {
  if (method === 'xpath') {
    const result = countXPathMatches(root, selector);
    return { count: result.count, error: result.error };
  }
  const result = countCssMatches(root, selector);
  return { count: result.count, error: result.error };
}

/** Projects a captured selection onto a typed extraction rule (UI-19 send target). */
export function selectionToRule(
  selection: SelectorSelection,
  method: 'css' | 'xpath',
  name?: string
): ExtractionRuleFormValue {
  const selector = method === 'xpath' ? selection.xpath : selection.css;
  return ruleFromCapturedSelector(selector, { method, name });
}

/** The selector string for the chosen method. */
export function selectorForMethod(selection: SelectorSelection, method: 'css' | 'xpath'): string {
  return method === 'xpath' ? selection.xpath : selection.css;
}
