import {
  ActionIcon,
  Badge,
  Button,
  Group,
  Menu,
  Title,
} from '@mantine/core';
import {
  Copy,
  History,
  Link2,
  MoreVertical,
  Play,
  Save,
  Trash2,
} from 'lucide-react';
import type { ManageActionsEditor } from './useManageActions';

export function ActionHeaderPanel({ editor }: { editor: ManageActionsEditor }) {
  const {
    navigate,
    isNewAction,
    newTriggers,
    draftRev,
    setApiInfoOpen,
    setConfirmDelete,
    activeAction,
    currentDraft: editorDraft,
    hasUnsavedChanges,
    requestCancelEdit,
    createMutation,
    saveMutation,
    runMutation,
    dupMutation,
  } = editor;
  if (!editorDraft) return null;
  const currentDraft = editorDraft;

  return (
    <Group justify="space-between" align="center" wrap="wrap" gap="xs">
      <Group gap="xs">
        <Title order={4}>{isNewAction ? 'New Action' : (currentDraft.name || activeAction?.name)}</Title>
        {hasUnsavedChanges && <Badge size="xs" color="ptbWarning" variant="light">Unsaved</Badge>}
      </Group>
      <Group gap="xs" wrap="wrap">
        <Button
          size="xs"
          leftSection={<Save size={14} />}
          loading={isNewAction ? createMutation.isPending : saveMutation.isPending}
          disabled={!currentDraft.name.trim()}
          onClick={() => {
            if (isNewAction) {
              createMutation.mutate({
                rev: draftRev,
                payload: {
                  ...currentDraft,
                  triggers: newTriggers.map((t) => ({
                    name: t.name,
                    type: t.type,
                    configuration: t.configuration,
                    enabled: t.enabled,
                    timerGroupId: t.timerGroupId ?? null,
                    commandId: t.commandId ?? null,
                    defaultCommandId: t.defaultCommandId ?? null,
                    keywordId: t.keywordId ?? null,
                  })),
                },
              });
            } else if (activeAction) {
              saveMutation.mutate({ actionId: activeAction.id, rev: draftRev, payload: currentDraft });
            }
          }}
        >
          Save
        </Button>
        {!isNewAction && activeAction && (
          <Button
            size="xs"
            variant="outline"
            leftSection={<Play size={14} />}
            loading={runMutation.isPending}
            onClick={() => runMutation.mutate(activeAction.id)}
          >
            Test
          </Button>
        )}
        <Button size="xs" variant="default" onClick={requestCancelEdit}>
          Cancel
        </Button>
        {!isNewAction && activeAction && (
          <Menu position="bottom-end" withinPortal>
            <Menu.Target>
              <ActionIcon variant="subtle" aria-label="More actions">
                <MoreVertical size={16} />
              </ActionIcon>
            </Menu.Target>
            <Menu.Dropdown>
              <Menu.Item leftSection={<Copy size={14} />} onClick={() => dupMutation.mutate(activeAction.id)}>
                Duplicate
              </Menu.Item>
              <Menu.Item
                leftSection={<History size={14} />}
                onClick={() => navigate(`/actions/history?actionId=${encodeURIComponent(activeAction.id)}`)}
              >
                History
              </Menu.Item>
              <Menu.Item
                leftSection={<Link2 size={14} />}
                onClick={() => setApiInfoOpen(true)}
              >
                API URL
              </Menu.Item>
              <Menu.Divider />
              <Menu.Item
                color="ptbError"
                leftSection={<Trash2 size={14} />}
                onClick={() => setConfirmDelete(activeAction)}
              >
                Delete
              </Menu.Item>
            </Menu.Dropdown>
          </Menu>
        )}
      </Group>
    </Group>

  );
}
