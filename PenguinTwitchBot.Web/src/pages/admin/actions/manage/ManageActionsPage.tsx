import {
  Button,
  Card,
  Container,
  Skeleton,
  Divider,
  Grid,
  Group,
  Modal,
  Stack,
  Text,
  Title,
} from '@mantine/core';
import {
  Bug,
  Database,
  Download,
  Sparkles,
  Upload,
  Zap,
} from 'lucide-react';
import { AdminAccessGuard } from '../../../../components/AdminAccessGuard';
import { ActionExecutionDetailsModal } from '../ActionExecutionDetailsModal';
import { ActionApiInfoModal } from './ActionApiInfoModal';
import { ExportActionsModal, ImportActionsModal } from './ActionImportExportModals';
import { ActionRecipeWizardModal } from './ActionRecipeWizardModal';
import { AvailableVariablesModal } from './AvailableVariablesModal';
import { LogicIfElseEditorModal } from './LogicIfElseEditorModal';
import { SubActionEditorModal } from './SubActionEditorModal';
import { TriggerEditorModal } from './TriggerEditorModal';
import { ValidationResultsModal } from './ValidationResultsModal';
import { HelpButton } from '../../../../components/help/HelpButton';
import { ConfirmDialog } from '../../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../../components/QueryErrorAlert';
import { useManageActions } from './useManageActions';
import { ActionListPanel } from './ActionListPanel';
import { ActionHeaderPanel } from './ActionHeaderPanel';
import { ActionConfigPanel } from './ActionConfigPanel';
import { ActionTriggersPanel } from './ActionTriggersPanel';
import { ActionSubActionsPanel } from './ActionSubActionsPanel';
import { ActionCatchSubActionsPanel } from './ActionCatchSubActionsPanel';
import { ActionExecutionsPanel } from './ActionExecutionsPanel';

export function ManageActionsPage() {
  return (
    <AdminAccessGuard>
      <ManageActionsContent />
    </AdminAccessGuard>
  );
}

