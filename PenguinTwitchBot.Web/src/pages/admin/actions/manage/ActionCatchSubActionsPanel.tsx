import {
  Accordion,
  ActionIcon,
  Badge,
  Button,
  Group,
  Paper,
  Stack,
  Switch,
  Text,
  Tooltip,
} from '@mantine/core';
import {
  ArrowDown,
  ArrowUp,
  Braces,
  GitBranch,
  GripVertical,
  Pencil,
  Plus,
  Trash2,
} from 'lucide-react';
import { reorderList } from '../../../../hooks/useDragReorder';
import type { ManageActionsEditor } from './useManageActions';
import { summarizeSubAction } from './actionSummaries';

export function ActionCatchSubActionsPanel({ editor }: { editor: ManageActionsEditor }) {
  const {
    setVariablesModal,
    setIfElseModal,
    setSubModal,
    patchDraft,
    catchSubActionsList,
    catchDrag,
    summaryLookups,
  } = editor;

  return (
    <Accordion variant="contained" radius="sm">
      <Accordion.Item value="catch">
        <Accordion.Control>
          <Group gap="xs">
            <Text fw={700} size="sm">Catch SubActions</Text>
            <Badge size="xs" color="ptbWarning" variant="light">{catchSubActionsList.length}</Badge>
          </Group>
        </Accordion.Control>
        <Accordion.Panel>
          <Stack gap="xs">
            <Group justify="space-between" wrap="wrap" gap="xs">
              <Text size="xs" c="dimmed">
                These execute when an error is found in the main subactions. Useful for error handling or notifications. Use <code>%ActionErrorMessage%</code> to get error message.
              </Text>
              <Group gap="xs">
                <Button
                  size="xs"
                  variant="outline"
                  color="ptbInfo"
                  leftSection={<Braces size={14} />}
                  onClick={() => setVariablesModal({ open: true, isCatch: true })}
                >
                  Available Variables
                </Button>
                <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setSubModal({ open: true, list: 'catchSubActions', editIndex: null })}>
                  Add Catch Sub-Action
                </Button>
              </Group>
            </Group>
            {catchSubActionsList.length === 0 ? (
              <Text size="xs" c="dimmed">No error-handling catch sub-actions configured.</Text>
            ) : (
              catchSubActionsList.map((sa, idx) => (
                <Paper key={sa.id ?? `catch-${idx}`} withBorder p="xs" className="ptb-drag-item" {...catchDrag.getItemProps(idx)}>
                  <Group justify="space-between" wrap="nowrap" gap="xs">
                    <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                      <span {...catchDrag.getHandleProps(idx)} style={{ display: 'inline-flex', alignItems: 'center' }}>
                        <GripVertical size={14} className="ptb-drag-handle" />
                      </span>
                      <Badge size="xs" color={sa.enabled ? 'ptbWarning' : 'gray'}>{sa.subActionType}</Badge>
                      <Text size="xs" truncate>{summarizeSubAction(sa, summaryLookups) ?? '(no payload)'}</Text>
                    </Group>
                    <Group gap={2} wrap="nowrap">
                      <Switch
                        size="xs"
                        checked={sa.enabled}
                        aria-label={`Toggle catch ${sa.subActionType}`}
                        onChange={(e) => {
                          const checked = e.currentTarget.checked;
                          patchDraft((d) => ({
                            ...d,
                            catchSubActions: (d.catchSubActions ?? []).map((x, i) => (i === idx ? { ...x, enabled: checked } : x)),
                          }));
                        }}
                      />
                      <ActionIcon size="xs" variant="subtle" disabled={idx === 0} onClick={() => patchDraft((d) => ({ ...d, catchSubActions: reorderList(d.catchSubActions ?? [], idx, idx - 1).map((x, i) => ({ ...x, index: i })) }))} aria-label="Move catch up"><ArrowUp size={12} /></ActionIcon>
                      <ActionIcon size="xs" variant="subtle" disabled={idx === catchSubActionsList.length - 1} onClick={() => patchDraft((d) => ({ ...d, catchSubActions: reorderList(d.catchSubActions ?? [], idx, idx + 1).map((x, i) => ({ ...x, index: i })) }))} aria-label="Move catch down"><ArrowDown size={12} /></ActionIcon>
                      {sa.subActionType === 'LogicIfElse' && (
                        <Tooltip label="Edit True/False branches">
                          <ActionIcon
                            size="xs"
                            variant="subtle"
                            color="ptbInfo"
                            onClick={() => setIfElseModal({ list: 'catchSubActions', index: idx })}
                            aria-label="Edit catch True/False branches"
                          >
                            <GitBranch size={12} />
                          </ActionIcon>
                        </Tooltip>
                      )}
                      <ActionIcon size="xs" variant="subtle" onClick={() => setSubModal({ open: true, list: 'catchSubActions', editIndex: idx })} aria-label="Edit catch sub-action"><Pencil size={12} /></ActionIcon>
                      <ActionIcon size="xs" variant="subtle" color="ptbError" onClick={() => patchDraft((d) => ({ ...d, catchSubActions: (d.catchSubActions ?? []).filter((_, i) => i !== idx).map((x, i) => ({ ...x, index: i })) }))} aria-label="Remove catch sub-action"><Trash2 size={12} /></ActionIcon>
                    </Group>
                  </Group>
                </Paper>
              ))
            )}
          </Stack>
        </Accordion.Panel>
      </Accordion.Item>
    </Accordion>
  );
}
