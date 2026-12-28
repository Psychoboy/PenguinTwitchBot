import {
  ActionIcon,
  Badge,
  Button,
  Group,
  Paper,
  Stack,
  Text,
  Tooltip,
} from '@mantine/core';
import {
  Pencil,
  Plus,
  Trash2,
} from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { ConfirmDialog } from '../../../../components/ConfirmDialog';
import type { ManageActionsEditor } from './useManageActions';
import { summarizeTrigger, triggerDisplayName, triggerTypeLabel } from './actionSummaries';

export function ActionTriggersPanel({ editor }: { editor: ManageActionsEditor }) {
  const [confirmDelete, setConfirmDelete] = useState<{ id: string; name: string } | null>(null);
  const {
    isNewAction,
    newTriggers,
    setNewTriggers,
    setTriggerModal,
    activeAction,
    deleteTriggerMutation,
    query,
  } = editor;
  const featureOff = (t: { type: string; defaultCommandId?: string | null }) =>
    Boolean(
      query.data?.featureDisabledTriggerTypes.includes(t.type) ||
      (t.type === 'DefaultCommand' && query.data?.defaultCommands.find((d) => d.id === t.defaultCommandId)?.featureDisabled),
    );

  return (
    <Paper withBorder p="md" radius="sm">
      <Stack gap="xs">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Text fw={700} size="sm" c="var(--ptb-primary)">Triggers</Text>
            <Badge size="xs" variant="light">{(isNewAction ? newTriggers : (activeAction?.triggers ?? [])).length}</Badge>
          </Group>
          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setTriggerModal({ open: true, editing: null })}>
            Add Trigger
          </Button>
        </Group>
        {(isNewAction ? newTriggers : (activeAction?.triggers ?? [])).length === 0 ? (
          <Text size="xs" c="dimmed">No triggers attached to this action.</Text>
        ) : (
          (isNewAction ? newTriggers : (activeAction?.triggers ?? [])).map((t) => {
            const summary = summarizeTrigger(t);
            const displayName = triggerDisplayName(t);
            return (
            <Paper key={t.id} withBorder p="xs">
              <Group justify="space-between" wrap="nowrap">
                <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                  <Badge size="xs" color="ptbPrimary">{triggerTypeLabel(t.type)}</Badge>
                  {t.timerGroupId ? (
                    <Link to={`/actions/timers?timerGroupId=${encodeURIComponent(t.timerGroupId)}`} style={{ fontWeight: 600, fontSize: 'var(--mantine-font-size-xs)' }}>
                      {t.name}
                    </Link>
                  ) : t.commandId ? (
                    <Link to={`/actions/commands?commandId=${encodeURIComponent(t.commandId)}`} style={{ fontWeight: 600, fontSize: 'var(--mantine-font-size-xs)' }}>
                      {t.name}
                    </Link>
                  ) : t.keywordId ? (
                    <Link to={`/actions/keywords?keywordId=${encodeURIComponent(t.keywordId)}`} style={{ fontWeight: 600, fontSize: 'var(--mantine-font-size-xs)' }}>
                      {t.name}
                    </Link>
                  ) : (
                    <Text size="xs" fw={600}>{displayName}</Text>
                  )}
                  {summary && <Text size="xs" c="dimmed" truncate>{summary}</Text>}
                  {!t.enabled && <Badge size="xs" color="gray">Disabled</Badge>}
                  {featureOff(t) && (
                    <Tooltip label="This trigger's feature is turned off, so it won't fire.">
                      <Badge size="xs" color="ptbWarning" variant="outline">Feature Disabled</Badge>
                    </Tooltip>
                  )}
                </Group>
                <Group gap={4}>
                  <ActionIcon size="sm" variant="subtle" onClick={() => setTriggerModal({ open: true, editing: t })} aria-label={`Edit trigger ${displayName}`}><Pencil size={13} /></ActionIcon>
                  <ActionIcon
                    size="sm"
                    variant="subtle"
                    color="ptbError"
                    onClick={() => {
                      if (isNewAction) {
                        setNewTriggers((prev) => prev.filter((x) => x.id !== t.id));
                      } else {
                        setConfirmDelete({ id: t.id, name: displayName });
                      }
                    }}
                    aria-label={`Delete trigger ${displayName}`}
                  >
                    <Trash2 size={13} />
                  </ActionIcon>
                </Group>
              </Group>
            </Paper>
            );
          })
        )}
      </Stack>

      <ConfirmDialog
        opened={confirmDelete !== null}
        title="Delete Trigger?"
        message={<>Delete <strong>{confirmDelete?.name}</strong>? It stops starting this action right away.</>}
        confirmLabel="Delete"
        pending={deleteTriggerMutation.isPending}
        onConfirm={() => confirmDelete && deleteTriggerMutation.mutate(confirmDelete.id, { onSuccess: () => setConfirmDelete(null) })}
        onClose={() => setConfirmDelete(null)}
      />
    </Paper>
  );
}