function ManageActionsContent() {
  const editor = useManageActions();
  const {
    query,
    navigate,
    groupFilter,
    selectedId,
    isNewAction,
    newTriggers,
    setNewTriggers,
    setDraftRev,
    pendingActionSwitch,
    isLeavePending,
    cancelActionSwitch,
    wizardOpen,
    setWizardOpen,
    recipeParam,
    setSearchParams,
    exportOpen,
    setExportOpen,
    importOpen,
    setImportOpen,
    validationOpen,
    setValidationOpen,
    apiInfoOpen,
    setApiInfoOpen,
    variablesModal,
    setVariablesModal,
    ifElseModal,
    setIfElseModal,
    confirmDelete,
    setConfirmDelete,
    inspectLogId,
    setInspectLogId,
    triggerModal,
    setTriggerModal,
    subModal,
    setSubModal,
    invalidate,
    actions,
    editableGroupSuggestions,
    activeAction,
    currentDraft,
    patchDraft,
    applyActionSelect,
    confirmDiscardAndProceed,
    deleteMutation,
    saveTriggerMutation,
    boot: editorBoot,
    handleSaveSubAction,
  } = editor;

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={360} /></Container>;
  if (!editorBoot) {
    return (
      <Container fluid py="md">
        <QueryErrorAlert title="Failed to load actions" error={query.error} onRetry={() => void query.refetch()} />
      </Container>
    );
  }
  const boot = editorBoot;

  return (
    <Container fluid px="md" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="wrap" gap="sm">
          <Group gap="xs">
            <Zap size={24} color="var(--ptb-primary)" />
            <Stack gap={0}>
              <Title order={2}>Manage Actions</Title>
              <Text size="xs" c="dimmed">
                Create, edit, and manage actions with their triggers and subactions.
              </Text>
            </Stack>
            <HelpButton topic="manage-actions" />
          </Group>
          <Group gap="xs" wrap="wrap">
            <Button size="xs" variant="outline" leftSection={<Bug size={14} />} onClick={() => setValidationOpen(true)}>
              Validate
            </Button>
            <Button size="xs" variant="outline" leftSection={<Upload size={14} />} onClick={() => setImportOpen(true)}>
              Import
            </Button>
            <Button size="xs" variant="outline" leftSection={<Download size={14} />} onClick={() => setExportOpen(true)}>
              Export
            </Button>
            <Button
              size="xs"
              variant="outline"
              color="cyan"
              leftSection={<Database size={14} />}
              onClick={() => navigate('/actions/globalvariables')}
            >
              Global Variables
            </Button>
            <Button size="xs" variant="light" leftSection={<Sparkles size={14} />} onClick={() => setWizardOpen(true)}>
              Create from Recipe
            </Button>
          </Group>
        </Group>

        <Grid gap="md" align="stretch">
          {/* Left Panel: Grouped Actions List */}
          <Grid.Col span={{ base: 12, lg: 4 }}>
            <ActionListPanel editor={editor} />
          </Grid.Col>

          {/* Right Panel: Action Details (Stacked Blazor Layout) */}
          <Grid.Col span={{ base: 12, lg: 8 }}>
            <Card withBorder className="ptb-surface" padding="md" style={{ height: 'calc(100vh - 150px)', minHeight: 540, overflowY: 'auto' }}>
              {(!activeAction && !isNewAction) || !currentDraft ? (
                <Stack align="center" justify="center" h="100%" gap="xs">
                  <Zap size={42} color="var(--ptb-text-secondary)" />
                  <Text size="md" fw={600} c="dimmed">Select an action to view details</Text>
                  <Text size="xs" c="dimmed">Or create a new action to get started</Text>
                </Stack>
              ) : (
                <Stack gap="md">
                  {/* Action Header */}
                  <ActionHeaderPanel editor={editor} />
                  <Divider color="var(--ptb-divider)" />

                  {/* Action Configuration */}
                  <ActionConfigPanel editor={editor} />

                  {/* Triggers Section */}
                  <ActionTriggersPanel editor={editor} />

                  {/* Sub-Actions Section */}
                  <ActionSubActionsPanel editor={editor} />

                  {/* Catch Sub-Actions Accordion */}
                  <ActionCatchSubActionsPanel editor={editor} />

                  {/* Recent Executions */}
                  {!isNewAction && activeAction && (
                  <ActionExecutionsPanel editor={editor} />
                  )}
                </Stack>
              )}
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <Modal opened={Boolean(pendingActionSwitch) || isLeavePending} onClose={cancelActionSwitch} title="Unsaved Changes" centered>
        <Stack gap="md">
          <Text size="sm">You have unsaved changes. Discard them?</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={cancelActionSwitch}>Stay</Button>
            <Button color="ptbError" onClick={confirmDiscardAndProceed}>Discard</Button>
          </Group>
        </Stack>
      </Modal>

      {triggerModal.open && (
        <TriggerEditorModal
          key={triggerModal.editing?.id ?? 'new-trigger'}
          opened={triggerModal.open}
          initial={triggerModal.editing}
          bootstrap={boot}
          saving={saveTriggerMutation.isPending}
          onClose={() => setTriggerModal({ open: false, editing: null })}
          onSave={(payload, existingId) => {
            if (isNewAction) {
              const links = { timerGroupId: null, commandId: null, defaultCommandId: null, keywordId: null, ...payload };
              setNewTriggers((prev) => {
                if (existingId) {
                  return prev.map((t) => (t.id === existingId ? { ...t, ...links } : t));
                }
                return [...prev, { id: `draft-${Date.now()}-${prev.length}`, ...links }];
              });
              setDraftRev((r) => r + 1);
              setTriggerModal({ open: false, editing: null });
            } else {
              saveTriggerMutation.mutate({ payload, existingId });
            }
          }}
        />
      )}

      {subModal.open && (
        <SubActionEditorModal
          key={`${subModal.list}-${subModal.editIndex ?? 'new'}`}
          opened={subModal.open}
          initial={subModal.editIndex !== null ? (currentDraft?.[subModal.list]?.[subModal.editIndex] ?? null) : null}
          bootstrap={boot}
          actionId={isNewAction ? null : selectedId}
          isCatchSubAction={subModal.list === 'catchSubActions'}
          triggers={(isNewAction ? newTriggers : (activeAction?.triggers ?? [])).map((t) => ({
            name: t.name,
            type: t.type,
            configuration: t.configuration,
            enabled: t.enabled,
            timerGroupId: t.timerGroupId ?? null,
            commandId: t.commandId ?? null,
            defaultCommandId: t.defaultCommandId ?? null,
            keywordId: t.keywordId ?? null,
          }))}
          previousSubActions={
            subModal.editIndex !== null
              ? (currentDraft?.[subModal.list] ?? []).slice(0, subModal.editIndex)
              : (currentDraft?.[subModal.list] ?? [])
          }
          onClose={() => setSubModal({ open: false, list: 'subActions', editIndex: null })}
          onSave={handleSaveSubAction}
        />
      )}

      <ActionRecipeWizardModal
        opened={wizardOpen}
        bootstrap={boot}
        initialRecipeId={recipeParam}
        onClose={() => {
          setWizardOpen(false);
          if (recipeParam) setSearchParams({}, { replace: true });
        }}
        onPackCreated={invalidate}
        onCreated={(created) => {
          setWizardOpen(false);
          applyActionSelect(created.id);
          invalidate();
        }}
      />

      <ExportActionsModal
        opened={exportOpen}
        actions={actions}
        selectedAction={activeAction}
        selectedGroup={groupFilter === 'None' ? '__UNGROUPED__' : groupFilter}
        onClose={() => setExportOpen(false)}
      />
      <ImportActionsModal
        opened={importOpen}
        availableQueues={boot.queueNames}
        groups={editableGroupSuggestions}
        onClose={() => setImportOpen(false)}
        onImported={invalidate}
      />
      <ValidationResultsModal opened={validationOpen} onClose={() => setValidationOpen(false)} />
      <ActionApiInfoModal
        opened={apiInfoOpen}
        actionId={activeAction?.id ?? null}
        actionName={activeAction?.name ?? ''}
        onClose={() => setApiInfoOpen(false)}
      />
      <AvailableVariablesModal
        opened={variablesModal.open}
        actionId={isNewAction ? null : (activeAction?.id ?? null)}
        actionName={currentDraft?.name || activeAction?.name || null}
        isCatchSubAction={variablesModal.isCatch}
        triggers={(isNewAction ? newTriggers : (activeAction?.triggers ?? [])).map((t) => ({
          name: t.name,
          type: t.type,
          configuration: t.configuration,
          enabled: t.enabled,
          timerGroupId: t.timerGroupId ?? null,
          commandId: t.commandId ?? null,
          defaultCommandId: t.defaultCommandId ?? null,
          keywordId: t.keywordId ?? null,
        }))}
        previousSubActions={
          variablesModal.previousSubActionsOverride ??
          (variablesModal.isCatch
            ? (currentDraft?.catchSubActions ?? [])
            : (currentDraft?.subActions ?? []))
        }
        onClose={() => setVariablesModal({ open: false, isCatch: false })}
      />
      {ifElseModal && currentDraft?.[ifElseModal.list]?.[ifElseModal.index] && (
        <LogicIfElseEditorModal
          opened
          subAction={currentDraft[ifElseModal.list]![ifElseModal.index]}
          bootstrap={boot}
          actionId={isNewAction ? null : selectedId}
          isCatchSubAction={ifElseModal.list === 'catchSubActions'}
          triggers={(isNewAction ? newTriggers : (activeAction?.triggers ?? [])).map((t) => ({
            name: t.name,
            type: t.type,
            configuration: t.configuration,
            enabled: t.enabled,
            timerGroupId: t.timerGroupId ?? null,
            commandId: t.commandId ?? null,
            defaultCommandId: t.defaultCommandId ?? null,
            keywordId: t.keywordId ?? null,
          }))}
          parentPreviousSubActions={(currentDraft[ifElseModal.list] ?? []).slice(0, ifElseModal.index)}
          onOpenVariables={(precedingSubActions) =>
            setVariablesModal({
              open: true,
              isCatch: ifElseModal.list === 'catchSubActions',
              previousSubActionsOverride: precedingSubActions,
            })
          }
          onChange={(updated) => {
            patchDraft((d) => ({
              ...d,
              [ifElseModal.list]: (d[ifElseModal.list] ?? []).map((item, i) =>
                i === ifElseModal.index ? updated : item,
              ),
            }));
          }}
          onClose={() => setIfElseModal(null)}
        />
      )}

      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Action"
        message={<>Delete <strong>{confirmDelete?.name}</strong> and all its triggers and sub-actions?</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}
        onClose={() => setConfirmDelete(null)}
      />

      <ActionExecutionDetailsModal
        logId={inspectLogId}
        onClose={() => setInspectLogId(null)}
        onSelectLog={(id) => setInspectLogId(id)}
      />
    </Container>
  );
}
