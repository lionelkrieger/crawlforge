// @vitest-environment jsdom
/**
 * Consent visit selector proofs (WP-12-12, UI-16; CR-035 §1).
 *
 * The selector is a controlled view-model over the recorded visits: the state
 * token comes from the locked ConsentStateWire vocabulary and the labels follow
 * CR-035 §1. These proofs drive the real rendered native <select> (a keyboard
 * operable control) and the pure default helper; they never call the surface,
 * parse a timeline or infer a state from commands:
 *  - the recorded `none` visit is preferred even when it is listed last;
 *  - no `none` option is invented when none was recorded;
 *  - an empty timeline reads as "No recorded visit";
 *  - a lone recorded visit still carries its label;
 *  - switching returns the exact recorded token;
 *  - applied visits read as accepted/rejected, failed or unverified ones read as
 *    attempts with their outcome (never as success);
 *  - a rerender for a different URL whose visits lack the previous state shows no
 *    stale success and never substitutes another visit.
 */

import { describe, expect, it, vi } from 'vitest';
import { act } from 'react';
import {
  ConsentVisitSelector,
  consentVisitLabel,
  defaultConsentVisit,
  type ConsentVisitOption
} from '../../../src/frontend/src/surfaces/martech/ConsentVisitSelector';
import { byTestId, render } from '../shell/helpers';

const NONE: ConsentVisitOption = { state: 'none', interaction: 'not-required' };
const ACCEPTED: ConsentVisitOption = { state: 'accepted', interaction: 'applied' };
const REJECTED: ConsentVisitOption = { state: 'rejected', interaction: 'applied' };
const FAILED_ACCEPT: ConsentVisitOption = { state: 'accepted', interaction: 'failed' };
const UNKNOWN_ACCEPT: ConsentVisitOption = { state: 'accepted', interaction: 'unknown' };
const FAILED_REJECT: ConsentVisitOption = { state: 'rejected', interaction: 'failed' };
const UNKNOWN_REJECT: ConsentVisitOption = { state: 'rejected', interaction: 'unknown' };

/** Drives the native select through React's onChange, as a keyboard user would. */
function selectVisit(select: HTMLSelectElement, value: string): void {
  act(() => {
    const setter = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')?.set;
    if (setter) setter.call(select, value);
    else select.value = value;
    select.dispatchEvent(new Event('change', { bubbles: true }));
  });
}

function options(view: { readonly container: HTMLElement }): string[] {
  return [...view.container.querySelectorAll('option')].map(option => option.textContent ?? '');
}

describe('defaultConsentVisit — pure default selection', () => {
  it('prefers the recorded none visit even when it is the last entry', () => {
    expect(defaultConsentVisit([ACCEPTED, REJECTED, NONE])).toBe('none');
    expect(defaultConsentVisit([NONE])).toBe('none');
  });

  it('does not invent a none visit when none was not recorded', () => {
    expect(defaultConsentVisit([ACCEPTED, REJECTED])).toBe('accepted');
    expect(defaultConsentVisit([REJECTED])).toBe('rejected');
  });

  it('returns no visit for an empty timeline', () => {
    expect(defaultConsentVisit([])).toBeNull();
  });
});

describe('consentVisitLabel — CR-035 §1 outcomes', () => {
  it('labels applied visits as consent accepted or rejected', () => {
    expect(consentVisitLabel(ACCEPTED)).toBe('Consent accepted');
    expect(consentVisitLabel(REJECTED)).toBe('Consent rejected');
  });

  it('labels failed and unverified actions as attempts, never as success', () => {
    expect(consentVisitLabel(FAILED_ACCEPT)).toBe('Accept attempted (failed)');
    expect(consentVisitLabel(FAILED_REJECT)).toBe('Reject attempted (failed)');
    expect(consentVisitLabel(UNKNOWN_ACCEPT)).toBe('Accept attempted (unverified)');
    expect(consentVisitLabel(UNKNOWN_REJECT)).toBe('Reject attempted (unverified)');
  });

  it('labels the none visit as no interaction and never infers a state from interaction', () => {
    expect(consentVisitLabel(NONE)).toBe('No interaction');
    // The recorded state token is authoritative: an inconsistent interaction
    // must not relabel a none visit as an accepted/rejected success.
    expect(consentVisitLabel({ state: 'none', interaction: 'applied' })).toBe('No interaction');
  });
});

