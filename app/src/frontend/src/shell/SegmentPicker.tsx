/**
 * Segment picker for the report surfaces (UI-11…UI-16; UI-06 also mounts the
 * picker in every report surface, FS-CRAWL-001 §8.7).
 *
 * Loads the saved segments for the CURRENT audit through `segments.list`
 * (`auditId` makes each row's `count` the member URL count) and renders
 * `name (count)`. The selected segment's rule tree is handed to the surface,
 * which applies it client-side with `segmentMatcher` (WP-12-18).
 *
 * @module shell/SegmentPicker
 */

import { useEffect, useState } from 'react';
import { Group, Text } from '@mantine/core';
import type { LoopbackApiClient } from '../contracts/api/client';
import { isSegmentArray, type Segment, type SegmentRuleTree } from '../contracts/api/segments';

/** Picker props. */
export interface SegmentPickerProps {
  /** Audit whose stored URLs are counted; null disables the count. */
  readonly auditId: string | null;
  /** Loopback client; null renders the offline hint. */
  readonly api: LoopbackApiClient | null;
  /** Selected segment id (null = all URLs). */
  readonly value: string | null;
  /** Fires with the selected segment (null clears the filter). */
  readonly onChange: (segment: Segment | null) => void;
  /** Optional label override. */
  readonly label?: string;
}

/** Convenience: the selected segment's rule tree, or null. */
export function selectedRuleTree(segment: Segment | null): SegmentRuleTree | null {
  return segment ? segment.ruleTree : null;
}

/** The report-surface segment picker. */
export function SegmentPicker({ auditId, api, value, onChange, label = 'Segment' }: SegmentPickerProps) {
  const [segments, setSegments] = useState<readonly Segment[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    let cancelled = false;
    if (!api) {
      setSegments([]);
      setLoading(false);
      return;
    }
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    const query: Record<string, unknown> = { offset: 0, limit: 200 };
    if (auditId) query.auditId = auditId;
    void api.request('segments.list', { query, signal: controller.signal })
      .then((envelope) => {
        if (cancelled || controller.signal.aborted) return;
        if (envelope.error || !envelope.data) {
          setError(envelope.error?.message ?? 'Segments unavailable.');
          return;
        }
        setSegments(isSegmentArray(envelope.data) ? envelope.data : []);
      })
      .catch(() => {
        if (!cancelled && !controller.signal.aborted) setError('Segments unavailable.');
      })
      .finally(() => {
        if (!cancelled && !controller.signal.aborted) setLoading(false);
      });
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [api, auditId]);

  return (
    <Group gap={6} wrap="nowrap" data-testid="segment-picker">
      <Text size="xs" fw={600} c="dimmed">{label}</Text>
      <select
        aria-label={label}
        value={value ?? ''}
        onChange={(event) => {
          const id = event.target.value;
          onChange(id.length === 0 ? null : segments.find((segment) => segment.id === id) ?? null);
        }}
        data-testid="segment-picker-select"
        style={{ minWidth: 180 }}
        disabled={loading && segments.length === 0}
      >
        <option value="">All URLs</option>
        {segments.map((segment) => (
          <option key={segment.id} value={segment.id}>
            {segment.name} ({segment.count})
          </option>
        ))}
      </select>
      {error ? <Text size="xs" c="var(--cf-danger)" data-testid="segment-picker-error">{error}</Text> : null}
    </Group>
  );
}
