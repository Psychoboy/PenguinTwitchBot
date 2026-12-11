import { Badge, Group, Paper, Select, SimpleGrid, Stack, Text, TextInput } from '@mantine/core';
import type { AvailableVariableDto, SubActionConditionPreviewDto } from '../../../../../api/actionsAdminApi';
import { VariablePickerButton } from './VariablePickerButton';

export const COMPARISON_LABELS: Record<string, string> = {
  Equals: 'is',
  NotEquals: 'is not',
  GreaterThan: 'is greater than',
  GreaterThanOrEqual: 'is at least',
  LessThan: 'is less than',
  LessThanOrEqual: 'is at most',
  Contains: 'contains',
  NotContains: 'does not contain',
  StartsWith: 'starts with',
  EndsWith: 'ends with',
};

const NUMERIC_OPERATORS = new Set(['GreaterThan', 'GreaterThanOrEqual', 'LessThan', 'LessThanOrEqual']);

interface IfElseSentenceBuilderProps {
  left: string;
  operator: string;
  right: string;
  operatorOptions: string[];
  variables: AvailableVariableDto[];
  testVariables: string[];
  testValues: Record<string, string>;
  result?: SubActionConditionPreviewDto | null;
  onChange: (prop: 'LeftValue' | 'Operator' | 'RightValue', value: string) => void;
  onInsert: (prop: 'LeftValue' | 'RightValue', token: string) => void;
  onTestValueChange: (name: string, value: string) => void;
  registerInput: (prop: string) => (el: HTMLInputElement | null) => void;
  onFocusField: (prop: string) => void;
}

export function IfElseSentenceBuilder({
  left,
  operator,
  right,
  operatorOptions,
  variables,
  testVariables,
  testValues,
  result,
  onChange,
  onInsert,
  onTestValueChange,
  registerInput,
  onFocusField,
}: IfElseSentenceBuilderProps) {
  const options = (operatorOptions.length ? operatorOptions : Object.keys(COMPARISON_LABELS)).map((o) => ({
    value: o,
    label: COMPARISON_LABELS[o] ?? o,
  }));

  return (
    <Stack gap="xs">
      <Text size="sm" fw={600}>
        Condition
      </Text>
      <Group align="flex-start" gap="xs" wrap="wrap">
        <Text size="sm" pt={6} fw={600}>
          If
        </Text>
        <Stack gap={2} style={{ flex: '1 1 160px' }}>
          <TextInput
            aria-label="First Value"
            placeholder="%points%"
            value={left}
            ref={registerInput('LeftValue')}
            onFocus={() => onFocusField('LeftValue')}
            onChange={(e) => onChange('LeftValue', e.currentTarget.value)}
          />
          <VariablePickerButton variables={variables} fieldLabel="First Value" onPick={(t) => onInsert('LeftValue', t)} />
        </Stack>
        <Select
          aria-label="Comparison Operator"
          data={options}
          value={operator || null}
          allowDeselect={false}
          w={170}
          onChange={(v) => onChange('Operator', v ?? 'Equals')}
        />
        <Stack gap={2} style={{ flex: '1 1 160px' }}>
          <TextInput
            aria-label="Second Value"
            placeholder="100"
            value={right}
            ref={registerInput('RightValue')}
            onFocus={() => onFocusField('RightValue')}
            onChange={(e) => onChange('RightValue', e.currentTarget.value)}
          />
          <VariablePickerButton variables={variables} fieldLabel="Second Value" onPick={(t) => onInsert('RightValue', t)} />
        </Stack>
      </Group>
      <Text size="xs" c="dimmed">
        Text comparisons ignore upper and lower case.
        {NUMERIC_OPERATORS.has(operator) ? ' Both sides must be numbers, otherwise the condition is false.' : ''}
      </Text>

      <Paper withBorder p="xs" radius="md">
        <Stack gap={6}>
          <Text size="xs" fw={600}>
            Try it
          </Text>
          {testVariables.length > 0 && (
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs" verticalSpacing={4}>
              {testVariables.map((name) => (
                <TextInput
                  key={name}
                  size="xs"
                  label={`%${name}%`}
                  placeholder="sample value"
                  value={testValues[name] ?? ''}
                  onChange={(e) => onTestValueChange(name, e.currentTarget.value)}
                />
              ))}
            </SimpleGrid>
          )}
          {result ? (
            <Group gap="xs" wrap="wrap">
              <Text size="xs" style={{ wordBreak: 'break-word' }}>
                "{result.left}" {COMPARISON_LABELS[operator] ?? operator} "{result.right}"
              </Text>
              <Badge size="sm" color={result.result ? 'ptbSuccess' : 'ptbError'} variant="light">
                {result.result ? 'True branch runs' : 'False branch runs'}
              </Badge>
            </Group>
          ) : (
            <Text size="xs" c="dimmed">
              Fill in both sides to see which branch would run.
            </Text>
          )}
        </Stack>
      </Paper>
    </Stack>
  );
}
