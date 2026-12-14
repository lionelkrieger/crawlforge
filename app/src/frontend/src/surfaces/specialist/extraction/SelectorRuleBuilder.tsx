/**
 * UI-19 Finder-style selector rule builder (WP-12-07; FS-CRAWL-001 §8.7 query
 * builder, criterion #42; reopens WP-06-05 "Finder selector picker exists in
 * tools but no send-to-extraction/scoping path").
 *
 * Point-and-click capture inside a caller-supplied root: the resilient CSS
 * selector and the positional XPath alternative are produced together, the
 * match count previews what the crawl will see, and the selection is sent
 * either into a new extraction rule (typed form value) or into scoping
 * (selector + XPath). The component performs no fetching and edits no
 * configuration itself — the parent owns both handoffs.
 *
 * @module surfaces/specialist/extraction/SelectorRuleBuilder
 */

import { useEffect, useMemo, useState } from 'react';
import { Button, Group, Paper, Select, Stack, Text, TextInput } from '@mantine/core';
import { IconSearch, IconX } from '../../../theme/icons';
import { captureSelection, previewSelector, selectorForMethod, selectionToRule, type SelectorSelection } from './selectorRule';

/** Props for the selector rule builder. */
export interface SelectorRuleBuilderProps {
  /** Capture root (a sandbox element rendering the target document). */
  readonly root: HTMLElement | null;
  /** Emits the typed extraction rule for the current selection. */
  readonly onSendToExtraction: (rule: ReturnType<typeof selectionToRule>) => void;
  /** Emits the raw selection for a scoping handoff (content scope / path scope). */
  readonly onSendToScoping?: (selection: SelectorSelection) => void;
  /** Notifies the parent of the current selection (preview / telemetry-free). */
  readonly onSelectionChange?: (selection: SelectorSelection | null) => void;
  readonly testId?: string;
}

/** Method choices for the captured selector. */
const METHOD_OPTIONS = [
  { value: 'css', label: 'CSS selector' },
  { value: 'xpath', label: 'XPath alternative' }
] as const;

/** The Finder-style selector rule builder. */
export function SelectorRuleBuilder({
  root,
  onSendToExtraction,
  onSendToScoping,
  onSelectionChange,
  testId = 'selector-rule-builder'
}: SelectorRuleBuilderProps) {
  const [selection, setSelection] = useState<SelectorSelection | null>(null);
  const [method, setMethod] = useState<'css' | 'xpath'>('css');
  const [name, setName] = useState('');
  const [picking, setPicking] = useState(false);

  // Capture phase: one click on the root picks the clicked element.
  useEffect(() => {
    if (!picking || !root) return;
    const handleClick = (event: MouseEvent) => {
      event.preventDefault();
      event.stopPropagation();
      const target = event.target;
      if (target instanceof Element && root.contains(target)) {
        const captured = captureSelection(target, root);
        setSelection(captured);
        setPicking(false);
        onSelectionChange?.(captured);
      }
    };
    root.addEventListener('click', handleClick, true);
    return () => root.removeEventListener('click', handleClick, true);
  }, [picking, root, onSelectionChange]);

  const selector = selection ? selectorForMethod(selection, method) : '';
  const preview = useMemo(
    () => (root && selector ? previewSelector(root, selector, method) : null),
    [root, selector, method]
  );

  const clear = () => {
    setSelection(null);
    setName('');
    setPicking(false);
    onSelectionChange?.(null);
  };

  return (
    <Paper withBorder p="sm" data-testid={testId}>
      <Group justify="space-between" mb={8}>
        <Text size="xs" fw={600} tt="uppercase" lts={0.5} c="dimmed">
          Finder selector builder
        </Text>
        {selection ? (
          <Button
            size="compact-xs"
            variant="subtle"
            color="red"
            leftSection={<IconX size={12} />}
            onClick={clear}
            data-testid={`${testId}-clear`}
          >
            Clear
          </Button>
        ) : null}
      </Group>

      <Stack gap={8}>
        <Group gap={8}>
          <Button
            size="compact-sm"
            leftSection={<IconSearch size={14} />}
            onClick={() => setPicking((value) => !value)}
            data-testid={`${testId}-pick`}
            variant={picking ? 'filled' : 'default'}
          >
            {picking ? 'Click an element…' : 'Pick an element'}
          </Button>
          {preview ? (
            <span className="cf-explorer-count" data-testid={`${testId}-match-count`}>
              <IconSearch size={12} /> {preview.count} match{preview.count === 1 ? '' : 'es'}
            </span>
          ) : null}
        </Group>

        {selection ? (
          <>
            <Stack gap={4}>
              <Text size="xs" c="dimmed" data-testid={`${testId}-tag`}>
                {selection.tag} — {selection.textPreview || '(no text)'}
              </Text>
              <Text size="xs" ff="monospace" c="dimmed" style={{ wordBreak: 'break-all' }} data-testid={`${testId}-css`}>
                {selection.css}
              </Text>
              <Text size="xs" ff="monospace" c="dimmed" style={{ wordBreak: 'break-all' }} data-testid={`${testId}-xpath`}>
                {selection.xpath}
              </Text>
              {preview?.error ? (
                <span className="cf-explorer-error" data-testid={`${testId}-error`}>
                  {preview.error}
                </span>
              ) : null}
            </Stack>

            <Select
              label="Selector syntax"
              size="xs"
              data-testid={`${testId}-method`}
              data-value={method}
              value={method}
              onChange={(value) => setMethod(value === 'xpath' ? 'xpath' : 'css')}
              data={METHOD_OPTIONS.map((entry) => ({ value: entry.value, label: entry.label }))}
            />

            <TextInput
              label="Rule name"
              size="xs"
              placeholder="e.g. article-title"
              value={name}
              onChange={(event) => setName(event.currentTarget.value)}
              data-testid={`${testId}-name`}
            />

            <Group gap={8}>
              <Button
                size="compact-sm"
                onClick={() => selection && onSendToExtraction(selectionToRule(selection, method, name))}
                data-testid={`${testId}-send-extraction`}
              >
                Send to extraction
              </Button>
              {onSendToScoping ? (
                <Button
                  size="compact-sm"
                  variant="default"
                  onClick={() => selection && onSendToScoping(selection)}
                  data-testid={`${testId}-send-scoping`}
                >
                  Send to scoping
                </Button>
              ) : null}
            </Group>
          </>
        ) : (
          <Text size="xs" c="dimmed">
            Pick an element inside the preview to capture a resilient CSS selector with its XPath alternative. The
            preview counts the matches the crawl will see.
          </Text>
        )}
      </Stack>
    </Paper>
  );
}
