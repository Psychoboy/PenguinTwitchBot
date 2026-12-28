import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Group,
  Modal,
  Paper,
  ScrollArea,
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
import { useMemo, useState } from 'react';
import type {
  ActionsWorkspaceBootstrapDto,
  SaveSubActionPayload,
  SaveTriggerPayload,
} from '../../../../api/actionsAdminApi';
import { reorderList, useDragReorder } from '../../../../hooks/useDragReorder';
import { SubActionEditorModal } from './SubActionEditorModal';
import { buildSummaryLookups, summarizeSubAction } from './actionSummaries';

interface LogicIfElseEditorModalProps {
  opened: boolean;
  subAction: SaveSubActionPayload;
  bootstrap: ActionsWorkspaceBootstrapDto;
  actionId?: string | null;
  isCatchSubAction?: boolean;
  triggers?: SaveTriggerPayload[];
  parentPreviousSubActions?: SaveSubActionPayload[];
  title?: string;
  onOpenVariables?: (precedingSubActions: SaveSubActionPayload[]) => void;
  onChange: (updated: SaveSubActionPayload) => void;
  onClose: () => void;
}

export function LogicIfElseEditorModal({
  opened,
  subAction,
  bootstrap,
  actionId,
  isCatchSubAction = false,
  triggers,
  parentPreviousSubActions = [],
  title = 'Edit True/False Branches',
  onOpenVariables,
  onChange,
  onClose,
}: LogicIfElseEditorModalProps) {
  const summaryLookups = useMemo(() => buildSummaryLookups(bootstrap), [bootstrap]);
  const trueList = subAction.trueSubActions ?? [];
  const falseList = subAction.falseSubActions ?? [];

  const [editModal, setEditModal] = useState<{
    open: boolean;
    branch: 'trueSubActions' | 'falseSubActions';
    editIndex: number | null;
  }>({ open: false, branch: 'trueSubActions', editIndex: null });

  const [nestedEdit, setNestedEdit] = useState<{
    branch: 'trueSubActions' | 'falseSubActions';
    index: number;
  } | null>(null);

  const updateBranch = (
    branch: 'trueSubActions' | 'falseSubActions',
    next: SaveSubActionPayload[],
  ) => {
    onChange({
      ...subAction,
      [branch]: next.map((item, idx) => ({ ...item, index: idx })),
    });
  };

  const trueDrag = useDragReorder(trueList, (next) => updateBranch('trueSubActions', next));
  const falseDrag = useDragReorder(falseList, (next) => updateBranch('falseSubActions', next));

  const handleSaveBranchItem = (payload: SaveSubActionPayload) => {
    const list = [...(subAction[editModal.branch] ?? [])];
    if (editModal.editIndex !== null) {
      const existing = list[editModal.editIndex];
      list[editModal.editIndex] = {
        ...payload,
        index: editModal.editIndex,
        trueSubActions: payload.trueSubActions ?? existing?.trueSubActions ?? null,
        falseSubActions: payload.falseSubActions ?? existing?.falseSubActions ?? null,
      };
    } else {
      list.push({ ...payload, id: null, index: list.length });
    }
    updateBranch(editModal.branch, list);
    setEditModal({ open: false, branch: 'trueSubActions', editIndex: null });
  };

  const renderBranchList = (
    branch: 'trueSubActions' | 'falseSubActions',
    items: SaveSubActionPayload[],
    drag: ReturnType<typeof useDragReorder<SaveSubActionPayload>>,
    heading: string,
    color: string,
  ) => (
    <Paper withBorder p="sm" radius="sm">
      <Stack gap="xs">
        <Group justify="space-between" wrap="wrap">
          <Text fw={700} size="sm" c={color === 'ptbSuccess' ? 'var(--ptb-success)' : 'var(--ptb-error)'}>
            {heading} ({items.length})
          </Text>
          <Button
            size="xs"
            color={color}
            leftSection={<Plus size={14} />}
            onClick={() => setEditModal({ open: true, branch, editIndex: null })}
          >
            Add SubAction
          </Button>
        </Group>

        {items.length === 0 ? (
          <Text size="xs" c="dimmed">No subactions configured</Text>
        ) : (
          <Stack gap={6}>
            {items.map((sa, idx) => (
              <Paper
                key={sa.id ?? `${branch}-${idx}`}
                withBorder
                p="xs"
                className="ptb-drag-item"
                style={{ opacity: sa.enabled ? 1 : 0.6 }}
                {...drag.getItemProps(idx)}
              >
                <Group justify="space-between" wrap="nowrap" gap="xs">
                  <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                    <span {...drag.getHandleProps(idx)} style={{ display: 'inline-flex', alignItems: 'center' }}>
                      <GripVertical size={14} className="ptb-drag-handle" />
                    </span>
                    <Badge size="xs" color={sa.enabled ? 'ptbInfo' : 'gray'}>{sa.subActionType}</Badge>
                    <Text
                      size="xs"
                      truncate
                      td={sa.enabled ? undefined : 'line-through'}
                    >
                      {summarizeSubAction(sa, summaryLookups) ?? '(no payload)'}
                    </Text>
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
                        updateBranch(
                          branch,
                          items.map((x, i) => (i === idx ? { ...x, enabled: checked } : x)),
                        );
                      }}
                    />
                    <ActionIcon
                      size="xs"
                      variant="subtle"
                      disabled={idx === 0}
                      onClick={() => updateBranch(branch, reorderList(items, idx, idx - 1))}
                      aria-label="Move up"
                    >
                      <ArrowUp size={12} />
                    </ActionIcon>
                    <ActionIcon
                      size="xs"
                      variant="subtle"
                      disabled={idx === items.length - 1}
                      onClick={() => updateBranch(branch, reorderList(items, idx, idx + 1))}
                      aria-label="Move down"
                    >
                      <ArrowDown size={12} />
                    </ActionIcon>
                    {sa.subActionType === 'LogicIfElse' && (
                      <Tooltip label="Edit nested True/False branches">
                        <ActionIcon
                          size="xs"
                          variant="subtle"
                          color="ptbInfo"
                          onClick={() => setNestedEdit({ branch, index: idx })}
                          aria-label="Edit nested True/False branches"
                        >
                          <GitBranch size={12} />
                        </ActionIcon>
                      </Tooltip>
                    )}
                    <ActionIcon
                      size="xs"
                      variant="subtle"
                      onClick={() => setEditModal({ open: true, branch, editIndex: idx })}
                      aria-label="Edit sub-action"
                    >
                      <Pencil size={12} />
                    </ActionIcon>
                    <ActionIcon
                      size="xs"
                      variant="subtle"
                      color="ptbError"
                      onClick={() => updateBranch(branch, items.filter((_, i) => i !== idx))}
                      aria-label="Remove sub-action"
                    >
                      <Trash2 size={12} />
                    </ActionIcon>
                  </Group>
                </Group>
              </Paper>
            ))}
          </Stack>
        )}
      </Stack>
    </Paper>
  );

  const nestedSubAction = nestedEdit
    ? (subAction[nestedEdit.branch]?.[nestedEdit.index] ?? null)
    : null;

  return (
    <>
      <Modal opened={opened} onClose={onClose} title={title} centered size="xl">
        <ScrollArea.Autosize mah="75vh" pr="xs">
          <Stack gap="md">
            <Group justify="space-between" wrap="wrap" gap="xs">
              <Alert color="ptbInfo" variant="light" py="xs" style={{ flex: 1 }}>
                Configure the subactions to execute when the condition is True or False.
              </Alert>
              {onOpenVariables && (
                <Button
                  size="xs"
                  variant="outline"
                  color="ptbInfo"
                  leftSection={<Braces size={14} />}
                  onClick={() => onOpenVariables(parentPreviousSubActions)}
                >
                  Available Variables
                </Button>
              )}
            </Group>

            {renderBranchList('trueSubActions', trueList, trueDrag, '[OK] If True - Execute These', 'ptbSuccess')}
            {renderBranchList('falseSubActions', falseList, falseDrag, '[X] If False - Execute These', 'ptbError')}

            <Group justify="flex-end">
              <Button onClick={onClose}>Close</Button>
            </Group>
          </Stack>
        </ScrollArea.Autosize>
      </Modal>

      {editModal.open && (
        <SubActionEditorModal
          key={`${editModal.branch}-${editModal.editIndex ?? 'new'}`}
          opened={editModal.open}
          initial={
            editModal.editIndex !== null
              ? (subAction[editModal.branch]?.[editModal.editIndex] ?? null)
              : null
          }
          bootstrap={bootstrap}
          actionId={actionId}
          isCatchSubAction={isCatchSubAction}
          triggers={triggers}
          previousSubActions={[
            ...parentPreviousSubActions,
            ...(editModal.editIndex !== null
              ? (subAction[editModal.branch] ?? []).slice(0, editModal.editIndex)
              : (subAction[editModal.branch] ?? [])),
          ]}
          onClose={() => setEditModal({ open: false, branch: 'trueSubActions', editIndex: null })}
          onSave={handleSaveBranchItem}
        />
      )}

      {nestedEdit && nestedSubAction && (
        <LogicIfElseEditorModal
          opened
          title="Edit Nested True/False Branches"
          subAction={nestedSubAction}
          bootstrap={bootstrap}
          actionId={actionId}
          isCatchSubAction={isCatchSubAction}
          triggers={triggers}
          parentPreviousSubActions={[
            ...parentPreviousSubActions,
            ...(subAction[nestedEdit.branch] ?? []).slice(0, nestedEdit.index),
          ]}
          onOpenVariables={onOpenVariables}
          onChange={(updatedNested) => {
            const list = [...(subAction[nestedEdit.branch] ?? [])];
            list[nestedEdit.index] = updatedNested;
            updateBranch(nestedEdit.branch, list);
          }}
          onClose={() => setNestedEdit(null)}
        />
      )}
    </>
  );
}
