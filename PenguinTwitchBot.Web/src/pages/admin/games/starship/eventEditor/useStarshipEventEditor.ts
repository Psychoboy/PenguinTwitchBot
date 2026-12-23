import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import { useMemo, useRef, useState } from 'react';
import {
  deleteStarshipEvent,
  exportStarshipCatalog,
  importStarshipEvents,
  saveStarshipEvent,
  validatePreviewStarshipEvent,
  type StarshipAdminStateDto,
  type StarshipEventChoiceDto,
  type StarshipEventDefinitionDto,
  type StarshipEventPreviewResponse,
  type StarshipEventStepDefinitionDto,
  type StarshipEventStepType,
  type StarshipExpeditionSettingsDto,
  type StarshipMetadataDto,
  type StarshipOptionDto,
  type StarshipRewardProfileDto,
} from '../../../../../api/starshipApi';
import { useDragReorder } from '../../../../../hooks/useDragReorder';
import {
  createBlankStarshipEvent,
  makeUniqueEventId,
  type EventTemplateSpec,
} from '../StarshipEventTemplates';

export interface StarshipEventCatalogTabProps {
  settings: StarshipExpeditionSettingsDto;
  metadata: StarshipMetadataDto;
  pointTypes: StarshipOptionDto[];
  actions: StarshipOptionDto[];
  disabled?: boolean;
  onBeginMutation: () => { seq: number; liveSeq: number };
  onEndMutation: () => void;
  onStateUpdated: (next: StarshipAdminStateDto, token: { seq: number; liveSeq: number }) => void;
}

