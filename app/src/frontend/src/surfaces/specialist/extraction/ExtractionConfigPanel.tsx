/**
 * UI-04 Extraction and search configuration tab (WP-12-07; FS-CRAWL-001
 * §7.9/§7.16/§7.17). Replaces the phase-09 placeholder panel.
 *
 * Three typed sections — extraction rules (CSS/XPath/regex method, capture
 * target, output type, multiple matches, source raw/rendered/both, length
 * bounds, path scoping), custom search (plain/regex terms, negative terms,
 * raw-markup targeting, path scoping) and JavaScript snippets (timeout,
 * isolation, row bound, path scoping) — plus a single-URL test mode that runs
 * a definition through the engine before the crawl starts.
 *
 * The panel is controlled and props-driven: the parent owns the form value and
 * the change callback; the test call is injected so the REST route (the Api
 * wiring seam) stays outside this component.
 *
 * @module surfaces/specialist/extraction/ExtractionConfigPanel
 */

import { useState } from 'react';
import {
  Button,
  Group,
  NumberInput,
  Paper,
  Select,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput
} from '@mantine/core';
import { IconPlay, IconPlus, IconX } from '../../../theme/icons';
import {
  EXTRACTION_SOURCES,
  EXTRACTION_TARGETS,
  EXTRACTION_VALUE_TYPES,
  SELECTOR_METHODS,
  type ExtractionSource,
  type ExtractionTarget,
  type ExtractionValueType,
  type SelectorMethod
} from './extractionKeys';
import {
  addRule,
  addSearchItem,
  addSnippet,
  moveRule,
  removeRule,
  removeSearchItem,
  removeSnippet,
  serializeDefinitionPayload,
  selectorMethodOf,
  updateRule,
  updateSearchItem,
  updateSnippet,
  validateDefinitionPayload,
  type CustomDefinitionFormValue,
  type ExtractionRuleFormValue,
  type SearchItemFormValue,
  type SnippetFormValue
} from './extractionPayload';

/** A single-URL test request (the Api route shape is the wiring seam's). */
export interface RuleTestRequest {
  readonly kind: 'rule' | 'search' | 'snippet';
  readonly url: string;
  readonly render: boolean;
  readonly definition: ExtractionRuleFormValue | SearchItemFormValue | SnippetFormValue;
}

/** One diagnostic returned by the single-URL test. */
export interface RuleTestDiagnostic {
  readonly itemKey: string;
  readonly kind: string;
  readonly message: string;
  readonly count: number;
}

/** Result of a single-URL test. */
export interface RuleTestResult {
  readonly values: readonly string[];
  readonly diagnostics: readonly RuleTestDiagnostic[];
  readonly error: string | null;
}

/** Props for the extraction/search configuration tab. */
export interface ExtractionConfigPanelProps {
  readonly value: CustomDefinitionFormValue;
  readonly onChange: (next: CustomDefinitionFormValue) => void;
  /** Single-URL test call (injected; the REST route is the wiring seam). */
  readonly onTestRule?: (request: RuleTestRequest) => Promise<RuleTestResult> | RuleTestResult;
  readonly testId?: string;
}

const METHOD_BY_BODY = (body: string): SelectorMethod => selectorMethodOf(body);

function Section({ title, note, testid, action }: {
  readonly title: string;
  readonly note: string;
  readonly testid: string;
  readonly action?: React.ReactNode;
}) {
  return (
    <Paper withBorder p="sm" data-testid={testid}>
      <Group justify="space-between" mb={6}>
        <Text size="xs" fw={600} tt="uppercase" lts={0.5} c="dimmed">{title}</Text>
        {action}
      </Group>
      <Text size="xs" c="dimmed" mb={8}>{note}</Text>
    </Paper>
  );
}

/** Splits a comma/line separated directive list. */
function splitDirectives(value: string): readonly string[] {
  return value.split(/[\n,]/).map((entry) => entry.trim()).filter((entry) => entry.length > 0);
}

