import { Button, Group, Modal, Radio, Select, Stack, Text, Textarea, TextInput } from '@mantine/core';
import { Sparkles } from 'lucide-react';
import { useState } from 'react';
import type { ActionsWorkspaceBootstrapDto, SaveActionPayload } from '../../../../api/actionsAdminApi';

type RecipeKind = 'chat-reply' | 'sound-alert' | 'fireworks-celebration' | 'timed-announcement';

interface ActionRecipeWizardModalProps {
  opened: boolean;
  bootstrap: ActionsWorkspaceBootstrapDto;
  creating: boolean;
  onClose: () => void;
  onCreate: (payload: SaveActionPayload) => void;
}

export function ActionRecipeWizardModal({
  opened,
  bootstrap,
  creating,
  onClose,
  onCreate,
}: ActionRecipeWizardModalProps) {
  const [recipe, setRecipe] = useState<RecipeKind>('chat-reply');
  const [actionName, setActionName] = useState('');
  const [group, setGroup] = useState('Recipes');
  const [messageText, setMessageText] = useState('Hello %user%!');
  const [audioFile, setAudioFile] = useState<string | null>(bootstrap.audioFiles[0] ?? null);

  const handleCreate = () => {
    const trimmed = actionName.trim();
    if (!trimmed) return;

    const subActions =
      recipe === 'chat-reply'
        ? [{ index: 0, subActionType: 'SendMessage', text: messageText, enabled: true }]
        : recipe === 'sound-alert'
          ? [
              {
                index: 0,
                subActionType: 'PlaySound',
                text: audioFile ?? '',
                enabled: true,
                properties: { File: audioFile ?? '', Enabled: true },
              },
              { index: 1, subActionType: 'SendMessage', text: messageText, enabled: true },
            ]
          : recipe === 'fireworks-celebration'
            ? [
                { index: 0, subActionType: 'Fireworks', text: JSON.stringify({ count: 5, duration: 4 }), enabled: true },
                { index: 1, subActionType: 'SendMessage', text: messageText, enabled: true },
              ]
            : [{ index: 0, subActionType: 'SendMessage', text: messageText, enabled: true }];

    onCreate({
      name: trimmed,
      group: group.trim() || 'Recipes',
      enabled: true,
      randomAction: false,
      concurrentAction: false,
      onlineOnly: recipe === 'timed-announcement',
      queueName: bootstrap.queueNames[0] ?? 'default',
      subActions,
      catchSubActions: [],
    });
  };

  return (
    <Modal opened={opened} onClose={onClose} title="Action Recipe Wizard" centered size="lg">
      <Stack gap="md">
        <Text size="xs" c="dimmed">
          Quickly scaffold a ready-to-use action with preconfigured sub-actions, then attach any trigger.
        </Text>

        <Radio.Group label="Choose a Recipe" value={recipe} onChange={(v) => setRecipe(v as RecipeKind)}>
          <Stack gap="xs" pt="xs">
            <Radio value="chat-reply" label="Chat Command Reply (SendMessage)" />
            <Radio value="sound-alert" label="Sound Effect + Chat Message (PlaySound + SendMessage)" />
            <Radio value="fireworks-celebration" label="Fireworks Celebration (Fireworks + SendMessage)" />
            <Radio value="timed-announcement" label="Online-Only Timed Announcement (SendMessage)" />
          </Stack>
        </Radio.Group>

        <Group grow>
          <TextInput label="Action Name" required placeholder="e.g. Welcome Celebration" value={actionName} onChange={(e) => setActionName(e.currentTarget.value)} />
          <TextInput label="Group" value={group} onChange={(e) => setGroup(e.currentTarget.value)} />
        </Group>

        {recipe === 'sound-alert' && (
          <Select
            label="Sound File"
            searchable
            data={bootstrap.audioFiles}
            value={audioFile}
            onChange={setAudioFile}
          />
        )}

        <Textarea label="Chat Message" minRows={2} value={messageText} onChange={(e) => setMessageText(e.currentTarget.value)} />

        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Cancel</Button>
          <Button leftSection={<Sparkles size={14} />} loading={creating} disabled={!actionName.trim()} onClick={handleCreate}>
            Create from Recipe
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