describe('ConsentVisitSelector — rendered control', () => {
  it('is a native keyboard-accessible select with an accessible name', async () => {
    const view = await render(
      <ConsentVisitSelector visits={[ACCEPTED, REJECTED]} selected={null} onSelect={() => undefined} />
    );
    try {
      const select = view.container.querySelector<HTMLSelectElement>('select');
      expect(select).not.toBeNull();
      expect(select!.tagName).toBe('SELECT');
      // Native controls are in the tab order without a positive tabindex.
      expect(select!.tabIndex).toBe(0);
      const label = view.container.querySelector('label');
      expect(label?.textContent).toBe('Recorded consent visit');
      expect(label?.getAttribute('for')).toBe(select!.id);
      expect(select!.id).not.toBe('');
    } finally {
      view.unmount();
    }
  });

  it('reports an empty timeline as no recorded visit', async () => {
    const view = await render(<ConsentVisitSelector visits={[]} selected={null} onSelect={() => undefined} />);
    try {
      expect(byTestId(view.container, 'consent-visit-empty')?.textContent).toBe('No recorded visit');
      expect(view.container.querySelector('select')?.value).toBe('');
      expect(options(view)).toEqual(['No recorded visit']);
    } finally {
      view.unmount();
    }
  });

  it('offers only the recorded visits and never invents a none option', async () => {
    const view = await render(
      <ConsentVisitSelector visits={[ACCEPTED, REJECTED]} selected={null} onSelect={() => undefined} />
    );
    try {
      expect(options(view)).toEqual(['Select a recorded visit', 'Consent accepted', 'Consent rejected']);
      expect(options(view)).not.toContain('No interaction');
      expect(byTestId(view.container, 'consent-visit-idle')?.textContent).toBe('Select a recorded visit.');
    } finally {
      view.unmount();
    }
  });

  it('labels a lone recorded visit', async () => {
    const view = await render(
      <ConsentVisitSelector visits={[ACCEPTED]} selected="accepted" onSelect={() => undefined} />
    );
    try {
      expect(byTestId(view.container, 'consent-visit-selected')?.textContent).toBe('Consent accepted');
      expect(options(view)).toEqual(['Select a recorded visit', 'Consent accepted']);
    } finally {
      view.unmount();
    }
  });

  it('returns the exact recorded token when the auditor switches visits', async () => {
    const onSelect = vi.fn();
    const view = await render(
      <ConsentVisitSelector visits={[ACCEPTED, REJECTED]} selected="accepted" onSelect={onSelect} />
    );
    try {
      const select = view.container.querySelector<HTMLSelectElement>('select')!;
      selectVisit(select, 'rejected');
      expect(onSelect).toHaveBeenCalledExactlyOnceWith('rejected');
      // The placeholder is not a visit token and must not be reported.
      selectVisit(select, '');
      expect(onSelect).toHaveBeenCalledExactlyOnceWith('rejected');
    } finally {
      view.unmount();
    }
  });

  it('follows the parent-selected state for the whole panel', async () => {
    const view = await render(
      <ConsentVisitSelector visits={[ACCEPTED, REJECTED]} selected="accepted" onSelect={() => undefined} />
    );
    try {
      const select = view.container.querySelector<HTMLSelectElement>('select')!;
      expect(select.value).toBe('accepted');
      view.rerender(
        <ConsentVisitSelector visits={[ACCEPTED, REJECTED]} selected="rejected" onSelect={() => undefined} />
      );
      expect(select.value).toBe('rejected');
      expect(byTestId(view.container, 'consent-visit-selected')?.textContent).toBe('Consent rejected');
    } finally {
      view.unmount();
    }
  });

  it('drops a stale success and never substitutes another visit when the URL changes', async () => {
    const onSelect = vi.fn();
    const view = await render(
      <ConsentVisitSelector visits={[ACCEPTED]} selected="accepted" onSelect={onSelect} />
    );
    try {
      expect(view.container.textContent).toContain('Consent accepted');
      // A different URL whose recorded visits no longer contain the previous state.
      view.rerender(
        <ConsentVisitSelector visits={[REJECTED]} selected="accepted" onSelect={onSelect} />
      );
      expect(view.container.textContent).not.toContain('Consent accepted');
      expect(byTestId(view.container, 'consent-visit-missing')?.textContent)
        .toBe('The selected visit was not recorded for this page.');
      // No automatic substitution: the control stays unset and nothing is reported.
      expect(view.container.querySelector('select')?.value).toBe('');
      expect(onSelect).not.toHaveBeenCalled();
    } finally {
      view.unmount();
    }
  });
});