/** Renders a directive list as a newline-separated string. */
function joinDirectives(values: readonly string[]): string {
  return values.join('\n');
}

/** One extraction-rule editor row. */
function RuleEditor({ rule, index, errors, onChange, onRemove, onMove }: {
  readonly rule: ExtractionRuleFormValue;
  readonly index: number;
  readonly errors: Readonly<Record<string, string>>;
  readonly onChange: (patch: Partial<ExtractionRuleFormValue>) => void;
  readonly onRemove: () => void;
  readonly onMove: (delta: -1 | 1) => void;
}) {
  const method = METHOD_BY_BODY(rule.selector);
  return (
    <Paper withBorder p="xs" data-testid={`extraction-rule-${index}`}>
      <Stack gap={6}>
        <Group gap={6} wrap="nowrap">
          <TextInput
            size="xs"
            label="Name"
            placeholder="Column label"
            value={rule.name}
            onChange={(event) => onChange({ name: event.currentTarget.value })}
            data-testid={`extraction-rule-name-${index}`}
          />
          <Button size="compact-xs" variant="default" onClick={() => onMove(-1)} data-testid={`extraction-rule-up-${index}`}>↑</Button>
          <Button size="compact-xs" variant="default" onClick={() => onMove(1)} data-testid={`extraction-rule-down-${index}`}>↓</Button>
          <Button
            size="compact-xs"
            variant="subtle"
            color="red"
            leftSection={<IconX size={12} />}
            onClick={onRemove}
            data-testid={`extraction-rule-remove-${index}`}
          >
            Remove
          </Button>
        </Group>
        {errors[`rules[${index}].name`] ? (
          <span className="cf-explorer-error">{errors[`rules[${index}].name`]}</span>
        ) : null}

        <Select
          size="xs"
          label="Method"
          data-testid={`extraction-rule-method-${index}`}
          data-value={method}
          value={method}
          onChange={(value) => {
            const next = value as SelectorMethod;
            const prefix = next === 'xpath' ? 'xpath:' : next === 'regex' ? 'regex:' : '';
            const body = rule.selector.replace(/^(xpath|regex):/i, '');
            onChange({ selector: `${prefix}${body}` });
          }}
          data={SELECTOR_METHODS.map((entry) => ({ value: entry.value, label: entry.label }))}
        />

        <TextInput
          size="xs"
          label={method === 'regex' ? 'Pattern' : method === 'xpath' ? 'XPath expression' : 'CSS selector'}
          placeholder={method === 'regex' ? 'Order (\\d+)' : method === 'xpath' ? '//h1' : '.price'}
          value={rule.selector}
          onChange={(event) => onChange({ selector: event.currentTarget.value })}
          data-testid={`extraction-rule-selector-${index}`}
        />
        {errors[`rules[${index}].selector`] ? (
          <span className="cf-explorer-error">{errors[`rules[${index}].selector`]}</span>
        ) : null}

        <Group gap={6}>
          <Select
            size="xs"
            label="Output type"
            data-testid={`extraction-rule-type-${index}`}
            value={rule.valueType}
            onChange={(next) => onChange({ valueType: (next as ExtractionValueType) ?? 'text' })}
            data={EXTRACTION_VALUE_TYPES.map((entry) => ({ value: entry.value, label: entry.label }))}
          />
          <Select
            size="xs"
            label="Source"
            data-testid={`extraction-rule-source-${index}`}
            value={rule.source}
            onChange={(next) => onChange({ source: (next as ExtractionSource) ?? 'auto' })}
            data={EXTRACTION_SOURCES.map((entry) => ({ value: entry.value, label: entry.label }))}
          />
          <Select
            size="xs"
            label="Capture target"
            data-testid={`extraction-rule-target-${index}`}
            value={rule.target}
            onChange={(next) => onChange({ target: (next as ExtractionTarget) ?? 'text' })}
            data={EXTRACTION_TARGETS.map((entry) => ({ value: entry.value, label: entry.label }))}
          />
        </Group>

        {rule.target === 'attribute' ? (
          <TextInput
            size="xs"
            label="Attribute name"
            placeholder="href"
            value={rule.attributeName ?? ''}
            onChange={(event) => onChange({ attributeName: event.currentTarget.value })}
            data-testid={`extraction-rule-attribute-${index}`}
          />
        ) : null}
        {errors[`rules[${index}].attributeName`] ? (
          <span className="cf-explorer-error">{errors[`rules[${index}].attributeName`]}</span>
        ) : null}

        <Group gap={6}>
          <NumberInput
            size="xs"
            label="Length cap"
            placeholder="Default"
            value={rule.maxLength ?? ''}
            onChange={(event) => onChange({ maxLength: event === '' ? null : Number(event) })}
            data-testid={`extraction-rule-maxlength-${index}`}
          />
          <Switch
            size="xs"
            label="Multiple matches"
            checked={rule.allowMultiple}
            onChange={(event) => onChange({ allowMultiple: event.currentTarget.checked })}
            data-testid={`extraction-rule-multiple-${index}`}
          />
          <Switch
            size="xs"
            label="Required"
            checked={rule.required}
            onChange={(event) => onChange({ required: event.currentTarget.checked })}
            data-testid={`extraction-rule-required-${index}`}
          />
        </Group>

        <Group gap={6}>
          <TextInput
            size="xs"
            label="Path includes"
            placeholder="/products"
            value={joinDirectives(rule.pathInclude)}
            onChange={(event) => onChange({ pathInclude: splitDirectives(event.currentTarget.value) })}
            data-testid={`extraction-rule-path-include-${index}`}
          />
          <TextInput
            size="xs"
            label="Path excludes"
            placeholder="/drafts"
            value={joinDirectives(rule.pathExclude)}
            onChange={(event) => onChange({ pathExclude: splitDirectives(event.currentTarget.value) })}
            data-testid={`extraction-rule-path-exclude-${index}`}
          />
        </Group>
      </Stack>
    </Paper>
  );
}

