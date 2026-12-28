import {
  Autocomplete,
  Grid,
  Group,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Text,
  TextInput,
} from '@mantine/core';
import type { ManageActionsEditor } from './useManageActions';

export function ActionConfigPanel({ editor }: { editor: ManageActionsEditor }) {
  const {
    editableGroupSuggestions,
    currentDraft: editorDraft,
    patchDraft,
    boot: editorBoot,
  } = editor;
  if (!editorDraft || !editorBoot) return null;
  const boot = editorBoot;
  const currentDraft = editorDraft;

  return (
    <Paper withBorder p="md" radius="sm">
      <Stack gap="sm">
        <Text fw={700} size="sm" c="var(--ptb-primary)">Action Configuration</Text>
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <TextInput
            size="xs"
            label="Action Name"
            required
            value={currentDraft.name}
            onChange={(e) => patchDraft((d) => ({ ...d, name: e.currentTarget.value }))}
          />
          <Autocomplete
            size="xs"
            label="Group"
            placeholder="Select or type a group"
            data={editableGroupSuggestions}
            value={currentDraft.group}
            onChange={(v) => patchDraft((d) => ({ ...d, group: v }))}
          />
        </SimpleGrid>
        <Grid gap="sm" align="flex-end">
          <Grid.Col span={{ base: 12, sm: 4 }}>
            <Select
              size="xs"
              label="Queue Name"
              required
              data={Array.from(
                new Set([
                  ...(boot.queueNames.length > 0 ? boot.queueNames : ['Default']),
                  ...(currentDraft.queueName ? [currentDraft.queueName] : []),
                ]),
              )}
              value={
                boot.queueNames.find((q) => q.toLowerCase() === (currentDraft.queueName || 'default').toLowerCase()) ??
                currentDraft.queueName ??
                'Default'
              }
              onChange={(v) => v && patchDraft((d) => ({ ...d, queueName: v }))}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 12, sm: 8 }}>
            <Group wrap="wrap" gap="md" pb={4}>
              <Switch size="xs" color="ptbSuccess" label="Enabled" checked={currentDraft.enabled} onChange={(e) => patchDraft((d) => ({ ...d, enabled: e.currentTarget.checked }))} />
              <Switch size="xs" label="Random Action" checked={currentDraft.randomAction} onChange={(e) => patchDraft((d) => ({ ...d, randomAction: e.currentTarget.checked }))} />
              <Switch size="xs" color="ptbInfo" label="Concurrent" checked={currentDraft.concurrentAction} onChange={(e) => patchDraft((d) => ({ ...d, concurrentAction: e.currentTarget.checked }))} />
              <Switch size="xs" color="ptbWarning" label="Online Only" checked={currentDraft.onlineOnly} onChange={(e) => patchDraft((d) => ({ ...d, onlineOnly: e.currentTarget.checked }))} />
            </Group>
          </Grid.Col>
        </Grid>
      </Stack>
    </Paper>
  );
}
