import {
  Accordion,
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Grid,
  Group,
  Menu,
  Modal,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowDown,
  ArrowUp,
  Braces,
  Bug,
  ChevronDown,
  ChevronRight,
  Copy,
  Database,
  Download,
  Eye,
  Folder,
  GitBranch,
  GripVertical,
  History,
  Link2,
  MoreVertical,
  Pencil,
  Play,
  Plus,
  RefreshCw,
  Save,
  Search,
  Sparkles,
  Trash2,
  Upload,
  Zap,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import {
  createAction,
  createActionTrigger,
  deleteAction,
  deleteActionTrigger,
  duplicateAction,
  fetchActionExecutions,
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

function formatDuration(ms?: number | null): string {
  if (ms === null || ms === undefined) return '-';
  if (ms < 1000) return `${Math.round(ms)}ms`;
  const seconds = ms / 1000;
  if (seconds < 60) return `${seconds.toFixed(2)}s`;
  return `${(seconds / 60).toFixed(2)}m`;
}

export function ManageActionsPage() {
  return (
    <AdminAccessGuard>
      <ManageActionsContent />
    </AdminAccessGuard>
  );
}

function ManageActionsContent() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const actionIdParam = searchParams.get('actionId');
  const [search, setSearch] = useState('');
  const [groupFilter, setGroupFilter] = useState<string | null>(null);
  const [expandedGroups, setExpandedGroups] = useState<Record<string, boolean>>({});
  const [selectedId, setSelectedId] = useState<string | null>(actionIdParam);
  const [isNewAction, setIsNewAction] = useState(false);
  const [newTriggers, setNewTriggers] = useState<ActionTriggerDto[]>([]);
  const [draft, setDraft] = useState<SaveActionPayload | null>(null);
  const [draftRev, setDraftRev] = useState(0);
  const [pendingActionSwitch, setPendingActionSwitch] = useState<{ type: 'select'; id: string } | { type: 'new' } | { type: 'cancel' } | null>(null);
  const [wizardOpen, setWizardOpen] = useState(false);
  const [exportOpen, setExportOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [validationOpen, setValidationOpen] = useState(false);
  const [apiInfoOpen, setApiInfoOpen] = useState(false);
  const [variablesModal, setVariablesModal] = useState<{
    open: boolean;
    isCatch: boolean;
    previousSubActionsOverride?: SaveSubActionPayload[];
  }>({ open: false, isCatch: false });
  const [ifElseModal, setIfElseModal] = useState<{ list: 'subActions' | 'catchSubActions'; index: number } | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<ActionDetailDto | null>(null);
  const [inspectLogId, setInspectLogId] = useState<string | null>(null);
  const [execSearch, setExecSearch] = useState('');
  const [execStateFilter, setExecStateFilter] = useState<string | null>(null);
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
  const allGroups = useMemo(() => {
    const set = new Set<string>();
    for (const a of actions) {
      set.add(a.group?.trim() || 'None');
    }
    return Array.from(set).sort((a, b) => {
      if (a === 'None') return 1;
      if (b === 'None') return -1;
      return a.localeCompare(b, undefined, { sensitivity: 'base' });
    });
  }, [actions]);

  const editableGroupSuggestions = useMemo(
    () => allGroups.filter((g) => g !== 'None'),
    [allGroups],
  );

  const filteredActions = useMemo(() => {
    const term = search.trim().toLowerCase();
    return actions.filter((a) => {
      const grp = a.group?.trim() || 'None';
      if (groupFilter && grp !== groupFilter) return false;
      return !term || a.name.toLowerCase().includes(term) || grp.toLowerCase().includes(term);
    });
  }, [actions, search, groupFilter]);

  const groupedActions = useMemo(() => {
    const map = new Map<string, ActionDetailDto[]>();
    for (const a of filteredActions) {
      const grp = a.group?.trim() || 'None';
      const arr = map.get(grp) ?? [];
      arr.push(a);
      map.set(grp, arr);
    }
    return Array.from(map.entries()).sort(([a], [b]) => {
      if (a === 'None') return 1;
      if (b === 'None') return -1;
      return a.localeCompare(b, undefined, { sensitivity: 'base' });
    });
  }, [filteredActions]);

  const activeAction =
    !isNewAction && selectedId
      ? actions.find((a) => a.id.toLowerCase() === selectedId.toLowerCase()) ?? null
      : null;

  const executionsQuery = useQuery({
    queryKey: ['admin-action-executions', activeAction?.id],
    queryFn: ({ signal }) => fetchActionExecutions(activeAction!.id, 50, signal),
    enabled: Boolean(activeAction?.id),
  });

  const filteredExecutions = useMemo(() => {
    const list = executionsQuery.data ?? [];
    const term = execSearch.trim().toLowerCase();
    return list.filter((ex) => {
      if (execStateFilter && ex.state !== execStateFilter) return false;
      if (!term) return true;
      return (
        ex.state.toLowerCase().includes(term) ||
        ex.queueName.toLowerCase().includes(term) ||
        (ex.errorMessage ?? '').toLowerCase().includes(term)
      );
    });
  }, [executionsQuery.data, execSearch, execStateFilter]);

  const activeActionIdRef = useRef<string | null>(null);
  const draftRevRef = useRef(0);
  useEffect(() => {
    activeActionIdRef.current = activeAction?.id ?? null;
    draftRevRef.current = draftRev;
  }, [activeAction?.id, draftRev]);

  const currentDraft: SaveActionPayload | null = useMemo(() => {
    if (draft) return draft;
    if (!activeAction) return null;
    const mapDtoToDraft = (s: ActionDetailDto['subActions'][number], idx: number): SaveSubActionPayload => ({
      id: s.id,
      index: idx,
      subActionType: s.subActionType,
      text: s.text,
      enabled: s.enabled,
      properties: s.properties ?? null,
      trueSubActions: s.trueSubActions ? s.trueSubActions.map(mapDtoToDraft) : null,
      falseSubActions: s.falseSubActions ? s.falseSubActions.map(mapDtoToDraft) : null,
    });
    return {
      name: activeAction.name,
      group: activeAction.group,
      enabled: activeAction.enabled,
      randomAction: activeAction.randomAction,
      concurrentAction: activeAction.concurrentAction,
      onlineOnly: activeAction.onlineOnly,
      queueName: activeAction.queueName,
      subActions: activeAction.subActions.map(mapDtoToDraft),
      catchSubActions: activeAction.catchSubActions.map(mapDtoToDraft),
    };
  }, [draft, activeAction]);

  const hasUnsavedChanges = isNewAction || Boolean(draft);

  const patchDraft = (updater: (prev: SaveActionPayload) => SaveActionPayload) => {
    if (!currentDraft) return;
    setDraftRev((r) => r + 1);
    setDraft(updater(currentDraft));
  };

  const startInlineNewAction = () => {
    const defaultQueue =
      query.data?.queueNames.find((q) => q.toLowerCase() === 'default') ??
      query.data?.queueNames[0] ??
      'Default';
    setIsNewAction(true);
    setSelectedId(null);
    setNewTriggers([]);
    setDraft({
      name: 'New Action',
      group: '',
      enabled: true,
      randomAction: false,
      concurrentAction: false,
      onlineOnly: false,
      queueName: defaultQueue,
      subActions: [],
      catchSubActions: [],
    });
    setDraftRev(0);
    setExecSearch('');
    setExecStateFilter(null);
    setSearchParams({}, { replace: true });
  };

  const applyActionSelect = (id: string) => {
    setIsNewAction(false);
    setNewTriggers([]);
    setDraft(null);
    setDraftRev(0);
    setSelectedId(id);
    setExecSearch('');
    setExecStateFilter(null);
    setSearchParams({ actionId: id }, { replace: true });
  };

  const requestActionSelect = (id: string) => {
    if (!isNewAction && activeAction?.id === id) return;
    if (hasUnsavedChanges) {
      setPendingActionSwitch({ type: 'select', id });
      return;
    }
    applyActionSelect(id);
  };

  const requestNewAction = () => {
    if (hasUnsavedChanges) {
      setPendingActionSwitch({ type: 'new' });
      return;
    }
    startInlineNewAction();
  };

  const clearSelection = () => {
    setIsNewAction(false);
    setNewTriggers([]);
    setDraft(null);
    setDraftRev(0);
    setSelectedId(null);
    setExecSearch('');
    setExecStateFilter(null);
    setSearchParams({}, { replace: true });
  };

  const requestCancelEdit = () => {
    if (hasUnsavedChanges) {
      setPendingActionSwitch({ type: 'cancel' });
      return;
    }
    clearSelection();
  };

  const confirmDiscardAndProceed = () => {
    const pending = pendingActionSwitch;
    setPendingActionSwitch(null);
    setIsNewAction(false);
    setNewTriggers([]);
    setDraft(null);
    setDraftRev(0);
    if (!pending) return;
    if (pending.type === 'select') {
      applyActionSelect(pending.id);
    } else if (pending.type === 'new') {
      startInlineNewAction();
    } else if (pending.type === 'cancel') {
      clearSelection();
    }
  };

  const subActionsList = currentDraft?.subActions ?? [];
  const subDrag = useDragReorder(subActionsList, (next) => {
    patchDraft((d) => ({ ...d, subActions: next.map((s, idx) => ({ ...s, index: idx })) }));
  });

  const catchSubActionsList = currentDraft?.catchSubActions ?? [];
  const catchDrag = useDragReorder(catchSubActionsList, (next) => {
    patchDraft((d) => ({ ...d, catchSubActions: next.map((s, idx) => ({ ...s, index: idx })) }));
  });

  const isNewActionRef = useRef(isNewAction);
  useEffect(() => {
    isNewActionRef.current = isNewAction;
  }, [isNewAction]);

  const createMutation = useMutation({
    mutationFn: (vars: { rev: number; payload: SaveActionPayload }) => createAction(vars.payload),
    onSuccess: (created, vars) => {
      setWizardOpen(false);
      if (isNewActionRef.current && draftRevRef.current === vars.rev) {
        clearSelection();
      } else if (isNewActionRef.current) {
        setIsNewAction(false);
        setSelectedId(created.id);
        setSearchParams({ actionId: created.id }, { replace: true });
      }
      notifications.show({ title: 'Action Created', message: `Action '${created.name}' created successfully.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Create Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const saveMutation = useMutation({
    mutationFn: (vars: { actionId: string; rev: number; payload: SaveActionPayload }) =>
      updateAction(vars.actionId, vars.payload),
    onSuccess: (saved, vars) => {
      if (activeActionIdRef.current === vars.actionId && draftRevRef.current === vars.rev) {
        clearSelection();
      }
      notifications.show({ title: 'Saved', message: `Saved action '${saved.name}'.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const runMutation = useMutation({
    mutationFn: (id: string) => runActionNow(id),
    onSuccess: () => {
      notifications.show({ title: 'Executed', message: 'Action enqueued for execution.', color: 'ptbInfo' });
      void queryClient.invalidateQueries({ queryKey: ['admin-action-executions', activeAction?.id] });
    },
    onError: (err) => notifications.show({ title: 'Run Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const dupMutation = useMutation({
    mutationFn: (id: string) => duplicateAction(id),
    onSuccess: (copy) => {
      setDraft(null);
      setDraftRev(0);
      setSelectedId(copy.id);
      setSearchParams({ actionId: copy.id }, { replace: true });
      notifications.show({ title: 'Duplicated', message: `Created '${copy.name}'.`, color: 'ptbSuccess' });
      invalidate();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteAction(id),
    onSuccess: () => {
      setConfirmDelete(null);
      setDraft(null);
      setDraftRev(0);
      setSelectedId(null);
      setSearchParams({}, { replace: true });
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

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={360} /></Container>;
  if (query.isError || !query.data) return <Container fluid py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const boot = query.data;

  const handleSaveSubAction = (payload: SaveSubActionPayload) => {
    const key = subModal.list;
    patchDraft((d) => {
      const list = [...(d[key] ?? [])];
      if (subModal.editIndex !== null) {
        const prev = list[subModal.editIndex];
        list[subModal.editIndex] = {
          ...payload,
          index: subModal.editIndex,
          trueSubActions: payload.trueSubActions ?? prev?.trueSubActions ?? null,
          falseSubActions: payload.falseSubActions ?? prev?.falseSubActions ?? null,
        };
      } else {
        list.push({ ...payload, index: list.length });
      }
      return { ...d, [key]: list };
    });
    setSubModal({ open: false, list: 'subActions', editIndex: null });
  };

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
            <Card withBorder className="ptb-surface" padding="sm" style={{ height: 'calc(100vh - 150px)', minHeight: 540, display: 'flex', flexDirection: 'column' }}>
              <Stack gap="xs" style={{ flex: 1, minHeight: 0 }}>
                <Group justify="space-between" wrap="nowrap">
                  <Text fw={700} size="sm">Actions ({actions.length})</Text>
                  <Tooltip label="New Action">
                    <ActionIcon variant="filled" size="sm" onClick={requestNewAction} aria-label="New Action">
                      <Plus size={14} />
                    </ActionIcon>
                  </Tooltip>
                </Group>

                <TextInput
                  size="xs"
                  placeholder="Search actions"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />
                <Select
                  size="xs"
                  clearable
                  placeholder="All Groups"
                  data={allGroups}
                  value={groupFilter}
                  onChange={setGroupFilter}
                />

                <Divider />

                <Stack gap={6} style={{ flex: 1, overflowY: 'auto', minHeight: 0 }}>
                  {groupedActions.length === 0 ? (
                    <Text size="xs" c="dimmed" ta="center" py="sm">No actions found</Text>
                  ) : (
                    groupedActions.map(([groupName, groupItems]) => {
                      const hasSelected = groupItems.some((item) => item.id === activeAction?.id);
                      const isExpanded = Boolean(search.trim() || groupFilter || expandedGroups[groupName] || (hasSelected && expandedGroups[groupName] !== false));
                      return (
                        <Stack key={groupName} gap={4}>
                          <UnstyledButton
                            onClick={() =>
                              setExpandedGroups((prev) => ({ ...prev, [groupName]: !isExpanded }))
                            }
                            px="xs"
                            py={6}
                            style={{
                              borderRadius: 'var(--mantine-radius-sm)',
                              backgroundColor: 'rgba(255, 255, 255, 0.03)',
                            }}
                          >
                            <Group justify="space-between" wrap="nowrap" gap="xs">
                              <Group gap={6} wrap="nowrap" style={{ minWidth: 0 }}>
                                {isExpanded ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                                <Folder size={13} color="var(--ptb-primary)" />
                                <Text size="xs" fw={700} truncate>{groupName}</Text>
                              </Group>
                              <Badge size="xs" variant="light">{groupItems.length}</Badge>
                            </Group>
                          </UnstyledButton>
                          {isExpanded && (
                            <Stack gap={4} pl="xs">
                              {groupItems.map((a) => {
                                const isSel = activeAction?.id === a.id;
                                return (
                                  <Paper
                                    key={a.id}
                                    withBorder
                                    p="xs"
                                    style={{
                                      cursor: 'pointer',
                                      borderColor: isSel ? 'var(--ptb-primary)' : undefined,
                                      backgroundColor: isSel ? 'rgba(0, 212, 255, 0.08)' : undefined,
                                    }}
                                    onClick={() => requestActionSelect(a.id)}
                                  >
                                    <Stack gap={4}>
                                      <Text size="sm" fw={isSel ? 700 : 600} truncate>{a.name}</Text>
                                      <Group gap={4} wrap="wrap">
                                        <Badge size="xs" color={a.enabled ? 'ptbSuccess' : 'ptbError'}>
                                          {a.enabled ? 'Enabled' : 'Disabled'}
                                        </Badge>
                                        <Badge size="xs" color="ptbInfo" variant="light">
                                          {a.subActions.length} SubActions
                                        </Badge>
                                        <Badge size="xs" color="gray" variant="light">
                                          {a.triggers.length} Triggers
                                        </Badge>
                                      </Group>
                                    </Stack>
                                  </Paper>
                                );
                              })}
                            </Stack>
                          )}
                        </Stack>
                      );
                    })
                  )}
                </Stack>
              </Stack>
            </Card>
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
                              color="red"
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

                  <Divider color="var(--ptb-divider)" />

                  {/* Action Configuration */}
                  <Paper withBorder p="md" radius="sm">
                    <Stack gap="sm">
                      <Text fw={700} size="sm" c="var(--ptb-primary)">Action Configuration</Text>
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <TextInput
                          size="xs"
                          label="Action Name"
                          required
                          value={currentDraft.name}
                          onChange={(e) => patchDraft((d) => ({ ...d, name: e.currentTarget.value }))}
                        />
                        <Autocomplete
                          size="xs"
                          label="Group"
                          placeholder="Select or type a group"
                          data={editableGroupSuggestions}
                          value={currentDraft.group}
                          onChange={(v) => patchDraft((d) => ({ ...d, group: v }))}
                        />
                      </SimpleGrid>
                      <Grid gap="sm" align="flex-end">
                        <Grid.Col span={{ base: 12, sm: 4 }}>
                          <Select
                            size="xs"
                            label="Queue Name"
                            required
                            data={Array.from(
                              new Set([
                                ...(boot.queueNames.length > 0 ? boot.queueNames : ['Default']),
                                ...(currentDraft.queueName ? [currentDraft.queueName] : []),
                              ]),
                            )}
                            value={
                              boot.queueNames.find((q) => q.toLowerCase() === (currentDraft.queueName || 'default').toLowerCase()) ??
                              currentDraft.queueName ??
                              'Default'
                            }
                            onChange={(v) => v && patchDraft((d) => ({ ...d, queueName: v }))}
                          />
                        </Grid.Col>
                        <Grid.Col span={{ base: 12, sm: 8 }}>
                          <Group wrap="wrap" gap="md" pb={4}>
                            <Switch size="xs" color="green" label="Enabled" checked={currentDraft.enabled} onChange={(e) => patchDraft((d) => ({ ...d, enabled: e.currentTarget.checked }))} />
                            <Switch size="xs" label="Random Action" checked={currentDraft.randomAction} onChange={(e) => patchDraft((d) => ({ ...d, randomAction: e.currentTarget.checked }))} />
                            <Switch size="xs" color="cyan" label="Concurrent" checked={currentDraft.concurrentAction} onChange={(e) => patchDraft((d) => ({ ...d, concurrentAction: e.currentTarget.checked }))} />
                            <Switch size="xs" color="yellow" label="Online Only" checked={currentDraft.onlineOnly} onChange={(e) => patchDraft((d) => ({ ...d, onlineOnly: e.currentTarget.checked }))} />
                          </Group>
                        </Grid.Col>
                      </Grid>
                    </Stack>
                  </Paper>

                  {/* Triggers Section */}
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
                        (isNewAction ? newTriggers : (activeAction?.triggers ?? [])).map((t) => (
                          <Paper key={t.id} withBorder p="xs">
                            <Group justify="space-between" wrap="nowrap">
                              <Group gap="xs">
                                <Badge size="xs" color="ptbPrimary">{t.type}</Badge>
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
                                  <Text size="xs" fw={600}>{t.name}</Text>
                                )}
                                {!t.enabled && <Badge size="xs" color="gray">Disabled</Badge>}
                              </Group>
                              <Group gap={4}>
                                <ActionIcon size="sm" variant="subtle" onClick={() => setTriggerModal({ open: true, editing: t })} aria-label={`Edit trigger ${t.name}`}><Pencil size={13} /></ActionIcon>
                                <ActionIcon
                                  size="sm"
                                  variant="subtle"
                                  color="ptbError"
                                  onClick={() => {
                                    if (isNewAction) {
                                      setNewTriggers((prev) => prev.filter((x) => x.id !== t.id));
                                    } else {
                                      deleteTriggerMutation.mutate(t.id);
                                    }
                                  }}
                                  aria-label={`Delete trigger ${t.name}`}
                                >
                                  <Trash2 size={13} />
                                </ActionIcon>
                              </Group>
                            </Group>
                          </Paper>
                        ))
                      )}
                    </Stack>
                  </Paper>

                  {/* Sub-Actions Section */}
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
                            color="cyan"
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
                                <Text size="xs" truncate>{sa.text || '(no payload)'}</Text>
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

                  {/* Catch Sub-Actions Accordion */}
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
                                color="cyan"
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
                                    <Text size="xs" truncate>{sa.text || '(no payload)'}</Text>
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

                  {/* Recent Executions */}
                  {!isNewAction && activeAction && (
                  <Paper withBorder p="md" radius="sm">
                    <Stack gap="xs">
                      <Group justify="space-between" wrap="wrap">
                        <Group gap="xs">
                          <History size={16} color="var(--ptb-primary)" />
                          <Text fw={700} size="sm" c="var(--ptb-primary)">Recent Executions</Text>
                        </Group>
                        <Group gap="xs">
                          <Badge size="xs" color="ptbInfo" variant="light">{filteredExecutions.length} shown</Badge>
                          <Button
                            size="xs"
                            variant="subtle"
                            leftSection={<RefreshCw size={13} />}
                            loading={executionsQuery.isFetching}
                            onClick={() => void executionsQuery.refetch()}
                          >
                            Refresh
                          </Button>
                          <Button
                            size="xs"
                            variant="outline"
                            onClick={() => navigate(`/actions/history?actionId=${encodeURIComponent(activeAction.id)}`)}
                          >
                            Full History
                          </Button>
                        </Group>
                      </Group>

                      <Group gap="xs" wrap="wrap">
                        <TextInput
                          size="xs"
                          placeholder="Search execution logs"
                          leftSection={<Search size={13} />}
                          value={execSearch}
                          onChange={(e) => setExecSearch(e.currentTarget.value)}
                          style={{ flex: 1, minWidth: 180 }}
                        />
                        <Select
                          size="xs"
                          placeholder="All States"
                          clearable
                          data={['Pending', 'Running', 'Completed', 'Failed', 'Cancelled']}
                          value={execStateFilter}
                          onChange={setExecStateFilter}
                          w={150}
                        />
                      </Group>

                      {executionsQuery.isLoading ? (
                        <Skeleton height={80} />
                      ) : filteredExecutions.length === 0 ? (
                        <Text size="xs" c="dimmed">No execution history found for this action.</Text>
                      ) : (
                        <Table.ScrollContainer minWidth={480}>
                          <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                            <Table.Thead>
                              <Table.Tr>
                                <Table.Th>State</Table.Th>
                                <Table.Th>Queued</Table.Th>
                                <Table.Th>Duration</Table.Th>
                                <Table.Th>Error</Table.Th>
                                <Table.Th ta="right">Actions</Table.Th>
                              </Table.Tr>
                            </Table.Thead>
                            <Table.Tbody>
                              {filteredExecutions.map((ex) => (
                                <Table.Tr key={ex.id} style={{ cursor: 'pointer' }} onClick={() => setInspectLogId(ex.id)}>
                                  <Table.Td>
                                    <Badge
                                      size="xs"
                                      color={
                                        ex.state === 'Completed'
                                          ? 'ptbSuccess'
                                          : ex.state === 'Failed'
                                            ? 'ptbError'
                                            : ex.state === 'Running'
                                              ? 'ptbInfo'
                                              : ex.state === 'Pending'
                                                ? 'ptbWarning'
                                                : 'gray'
                                      }
                                    >
                                      {ex.state}
                                    </Badge>
                                  </Table.Td>
                                  <Table.Td><Text size="xs">{new Date(ex.enqueuedAtUtc).toLocaleString()}</Text></Table.Td>
                                  <Table.Td><Text size="xs">{formatDuration(ex.totalTimeMs)}</Text></Table.Td>
                                  <Table.Td>
                                    <Text size="xs" c={ex.errorMessage ? 'ptbError' : 'dimmed'} lineClamp={1}>
                                      {ex.errorMessage || '-'}
                                    </Text>
                                  </Table.Td>
                                  <Table.Td ta="right" onClick={(e) => e.stopPropagation()}>
                                    <Button
                                      size="xs"
                                      variant="outline"
                                      leftSection={<Eye size={13} />}
                                      onClick={() => setInspectLogId(ex.id)}
                                    >
                                      View Details
                                    </Button>
                                  </Table.Td>
                                </Table.Tr>
                              ))}
                            </Table.Tbody>
                          </Table>
                        </Table.ScrollContainer>
                      )}
                    </Stack>
                  </Paper>
                  )}
                </Stack>
              )}
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <Modal opened={Boolean(pendingActionSwitch)} onClose={() => setPendingActionSwitch(null)} title="Unsaved Changes" centered>
        <Stack gap="md">
          <Text size="sm">You have unsaved changes. Discard them?</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setPendingActionSwitch(null)}>Stay</Button>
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
        queueNames={boot.queueNames}
        onClose={() => setWizardOpen(false)}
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

      <ActionExecutionDetailsModal
        logId={inspectLogId}
        onClose={() => setInspectLogId(null)}
        onSelectLog={(id) => setInspectLogId(id)}
      />
    </Container>
  );
}