/** One custom-search editor row. */
function SearchItemEditor({ item, index, errors, onChange, onRemove }: {
  readonly item: SearchItemFormValue;
  readonly index: number;
  readonly errors: Readonly<Record<string, string>>;
  readonly onChange: (patch: Partial<SearchItemFormValue>) => void;
  readonly onRemove: () => void;
}) {
  return (
    <Paper withBorder p="xs" data-testid={`search-item-${index}`}>
      <Stack gap={6}>
        <Group gap={6} wrap="nowrap">
          <TextInput
            size="xs"
            label="Key"
            value={item.key}
            onChange={(event) => onChange({ key: event.currentTarget.value })}
            data-testid={`search-item-key-${index}`}
          />
          <Button
            size="compact-xs"
            variant="subtle"
            color="red"
            leftSection={<IconX size={12} />}
            onClick={onRemove}
            data-testid={`search-item-remove-${index}`}
          >
            Remove
          </Button>
        </Group>
        <TextInput
          size="xs"
          label="Pattern"
          value={item.pattern}
          onChange={(event) => onChange({ pattern: event.currentTarget.value })}
          data-testid={`search-item-pattern-${index}`}
        />
        <Group gap={6}>
          <Switch
            size="xs"
            label="Regular expression"
            checked={item.isRegex}
            onChange={(event) => onChange({ isRegex: event.currentTarget.checked })}
            data-testid={`search-item-regex-${index}`}
          />
          <Switch
            size="xs"
            label="Search raw markup"
            checked={item.rawMarkup}
            onChange={(event) => onChange({ rawMarkup: event.currentTarget.checked })}
            data-testid={`search-item-raw-${index}`}
          />
        </Group>
        <TextInput
          size="xs"
          label="Negative terms (must be absent)"
          placeholder="out of stock, discontinued"
          value={joinDirectives(item.negativeTerms)}
          onChange={(event) => onChange({ negativeTerms: splitDirectives(event.currentTarget.value) })}
          data-testid={`search-item-negative-${index}`}
        />
        <Group gap={6}>
          <TextInput
            size="xs"
            label="Path includes"
            value={joinDirectives(item.pathInclude)}
            onChange={(event) => onChange({ pathInclude: splitDirectives(event.currentTarget.value) })}
            data-testid={`search-item-path-include-${index}`}
          />
          <TextInput
            size="xs"
            label="Path excludes"
            value={joinDirectives(item.pathExclude)}
            onChange={(event) => onChange({ pathExclude: splitDirectives(event.currentTarget.value) })}
            data-testid={`search-item-path-exclude-${index}`}
          />
        </Group>
        {errors[`searchItems[${index}].pattern`] ? (
          <span className="cf-explorer-error">{errors[`searchItems[${index}].pattern`]}</span>
        ) : null}
      </Stack>
    </Paper>
  );
}

