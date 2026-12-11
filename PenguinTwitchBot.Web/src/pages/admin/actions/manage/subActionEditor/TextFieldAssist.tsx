import { Group, Stack, Text } from '@mantine/core';
import type { AvailableVariableDto } from '../../../../../api/actionsAdminApi';
import { VariablePickerButton } from './VariablePickerButton';

export const CHAT_MESSAGE_LIMIT = 500;
export const CHAT_SPLIT_SIZE = 450;

interface TextFieldAssistProps {
  fieldLabel: string;
  value: string;
  resolved?: string;
  variables: AvailableVariableDto[];
  chatLimit?: boolean;
  mathHint?: boolean;
  onInsert: (token: string) => void;
}

export function TextFieldAssist({ fieldLabel, value, resolved, variables, chatLimit, mathHint, onInsert }: TextFieldAssistProps) {
  const showResolved = resolved !== undefined && resolved !== value;
  const measured = resolved ?? value;
  const parts = Math.ceil(measured.length / CHAT_SPLIT_SIZE);
  const overLimit = chatLimit && measured.length > CHAT_MESSAGE_LIMIT;

  return (
    <Stack gap={2} mt={-4}>
      <Group justify="space-between" gap="xs" wrap="nowrap">
        <VariablePickerButton variables={variables} fieldLabel={fieldLabel} onPick={onInsert} />
        {chatLimit && value.length > 0 && (
          <Text size="xs" c={overLimit ? 'ptbWarning' : 'dimmed'}>
            {measured.length}/{CHAT_MESSAGE_LIMIT}
            {overLimit ? ` (sent as ${parts} messages)` : ''}
          </Text>
        )}
      </Group>
      {showResolved && (
        <Text size="xs" c="dimmed" style={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>
          <Text span size="xs" fw={600}>
            With sample values:{' '}
          </Text>
          {resolved || '(empty)'}
        </Text>
      )}
      {mathHint && !value.includes('$math(') && (
        <Text size="xs" c="dimmed">
          Tip: math works here, e.g. $math(%points% * 2)$
        </Text>
      )}
    </Stack>
  );
}
