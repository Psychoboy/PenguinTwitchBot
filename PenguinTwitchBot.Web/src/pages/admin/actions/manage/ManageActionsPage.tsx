import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  Modal,
  Paper,
  Select,
  Skeleton,
  Stack,
  Switch,
  Tabs,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowDown,
  ArrowUp,
  Copy,
  Download,
  GripVertical,
  Pencil,
  Play,
  Plus,
  Save,
  Search,
  Sparkles,
  Trash2,
  Upload,
  Zap,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  createAction,
  createActionTrigger,
  deleteAction,
  deleteActionTrigger,
  duplicateAction,
  fetchActionsBootstrap,
  runActionNow,
  updateAction,
  updateActionTrigger,
  type ActionDetailDto,
  type ActionTriggerDto,
  type SaveActionPayload,
  type SaveSubActionPayload,
  type SaveTriggerPayload,
} from '../../../../api/actionsAdminApi';
import { AdminAccessGuard } from '../../../../components/AdminAccessGuard';
import { reorderList, useDragReorder } from '../../../../hooks/useDragReorder';
import { ExportActionsModal, ImportActionsModal } from './ActionImportExportModals';
import { ActionRecipeWizardModal } from './ActionRecipeWizardModal';
import { SubActionEditorModal } from './SubActionEditorModal';
import { TriggerEditorModal } from './TriggerEditorModal';

export function ManageActionsPage() {
  return (
    <AdminAccessGuard>
      <ManageActionsContent />
    </AdminAccessGuard>
  );
}

