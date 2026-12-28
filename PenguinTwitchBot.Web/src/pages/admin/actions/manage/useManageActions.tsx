import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useBlocker, useNavigate, useSearchParams } from 'react-router-dom';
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
import { useDragReorder } from '../../../../hooks/useDragReorder';
import { buildSummaryLookups } from './actionSummaries';
import { useDeepLink } from '../../../../hooks/useDeepLink';

export function useManageActions() {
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
  const recipeParam = searchParams.get('recipe');
  const [wizardOpen, setWizardOpen] = useState(Boolean(recipeParam));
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

  const leaveBlocker = useBlocker(
    ({ currentLocation, nextLocation }) => hasUnsavedChanges && currentLocation.pathname !== nextLocation.pathname
  );

  useEffect(() => {
    if (!hasUnsavedChanges) return;
    const onBeforeUnload = (e: BeforeUnloadEvent) => {
      e.preventDefault();
    };
    window.addEventListener('beforeunload', onBeforeUnload);
    return () => {
      window.removeEventListener('beforeunload', onBeforeUnload);
    };
  }, [hasUnsavedChanges]);

  const isLeavePending = leaveBlocker.state === 'blocked';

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

  useDeepLink('actionId', true, (id) => {
    if (id === selectedId) return;
    if (hasUnsavedChanges) {
      setPendingActionSwitch({ type: 'select', id });
      return;
    }
    setIsNewAction(false);
    setNewTriggers([]);
    setDraft(null);
    setDraftRev(0);
    setSelectedId(id);
    setExecSearch('');
    setExecStateFilter(null);
  });

  const requestNewAction = () => {
    if (hasUnsavedChanges) {
      setPendingActionSwitch({ type: 'new' });
      return;
    }
    startInlineNewAction();
  };

  const clearSelection = () => {
    const openGroup = activeAction ? activeAction.group?.trim() || 'None' : null;
    if (openGroup) setExpandedGroups((prev) => (openGroup in prev ? prev : { ...prev, [openGroup]: true }));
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

  const cancelActionSwitch = () => {
    if (isLeavePending) {
      leaveBlocker.reset();
      return;
    }
    setPendingActionSwitch(null);
    if (searchParams.get('actionId') !== (isNewAction ? null : selectedId)) {
      setSearchParams(!isNewAction && selectedId ? { actionId: selectedId } : {}, { replace: true });
    }
  };

  const confirmDiscardAndProceed = () => {
    const pending = pendingActionSwitch;
    setPendingActionSwitch(null);
    setIsNewAction(false);
    setNewTriggers([]);
    setDraft(null);
    setDraftRev(0);
    if (isLeavePending) {
      leaveBlocker.proceed();
      return;
    }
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
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const boot = query.data;
  const summaryLookups = useMemo(() => buildSummaryLookups(boot), [boot]);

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

  return {
    queryClient,
    navigate,
    searchParams,
    setSearchParams,
    actionIdParam,
    recipeParam,
    search,
    setSearch,
    groupFilter,
    setGroupFilter,
    expandedGroups,
    setExpandedGroups,
    selectedId,
    setSelectedId,
    isNewAction,
    setIsNewAction,
    newTriggers,
    setNewTriggers,
    draft,
    setDraft,
    draftRev,
    setDraftRev,
    pendingActionSwitch,
    setPendingActionSwitch,
    isLeavePending,
    wizardOpen,
    setWizardOpen,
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
    execSearch,
    setExecSearch,
    execStateFilter,
    setExecStateFilter,
    triggerModal,
    setTriggerModal,
    subModal,
    setSubModal,
    query,
    invalidate,
    actions,
    allGroups,
    editableGroupSuggestions,
    filteredActions,
    groupedActions,
    activeAction,
    executionsQuery,
    filteredExecutions,
    activeActionIdRef,
    draftRevRef,
    currentDraft,
    hasUnsavedChanges,
    patchDraft,
    startInlineNewAction,
    applyActionSelect,
    requestActionSelect,
    requestNewAction,
    clearSelection,
    requestCancelEdit,
    cancelActionSwitch,
    confirmDiscardAndProceed,
    subActionsList,
    subDrag,
    catchSubActionsList,
    catchDrag,
    isNewActionRef,
    createMutation,
    saveMutation,
    runMutation,
    dupMutation,
    deleteMutation,
    saveTriggerMutation,
    deleteTriggerMutation,
    boot,
    summaryLookups,
    handleSaveSubAction,
  };
}

export type ManageActionsEditor = ReturnType<typeof useManageActions>;
