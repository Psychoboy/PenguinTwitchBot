import { Button, Group, Paper, Stack, Switch, Text, TextInput } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import {
  createActionCommand,
  createKeyword,
  fetchCommandPointTypes,
  type BaseCommandAdminFields,
} from '../../../../api/commandsAdminApi';
import { BaseCommandFields, DEFAULT_BASE_COMMAND_FIELDS } from '../../commands/BaseCommandFields';

interface QuickCreateCommandFormProps {
  kind: 'command' | 'keyword';
  existingNames: string[];
  onCreated: (option: { id: string; name: string }) => void;
  onCancel: () => void;
}

export function QuickCreateCommandForm({ kind, existingNames, onCreated, onCancel }: QuickCreateCommandFormProps) {
  const queryClient = useQueryClient();
  const isKeyword = kind === 'keyword';
  const [commandName, setCommandName] = useState('');
  const [isRegex, setIsRegex] = useState(false);
  const [isCaseSensitive, setIsCaseSensitive] = useState(false);
  const [base, setBase] = useState<BaseCommandAdminFields>({ ...DEFAULT_BASE_COMMAND_FIELDS });
  const patchBase = (patch: Partial<BaseCommandAdminFields>) => setBase((b) => ({ ...b, ...patch }));

  const pointTypesQuery = useQuery({
    queryKey: ['admin-command-point-types'],
    queryFn: ({ signal }) => fetchCommandPointTypes(signal),
  });

  const name = isKeyword ? commandName.trim() : commandName.trim().replace(/^!/, '');
  const shownName = (n: string) => (isKeyword ? n : `!${n}`);
  const displayName = shownName(name);
  const duplicate = name.length > 0 && existingNames.some((n) => n.toLowerCase() === displayName.toLowerCase());
  const nameError = duplicate ? `${displayName} already exists. Select it above instead.` : undefined;
  const canSave = name.length > 0 && !duplicate && !(base.cost > 0 && !base.pointTypeId);

  const createMutation = useMutation({
    mutationFn: () =>
      isKeyword
        ? createKeyword({ ...base, commandName: name, response: '', isRegex, isCaseSensitive })
        : createActionCommand({ ...base, commandName: name }),
    onSuccess: (created) => {
      notifications.show({ title: 'Created', message: `${shownName(created.commandName)} created.`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['admin-actions-bootstrap'] });
      void queryClient.invalidateQueries({ queryKey: [isKeyword ? 'admin-keywords' : 'admin-action-commands'] });
    },
    onError: (err) =>
      notifications.show({ title: 'Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  return (
    <Paper withBorder p="sm" radius="sm">
      <Stack gap="sm">
        <Text fw={700} size="sm" c="var(--ptb-primary)">{isKeyword ? 'New Keyword' : 'New Action Command'}</Text>
        <TextInput
          label={isKeyword ? 'Keyword/Pattern' : 'Command Name'}
          description={isKeyword ? (isRegex ? 'Regex pattern' : 'Text to match') : 'Do not include the ! prefix'}
          inputWrapperOrder={['label', 'input', 'description', 'error']}
          required
          data-autofocus
          value={commandName}
          error={nameError}
          onChange={(e) => setCommandName(e.currentTarget.value)}
        />
        <TextInput label="Category" value={base.category} onChange={(e) => patchBase({ category: e.currentTarget.value })} />
        <TextInput label="Description" value={base.description} onChange={(e) => patchBase({ description: e.currentTarget.value })} />
        {isKeyword && (
          <Group gap="lg">
            <Switch label="Is Regex" checked={isRegex} onChange={(e) => setIsRegex(e.currentTarget.checked)} />
            <Switch
              label="Case Sensitive"
              checked={isCaseSensitive}
              onChange={(e) => setIsCaseSensitive(e.currentTarget.checked)}
            />
          </Group>
        )}
        <BaseCommandFields
          value={base}
          onChange={patchBase}
          pointTypes={pointTypesQuery.data ?? []}
          requirePointTypeWhenCostPositive
        />
        <Group justify="flex-end" gap="xs">
          <Button size="xs" variant="default" onClick={onCancel}>Cancel</Button>
          <Button size="xs" disabled={!canSave} loading={createMutation.isPending} onClick={() =>
              createMutation.mutate(undefined, {
                onSuccess: (created) => onCreated({ id: created.id, name: shownName(created.commandName) }),
              })
            }>
            Create
          </Button>
        </Group>
      </Stack>
    </Paper>
  );
}