function downloadJson(filename: string, content: string) {
  const blob = new Blob([content], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

export function describeChoiceQuick(choice: StarshipEventChoiceDto): string {
  const parts: string[] = [];
  if (choice.successChanceModifierPercent !== 0) {
    parts.push(
      `${choice.successChanceModifierPercent > 0 ? '+' : ''}${choice.successChanceModifierPercent}% odds`,
    );
  }
  if (choice.rewardMultiplierPercent !== 100) {
    parts.push(`${choice.rewardMultiplierPercent}% reward`);
  }
  if (choice.riskMultiplierPercent !== 100) {
    parts.push(`${choice.riskMultiplierPercent}% risk`);
  }
  if (choice.revealsRarity) parts.push('reveals rarity');
  if (choice.endsWithoutReward) parts.push('no reward');
  return parts.join(', ') || 'Standard';
}

export function useStarshipEventEditor({
  settings,
  metadata,
  pointTypes,
  actions,
  disabled = false,
  onBeginMutation,
  onEndMutation,
  onStateUpdated,
}: StarshipEventCatalogTabProps) {
  const [search, setSearch] = useState('');
  const [stateFilter, setStateFilter] = useState<string>('all');
  const [templateModalOpen, setTemplateModalOpen] = useState(false);
  const [importModalOpen, setImportModalOpen] = useState(false);
  const [importJson, setImportJson] = useState('');
  const [deleteTarget, setDeleteTarget] = useState<string | null>(null);

  // Active Event Editor state
  const [draft, setDraft] = useState<StarshipEventDefinitionDto | null>(null);
  const [originalId, setOriginalId] = useState<string | null>(null);
  const [autoSlug, setAutoSlug] = useState(true);
  const [ownedProfile, setOwnedProfile] = useState<StarshipRewardProfileDto | null>(null);
  const [subjectNamesText, setSubjectNamesText] = useState('');
  const [editorSessionId, setEditorSessionId] = useState(0);
  const [editorTab, setEditorTab] = useState<string | null>('basics');
  const [selectedStepId, setSelectedStepId] = useState<string>('');
  const [selectedChoiceIdx, setSelectedChoiceIdx] = useState<number>(0);
  const [newStepType, setNewStepType] = useState<StarshipEventStepType>('Vote');
  const [sampleSeed, setSampleSeed] = useState(12345);
  const [previewResult, setPreviewResult] = useState<StarshipEventPreviewResponse | null>(null);

  const editorSessionRef = useRef(0);
  const editorDraftRevRef = useRef(0);
  const previewSeqRef = useRef(0);

  const parseSubjectNames = (raw: string): string[] =>
    raw
      .split('\n')
      .map((s) => s.trim())
      .filter(Boolean);

  const activeOwnedProfile =
    ownedProfile && draft && draft.rewardProfileId === ownedProfile.id ? ownedProfile : null;

  const closeEditor = () => {
    editorSessionRef.current += 1;
    previewSeqRef.current += 1;
    setEditorSessionId(editorSessionRef.current);
    setDraft(null);
    setOriginalId(null);
    setOwnedProfile(null);
    setSubjectNamesText('');
    setPreviewResult(null);
  };

  const builtInSet = useMemo(
    () => new Set(metadata.builtInEventTypes.map((e) => e.toLowerCase())),
    [metadata.builtInEventTypes],
  );
  const structuralSet = useMemo(
    () => new Set(metadata.structuralEventTypes.map((e) => e.toLowerCase())),
    [metadata.structuralEventTypes],
  );

  const isStructural = draft ? structuralSet.has(draft.eventType.toLowerCase()) : false;
  const isGraph = Boolean(draft && draft.steps.length > 0);
  const currentStep =
    draft && isGraph
      ? draft.steps.find((s) => s.stepId === selectedStepId) ?? draft.steps[0] ?? null
      : null;
  const activeChoices = draft
    ? isGraph
      ? currentStep?.type === 'Vote'
        ? currentStep.choices
        : []
      : draft.choices
    : [];

  const filteredEvents = useMemo(() => {
    const q = search.trim().toLowerCase();
    const sorted = [...settings.eventCatalog].sort(
      (a, b) => a.sortOrder - b.sortOrder || a.title.localeCompare(b.title),
    );
    return sorted.filter((e) => {
      const isStruct = structuralSet.has(e.eventType.toLowerCase());
      const isBuiltIn = builtInSet.has(e.eventType.toLowerCase());
      if (stateFilter === 'enabled' && !e.enabled && !isStruct) return false;
      if (stateFilter === 'disabled' && (e.enabled || isStruct)) return false;
      if (stateFilter === 'custom' && isBuiltIn) return false;
      if (!q) return true;
      return (
        e.title.toLowerCase().includes(q) ||
        e.eventType.toLowerCase().includes(q) ||
        e.description.toLowerCase().includes(q)
      );
    });
  }, [settings.eventCatalog, search, stateFilter, structuralSet, builtInSet]);

  const saveMutation = useMutation({
    mutationFn: (vars: {
      payload: StarshipEventDefinitionDto;
      origId: string | null;
      profile: StarshipRewardProfileDto | null;
      token: { seq: number; liveSeq: number };
      sessionId: number;
      draftRev: number;
    }) => saveStarshipEvent(vars.payload, vars.origId, vars.profile),
    onSuccess: (updated, vars) => {
      onStateUpdated(updated, vars.token);
      notifications.show({
        color: 'ptbSuccess',
        message: `Event '${vars.payload.title || vars.payload.eventType}' saved!`,
      });
      if (vars.sessionId === editorSessionRef.current) {
        if (vars.draftRev === editorDraftRevRef.current) {
          closeEditor();
        } else {
          setOriginalId(vars.payload.eventType);
          setAutoSlug(false);
        }
      }
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save event.',
      }),
    onSettled: () => onEndMutation(),
  });

  const deleteMutation = useMutation({
    mutationFn: (vars: { eventType: string; token: { seq: number; liveSeq: number } }) =>
      deleteStarshipEvent(vars.eventType),
    onSuccess: (updated, vars) => {
      onStateUpdated(updated, vars.token);
      setDeleteTarget(null);
      if (originalId === vars.eventType) {
        closeEditor();
      }
      notifications.show({ color: 'ptbInfo', message: `Deleted event '${vars.eventType}'.` });
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to delete event.',
      }),
    onSettled: () => onEndMutation(),
  });

  const previewMutation = useMutation({
    mutationFn: (vars: {
      payload: StarshipEventDefinitionDto;
      origId: string | null;
      profile: StarshipRewardProfileDto | null;
      seed: number;
      seq: number;
      sessionId: number;
    }) => validatePreviewStarshipEvent(vars.payload, vars.origId, vars.profile, vars.seed),
    onSuccess: (res, vars) => {
      if (vars.seq !== previewSeqRef.current || vars.sessionId !== editorSessionRef.current) {
        return;
      }
      setPreviewResult(res);
    },
    onError: (err, vars) => {
      if (vars.seq !== previewSeqRef.current || vars.sessionId !== editorSessionRef.current) {
        return;
      }
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to validate/preview event.',
      });
    },
  });

  const importMutation = useMutation({
    mutationFn: (vars: { json: string; replaceAll: boolean; token: { seq: number; liveSeq: number } }) =>
      importStarshipEvents(vars.json, vars.replaceAll),
    onSuccess: (res, vars) => {
      onStateUpdated(res.state, vars.token);
      setImportModalOpen(false);
      setImportJson('');
      notifications.show({
        color: 'ptbSuccess',
        message: vars.replaceAll
          ? `Replaced the catalog with ${res.importedCount} event(s).`
          : `Imported ${res.importedCount} event(s): ${res.importedEventTypes.join(', ')}`,
      });
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Event import failed.',
      }),
    onSettled: () => onEndMutation(),
  });

  const catalogBusy =
    disabled || saveMutation.isPending || deleteMutation.isPending || importMutation.isPending;

  const openDraftInEditor = (
    nextDraft: StarshipEventDefinitionDto,
    nextOriginalId: string | null,
    nextAutoSlug: boolean,
  ) => {
    editorSessionRef.current += 1;
    previewSeqRef.current += 1;
    setEditorSessionId(editorSessionRef.current);
    setDraft(nextDraft);
    setOriginalId(nextOriginalId);
    setAutoSlug(nextAutoSlug);
    setOwnedProfile(null);
    setSubjectNamesText(nextDraft.subjectNames.join('\n'));
    setSelectedStepId(nextDraft.startStepId || nextDraft.steps[0]?.stepId || '');
    setSelectedChoiceIdx(0);
    setEditorTab('basics');
    setPreviewResult(null);
    setTemplateModalOpen(false);
  };

  const openTemplate = (tpl: EventTemplateSpec) => {
    openDraftInEditor(tpl.build(settings, metadata), null, true);
  };

  const openBlankEvent = () => {
    openDraftInEditor(createBlankStarshipEvent(settings), null, true);
  };

  const openExisting = (ev: StarshipEventDefinitionDto) => {
    const copy: StarshipEventDefinitionDto = JSON.parse(JSON.stringify(ev));
    openDraftInEditor(copy, ev.eventType, false);
  };

  const duplicateEvent = (ev: StarshipEventDefinitionDto) => {
    const copy: StarshipEventDefinitionDto = JSON.parse(JSON.stringify(ev));
    if (copy.rewardProfileId == null) {
      const lowerType = ev.eventType.toLowerCase();
      const boundEntry = Object.entries(settings.eventRewardProfileIds).find(
        ([k]) => k.toLowerCase() === lowerType,
      );
      if (boundEntry !== undefined) {
        copy.rewardProfileId = boundEntry[1];
      } else {
        const legacyProfile = settings.rewardProfiles.find(
          (p) => p.eventType.toLowerCase() === lowerType,
        );
        if (legacyProfile) copy.rewardProfileId = legacyProfile.id;
      }
    }
    copy.eventType = makeUniqueEventId(
      `${ev.eventType}-copy`,
      settings.eventCatalog.map((e) => e.eventType),
    );
    copy.title = `${ev.title.slice(0, 92)} Copy`;
    copy.sortOrder = settings.eventCatalog.length;
    openDraftInEditor(copy, null, false);
  };

  const updateDraft = (updater: (cur: StarshipEventDefinitionDto) => StarshipEventDefinitionDto) => {
    editorDraftRevRef.current += 1;
    previewSeqRef.current += 1;
    setDraft((prev) => (prev ? updater(prev) : prev));
    setPreviewResult(null);
  };

  const buildNormalizedDraft = (): StarshipEventDefinitionDto | null => {
    if (!draft) return null;
    return {
      ...draft,
      subjectNames: parseSubjectNames(subjectNamesText),
    };
  };

  const triggerSave = () => {
    const payload = buildNormalizedDraft();
    if (!payload || catalogBusy) return;
    const token = onBeginMutation();
    saveMutation.mutate({
      payload,
      origId: originalId,
      profile: activeOwnedProfile,
      token,
      sessionId: editorSessionRef.current,
      draftRev: editorDraftRevRef.current,
    });
  };

  const triggerPreview = () => {
    const payload = buildNormalizedDraft();
    if (!payload || previewMutation.isPending) return;
    if (!Number.isInteger(sampleSeed) || sampleSeed < -2147483648 || sampleSeed > 2147483647) {
      notifications.show({
        color: 'ptbError',
        message: 'Sample seed must be a 32-bit integer (-2147483648 to 2147483647).',
      });
      return;
    }
    previewSeqRef.current += 1;
    previewMutation.mutate({
      payload,
      origId: originalId,
      profile: activeOwnedProfile,
      seed: sampleSeed,
      seq: previewSeqRef.current,
      sessionId: editorSessionRef.current,
    });
  };

  const updateCurrentStep = (
    updater: (step: StarshipEventStepDefinitionDto) => StarshipEventStepDefinitionDto,
  ) => {
    if (!currentStep) return;
    updateDraft((cur) => ({
      ...cur,
      steps: cur.steps.map((s) => (s.stepId === currentStep.stepId ? updater(s) : s)),
    }));
  };

  const setActiveChoices = (nextChoices: StarshipEventChoiceDto[]) => {
    if (isGraph && currentStep) {
      updateCurrentStep((step) => ({ ...step, choices: nextChoices }));
    } else {
      updateDraft((cur) => ({ ...cur, choices: nextChoices }));
    }
  };

  const choiceDrag = useDragReorder(
    activeChoices,
    (reordered) => {
      const prevSelectedId = activeChoices[selectedChoiceIdx]?.choiceId;
      setActiveChoices(reordered);
      if (prevSelectedId) {
        const nextIdx = reordered.findIndex((c) => c.choiceId === prevSelectedId);
        if (nextIdx >= 0) setSelectedChoiceIdx(nextIdx);
      }
    },
    isStructural,
  );

  const convertToMultiStep = () => {
    if (!draft || draft.steps.length > 0 || isStructural) return;
    const hadLegacyFlags = draft.choices.some((c) => c.continuesEvent || Boolean(c.grantsFlag));
    const starterChoices: StarshipEventChoiceDto[] =
      draft.choices.length > 0
        ? draft.choices.map((c) => ({
            ...c,
            continuesEvent: false,
            grantsFlag: '',
            nextStepId: c.nextStepId || 'ending',
          }))
        : [
            {
              choiceId: 'choice-1',
              label: 'Option 1',
              story: '{crew} takes action.',
              hint: '',
              successChanceModifierPercent: 0,
              rewardMultiplierPercent: 100,
              riskMultiplierPercent: 100,
              revealsRarity: false,
              endsWithoutReward: false,
              continuesEvent: false,
              grantsFlag: '',
              nextStepId: 'ending',
            },
            {
              choiceId: 'choice-2',
              label: 'Option 2',
              story: '{crew} chooses an alternate path.',
              hint: '',
              successChanceModifierPercent: 0,
              rewardMultiplierPercent: 100,
              riskMultiplierPercent: 100,
              revealsRarity: false,
              endsWithoutReward: false,
              continuesEvent: false,
              grantsFlag: '',
              nextStepId: 'ending',
            },
          ];
    const defaultId = starterChoices.some((c) => c.choiceId === draft.defaultChoiceId)
      ? draft.defaultChoiceId
      : starterChoices[0].choiceId;
    const steps: StarshipEventStepDefinitionDto[] = [
      {
        stepId: 'approach',
        type: 'Vote',
        prompt: draft.description || 'What should the crew do?',
        narrative: '',
        defaultChoiceId: defaultId,
        completesVoyageEarly: false,
        choices: starterChoices,
      },
      {
        stepId: 'ending',
        type: 'End',
        prompt: 'The encounter concludes.',
        narrative: '',
        defaultChoiceId: '',
        completesVoyageEarly: false,
        choices: [],
      },
    ];
    updateDraft((cur) => ({
      ...cur,
      startStepId: 'approach',
      steps,
      choices: [],
    }));
    setSelectedStepId('approach');
    setSelectedChoiceIdx(0);
    if (hadLegacyFlags) {
      notifications.show({
        color: 'ptbInfo',
        message: 'Cleared legacy Continues Event / Grants Flag fields; use step edges in the multi-step flow instead.',
      });
    }
  };

  const addStep = () => {
    if (!draft || draft.steps.length >= metadata.maximumTotalSteps) return;
    let idx = draft.steps.length + 1;
    let stepId = `step-${idx}`;
    while (draft.steps.some((s) => s.stepId.toLowerCase() === stepId)) {
      idx += 1;
      stepId = `step-${idx}`;
    }
    const endTarget =
      draft.steps.find((s) => s.type === 'End')?.stepId ?? draft.steps[0]?.stepId ?? '';
    const created: StarshipEventStepDefinitionDto = {
      stepId,
      type: newStepType,
      prompt:
        newStepType === 'End'
          ? 'The event concludes.'
          : newStepType === 'Automatic'
            ? 'Moving to the next phase...'
            : 'What should the crew do next?',
      narrative: '',
      defaultChoiceId: newStepType === 'Vote' ? 'choice-1' : '',
      nextStepId: newStepType === 'Automatic' ? endTarget : null,
      completesVoyageEarly: false,
      choices:
        newStepType === 'Vote'
          ? [
              {
                choiceId: 'choice-1',
                label: 'Option 1',
                story: '{crew} takes action.',
                hint: '',
                successChanceModifierPercent: 0,
                rewardMultiplierPercent: 100,
                riskMultiplierPercent: 100,
                revealsRarity: false,
                endsWithoutReward: false,
                continuesEvent: false,
                grantsFlag: '',
                nextStepId: endTarget,
              },
              {
                choiceId: 'choice-2',
                label: 'Option 2',
                story: '{crew} chooses an alternate path.',
                hint: '',
                successChanceModifierPercent: 0,
                rewardMultiplierPercent: 100,
                riskMultiplierPercent: 100,
                revealsRarity: false,
                endsWithoutReward: false,
                continuesEvent: false,
                grantsFlag: '',
                nextStepId: endTarget,
              },
            ]
          : [],
    };
    updateDraft((cur) => ({ ...cur, steps: [...cur.steps, created] }));
    setSelectedStepId(stepId);
    setSelectedChoiceIdx(0);
  };

  const removeStep = (stepId: string) => {
    if (!draft || draft.steps.length <= 1) return;
    const remaining = draft.steps
      .filter((s) => s.stepId !== stepId)
      .map((s) => ({
        ...s,
        nextStepId: s.nextStepId === stepId ? null : s.nextStepId,
        choices: s.choices.map((c) => ({
          ...c,
          nextStepId: c.nextStepId === stepId ? null : c.nextStepId,
        })),
      }));
    updateDraft((cur) => ({
      ...cur,
      startStepId: cur.startStepId === stepId ? remaining[0]?.stepId : cur.startStepId,
      steps: remaining,
    }));
    if (selectedStepId === stepId) {
      setSelectedStepId(remaining[0]?.stepId ?? '');
      setSelectedChoiceIdx(0);
    }
  };

  const renameStep = (oldId: string, newIdRaw: string) => {
    const newId = newIdRaw.trim();
    if (!draft || !newId || oldId === newId) return;
    const collision = draft.steps.some(
      (s) => s.stepId !== oldId && s.stepId.toLowerCase() === newId.toLowerCase(),
    );
    if (collision) {
      notifications.show({
        color: 'ptbError',
        message: `Step ID '${newId}' already exists in this event.`,
      });
      return;
    }
    updateDraft((cur) => ({
      ...cur,
      startStepId: cur.startStepId === oldId ? newId : cur.startStepId,
      steps: cur.steps.map((s) => ({
        ...s,
        stepId: s.stepId === oldId ? newId : s.stepId,
        nextStepId: s.nextStepId === oldId ? newId : s.nextStepId,
        choices: s.choices.map((c) => ({
          ...c,
          nextStepId: c.nextStepId === oldId ? newId : c.nextStepId,
        })),
      })),
    }));
    if (selectedStepId === oldId) setSelectedStepId(newId);
  };

  const addChoice = () => {
    if (activeChoices.length >= metadata.maximumChoices) return;
    let n = activeChoices.length + 1;
    let choiceId = `choice-${n}`;
    while (activeChoices.some((c) => c.choiceId.toLowerCase() === choiceId)) {
      n += 1;
      choiceId = `choice-${n}`;
    }
    const defaultTarget =
      draft?.steps.find((s) => s.stepId !== currentStep?.stepId && s.type === 'End')?.stepId ??
      draft?.steps.find((s) => s.stepId !== currentStep?.stepId)?.stepId ??
      '';
    const nextChoice: StarshipEventChoiceDto = {
      choiceId,
      label: `Option ${n}`,
      story: '{crew} executes the maneuver.',
      hint: '',
      successChanceModifierPercent: 0,
      rewardMultiplierPercent: 100,
      riskMultiplierPercent: 100,
      revealsRarity: false,
      endsWithoutReward: false,
      continuesEvent: false,
      grantsFlag: '',
      nextStepId: isGraph ? defaultTarget : null,
    };
    const nextList = [...activeChoices, nextChoice];
    setActiveChoices(nextList);
    if (!isGraph && draft && !draft.defaultChoiceId) {
      updateDraft((cur) => ({ ...cur, choices: nextList, defaultChoiceId: choiceId }));
    }
    setSelectedChoiceIdx(activeChoices.length);
  };

  const selectedChoice =
    selectedChoiceIdx >= 0 && selectedChoiceIdx < activeChoices.length
      ? activeChoices[selectedChoiceIdx]
      : null;

  const updateSelectedChoice = (patch: Partial<StarshipEventChoiceDto>) => {
    setActiveChoices(
      activeChoices.map((c, i) => (i === selectedChoiceIdx ? { ...c, ...patch } : c)),
    );
  };

  const allRoutes = useMemo(
    () => Array.from(new Set([...metadata.builtInRoutes, ...settings.customRoutes.filter(Boolean)])),
    [metadata.builtInRoutes, settings.customRoutes],
  );
  const allSectors = useMemo(
    () => Array.from(new Set([...metadata.builtInSectors, ...settings.customSectors.filter(Boolean)])),
    [metadata.builtInSectors, settings.customSectors],
  );

  const effectiveProfile = useMemo(() => {
    if (!draft) return null;
    if (ownedProfile && draft.rewardProfileId === ownedProfile.id) return ownedProfile;
    const pid =
      draft.rewardProfileId ?? settings.eventRewardProfileIds[draft.eventType] ?? '';
    return settings.rewardProfiles.find((p) => p.id === pid) ?? null;
  }, [draft, ownedProfile, settings.eventRewardProfileIds, settings.rewardProfiles]);

  const handleExportAll = async () => {
    try {
      const res = await exportStarshipCatalog();
      downloadJson('starship-events.json', res.json);
    } catch (err) {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Export failed.',
      });
    }
  };

  const handleExportSingle = () => {
    const payload = buildNormalizedDraft();
    if (!payload) return;
    const doc = { schemaVersion: 1, event: payload };
    downloadJson(
      `starship-event-${payload.eventType || 'draft'}.json`,
      JSON.stringify(doc, null, 2),
    );
  };

  const getProfileName = (ev: StarshipEventDefinitionDto) => {
    if (structuralSet.has(ev.eventType.toLowerCase())) return '-';
    const pid = ev.rewardProfileId ?? settings.eventRewardProfileIds[ev.eventType] ?? '';
    if (!pid) return 'No rewards';
    return settings.rewardProfiles.find((p) => p.id === pid)?.name ?? pid;
  };

  return {
    settings,
    metadata,
    pointTypes,
    actions,
    disabled,
    onBeginMutation,
    onEndMutation,
    onStateUpdated,
    search,
    setSearch,
    stateFilter,
    setStateFilter,
    templateModalOpen,
    setTemplateModalOpen,
    importModalOpen,
    setImportModalOpen,
    importJson,
    setImportJson,
    deleteTarget,
    setDeleteTarget,
    draft,
    setDraft,
    originalId,
    setOriginalId,
    autoSlug,
    setAutoSlug,
    ownedProfile,
    setOwnedProfile,
    subjectNamesText,
    setSubjectNamesText,
    editorSessionId,
    setEditorSessionId,
    editorTab,
    setEditorTab,
    selectedStepId,
    setSelectedStepId,
    selectedChoiceIdx,
    setSelectedChoiceIdx,
    newStepType,
    setNewStepType,
    sampleSeed,
    setSampleSeed,
    previewResult,
    setPreviewResult,
    editorSessionRef,
    editorDraftRevRef,
    previewSeqRef,
    parseSubjectNames,
    activeOwnedProfile,
    closeEditor,
    builtInSet,
    structuralSet,
    isStructural,
    isGraph,
    currentStep,
    activeChoices,
    filteredEvents,
    saveMutation,
    deleteMutation,
    previewMutation,
    importMutation,
    catalogBusy,
    openDraftInEditor,
    openTemplate,
    openBlankEvent,
    openExisting,
    duplicateEvent,
    updateDraft,
    buildNormalizedDraft,
    triggerSave,
    triggerPreview,
    updateCurrentStep,
    setActiveChoices,
    choiceDrag,
    convertToMultiStep,
    addStep,
    removeStep,
    renameStep,
    addChoice,
    selectedChoice,
    updateSelectedChoice,
    allRoutes,
    allSectors,
    effectiveProfile,
    handleExportAll,
    handleExportSingle,
    getProfileName,
  };
}

export type StarshipEventEditor = ReturnType<typeof useStarshipEventEditor>;
