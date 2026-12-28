import {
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

export function ActionSubActionsPanel({ editor }: { editor: ManageActionsEditor }) {
  const {
    setVariablesModal,
    setIfElseModal,
    setSubModal,
    patchDraft,
    subActionsList,
    subDrag,
    summaryLookups,
  } = editor;

  return (
    <Paper withBorder p="md" radius="sm">
      <Stack gap="xs">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Text fw={700} size="sm" c="var(--ptb-primary)">Sub-Actions</Text>
            <Badge size="xs" variant="light">{subActionsList.length}</Badge>
          </Group>
          <Group gap="xs">
            <Button
              size="xs"
              variant="outline"
              color="ptbInfo"
              leftSection={<Braces size={14} />}
              onClick={() => setVariablesModal({ open: true, isCatch: false })}
            >
              Available Variables
            </Button>
            <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setSubModal({ open: true, list: 'subActions', editIndex: null })}>
              Add Sub-Action
            </Button>
          </Group>
        </Group>
        {subActionsList.length === 0 ? (
          <Text size="xs" c="dimmed">No sub-actions configured.</Text>
        ) : (
          subActionsList.map((sa, idx) => (
            <Paper key={sa.id ?? `sa-${idx}`} withBorder p="xs" className="ptb-drag-item" {...subDrag.getItemProps(idx)}>
              <Group justify="space-between" wrap="nowrap" gap="xs">
                <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                  <span {...subDrag.getHandleProps(idx)} style={{ display: 'inline-flex', alignItems: 'center' }}>
                    <GripVertical size={14} className="ptb-drag-handle" />
                  </span>
                  <Badge size="xs" color={sa.enabled ? 'ptbInfo' : 'gray'}>{sa.subActionType}</Badge>
                  <Text size="xs" truncate>{summarizeSubAction(sa, summaryLookups) ?? '(no payload)'}</Text>
                  {sa.subActionType === 'LogicIfElse' && (
                    <Badge size="xs" variant="outline" color="ptbPrimary">
                      T:{sa.trueSubActions?.length ?? 0} / F:{sa.falseSubActions?.length ?? 0}
                    </Badge>
                  )}
                </Group>
                <Group gap={2} wrap="nowrap">
                  <Switch
                    size="xs"
                    checked={sa.enabled}
                    aria-label={`Toggle ${sa.subActionType}`}
                    onChange={(e) => {
                      const checked = e.currentTarget.checked;
                      patchDraft((d) => ({
                        ...d,
                        subActions: (d.subActions ?? []).map((x, i) => (i === idx ? { ...x, enabled: checked } : x)),
                      }));
                    }}
                  />
                  <ActionIcon size="xs" variant="subtle" disabled={idx === 0} onClick={() => patchDraft((d) => ({ ...d, subActions: reorderList(d.subActions ?? [], idx, idx - 1).map((x, i) => ({ ...x, index: i })) }))} aria-label="Move up"><ArrowUp size={12} /></ActionIcon>
                  <ActionIcon size="xs" variant="subtle" disabled={idx === subActionsList.length - 1} onClick={() => patchDraft((d) => ({ ...d, subActions: reorderList(d.subActions ?? [], idx, idx + 1).map((x, i) => ({ ...x, index: i })) }))} aria-label="Move down"><ArrowDown size={12} /></ActionIcon>
                  {sa.subActionType === 'LogicIfElse' && (
                    <Tooltip label="Edit True/False branches">
                      <ActionIcon size="xs" variant="subtle" color="ptbInfo" onClick={() => setIfElseModal({ list: 'subActions', index: idx })} aria-label="Edit True/False branches">
                        <GitBranch size={12} />
                      </ActionIcon>
                    </Tooltip>
                  )}
                  <ActionIcon size="xs" variant="subtle" onClick={() => setSubModal({ open: true, list: 'subActions', editIndex: idx })} aria-label="Edit sub-action"><Pencil size={12} /></ActionIcon>
                  <ActionIcon size="xs" variant="subtle" color="ptbError" onClick={() => patchDraft((d) => ({ ...d, subActions: (d.subActions ?? []).filter((_, i) => i !== idx).map((x, i) => ({ ...x, index: i })) }))} aria-label="Remove sub-action"><Trash2 size={12} /></ActionIcon>
                </Group>
              </Group>
            </Paper>
          ))
        )}
      </Stack>
    </Paper>
  );
}