/** One snippet editor row. */
function SnippetEditor({ snippet, index, errors, onChange, onRemove }: {
  readonly snippet: SnippetFormValue;
  readonly index: number;
  readonly errors: Readonly<Record<string, string>>;
  readonly onChange: (patch: Partial<SnippetFormValue>) => void;
  readonly onRemove: () => void;
}) {
  return (
    <Paper withBorder p="xs" data-testid={`snippet-${index}`}>
      <Stack gap={6}>
        <Group gap={6} wrap="nowrap">
          <TextInput
            size="xs"
            label="Key"
            value={snippet.key}
            onChange={(event) => onChange({ key: event.currentTarget.value })}
            data-testid={`snippet-key-${index}`}
          />
          <TextInput
            size="xs"
            label="Name"
            value={snippet.name}
            onChange={(event) => onChange({ name: event.currentTarget.value })}
            data-testid={`snippet-name-${index}`}
          />
          <Button
            size="compact-xs"
            variant="subtle"
            color="red"
            leftSection={<IconX size={12} />}
            onClick={onRemove}
            data-testid={`snippet-remove-${index}`}
          >
            Remove
          </Button>
        </Group>
        <Textarea
          size="xs"
          label="JavaScript (cf.submit(column, value))"
          autosize
          minRows={3}
          value={snippet.javascript}
          onChange={(event) => onChange({ javascript: event.currentTarget.value })}
          data-testid={`snippet-javascript-${index}`}
        />
        {errors[`snippets[${index}].javascript`] ? (
          <span className="cf-explorer-error">{errors[`snippets[${index}].javascript`]}</span>
        ) : null}
        <Group gap={6}>
          <NumberInput
            size="xs"
            label="Row bound"
            value={snippet.maxRows}
            onChange={(event) => onChange({ maxRows: Number(event) })}
            data-testid={`snippet-maxrows-${index}`}
          />
          <NumberInput
            size="xs"
            label="Timeout (ms)"
            placeholder="Default"
            value={snippet.timeoutMs ?? ''}
            onChange={(event) => onChange({ timeoutMs: event === '' ? null : Number(event) })}
            data-testid={`snippet-timeout-${index}`}
          />
          <Switch
            size="xs"
            label="Isolated wrapper"
            checked={snippet.isolated}
            onChange={(event) => onChange({ isolated: event.currentTarget.checked })}
            data-testid={`snippet-isolated-${index}`}
            disabled
          />
        </Group>
        <Group gap={6}>
          <TextInput
            size="xs"
            label="Path includes"
            value={joinDirectives(snippet.pathInclude)}
            onChange={(event) => onChange({ pathInclude: splitDirectives(event.currentTarget.value) })}
            data-testid={`snippet-path-include-${index}`}
          />
          <TextInput
            size="xs"
            label="Path excludes"
            value={joinDirectives(snippet.pathExclude)}
            onChange={(event) => onChange({ pathExclude: splitDirectives(event.currentTarget.value) })}
            data-testid={`snippet-path-exclude-${index}`}
          />
        </Group>
      </Stack>
    </Paper>
  );
}

