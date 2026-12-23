import { useId } from 'react';
import { isConsentStateWire, type ConsentStateWire } from '../../contracts/api/vocabulary';

/**
 * Recorded consent-visit selector for UI-16 (WP-12-12, CR-035 §1).
 *
 * The parent owns one selected state for the whole panel and resets it when the
 * URL (and its `consentTimeline`) changes. This component only renders the
 * recorded options and reports the auditor's choice as the exact recorded token.
 * It performs no route, timeline or command parsing, and it never derives a
 * visit's state from its commands: the recorded `state` token is authoritative.
 *
 * Labels follow CR-035 §1: `none` is "No interaction"; an applied accept/reject
 * is "Consent accepted"/"Consent rejected"; a failed or unverified accept/reject
 * is an attempt ("Accept attempted"/"Reject attempted") carrying its outcome,
 * never a successful interaction. An applied action does not prove the page
 * honoured it.
 */

/**
 * Interaction outcome recorded for one visit (CR-035 §1 wire field). This is a
 * view-model member of the selector, not a new analytics DTO: the state token
 * comes from the locked {@link ConsentStateWire} vocabulary.
 */
export type ConsentVisitInteraction = 'not-required' | 'applied' | 'failed' | 'unknown';

/** One recorded visit option handed to the selector by the parent. */
export interface ConsentVisitOption {
  /** Recorded visit state token; authoritative, never inferred from commands. */
  readonly state: ConsentStateWire;
  /** Recorded interaction outcome for that visit. */
  readonly interaction: ConsentVisitInteraction;
}

export interface ConsentVisitSelectorProps {
  /** Recorded visits for the current URL, already parsed by the parent. */
  readonly visits: readonly ConsentVisitOption[];
  /** The parent's single selected state for the panel; null before a choice. */
  readonly selected: ConsentStateWire | null;
  /** Reports the exact recorded token the auditor chose. */
  readonly onSelect: (state: ConsentStateWire) => void;
}

/** CR-035 §1 label for one recorded visit, including its interaction outcome. */
export function consentVisitLabel(visit: ConsentVisitOption): string {
  // The recorded state token wins: an inconsistent interaction never relabels it.
  if (visit.state === 'none') return 'No interaction';
  if (visit.interaction === 'applied') {
    return visit.state === 'accepted' ? 'Consent accepted' : 'Consent rejected';
  }
  const action = visit.state === 'accepted' ? 'Accept' : 'Reject';
  const outcome = visit.interaction === 'failed' ? 'failed'
    : visit.interaction === 'unknown' ? 'unverified' : 'not required';
  return `${action} attempted (${outcome})`;
}

/**
 * Pure default for a newly loaded page: the recorded `none` visit when one
 * exists (even when it is the last entry), otherwise the first recorded state.
 * Returns null when nothing was recorded; it never invents a `none` visit.
 */
export function defaultConsentVisit(visits: readonly ConsentVisitOption[]): ConsentStateWire | null {
  if (visits.length === 0) return null;
  const none = visits.find(visit => visit.state === 'none');
  return none ? none.state : (visits[0]?.state ?? null);
}

/**
 * Accessible controlled selector over the recorded consent visits. The parent
 * binds one state for the entire panel; switching here reports only the token,
 * so the parent must move the events, first request, platform time and verdict
 * together with it.
 */
export function ConsentVisitSelector({ visits, selected, onSelect }: ConsentVisitSelectorProps) {
  const controlId = useId();
  const active = visits.find(visit => visit.state === selected) ?? null;
  return (
    <div className="consent-visit-selector">
      <label htmlFor={controlId}>Recorded consent visit</label>
      <select
        id={controlId}
        data-testid="consent-visit-select"
        value={active?.state ?? ''}
        onChange={event => {
          const token = event.target.value;
          if (isConsentStateWire(token)) onSelect(token);
        }}
      >
        <option value="">{visits.length === 0 ? 'No recorded visit' : 'Select a recorded visit'}</option>
        {visits.map(visit => (
          <option key={visit.state} value={visit.state}>{consentVisitLabel(visit)}</option>
        ))}
      </select>
      {active ? (
        <p data-testid="consent-visit-selected">{consentVisitLabel(active)}</p>
      ) : visits.length === 0 ? (
        <p data-testid="consent-visit-empty">No recorded visit</p>
      ) : selected === null ? (
        <p data-testid="consent-visit-idle">Select a recorded visit.</p>
      ) : (
        <p data-testid="consent-visit-missing">The selected visit was not recorded for this page.</p>
      )}
    </div>
  );
}
