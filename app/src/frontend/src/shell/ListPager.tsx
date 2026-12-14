/**
 * Compact offset pager for the shell's windowed lists (projects, audits).
 * The store keeps ONE server page per list (contracts/store WindowedPage), so
 * older rows stay reachable by moving the window instead of growing it: the
 * list never holds more than `limit` rows (FS-CRAWL-002 §7.4).
 *
 * @module shell/ListPager
 */

import { Button, Group, Text } from '@mantine/core';
import type { WindowedPage } from '../contracts/store/state';

/** Pager props: the current window and the offset change handler. */
export interface ListPagerProps<T> {
  /** Testid prefix (`${id}-pager`, `${id}-page-prev`, `${id}-page-next`). */
  readonly id: string;
  /** The current list window, when loaded. */
  readonly page: WindowedPage<T> | null;
  /** Requests the window starting at `offset`. */
  readonly onPage: (offset: number) => void;
}

/** Renders nothing while the whole list fits in one window. */
export function ListPager<T>({ id, page, onPage }: ListPagerProps<T>) {
  if (!page || page.total <= page.limit) return null;
  const from = page.total === 0 ? 0 : page.offset + 1;
  const to = Math.min(page.offset + page.items.length, page.total);
  const hasPrev = page.offset > 0;
  const hasNext = page.offset + page.limit < page.total;
  return (
    <Group justify="space-between" mt="sm" data-testid={`${id}-pager`}>
      <Text size="xs" c="dimmed">
        {from}–{to} of {page.total}
      </Text>
      <Group gap={6}>
        <Button
          size="compact-xs"
          variant="default"
          disabled={!hasPrev}
          onClick={() => onPage(Math.max(0, page.offset - page.limit))}
          data-testid={`${id}-page-prev`}
        >
          Previous
        </Button>
        <Button
          size="compact-xs"
          variant="default"
          disabled={!hasNext}
          onClick={() => onPage(page.offset + page.limit)}
          data-testid={`${id}-page-next`}
        >
          Next
        </Button>
      </Group>
    </Group>
  );
}
