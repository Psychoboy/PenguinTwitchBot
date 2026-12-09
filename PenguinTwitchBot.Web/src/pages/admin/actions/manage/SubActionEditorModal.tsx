import { Button, Group, Modal, Select, Stack, Switch, Text, Textarea, TextInput } from '@mantine/core';
import { useState } from 'react';
import type {
  ActionsWorkspaceBootstrapDto,
  SaveSubActionPayload,
} from '../../../../api/actionsAdminApi';

function categorizeSubAction(type: string): string {
  if (type.startsWith('Obs')) return 'OBS Studio';
  if (type.startsWith('Fishing')) return 'Fishing & Tournaments';
  if (type.startsWith('Raffle')) return 'Raffles';
  if (type.startsWith('Starship') || type.startsWith('Parachute') || type.startsWith('Plinko') || type.startsWith('Balloon') || type.startsWith('Curling') || type.startsWith('Golf') || type.startsWith('Racing') || type.startsWith('UfoClaw') || type.includes('DropGame')) {
    return 'Minigames';
  }
  if (type.startsWith('OverlayTimer') || type.startsWith('Credits') || type === 'Fireworks' || type === 'Alert' || type === 'PlaySound' || type.startsWith('Tts')) {
    return 'Alerts, Audio & Overlays';
  }
  if (['SendMessage', 'ReplyToMessage', 'Followage', 'Uptime', 'WatchTime', 'CurrentTime', 'GiveawayPrize'].includes(type)) {
    return 'Chat & Messaging';
  }
  if (['SetVariable', 'SetGlobalVariable', 'GetGlobalVariable', 'LogicIfElse', 'Delay', 'Break', 'RandomInt', 'ForEachViewer', 'SelectRandomViewers', 'ExecuteAction'].includes(type)) {
    return 'Logic, Variables & Flow';
  }
  if (['GiftPoints', 'CheckPoints', 'ManagePoints', 'ExecutePointCommand', 'MultiCounter', 'MultiCounterAlert', 'ResetCooldowns'].includes(type)) {
    return 'Points, Counters & Cooldowns';
  }
  return 'Commands & Integrations';
}

interface SubActionEditorModalProps {
  opened: boolean;
  initial?: SaveSubActionPayload | null;
  bootstrap: ActionsWorkspaceBootstrapDto;
  onClose: () => void;
  onSave: (payload: SaveSubActionPayload) => void;
}

export function SubActionEditorModal({
  opened,
  initial,
  bootstrap,
  onClose,
  onSave,
}: SubActionEditorModalProps) {
  const [subActionType, setSubActionType] = useState(initial?.subActionType ?? 'SendMessage');
  const [text, setText] = useState(initial?.text ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);

  const grouped = new Map<string, string[]>();
  for (const t of bootstrap.subActionTypes) {
    const cat = categorizeSubAction(t);
    const list = grouped.get(cat) ?? [];
    list.push(t);
    grouped.set(cat, list);
  }
  const selectData = Array.from(grouped.entries()).map(([group, items]) => ({ group, items }));

  const handleSubmit = () => {
    const nextProperties =
      subActionType === 'PlaySound'
        ? { ...(initial?.properties ?? {}), File: text.trim(), Enabled: enabled }
        : initial?.subActionType === subActionType
          ? (initial.properties ?? null)
          : null;

    onSave({
      id: initial?.id ?? null,
      index: initial?.index ?? 0,
      subActionType,
      text,
      enabled,
      properties: nextProperties,
    });
  };

  return (
    <Modal opened={opened} onClose={onClose} title={initial ? 'Edit Sub-Action' : 'Add Sub-Action'} centered size="lg">
      <Stack gap="sm">
        <Select
          label="Sub-Action Type"
          searchable
          data={selectData}
          value={subActionType}
          onChange={(v) => v && setSubActionType(v)}
        />

        {subActionType === 'PlaySound' && bootstrap.audioFiles.length > 0 && (
          <Select
            label="Quick Pick Audio File"
            searchable
            clearable
            data={bootstrap.audioFiles}
            value={bootstrap.audioFiles.includes(text) ? text : null}
            onChange={(v) => v && setText(v)}
          />
        )}

        {subActionType === 'Delay' && (
          <TextInput
            label="Delay (milliseconds)"
            placeholder="e.g. 1500"
            value={text}
            onChange={(e) => setText(e.currentTarget.value)}
          />
        )}

        {subActionType !== 'Delay' && (
          <Textarea
            label={
              subActionType === 'SendMessage' || subActionType === 'ReplyToMessage' || subActionType === 'Tts'
                ? 'Message Text'
                : 'Sub-Action Payload / Configuration'
            }
            description="Supports variables like %user%, %rawInput%, %counter%, and JSON configs for structured sub-actions."
            minRows={4}
            autosize
            maxRows={14}
            styles={{ input: { fontFamily: subActionType.startsWith('Obs') || text.trim().startsWith('{') ? 'monospace' : undefined } }}
            value={text}
            onChange={(e) => setText(e.currentTarget.value)}
          />
        )}

        <Switch label="Enabled" checked={enabled} onChange={(e) => setEnabled(e.currentTarget.checked)} />

        <Text size="xs" c="dimmed">
          Tip: You can drag and drop sub-actions in the list to change execution order.
        </Text>

        <Group justify="flex-end" pt="xs">
          <Button variant="default" onClick={onClose}>Cancel</Button>
          <Button onClick={handleSubmit}>{initial ? 'Update Sub-Action' : 'Add Sub-Action'}</Button>
        </Group>
      </Stack>
    </Modal>
  );
}