function ManageActionsContent() {
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const actionIdParam = searchParams.get('actionId');
  const [search, setSearch] = useState('');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [draft, setDraft] = useState<SaveActionPayload | null>(null);
  const [draftRev, setDraftRev] = useState(0);
  const [newActionOpen, setNewActionOpen] = useState(false);
  const [newName, setNewName] = useState('');
  const [newGroup, setNewGroup] = useState('');
  const [wizardOpen, setWizardOpen] = useState(false);
  const [exportOpen, setExportOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState<ActionDetailDto | null>(null);
  const [triggerModal, setTriggerModal] = useState<{ open: boolean; editing: ActionTriggerDto | null }>({ open: false, editing: null });
  const [subModal, setSubModal] = useState<{ open: boolean; list: 'subActions' | 'catchSubActions'; editIndex: number | null }>({
    open: false,
    list: 'subActions',
    editIndex: null,
  });

  const query = useQuery({
    queryKey: ['admin-actions-bootstrap'],
    queryFn: ({ signal }) => fetchActionsBootstrap(signal),
  });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-actions-bootstrap'] });

  const actions = useMemo(() => query.data?.actions ?? [], [query.data?.actions]);
  const filteredActions = useMemo(() => {
    const term = search.trim().toLowerCase();
    return actions.filter(
      (a) => !term || a.name.toLowerCase().includes(term) || a.group.toLowerCase().includes(term)
    );
  }, [actions, search]);

  const activeAction =
    actions.find((a) => a.id === selectedId) ??
    (actionIdParam ? actions.find((a) => a.id.toLowerCase() === actionIdParam.toLowerCase()) : undefined) ??
    actions[0] ??
    null;

  const activeActionIdRef = useRef<string | null>(null);
  const draftRevRef = useRef(0);
  useEffect(() => {
    activeActionIdRef.current = activeAction?.id ?? null;
    draftRevRef.current = draftRev;
  }, [activeAction?.id, draftRev]);

  const currentDraft: SaveActionPayload | null = useMemo(() => {
    if (draft) return draft;
    if (!activeAction) return null;
    return {
      name: activeAction.name,
      group: activeAction.group,
      enabled: activeAction.enabled,
      randomAction: activeAction.randomAction,
      concurrentAction: activeAction.concurrentAction,
      onlineOnly: activeAction.onlineOnly,
      queueName: activeAction.queueName,
      subActions: activeAction.subActions.map((s, idx) => ({
        id: s.id,
        index: idx,
        subActionType: s.subActionType,
        text: s.text,
        enabled: s.enabled,
        properties: s.properties ?? null,
      })),
      catchSubActions: activeAction.catchSubActions.map((s, idx) => ({
        id: s.id,
        index: idx,
        subActionType: s.subActionType,
        text: s.text,
        enabled: s.enabled,
        properties: s.properties ?? null,
      })),
    };
  }, [draft, activeAction]);

  const patchDraft = (updater: (prev: SaveActionPayload) => SaveActionPayload) => {
    if (!currentDraft) return;
    setDraftRev((r) => r + 1);
    setDraft(updater(currentDraft));
  };

  const subActionsList = currentDraft?.subActions ?? [];
  const subDrag = useDragReorder(subActionsList, (next) => {
    patchDraft((d) => ({ ...d, subActions: next.map((s, idx) => ({ ...s, index: idx })) }));
  });

  const createMutation = useMutation({
    mutationFn: (payload: SaveActionPayload) => createAction(payload),
    onSuccess: (created) => {
      setNewActionOpen(false);
      setWizardOpen(false);
      setNewName('');
      setNewGroup('');
      setDraft(null);
      setSelectedId(created.id);
      notifications.show({ title: 'Action Created', message: `Created '${created.name}'.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveMutation = useMutation({
    mutationFn: (vars: { actionId: string; rev: number; payload: SaveActionPayload }) =>
      updateAction(vars.actionId, vars.payload),
    onSuccess: (saved, vars) => {
      if (activeActionIdRef.current === vars.actionId && draftRevRef.current === vars.rev) {
        setDraft(null);
        setDraftRev(0);
      }
      notifications.show({ title: 'Saved', message: `Saved action '${saved.name}'.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const runMutation = useMutation({
    mutationFn: (id: string) => runActionNow(id),
    onSuccess: () => notifications.show({ title: 'Executed', message: 'Action enqueued for execution.', color: 'ptbInfo' }),
    onError: (err) => notifications.show({ title: 'Run Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const dupMutation = useMutation({
    mutationFn: (id: string) => duplicateAction(id),
    onSuccess: (copy) => {
      setDraft(null);
      setSelectedId(copy.id);
      notifications.show({ title: 'Duplicated', message: `Created '${copy.name}'.`, color: 'ptbSuccess' });
      invalidate();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteAction(id),
    onSuccess: () => {
      setConfirmDelete(null);
      setDraft(null);
      setSelectedId(null);
      notifications.show({ title: 'Deleted', message: 'Action deleted.', color: 'ptbInfo' });
      invalidate();
    },
  });

  const saveTriggerMutation = useMutation({
    mutationFn: ({ payload, existingId }: { payload: SaveTriggerPayload; existingId?: string }) =>
      existingId ? updateActionTrigger(existingId, payload) : createActionTrigger(activeAction!.id, payload),
    onSuccess: () => {
      setTriggerModal({ open: false, editing: null });
      notifications.show({ title: 'Trigger Saved', message: 'Action trigger saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Trigger Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteTriggerMutation = useMutation({
    mutationFn: (id: string) => deleteActionTrigger(id),
    onSuccess: () => {
      notifications.show({ title: 'Trigger Removed', message: 'Trigger deleted.', color: 'ptbInfo' });
      invalidate();
    },
  });

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={360} /></Container>;
  if (query.isError || !query.data) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const boot = query.data;

  const handleSaveSubAction = (payload: SaveSubActionPayload) => {
    const key = subModal.list;
    patchDraft((d) => {
      const list = [...(d[key] ?? [])];
      if (subModal.editIndex !== null) {
        list[subModal.editIndex] = { ...payload, index: subModal.editIndex };
      } else {
        list.push({ ...payload, index: list.length });
      }
      return { ...d, [key]: list };
    });
    setSubModal({ open: false, list: 'subActions', editIndex: null });
  };

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap" gap="sm">
          <Group gap="xs">
            <Zap size={24} color="var(--ptb-primary)" />
            <Title order={2}>Manage Actions</Title>
            <Badge color="ptbInfo" variant="light">{actions.length}</Badge>
          </Group>
          <Group gap="xs" wrap="wrap">
            <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setNewActionOpen(true)}>
              New Action
            </Button>
            <Button size="xs" variant="light" leftSection={<Sparkles size={14} />} onClick={() => setWizardOpen(true)}>
              Recipe Wizard
            </Button>
            <Button size="xs" variant="outline" leftSection={<Download size={14} />} onClick={() => setExportOpen(true)}>
              Export
            </Button>
            <Button size="xs" variant="outline" leftSection={<Upload size={14} />} onClick={() => setImportOpen(true)}>
              Import
            </Button>
          </Group>
        </Group>

        <Grid gap="md">
          <Grid.Col span={{ base: 12, lg: 4 }}>
            <Card withBorder className="ptb-surface" padding="sm">
              <Stack gap="xs">
                <TextInput
                  size="xs"
                  placeholder="Search actions or groups..."
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />
                <Stack gap={4} mah={580} style={{ overflowY: 'auto' }}>
                  {filteredActions.length === 0 ? (
                    <Text size="xs" c="dimmed" py="sm">No matching actions.</Text>
                  ) : (
                    filteredActions.map((a) => {
                      const isSel = activeAction?.id === a.id;
                      return (
                        <Paper
                          key={a.id}
                          withBorder
                          p="xs"
                          style={{
                            cursor: 'pointer',
                            borderColor: isSel ? 'var(--ptb-primary)' : undefined,
                          }}
                          onClick={() => {
                            setDraft(null);
                            setSelectedId(a.id);
                          }}
                        >
                          <Group justify="space-between" wrap="nowrap" gap="xs">
                            <div style={{ minWidth: 0 }}>
                              <Text size="xs" fw={isSel ? 700 : 500} truncate>{a.name}</Text>
                              <Group gap={4}>
                                {a.group && <Badge size="xs" variant="outline">{a.group}</Badge>}
                                <Text size="10px" c="dimmed">
                                  {a.triggers.length}T / {a.subActions.length}S
                                </Text>
                              </Group>
                            </div>
                            <Badge size="xs" color={a.enabled ? 'ptbSuccess' : 'gray'}>
                              {a.enabled ? 'On' : 'Off'}
                            </Badge>
                          </Group>
                        </Paper>
                      );
                    })
                  )}
                </Stack>
              </Stack>
            </Card>
          </Grid.Col>

          <Grid.Col span={{ base: 12, lg: 8 }}>
            {!activeAction || !currentDraft ? (
              <Card withBorder className="ptb-surface" padding="lg">
                <Text size="sm" c="dimmed">Select an action or create a new one to edit its triggers and sub-actions.</Text>
              </Card>
            ) : (
              <Card withBorder className="ptb-surface" padding="md">
                <Stack gap="md">
                  <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                    <Title order={4}>{currentDraft.name || activeAction.name}</Title>
                    <Group gap="xs" wrap="wrap">
                      <Tooltip label="Run action now">
                        <Button size="xs" variant="light" color="ptbSuccess" leftSection={<Play size={14} />} loading={runMutation.isPending} onClick={() => runMutation.mutate(activeAction.id)}>
                          Run
                        </Button>
                      </Tooltip>
                      <Button size="xs" variant="outline" leftSection={<Copy size={14} />} loading={dupMutation.isPending} onClick={() => dupMutation.mutate(activeAction.id)}>
                        Duplicate
                      </Button>
                      <Button
                        size="xs"
                        leftSection={<Save size={14} />}
                        loading={saveMutation.isPending}
                        onClick={() =>
                          saveMutation.mutate({ actionId: activeAction.id, rev: draftRev, payload: currentDraft })
                        }
                      >
                        Save Changes
                      </Button>
                      <ActionIcon variant="subtle" color="ptbError" onClick={() => setConfirmDelete(activeAction)} aria-label="Delete action">
                        <Trash2 size={16} />
                      </ActionIcon>
                    </Group>
                  </Group>

                  <Group grow wrap="wrap">
                    <TextInput size="xs" label="Name" value={currentDraft.name} onChange={(e) => patchDraft((d) => ({ ...d, name: e.currentTarget.value }))} />
                    <TextInput size="xs" label="Group" value={currentDraft.group} onChange={(e) => patchDraft((d) => ({ ...d, group: e.currentTarget.value }))} />
                    <Select
                      size="xs"
                      label="Queue"
                      data={boot.queueNames.length > 0 ? boot.queueNames : ['default']}
                      value={currentDraft.queueName}
                      onChange={(v) => v && patchDraft((d) => ({ ...d, queueName: v }))}
                    />
                  </Group>

                  <Group wrap="wrap" gap="md">
                    <Switch size="xs" label="Enabled" checked={currentDraft.enabled} onChange={(e) => patchDraft((d) => ({ ...d, enabled: e.currentTarget.checked }))} />
                    <Switch size="xs" label="Random Sub-Action" checked={currentDraft.randomAction} onChange={(e) => patchDraft((d) => ({ ...d, randomAction: e.currentTarget.checked }))} />
                    <Switch size="xs" label="Concurrent" checked={currentDraft.concurrentAction} onChange={(e) => patchDraft((d) => ({ ...d, concurrentAction: e.currentTarget.checked }))} />
                    <Switch size="xs" label="Online Only" checked={currentDraft.onlineOnly} onChange={(e) => patchDraft((d) => ({ ...d, onlineOnly: e.currentTarget.checked }))} />
                  </Group>

                  <Divider color="var(--ptb-divider)" />

                  <Tabs defaultValue="subactions">
                    <Tabs.List>
                      <Tabs.Tab value="triggers">Triggers ({activeAction.triggers.length})</Tabs.Tab>
                      <Tabs.Tab value="subactions">Sub-Actions ({subActionsList.length})</Tabs.Tab>
                      <Tabs.Tab value="catch">Catch Sub-Actions ({(currentDraft.catchSubActions ?? []).length})</Tabs.Tab>
                    </Tabs.List>

                    <Tabs.Panel value="triggers" pt="sm">
                      <Stack gap="xs">
                        <Group justify="flex-end">
                          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setTriggerModal({ open: true, editing: null })}>
                            Add Trigger
                          </Button>
                        </Group>
                        {activeAction.triggers.length === 0 ? (
                          <Text size="xs" c="dimmed">No triggers attached to this action.</Text>
                        ) : (
                          activeAction.triggers.map((t) => (
                            <Paper key={t.id} withBorder p="xs">
                              <Group justify="space-between" wrap="nowrap">
                                <Group gap="xs">
                                  <Badge size="xs" color="ptbPrimary">{t.type}</Badge>
                                  <Text size="xs" fw={600}>{t.name}</Text>
                                  {!t.enabled && <Badge size="xs" color="gray">Disabled</Badge>}
                                </Group>
                                <Group gap={4}>
                                  <ActionIcon size="sm" variant="subtle" onClick={() => setTriggerModal({ open: true, editing: t })} aria-label={`Edit trigger ${t.name}`}><Pencil size={13} /></ActionIcon>
                                  <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteTriggerMutation.mutate(t.id)} aria-label={`Delete trigger ${t.name}`}><Trash2 size={13} /></ActionIcon>
                                </Group>
                              </Group>
                            </Paper>
                          ))
                        )}
                      </Stack>
                    </Tabs.Panel>

                    <Tabs.Panel value="subactions" pt="sm">
                      <Stack gap="xs">
                        <Group justify="flex-end">
                          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setSubModal({ open: true, list: 'subActions', editIndex: null })}>
                            Add Sub-Action
                          </Button>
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
                                  <Text size="xs" truncate>{sa.text || '(no payload)'}</Text>
                                </Group>
                                <Group gap={2} wrap="nowrap">
                                  <ActionIcon size="xs" variant="subtle" disabled={idx === 0} onClick={() => patchDraft((d) => ({ ...d, subActions: reorderList(d.subActions ?? [], idx, idx - 1).map((x, i) => ({ ...x, index: i })) }))} aria-label="Move up"><ArrowUp size={12} /></ActionIcon>
                                  <ActionIcon size="xs" variant="subtle" disabled={idx === subActionsList.length - 1} onClick={() => patchDraft((d) => ({ ...d, subActions: reorderList(d.subActions ?? [], idx, idx + 1).map((x, i) => ({ ...x, index: i })) }))} aria-label="Move down"><ArrowDown size={12} /></ActionIcon>
                                  <ActionIcon size="xs" variant="subtle" onClick={() => setSubModal({ open: true, list: 'subActions', editIndex: idx })} aria-label="Edit sub-action"><Pencil size={12} /></ActionIcon>
                                  <ActionIcon size="xs" variant="subtle" color="ptbError" onClick={() => patchDraft((d) => ({ ...d, subActions: (d.subActions ?? []).filter((_, i) => i !== idx).map((x, i) => ({ ...x, index: i })) }))} aria-label="Remove sub-action"><Trash2 size={12} /></ActionIcon>
                                </Group>
                              </Group>
                            </Paper>
                          ))
                        )}
                      </Stack>
                    </Tabs.Panel>

                    <Tabs.Panel value="catch" pt="sm">
                      <Stack gap="xs">
                        <Group justify="flex-end">
                          <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setSubModal({ open: true, list: 'catchSubActions', editIndex: null })}>
                            Add Catch Sub-Action
                          </Button>
                        </Group>
                        {(currentDraft.catchSubActions ?? []).length === 0 ? (
                          <Text size="xs" c="dimmed">No error-handling catch sub-actions configured.</Text>
                        ) : (
                          (currentDraft.catchSubActions ?? []).map((sa, idx) => (
                            <Paper key={sa.id ?? `catch-${idx}`} withBorder p="xs">
                              <Group justify="space-between" wrap="nowrap">
                                <Group gap="xs" wrap="nowrap" style={{ minWidth: 0 }}>
                                  <Badge size="xs" color="ptbWarning">{sa.subActionType}</Badge>
                                  <Text size="xs" truncate>{sa.text || '(no payload)'}</Text>
                                </Group>
                                <Group gap={2}>
                                  <ActionIcon size="xs" variant="subtle" onClick={() => setSubModal({ open: true, list: 'catchSubActions', editIndex: idx })} aria-label="Edit catch sub-action"><Pencil size={12} /></ActionIcon>
                                  <ActionIcon size="xs" variant="subtle" color="ptbError" onClick={() => patchDraft((d) => ({ ...d, catchSubActions: (d.catchSubActions ?? []).filter((_, i) => i !== idx).map((x, i) => ({ ...x, index: i })) }))} aria-label="Remove catch sub-action"><Trash2 size={12} /></ActionIcon>
                                </Group>
                              </Group>
                            </Paper>
                          ))
                        )}
                      </Stack>
                    </Tabs.Panel>
                  </Tabs>
                </Stack>
              </Card>
            )}
          </Grid.Col>
        </Grid>
      </Stack>

      <Modal opened={newActionOpen} onClose={() => setNewActionOpen(false)} title="Create New Action" centered>
        <Stack gap="md">
          <TextInput label="Action Name" required value={newName} onChange={(e) => setNewName(e.currentTarget.value)} />
          <TextInput label="Group (optional)" value={newGroup} onChange={(e) => setNewGroup(e.currentTarget.value)} />
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setNewActionOpen(false)}>Cancel</Button>
            <Button
              loading={createMutation.isPending}
              disabled={!newName.trim()}
              onClick={() =>
                createMutation.mutate({
                  name: newName.trim(),
                  group: newGroup.trim(),
                  enabled: true,
                  randomAction: false,
                  concurrentAction: false,
                  onlineOnly: false,
                  queueName: boot.queueNames[0] ?? 'default',
                  subActions: [],
                  catchSubActions: [],
                })
              }
            >
              Create
            </Button>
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
          onSave={(payload, existingId) => saveTriggerMutation.mutate({ payload, existingId })}
        />
      )}

      {subModal.open && (
        <SubActionEditorModal
          key={`${subModal.list}-${subModal.editIndex ?? 'new'}`}
          opened={subModal.open}
          initial={subModal.editIndex !== null ? (currentDraft?.[subModal.list]?.[subModal.editIndex] ?? null) : null}
          bootstrap={boot}
          onClose={() => setSubModal({ open: false, list: 'subActions', editIndex: null })}
          onSave={handleSaveSubAction}
        />
      )}

      <ActionRecipeWizardModal
        opened={wizardOpen}
        bootstrap={boot}
        creating={createMutation.isPending}
        onClose={() => setWizardOpen(false)}
        onCreate={(payload) => createMutation.mutate(payload)}
      />

      <ExportActionsModal opened={exportOpen} actions={actions} onClose={() => setExportOpen(false)} />
      <ImportActionsModal opened={importOpen} onClose={() => setImportOpen(false)} onImported={invalidate} />

      <Modal opened={Boolean(confirmDelete)} onClose={() => setConfirmDelete(null)} title="Delete Action" centered>
        {confirmDelete && (
          <Stack gap="md">
            <Text size="sm">Delete <strong>{confirmDelete.name}</strong> and all its triggers and sub-actions?</Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmDelete(null)}>Cancel</Button>
              <Button color="ptbError" loading={deleteMutation.isPending} onClick={() => deleteMutation.mutate(confirmDelete.id)}>Delete</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
