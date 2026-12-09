import { Button, Group, Modal, Select, Stack, Switch, Text, Textarea, TextInput } from '@mantine/core';
import { useState } from 'react';
import type {
  ActionsWorkspaceBootstrapDto,
  ActionTriggerDto,
  SaveTriggerPayload,
} from '../../../../api/actionsAdminApi';

const TRIGGER_GROUPS: Array<{ group: string; items: string[] }> = [
  { group: 'Chat & Commands', items: ['Command', 'DefaultCommand', 'Keyword'] },
  { group: 'Twitch & Channel Events', items: ['TwitchEvent', 'BannedSongRequest'] },
  { group: 'Timers & Overlays', items: ['Timer', 'StreamTimerZero', 'CreditsCompleted', 'Manual'] },
  {
    group: 'Fishing & Tournaments',
    items: ['FishCatch', 'FishingTournamentCatch', 'FishingTournamentStart', 'FishingTournamentEnd', 'FishingItemBroken', 'FishingAccident'],
  },
];

interface TriggerEditorModalProps {
  opened: boolean;
  initial?: ActionTriggerDto | null;
  bootstrap: ActionsWorkspaceBootstrapDto;
  saving: boolean;
  onClose: () => void;
  onSave: (payload: SaveTriggerPayload, existingId?: string) => void;
}

export function TriggerEditorModal({
  opened,
  initial,
  bootstrap,
  saving,
  onClose,
  onSave,
}: TriggerEditorModalProps) {
  const [name, setName] = useState(initial?.name ?? '');
  const [type, setType] = useState(initial?.type ?? 'Command');
  const [configuration, setConfiguration] = useState(initial?.configuration ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [commandId, setCommandId] = useState<string | null>(initial?.commandId ?? null);
  const [defaultCommandId, setDefaultCommandId] = useState<string | null>(initial?.defaultCommandId ?? null);
  const [keywordId, setKeywordId] = useState<string | null>(initial?.keywordId ?? null);
  const [timerGroupId, setTimerGroupId] = useState<string | null>(initial?.timerGroupId ?? null);

  const knownSet = new Set(TRIGGER_GROUPS.flatMap((g) => g.items));
  const extraTypes = bootstrap.triggerTypes.filter((t) => !knownSet.has(t));
  const groupedData = [
    ...TRIGGER_GROUPS.map((g) => ({
      group: g.group,
      items: g.items.filter((t) => bootstrap.triggerTypes.includes(t)),
    })).filter((g) => g.items.length > 0),
    ...(extraTypes.length > 0 ? [{ group: 'Other', items: extraTypes }] : []),
  ];

  const commandMissing = type === 'Command' && !commandId;

  const handleSubmit = () => {
    if (commandMissing) return;
    onSave(
      {
        name: name.trim() || type,
        type,
        configuration,
        enabled,
        commandId: type === 'Command' ? commandId : null,
        defaultCommandId: type === 'DefaultCommand' ? defaultCommandId : null,
        keywordId: type === 'Keyword' ? keywordId : null,
        timerGroupId: type === 'Timer' ? timerGroupId : null,
      },
      initial?.id
    );
  };

  return (
    <Modal opened={opened} onClose={onClose} title={initial ? 'Edit Trigger' : 'Add Trigger'} centered size="lg">
      <Stack gap="sm">
        <Select
          label="Trigger Type"
          searchable
          data={groupedData}
          value={type}
          onChange={(v) => v && setType(v)}
        />

        <TextInput
          label="Trigger Label"
          placeholder={type}
          value={name}
          onChange={(e) => setName(e.currentTarget.value)}
        />

        {type === 'Command' && (
          <Select
            label="Action Command"
            required
            searchable
            clearable
            error={commandMissing ? 'Select an Action Command before saving.' : undefined}
            data={bootstrap.actionCommands.map((c) => ({ value: c.id, label: c.name }))}
            value={commandId}
            onChange={(v) => {
              setCommandId(v);
              const match = bootstrap.actionCommands.find((c) => c.id === v);
              if (match && !name.trim()) setName(match.name);
            }}
          />
        )}

        {type === 'DefaultCommand' && (
          <Select
            label="Default Command"
            searchable
            clearable
            data={bootstrap.defaultCommands.map((c) => ({ value: c.id, label: c.name }))}
            value={defaultCommandId}
            onChange={(v) => {
              setDefaultCommandId(v);
              const match = bootstrap.defaultCommands.find((c) => c.id === v);
              if (match && !name.trim()) setName(match.name);
            }}
          />
        )}

        {type === 'Keyword' && (
          <Select
            label="Keyword"
            searchable
            clearable
            data={bootstrap.keywords.map((k) => ({ value: k.id, label: k.name }))}
            value={keywordId}
            onChange={(v) => {
              setKeywordId(v);
              const match = bootstrap.keywords.find((k) => k.id === v);
              if (match && !name.trim()) setName(match.name);
            }}
          />
        )}

        {type === 'Timer' && (
          <Select
            label="Timer Group"
            searchable
            clearable
            data={bootstrap.timerGroups.map((t) => ({ value: t.id, label: t.name }))}
            value={timerGroupId}
            onChange={(v) => {
              setTimerGroupId(v);
              const match = bootstrap.timerGroups.find((t) => t.id === v);
              if (match && !name.trim()) setName(match.name);
            }}
          />
        )}

        <Textarea
          label="Trigger Configuration (JSON / Event Filter)"
          description="Optional JSON payload for TwitchEvent, Fishing, StreamTimerZero, or CreditsCompleted filters."
          minRows={3}
          autosize
          styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
          value={configuration}
          onChange={(e) => setConfiguration(e.currentTarget.value)}
        />

        <Switch label="Enabled" checked={enabled} onChange={(e) => setEnabled(e.currentTarget.checked)} />

        {type === 'Manual' && (
          <Text size="xs" c="dimmed">
            Manual triggers allow running this action from the UI or via API/other actions.
          </Text>
        )}

        <Group justify="flex-end" pt="xs">
          <Button variant="default" onClick={onClose}>Cancel</Button>
          <Button loading={saving} disabled={commandMissing} onClick={handleSubmit}>
            {initial ? 'Save Trigger' : 'Add Trigger'}
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
