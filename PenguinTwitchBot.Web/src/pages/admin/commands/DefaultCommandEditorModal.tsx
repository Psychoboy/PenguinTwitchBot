import {
  Button,
  Divider,
  Group,
  Modal,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import {
  fetchCommandPointTypes,
  updateDefaultCommand,
  type DefaultCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { BaseCommandFields } from './BaseCommandFields';

interface DefaultCommandEditorModalProps {
  command: DefaultCommandAdminDto | null;
  onClose: () => void;
  onSaved?: () => void;
}

export function DefaultCommandEditorModal({
  command,
  onClose,
  onSaved,
}: DefaultCommandEditorModalProps) {
  const queryClient = useQueryClient();
  const sessionSeqRef = useRef(0);
  const [editing, setEditing] = useState<(DefaultCommandAdminDto & { sessionId: number }) | null>(null);

  useEffect(() => {
    if (!command) {
      const id = window.setTimeout(() => setEditing(null), 0);
      return () => window.clearTimeout(id);
    }
    sessionSeqRef.current += 1;
    const sessionId = sessionSeqRef.current;
    const id = window.setTimeout(() => setEditing({ ...command, sessionId }), 0);
    return () => window.clearTimeout(id);
  }, [command]);

  const pointTypesQuery = useQuery({
    queryKey: ['admin-command-point-types'],
    queryFn: ({ signal }) => fetchCommandPointTypes(signal),
    enabled: Boolean(command),
  });

  const saveMutation = useMutation({
    mutationFn: (cmd: DefaultCommandAdminDto & { sessionId: number }) =>
      updateDefaultCommand(cmd.id, {
        customCommandName: cmd.customCommandName,
        category: cmd.category,
        description: cmd.description,
        minimumRank: cmd.minimumRank,
        specificRanks: cmd.specificRanks,
        specificUserOnly: cmd.specificUserOnly ?? null,
        specificUsersOnly: cmd.specificUsersOnly,
        cost: cmd.cost,
        pointTypeId: cmd.pointTypeId ?? null,
        userCooldown: cmd.userCooldown,
        userCooldownMax: cmd.userCooldownMax,
        globalCooldown: cmd.globalCooldown,
        globalCooldownMax: cmd.globalCooldownMax,
        disabled: cmd.disabled,
        sayCooldown: cmd.sayCooldown,
        sayRankRequirement: cmd.sayRankRequirement,
        excludeFromUi: cmd.excludeFromUi,
        sourceOnly: cmd.sourceOnly,
      }),
    onSuccess: (_data, vars) => {
      notifications.show({ title: 'Saved', message: 'Default command updated.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['admin-default-commands'] });
      onSaved?.();
      setEditing((prev) => {
        if (prev && prev.sessionId === vars.sessionId) {
          onClose();
          return null;
        }
        return prev;
      });
    },
    onError: (err) =>
      notifications.show({
        title: 'Save Failed',
        message: err instanceof Error ? err.message : 'Error',
        color: 'ptbError',
      }),
  });

  return (
    <Modal
      closeOnClickOutside={!saveMutation.isPending}
      closeOnEscape={!saveMutation.isPending}
      withCloseButton={!saveMutation.isPending}
      opened={Boolean(command && editing)}
      onClose={onClose}
      title={`Edit Default Command: !${editing?.commandName ?? command?.commandName ?? ''}`}
      centered
      size="xl"
    >
      {editing && (
        <Stack gap="md">
          <Stack gap="xs">
            <Text fw={700} size="sm" c="var(--ptb-primary)">
              Command Identity
            </Text>
            <Divider />
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <TextInput
                label="Custom Command Trigger"
                required
                description="The chat trigger viewers type (without prefix !)"
                inputWrapperOrder={['label', 'input', 'description', 'error']}
                value={editing.customCommandName}
                onChange={(e) => setEditing({ ...editing, customCommandName: e.currentTarget.value })}
              />
              <TextInput
                label="Original System Command"
                description={`Provided by module: ${editing.moduleName}`}
                inputWrapperOrder={['label', 'input', 'description', 'error']}
                value={editing.commandName}
                readOnly
                disabled
              />
              <TextInput
                label="Category"
                value={editing.category}
                onChange={(e) => setEditing({ ...editing, category: e.currentTarget.value })}
              />
              <TextInput
                label="Description"
                value={editing.description}
                onChange={(e) => setEditing({ ...editing, description: e.currentTarget.value })}
              />
            </SimpleGrid>
          </Stack>

          <BaseCommandFields
            value={editing}
            onChange={(patch) => setEditing((prev) => (prev ? { ...prev, ...patch } : prev))}
            pointTypes={pointTypesQuery.data ?? []}
          />

          <Group justify="flex-end" pt="xs">
            <Button disabled={saveMutation.isPending} variant="default" onClick={onClose}>
              Cancel
            </Button>
            <Button
              loading={saveMutation.isPending}
              disabled={!editing.customCommandName.trim()}
              onClick={() => saveMutation.mutate(editing)}
            >
              Save Changes
            </Button>
          </Group>
        </Stack>
      )}
    </Modal>
  );
}