/** The single-URL test form. */
function RuleTester({ value, onTestRule, testId }: {
  readonly value: CustomDefinitionFormValue;
  readonly onTestRule?: (request: RuleTestRequest) => Promise<RuleTestResult> | RuleTestResult;
  readonly testId: string;
}) {
  const [kind, setKind] = useState<'rule' | 'search' | 'snippet'>('rule');
  const [index, setIndex] = useState(0);
  const [url, setUrl] = useState('');
  const [render, setRender] = useState(true);
  const [result, setResult] = useState<RuleTestResult | null>(null);
  const [busy, setBusy] = useState(false);

  const count = kind === 'rule' ? value.rules.length : kind === 'search' ? value.searchItems.length : value.snippets.length;
  const safeIndex = Math.min(index, Math.max(0, count - 1));

  const run = async () => {
    if (!onTestRule) return;
    setBusy(true);
    const definition = kind === 'rule' ? value.rules[safeIndex] : kind === 'search' ? value.searchItems[safeIndex] : value.snippets[safeIndex];
    if (!definition) {
      setResult({ values: [], diagnostics: [], error: 'No definition selected.' });
      setBusy(false);
      return;
    }
    try {
      const next = await onTestRule({ kind, url, render, definition });
      setResult(next);
    } catch (error) {
      setResult({ values: [], diagnostics: [], error: error instanceof Error ? error.message : 'Test failed.' });
    }
    setBusy(false);
  };

  return (
    <Stack gap={6}>
      <Group gap={6}>
        <Select
          size="xs"
          label="Definition type"
          data-testid={`${testId}-test-kind`}
          value={kind}
          onChange={(next) => { setKind((next as 'rule' | 'search' | 'snippet') ?? 'rule'); setIndex(0); }}
          data={[
            { value: 'rule', label: 'Extraction rule' },
            { value: 'search', label: 'Search item' },
            { value: 'snippet', label: 'Snippet' }
          ]}
        />
        <NumberInput
          size="xs"
          label="Row #"
          min={0}
          value={safeIndex}
          onChange={(event) => setIndex(Number(event))}
          data-testid={`${testId}-test-index`}
        />
        <TextInput
          size="xs"
          label="Sample URL"
          placeholder="https://example.com/page"
          value={url}
          onChange={(event) => setUrl(event.currentTarget.value)}
          data-testid={`${testId}-test-url`}
        />
        <Switch
          size="xs"
          label="Render"
          checked={render}
          onChange={(event) => setRender(event.currentTarget.checked)}
          data-testid={`${testId}-test-render`}
        />
        <Button
          size="compact-sm"
          leftSection={<IconPlay size={14} />}
          onClick={run}
          disabled={!onTestRule || count === 0}
          loading={busy}
          data-testid={`${testId}-test-run`}
        >
          Test before crawling
        </Button>
      </Group>

      {result ? (
        <Stack gap={4} data-testid={`${testId}-test-result`}>
          {result.error ? (
            <span className="cf-explorer-error" data-testid={`${testId}-test-error`}>{result.error}</span>
          ) : null}
          {result.values.length > 0 ? (
            <Text size="xs" data-testid={`${testId}-test-values`}>
              Captured: {result.values.join(' | ')}
            </Text>
          ) : null}
          {result.diagnostics.length > 0 ? (
            <Stack gap={2}>
              {result.diagnostics.map((diagnostic, position) => (
                <span
                  className="cf-explorer-count"
                  key={position}
                  data-testid={`${testId}-test-diagnostic-${position}`}
                  data-kind={diagnostic.kind}
                >
                  {diagnostic.itemKey}: {diagnostic.kind} — {diagnostic.message}
                </span>
              ))}
            </Stack>
          ) : null}
          {!result.error && result.values.length === 0 && result.diagnostics.length === 0 ? (
            <Text size="xs" c="dimmed">No values captured.</Text>
          ) : null}
        </Stack>
      ) : null}
    </Stack>
  );
}

