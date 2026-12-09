import { Button, Checkbox, Group, Modal, Stack, Text, Textarea } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { Copy, Download, Upload } from 'lucide-react';
import { useState } from 'react';
import {
  exportActionsJson,
  importActionsJson,
  type ActionDetailDto,
} from '../../../../api/actionsAdminApi';

interface ExportModalProps {
  opened: boolean;
  actions: ActionDetailDto[];
  onClose: () => void;
}

export function ExportActionsModal({ opened, actions, onClose }: ExportModalProps) {
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [exportedJson, setExportedJson] = useState('');

  const exportMutation = useMutation({
    mutationFn: () => exportActionsJson(selectedIds),
    onSuccess: (res) => setExportedJson(res.json),
    onError: (err) => notifications.show({ title: 'Export Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const toggle = (id: string) =>
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));

  return (
    <Modal opened={opened} onClose={onClose} title="Export Actions" centered size="lg">
      <Stack gap="md">
        <Text size="xs" c="dimmed">
          Select actions to export (leave all unchecked to export every action).
        </Text>
        <Stack gap={4} mah={200} style={{ overflowY: 'auto' }}>
          {actions.map((a) => (
            <Checkbox
              key={a.id}
              size="xs"
              label={a.group ? `[${a.group}] ${a.name}` : a.name}
              checked={selectedIds.includes(a.id)}
              onChange={() => toggle(a.id)}
            />
          ))}
        </Stack>
        <Group>
          <Button size="xs" leftSection={<Download size={14} />} loading={exportMutation.isPending} onClick={() => exportMutation.mutate()}>
            Generate JSON
          </Button>
          {exportedJson && (
            <Button
              size="xs"
              variant="outline"
              leftSection={<Copy size={14} />}
              onClick={async () => {
                await navigator.clipboard.writeText(exportedJson);
                notifications.show({ title: 'Copied', message: 'Exported JSON copied to clipboard.', color: 'ptbInfo' });
              }}
            >
              Copy JSON
            </Button>
          )}
        </Group>
        {exportedJson && (
          <Textarea
            minRows={8}
            readOnly
            value={exportedJson}
            styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
          />
        )}
      </Stack>
    </Modal>
  );
}

interface ImportModalProps {
  opened: boolean;
  onClose: () => void;
  onImported: () => void;
}

export function ImportActionsModal({ opened, onClose, onImported }: ImportModalProps) {
  const [json, setJson] = useState('');

  const importMutation = useMutation({
    mutationFn: () => importActionsJson(json),
    onSuccess: (res) => {
      setJson('');
      notifications.show({
        title: 'Import Complete',
        message: `Imported ${res.importedCount} ${res.importedCount === 1 ? 'action' : 'actions'}.`,
        color: 'ptbSuccess',
      });
      onImported();
      onClose();
    },
    onError: (err) => notifications.show({ title: 'Import Failed', message: err instanceof Error ? err.message : 'Invalid JSON', color: 'ptbError' }),
  });

  return (
    <Modal opened={opened} onClose={onClose} title="Import Actions" centered size="lg">
      <Stack gap="md">
        <Textarea
          label="Exported Actions JSON"
          placeholder="Paste JSON array exported from PenguinTwitchBot..."
          minRows={8}
          styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
          value={json}
          onChange={(e) => setJson(e.currentTarget.value)}
        />
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Cancel</Button>
          <Button leftSection={<Upload size={14} />} loading={importMutation.isPending} disabled={!json.trim()} onClick={() => importMutation.mutate()}>
            Import
          </Button>
        </Group>
      </Stack>
    </Modal>
  );
}