/** The UI-04 Extraction and search tab. */
export function ExtractionConfigPanel({
  value,
  onChange,
  onTestRule,
  testId = 'config-panel-extraction'
}: ExtractionConfigPanelProps) {
  const errors = validateDefinitionPayload(value);

  return (
    <Stack gap="md" data-testid={testId}>
      <Section
        title="Custom extraction rules"
        note="Rules run during per-URL processing against the stored parsed document (post-render DOM in rendering mode), with per-page value caps, surrogate-safe length caps and a time bound. Values become dynamic columns in the report and exports."
        testid={`${testId}-rules`}
        action={
          <Button
            size="compact-xs"
            leftSection={<IconPlus size={12} />}
            onClick={() => onChange(addRule(value))}
            data-testid={`${testId}-add-rule`}
          >
            Add rule
          </Button>
        }
      />
      {value.rules.length === 0 ? (
        <Text size="xs" c="dimmed" data-testid={`${testId}-rules-empty`}>
          No extraction rules. Add a rule to create a typed dynamic column.
        </Text>
      ) : (
        <Stack gap={6}>
          {value.rules.map((rule, index) => (
            <RuleEditor
              key={index}
              rule={rule}
              index={index}
              errors={errors}
              onChange={(patch) => onChange(updateRule(value, index, patch))}
              onRemove={() => onChange(removeRule(value, index))}
              onMove={(delta) => onChange(moveRule(value, index, delta))}
            />
          ))}
        </Stack>
      )}

      <Section
        title="Custom search"
        note="Plain terms or regular expressions with optional negative terms that must be absent. Items target scoped visible text or raw markup and record per-URL match counts with bounded snippets."
        testid={`${testId}-search`}
        action={
          <Button
            size="compact-xs"
            leftSection={<IconPlus size={12} />}
            onClick={() => onChange(addSearchItem(value))}
            data-testid={`${testId}-add-search`}
          >
            Add search item
          </Button>
        }
      />
      {value.searchItems.length === 0 ? (
        <Text size="xs" c="dimmed" data-testid={`${testId}-search-empty`}>
          No search items.
        </Text>
      ) : (
        <Stack gap={6}>
          {value.searchItems.map((item, index) => (
            <SearchItemEditor
              key={index}
              item={item}
              index={index}
              errors={errors}
              onChange={(patch) => onChange(updateSearchItem(value, index, patch))}
              onRemove={() => onChange(removeSearchItem(value, index))}
            />
          ))}
        </Stack>
      )}

      <Section
        title="JavaScript snippets"
        note="Local user-authored scripts executed in an isolated wrapper (cf.submit / cf.error / cf.loadScript from the local library). Requires rendering mode; execution is time- and statement-bounded and a failure never fails the audit."
        testid={`${testId}-snippets`}
        action={
          <Button
            size="compact-xs"
            leftSection={<IconPlus size={12} />}
            onClick={() => onChange(addSnippet(value))}
            data-testid={`${testId}-add-snippet`}
          >
            Add snippet
          </Button>
        }
      />
      {value.snippets.length === 0 ? (
        <Text size="xs" c="dimmed" data-testid={`${testId}-snippets-empty`}>
          No snippets.
        </Text>
      ) : (
        <Stack gap={6}>
          {value.snippets.map((snippet, index) => (
            <SnippetEditor
              key={index}
              snippet={snippet}
              index={index}
              errors={errors}
              onChange={(patch) => onChange(updateSnippet(value, index, patch))}
              onRemove={() => onChange(removeSnippet(value, index))}
            />
          ))}
        </Stack>
      )}

      <Section
        title="Test before crawling"
        note="Runs one definition against a single URL through the engine before the crawl starts. The REST route is wired by the shell coordinator."
        testid={`${testId}-tester`}
      />
      <RuleTester value={value} onTestRule={onTestRule} testId={testId} />

      <Text size="xs" c="dimmed" data-testid={`${testId}-payload`}>
        Configuration document: {serializeDefinitionPayload(value).slice(0, 240)}
        {serializeDefinitionPayload(value).length > 240 ? '…' : ''}
      </Text>
    </Stack>
  );
}
