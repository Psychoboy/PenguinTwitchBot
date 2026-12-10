import {
  Accordion,
  ActionIcon,
  Alert,
  Badge,
  Button,
  Checkbox,
  Divider,
  Group,
  Modal,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowDown,
  ArrowRight,
  ArrowUp,
  BookOpen,
  Check,
  Copy,
  Download,
  Edit,
  Eye,
  GitBranch,
  GripVertical,
  Plus,
  Save,
  Search,
  Settings,
  Shield,
  Sparkles,
  Trash2,
  Undo2,
  Upload,
} from 'lucide-react';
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
} from '../../../../api/starshipApi';
import { MediaUrlPicker } from '../../../../components/MediaUrlPicker';
import { useDragReorder } from '../../../../hooks/useDragReorder';
import { DropGameSoundEditor } from '../shared/DropGameSoundEditor';
import {
  createBlankStarshipEvent,
  makeUniqueEventId,
  STARSHIP_EVENT_TEMPLATES,
  STARSHIP_STORY_TOKENS,
  type EventTemplateSpec,
} from './StarshipEventTemplates';
import { StarshipRewardProfileEditor } from './StarshipRewardProfilesTab';
import { StarshipShipEffectEditor, StarshipShipUpgradeEditor } from './StarshipShipControls';

interface StarshipEventCatalogTabProps {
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

function describeChoiceQuick(choice: StarshipEventChoiceDto): string {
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

export function StarshipEventCatalogTab({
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
    mutationFn: (vars: { json: string; token: { seq: number; liveSeq: number } }) =>
      importStarshipEvents(vars.json),
    onSuccess: (res, vars) => {
      onStateUpdated(res.state, vars.token);
      setImportModalOpen(false);
      setImportJson('');
      notifications.show({
        color: 'ptbSuccess',
        message: `Imported ${res.importedCount} event(s): ${res.importedEventTypes.join(', ')}`,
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

  return (
    <Stack gap="md">
      {/* Catalog List Header & Table */}
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Group gap="xs" wrap="wrap">
              <TextInput
                size="xs"
                placeholder="Search events..."
                leftSection={<Search size={13} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
                style={{ width: 220 }}
              />
              <Select
                size="xs"
                allowDeselect={false}
                data={[
                  { value: 'all', label: `All (${settings.eventCatalog.length})` },
                  { value: 'enabled', label: 'Enabled' },
                  { value: 'disabled', label: 'Disabled' },
                  { value: 'custom', label: 'Custom Only' },
                ]}
                value={stateFilter}
                onChange={(v) => v && setStateFilter(v)}
                w={135}
              />
              <Button
                size="xs"
                leftSection={<Sparkles size={14} />}
                onClick={() => setTemplateModalOpen(true)}
              >
                New Event (Guided)
              </Button>
              <Button
                size="xs"
                variant="outline"
                leftSection={<Plus size={14} />}
                onClick={openBlankEvent}
              >
                New Blank Event
              </Button>
            </Group>

            <Group gap="xs" wrap="wrap">
              <Button
                size="xs"
                variant="outline"
                leftSection={<Upload size={13} />}
                onClick={() => setImportModalOpen(true)}
              >
                Import JSON
              </Button>
              <Button
                size="xs"
                variant="outline"
                leftSection={<Download size={13} />}
                onClick={() => void handleExportAll()}
              >
                Export All
              </Button>
            </Group>
          </Group>

          <Table.ScrollContainer minWidth={640}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Event</Table.Th>
                  <Table.Th>State</Table.Th>
                  <Table.Th>Flow</Table.Th>
                  <Table.Th>Reward Profile</Table.Th>
                  <Table.Th>Weight</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filteredEvents.map((ev) => {
                  const isStruct = structuralSet.has(ev.eventType.toLowerCase());
                  const isBuiltIn = builtInSet.has(ev.eventType.toLowerCase());
                  const isActive = originalId === ev.eventType;
                  return (
                    <Table.Tr
                      key={ev.eventType}
                      style={
                        isActive
                          ? { backgroundColor: 'color-mix(in srgb, var(--ptb-primary) 12%, transparent)' }
                          : undefined
                      }
                    >
                      <Table.Td>
                        <Text size="xs" fw={600}>{ev.title}</Text>
                        <Text size="10px" c="dimmed" ff="monospace">{ev.eventType}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Badge
                          size="xs"
                          variant="light"
                          color={isStruct ? 'ptbInfo' : ev.enabled ? 'ptbSuccess' : 'gray'}
                        >
                          {isStruct ? 'Structural' : ev.enabled ? 'Enabled' : 'Disabled'}
                        </Badge>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs" c="dimmed">
                          {ev.steps.length > 0
                            ? `${ev.steps.length} steps`
                            : `${ev.choices.length} choices`}
                        </Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{getProfileName(ev)}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{isStruct ? '-' : ev.weight}</Text>
                      </Table.Td>
                      <Table.Td ta="right">
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edit event">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              aria-label={`Edit ${ev.eventType}`}
                              onClick={() => openExisting(ev)}
                            >
                              <Edit size={14} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Duplicate as custom">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              aria-label={`Duplicate ${ev.eventType}`}
                              onClick={() => duplicateEvent(ev)}
                            >
                              <Copy size={14} />
                            </ActionIcon>
                          </Tooltip>
                          {!isBuiltIn && (
                            <Tooltip label="Delete event">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbError"
                                aria-label={`Delete ${ev.eventType}`}
                                onClick={() => setDeleteTarget(ev.eventType)}
                              >
                                <Trash2 size={14} />
                              </ActionIcon>
                            </Tooltip>
                          )}
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>

      {/* Guided 5-Tab Event Builder / Editor Popup Dialog */}
      <Modal
        opened={Boolean(draft)}
        onClose={() => {
          if (saveMutation.isPending) return;
          closeEditor();
        }}
        closeOnClickOutside={false}
        closeOnEscape={!saveMutation.isPending}
        withCloseButton={!saveMutation.isPending}
        size="92%"
        styles={{ content: { maxWidth: 1180 } }}
        title={
          draft && (
            <Group gap="xs" wrap="wrap">
              <Text fw={700} size="md">
                {originalId ? `Edit Event: ${draft.title}` : `New Event: ${draft.title || 'Untitled'}`}
              </Text>
              <Badge size="xs" variant="outline" ff="monospace">
                {draft.eventType}
              </Badge>
            </Group>
          )
        }
      >
        {draft && (
          <Stack gap="md">
            <Group justify="space-between" align="center" wrap="wrap" gap="xs">
              <Text size="xs" c="dimmed">
                Work left-to-right across the tabs below. Click Save Event when ready.
              </Text>
              <Group gap="xs" wrap="wrap">
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Download size={13} />}
                  onClick={handleExportSingle}
                >
                  Export Draft JSON
                </Button>
                <Button
                  size="xs"
                  variant="default"
                  leftSection={<Undo2 size={13} />}
                  disabled={saveMutation.isPending}
                  onClick={closeEditor}
                >
                  Discard
                </Button>
                <Button
                  size="xs"
                  leftSection={<Save size={13} />}
                  loading={saveMutation.isPending}
                  disabled={catalogBusy}
                  onClick={triggerSave}
                >
                  Save Event
                </Button>
              </Group>
            </Group>

            {previewResult && !previewResult.valid && previewResult.validationError && (
              <Alert color="ptbError" icon={<AlertCircle size={15} />} py="xs">
                {previewResult.validationError}
              </Alert>
            )}

            <Tabs value={editorTab} onChange={setEditorTab} keepMounted={false}>
              <Tabs.List mb="md">
                <Tabs.Tab value="basics" leftSection={<Settings size={14} />}>
                  1. Basics & Media
                </Tabs.Tab>
                <Tabs.Tab value="flow" leftSection={<GitBranch size={14} />}>
                  2. Flow & Choices
                </Tabs.Tab>
                <Tabs.Tab value="stories" leftSection={<BookOpen size={14} />}>
                  3. Stories & Loot
                </Tabs.Tab>
                {!isStructural && (
                  <Tabs.Tab value="rewards" leftSection={<Shield size={14} />}>
                    4. Rewards & Ship Effects
                  </Tabs.Tab>
                )}
                <Tabs.Tab value="preview" leftSection={<Eye size={14} />}>
                  {isStructural ? '4.' : '5.'} Validate & Preview
                </Tabs.Tab>
              </Tabs.List>

              {/* SUB-TAB 1: BASICS & SCHEDULING */}
              <Tabs.Panel value="basics">
                <Stack gap="sm">
                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                    <TextInput
                      label="Title"
                      required
                      maxLength={100}
                      value={draft.title}
                      onChange={(e) => {
                        const title = e.currentTarget.value;
                        updateDraft((cur) => ({
                          ...cur,
                          title,
                          eventType:
                            !originalId && autoSlug
                              ? makeUniqueEventId(
                                  title,
                                  settings.eventCatalog.map((ev) => ev.eventType),
                                )
                              : cur.eventType,
                        }));
                      }}
                    />
                    <TextInput
                      label="Event ID (slug)"
                      description={
                        originalId
                          ? 'Existing event IDs cannot be changed.'
                          : 'Auto-generated from title; customize if desired.'
                      }
                      disabled={Boolean(originalId)}
                      maxLength={80}
                      value={draft.eventType}
                      onChange={(e) => {
                        setAutoSlug(false);
                        const val = e.currentTarget.value;
                        updateDraft((cur) => ({ ...cur, eventType: val }));
                      }}
                    />
                  </SimpleGrid>

                  <Textarea
                    label="Description"
                    description="Shown to viewers when the event opens. Supports tokens like {subject} and {sector}."
                    minRows={2}
                    maxLength={1000}
                    value={draft.description}
                    onChange={(e) => {
                      const val = e.currentTarget.value;
                      updateDraft((cur) => ({ ...cur, description: val }));
                    }}
                  />

                  <Group gap={6} wrap="wrap">
                    <Text size="xs" c="dimmed">Insert token into description:</Text>
                    {STARSHIP_STORY_TOKENS.map((t) => (
                      <Tooltip key={t.token} label={t.help}>
                        <Button
                          size="compact-xs"
                          variant="light"
                          onClick={() =>
                            updateDraft((cur) => ({
                              ...cur,
                              description: `${cur.description}${cur.description && !cur.description.endsWith(' ') ? ' ' : ''}${t.token}`,
                            }))
                          }
                        >
                          {t.token}
                        </Button>
                      </Tooltip>
                    ))}
                  </Group>

                  {!isStructural && (
                    <>
                      <Divider />
                      <Group gap="md" align="flex-end" wrap="wrap">
                        <Switch
                          label="Enabled in Random Pool"
                          checked={draft.enabled}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateDraft((cur) => ({ ...cur, enabled: checked }));
                          }}
                        />
                        <NumberInput
                          size="xs"
                          label="Selection Weight (1-10)"
                          description="Higher weight appears more often"
                          min={1}
                          max={10}
                          allowDecimal={false}
                          value={draft.weight}
                          onChange={(v) =>
                            typeof v === 'number' && updateDraft((cur) => ({ ...cur, weight: v }))
                          }
                          w={170}
                        />
                      </Group>

                      <div>
                        <Text size="xs" fw={600} mb={4}>
                          Allowed Routes (leave all unchecked for any route)
                        </Text>
                        <Group gap="sm" wrap="wrap">
                          {allRoutes.map((route) => (
                            <Checkbox
                              key={route}
                              size="xs"
                              label={route}
                              checked={draft.allowedRoutes.some(
                                (r) => r.toLowerCase() === route.toLowerCase(),
                              )}
                              onChange={(e) => {
                                const checked = e.currentTarget.checked;
                                updateDraft((cur) => ({
                                  ...cur,
                                  allowedRoutes: checked
                                    ? [...cur.allowedRoutes, route]
                                    : cur.allowedRoutes.filter(
                                        (r) => r.toLowerCase() !== route.toLowerCase(),
                                      ),
                                }));
                              }}
                            />
                          ))}
                        </Group>
                      </div>

                      <div>
                        <Text size="xs" fw={600} mb={4}>
                          Allowed Sectors (leave all unchecked for any sector)
                        </Text>
                        <Group gap="sm" wrap="wrap">
                          {allSectors.map((sector) => (
                            <Checkbox
                              key={sector}
                              size="xs"
                              label={sector}
                              checked={draft.allowedSectors.some(
                                (s) => s.toLowerCase() === sector.toLowerCase(),
                              )}
                              onChange={(e) => {
                                const checked = e.currentTarget.checked;
                                updateDraft((cur) => ({
                                  ...cur,
                                  allowedSectors: checked
                                    ? [...cur.allowedSectors, sector]
                                    : cur.allowedSectors.filter(
                                        (s) => s.toLowerCase() !== sector.toLowerCase(),
                                      ),
                                }));
                              }}
                            />
                          ))}
                        </Group>
                      </div>
                    </>
                  )}

                  <Divider label="Visuals & Audio Cue" labelPosition="left" />

                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                    <Select
                      size="xs"
                      label="Subject Style"
                      allowDeselect={false}
                      data={metadata.subjectStyles.map((s) => ({
                        value: s,
                        label: s || 'Default',
                      }))}
                      value={draft.subjectStyle}
                      onChange={(v) =>
                        v !== null && updateDraft((cur) => ({ ...cur, subjectStyle: v }))
                      }
                    />
                    <Select
                      size="xs"
                      label="Object Art"
                      allowDeselect={false}
                      data={metadata.objectKinds.map((k) => ({
                        value: k,
                        label: k || 'Ship fallback',
                      }))}
                      value={draft.objectKind}
                      onChange={(v) =>
                        v !== null && updateDraft((cur) => ({ ...cur, objectKind: v }))
                      }
                    />
                  </SimpleGrid>

                  <Textarea
                    size="xs"
                    label="Custom Subject Names (one per line, optional)"
                    minRows={2}
                    value={subjectNamesText}
                    onChange={(e) => {
                      const raw = e.currentTarget.value;
                      editorDraftRevRef.current += 1;
                      setSubjectNamesText(raw);
                      previewSeqRef.current += 1;
                      setPreviewResult(null);
                    }}
                    onBlur={() => {
                      const list = parseSubjectNames(subjectNamesText);
                      setSubjectNamesText(list.join('\n'));
                      updateDraft((cur) => ({ ...cur, subjectNames: list }));
                    }}
                  />

                  <MediaUrlPicker
                    label="Event Images (optional)"
                    kind="image"
                    allowMultiple
                    value={draft.images.join(', ')}
                    entityKey={`starship-event-img-${editorSessionId}`}
                    onChange={(val) =>
                      updateDraft((cur) => ({
                        ...cur,
                        images: val
                          .split(',')
                          .map((s) => s.trim())
                          .filter(Boolean),
                      }))
                    }
                  />

                  <DropGameSoundEditor
                    title="Event Open Cue"
                    isThemeOverride
                    soundOverride={draft.openSound}
                    onSoundOverrideChange={(next) =>
                      updateDraft((cur) => ({ ...cur, openSound: next }))
                    }
                    overrideLabel="Event Cue"
                    inheritLabel="Inherit Event-Type Default"
                    customLabel="Custom Cue"
                    muteLabel="Mute This Event"
                    fallbackInfo="Uses this event type's default cue configured in Appearance & Audio."
                    entityKey={`starship-event-cue-${editorSessionId}`}
                  />
                </Stack>
              </Tabs.Panel>

              {/* SUB-TAB 2: FLOW & CHOICES */}
              <Tabs.Panel value="flow">
                <Stack gap="md">
                  {!isGraph && !isStructural && (
                    <Paper withBorder p="sm" radius="sm">
                      <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                        <div>
                          <Text fw={700} size="sm">Flat Choice Event</Text>
                          <Text size="xs" c="dimmed">
                            This event uses single-step flat choices. Convert to a multi-step flow to add branching Vote, Automatic, and End steps.
                          </Text>
                        </div>
                        <Button
                          size="xs"
                          variant="light"
                          leftSection={<GitBranch size={13} />}
                          onClick={convertToMultiStep}
                        >
                          Convert to Multi-Step Flow
                        </Button>
                      </Group>
                      {activeChoices.length > 0 && (
                        <Select
                          mt="sm"
                          size="xs"
                          label="No-Vote Default Choice"
                          allowDeselect={false}
                          data={activeChoices.map((c) => ({
                            value: c.choiceId,
                            label: c.label || c.choiceId,
                          }))}
                          value={draft.defaultChoiceId || null}
                          onChange={(v) =>
                            v && updateDraft((cur) => ({ ...cur, defaultChoiceId: v }))
                          }
                          style={{ maxWidth: 280 }}
                        />
                      )}
                    </Paper>
                  )}
                  {isGraph && (
                    <Paper withBorder p="sm" radius="sm">
                      <Stack gap="sm">
                        <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                          <div>
                            <Text fw={700} size="sm">Event Flow Map</Text>
                            <Text size="xs" c="dimmed">
                              Click any step pill below to edit its prompt, choices, or ending. Up to {metadata.maximumTotalSteps} steps.
                            </Text>
                          </div>
                          <Group gap="xs" wrap="wrap">
                            <Select
                              size="xs"
                              allowDeselect={false}
                              data={[
                                { value: 'Vote', label: 'Vote Step' },
                                { value: 'Automatic', label: 'Automatic Step' },
                                { value: 'End', label: 'End Step' },
                              ]}
                              value={newStepType}
                              onChange={(v) => v && setNewStepType(v as StarshipEventStepType)}
                              w={140}
                            />
                            <Button
                              size="xs"
                              variant="light"
                              leftSection={<Plus size={13} />}
                              disabled={draft.steps.length >= metadata.maximumTotalSteps}
                              onClick={addStep}
                            >
                              Add Step
                            </Button>
                          </Group>
                        </Group>

                        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                          <Select
                            size="xs"
                            label="Start Step"
                            allowDeselect={false}
                            data={draft.steps.map((s) => ({
                              value: s.stepId,
                              label: `${s.stepId} (${s.type})`,
                            }))}
                            value={draft.startStepId || null}
                            onChange={(v) =>
                              v && updateDraft((cur) => ({ ...cur, startStepId: v }))
                            }
                          />
                          <NumberInput
                            size="xs"
                            label="Default Supplies Cost per Step"
                            min={0}
                            max={100}
                            allowDecimal={false}
                            value={draft.defaultStepSuppliesCost}
                            onChange={(v) =>
                              typeof v === 'number' &&
                              updateDraft((cur) => ({ ...cur, defaultStepSuppliesCost: v }))
                            }
                          />
                        </SimpleGrid>

                        {/* Visual Step Pills */}
                        <Group gap="xs" wrap="wrap">
                          {draft.steps.map((step) => {
                            const selected = step.stepId === currentStep?.stepId;
                            const isStart = draft.startStepId === step.stepId;
                            const targets =
                              step.type === 'Vote'
                                ? step.choices.map((c) => `${c.label} -> ${c.nextStepId || '?'}`).join(' | ')
                                : step.type === 'Automatic'
                                  ? `-> ${step.nextStepId || '?'}`
                                  : step.fixedOutcome || 'Resolves';
                            return (
                              <Button
                                key={step.stepId}
                                size="xs"
                                variant={selected ? 'filled' : 'outline'}
                                color={
                                  step.type === 'End'
                                    ? 'ptbSuccess'
                                    : step.type === 'Automatic'
                                      ? 'ptbInfo'
                                      : 'ptbPrimary'
                                }
                                onClick={() => {
                                  setSelectedStepId(step.stepId);
                                  setSelectedChoiceIdx(0);
                                }}
                              >
                                {isStart ? '[Start] ' : ''}
                                {step.stepId} ({step.type})
                                <Text span size="10px" ml={6} opacity={0.85}>
                                  {targets.slice(0, 36)}
                                </Text>
                              </Button>
                            );
                          })}
                        </Group>

                        {currentStep && (
                          <Paper withBorder p="sm" radius="sm">
                            <Stack gap="xs">
                              <Group justify="space-between" align="center">
                                <Text fw={700} size="xs">
                                  Step Settings: {currentStep.stepId}
                                </Text>
                                <Button
                                  size="compact-xs"
                                  variant="subtle"
                                  color="ptbError"
                                  leftSection={<Trash2 size={12} />}
                                  disabled={draft.steps.length <= 1}
                                  onClick={() => removeStep(currentStep.stepId)}
                                >
                                  Delete Step
                                </Button>
                              </Group>

                              <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                                <TextInput
                                  size="xs"
                                  label="Step ID"
                                  maxLength={40}
                                  defaultValue={currentStep.stepId}
                                  key={`step-id-${currentStep.stepId}`}
                                  onBlur={(e) => renameStep(currentStep.stepId, e.currentTarget.value)}
                                />
                                <Select
                                  size="xs"
                                  label="Step Type"
                                  allowDeselect={false}
                                  data={[
                                    { value: 'Vote', label: 'Vote' },
                                    { value: 'Automatic', label: 'Automatic' },
                                    { value: 'End', label: 'End' },
                                  ]}
                                  value={currentStep.type}
                                  onChange={(v) => {
                                    if (!v || v === currentStep.type) return;
                                    const nextType = v as StarshipEventStepType;
                                    const fallbackTarget =
                                      draft.steps.find((st) => st.stepId !== currentStep.stepId && st.type === 'End')?.stepId ??
                                      draft.steps.find((st) => st.stepId !== currentStep.stepId)?.stepId ??
                                      '';
                                    updateCurrentStep((s) => {
                                      if (nextType === 'Vote') {
                                        const choices =
                                          s.choices.length >= 2
                                            ? s.choices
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
                                                  nextStepId: fallbackTarget,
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
                                                  nextStepId: fallbackTarget,
                                                },
                                              ];
                                        return {
                                          ...s,
                                          type: 'Vote',
                                          choices,
                                          defaultChoiceId: s.defaultChoiceId || choices[0].choiceId,
                                          nextStepId: null,
                                          fixedOutcome: null,
                                          targetRoute: null,
                                          completesVoyageEarly: false,
                                        };
                                      }
                                      if (nextType === 'Automatic') {
                                        return {
                                          ...s,
                                          type: 'Automatic',
                                          choices: [],
                                          defaultChoiceId: '',
                                          nextStepId: s.nextStepId || fallbackTarget,
                                          fixedOutcome: null,
                                          targetRoute: null,
                                          completesVoyageEarly: false,
                                        };
                                      }
                                      return {
                                        ...s,
                                        type: 'End',
                                        choices: [],
                                        defaultChoiceId: '',
                                        nextStepId: null,
                                      };
                                    });
                                    setSelectedChoiceIdx(0);
                                  }}
                                />
                                <NumberInput
                                  size="xs"
                                  label="Supplies Cost Override"
                                  placeholder="Inherit default"
                                  min={0}
                                  max={100}
                                  allowDecimal={false}
                                  value={currentStep.suppliesCostOverride ?? ''}
                                  onChange={(v) =>
                                    updateCurrentStep((s) => ({
                                      ...s,
                                      suppliesCostOverride: typeof v === 'number' ? v : null,
                                    }))
                                  }
                                />
                              </SimpleGrid>

                              <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                                <Textarea
                                  size="xs"
                                  label="Step Prompt"
                                  minRows={2}
                                  maxLength={1000}
                                  value={currentStep.prompt}
                                  onChange={(e) => {
                                    const val = e.currentTarget.value;
                                    updateCurrentStep((s) => ({ ...s, prompt: val }));
                                  }}
                                />
                                <Textarea
                                  size="xs"
                                  label="Step Narrative (optional)"
                                  minRows={2}
                                  maxLength={1000}
                                  value={currentStep.narrative ?? ''}
                                  onChange={(e) => {
                                    const val = e.currentTarget.value;
                                    updateCurrentStep((s) => ({ ...s, narrative: val }));
                                  }}
                                />
                              </SimpleGrid>

                              {currentStep.type === 'Vote' && (
                                <Select
                                  size="xs"
                                  label="No-Vote Default Choice"
                                  allowDeselect={false}
                                  data={currentStep.choices.map((c) => ({
                                    value: c.choiceId,
                                    label: c.label || c.choiceId,
                                  }))}
                                  value={currentStep.defaultChoiceId || null}
                                  onChange={(v) =>
                                    v && updateCurrentStep((s) => ({ ...s, defaultChoiceId: v }))
                                  }
                                  style={{ maxWidth: 280 }}
                                />
                              )}

                              {currentStep.type === 'Automatic' && (
                                <Select
                                  size="xs"
                                  label="Next Step"
                                  allowDeselect={false}
                                  data={draft.steps
                                    .filter((s) => s.stepId !== currentStep.stepId)
                                    .map((s) => ({
                                      value: s.stepId,
                                      label: `${s.stepId} (${s.type})`,
                                    }))}
                                  value={currentStep.nextStepId || null}
                                  onChange={(v) =>
                                    v && updateCurrentStep((s) => ({ ...s, nextStepId: v }))
                                  }
                                  style={{ maxWidth: 280 }}
                                />
                              )}

                              {currentStep.type === 'End' && (
                                <Stack gap="xs">
                                  <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                                    <Select
                                      size="xs"
                                      label="Fixed Outcome"
                                      allowDeselect={false}
                                      data={[
                                        { value: '', label: 'Roll normally' },
                                        ...metadata.allOutcomes.map((o) => ({ value: o, label: o })),
                                      ]}
                                      value={currentStep.fixedOutcome ?? ''}
                                      onChange={(v) =>
                                        updateCurrentStep((s) => ({
                                          ...s,
                                          fixedOutcome: v || null,
                                        }))
                                      }
                                    />
                                    <NumberInput
                                      size="xs"
                                      label="Reward Multiplier Override (%)"
                                      placeholder="Accumulated"
                                      min={0}
                                      max={500}
                                      allowDecimal={false}
                                      value={currentStep.rewardMultiplierOverridePercent ?? ''}
                                      onChange={(v) =>
                                        updateCurrentStep((s) => ({
                                          ...s,
                                          rewardMultiplierOverridePercent:
                                            typeof v === 'number' ? v : null,
                                        }))
                                      }
                                    />
                                    <NumberInput
                                      size="xs"
                                      label="Loss Multiplier Override (%)"
                                      placeholder="Accumulated"
                                      min={0}
                                      max={500}
                                      allowDecimal={false}
                                      value={currentStep.riskMultiplierOverridePercent ?? ''}
                                      onChange={(v) =>
                                        updateCurrentStep((s) => ({
                                          ...s,
                                          riskMultiplierOverridePercent:
                                            typeof v === 'number' ? v : null,
                                        }))
                                      }
                                    />
                                  </SimpleGrid>

                                  <Group gap="md" align="flex-end" wrap="wrap">
                                    <Select
                                      size="xs"
                                      label="Transition to Route"
                                      allowDeselect={false}
                                      data={[
                                        { value: '', label: 'Keep current route' },
                                        ...allRoutes.map((r) => ({ value: r, label: r })),
                                      ]}
                                      value={currentStep.targetRoute ?? ''}
                                      onChange={(v) =>
                                        updateCurrentStep((s) => ({ ...s, targetRoute: v || null }))
                                      }
                                      style={{ minWidth: 200 }}
                                    />
                                    <Checkbox
                                      size="xs"
                                      label="Completes Voyage Early (Shortcut Home)"
                                      checked={currentStep.completesVoyageEarly}
                                      onChange={(e) => {
                                        const checked = e.currentTarget.checked;
                                        updateCurrentStep((s) => ({
                                          ...s,
                                          completesVoyageEarly: checked,
                                        }));
                                      }}
                                    />
                                  </Group>

                                  <StarshipShipEffectEditor
                                    label="End Step Ship Effect"
                                    value={currentStep.shipEffectOverride}
                                    onChange={(eff) =>
                                      updateCurrentStep((s) => ({ ...s, shipEffectOverride: eff }))
                                    }
                                  />
                                  <StarshipShipUpgradeEditor
                                    label="at This Ending"
                                    value={currentStep.grantedUpgrade}
                                    onChange={(upg) =>
                                      updateCurrentStep((s) => ({ ...s, grantedUpgrade: upg }))
                                    }
                                  />
                                </Stack>
                              )}
                            </Stack>
                          </Paper>
                        )}
                      </Stack>
                    </Paper>
                  )}

                  {/* Choices Table & Inline Choice Editor */}
                  {(!isGraph || currentStep?.type === 'Vote') && (
                    <Stack gap="sm">
                      <Group justify="space-between" align="center">
                        <Text fw={700} size="sm">
                          Choices{isGraph && currentStep ? ` in "${currentStep.stepId}"` : ''}
                        </Text>
                        {!isStructural && (
                          <Button
                            size="xs"
                            variant="light"
                            leftSection={<Plus size={13} />}
                            disabled={activeChoices.length >= metadata.maximumChoices}
                            onClick={addChoice}
                          >
                            Add Choice
                          </Button>
                        )}
                      </Group>

                      <Table.ScrollContainer minWidth={560}>
                        <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                          <Table.Thead>
                            <Table.Tr>
                              {!isStructural && <Table.Th w={30} />}
                              <Table.Th w={36}>#</Table.Th>
                              <Table.Th>Choice</Table.Th>
                              <Table.Th>Effects & Target</Table.Th>
                              <Table.Th ta="right" w={120}>Actions</Table.Th>
                            </Table.Tr>
                          </Table.Thead>
                          <Table.Tbody>
                            {activeChoices.map((choice, idx) => {
                              const isDef = isGraph
                                ? currentStep?.defaultChoiceId === choice.choiceId
                                : draft.defaultChoiceId === choice.choiceId;
                              const isSel = idx === selectedChoiceIdx;
                              return (
                                <Table.Tr
                                  key={`${choice.choiceId}-${idx}`}
                                  {...choiceDrag.getItemProps(idx)}
                                  style={
                                    isSel
                                      ? {
                                          backgroundColor:
                                            'color-mix(in srgb, var(--ptb-primary) 12%, transparent)',
                                        }
                                      : undefined
                                  }
                                >
                                  {!isStructural && (
                                    <Table.Td>
                                      <span
                                        {...choiceDrag.getHandleProps(idx)}
                                        style={{ cursor: 'grab', display: 'inline-flex' }}
                                      >
                                        <GripVertical size={14} />
                                      </span>
                                    </Table.Td>
                                  )}
                                  <Table.Td>{idx + 1}</Table.Td>
                                  <Table.Td>
                                    <Group gap={6}>
                                      <Text size="xs" fw={600}>{choice.label}</Text>
                                      {isDef && (
                                        <Badge size="xs" variant="light" color="ptbPrimary">
                                          default
                                        </Badge>
                                      )}
                                    </Group>
                                  </Table.Td>
                                  <Table.Td>
                                    <Group gap={6} wrap="wrap">
                                      <Text size="xs" c="dimmed">{describeChoiceQuick(choice)}</Text>
                                      {isGraph && choice.nextStepId && (
                                        <Badge
                                          size="xs"
                                          variant="outline"
                                          leftSection={<ArrowRight size={10} />}
                                        >
                                          {choice.nextStepId}
                                        </Badge>
                                      )}
                                    </Group>
                                  </Table.Td>
                                  <Table.Td ta="right">
                                    <Group gap={4} justify="flex-end" wrap="nowrap">
                                      <ActionIcon
                                        size="sm"
                                        variant={isSel ? 'filled' : 'subtle'}
                                        aria-label={`Edit choice ${idx + 1}`}
                                        onClick={() => setSelectedChoiceIdx(idx)}
                                      >
                                        <Edit size={13} />
                                      </ActionIcon>
                                      {!isStructural && (
                                        <>
                                          <ActionIcon
                                            size="sm"
                                            variant="subtle"
                                            disabled={idx === 0}
                                            aria-label="Move choice up"
                                            onClick={() => {
                                              const next = [...activeChoices];
                                              [next[idx - 1], next[idx]] = [next[idx], next[idx - 1]];
                                              setActiveChoices(next);
                                              setSelectedChoiceIdx(idx - 1);
                                            }}
                                          >
                                            <ArrowUp size={13} />
                                          </ActionIcon>
                                          <ActionIcon
                                            size="sm"
                                            variant="subtle"
                                            disabled={idx === activeChoices.length - 1}
                                            aria-label="Move choice down"
                                            onClick={() => {
                                              const next = [...activeChoices];
                                              [next[idx + 1], next[idx]] = [next[idx], next[idx + 1]];
                                              setActiveChoices(next);
                                              setSelectedChoiceIdx(idx + 1);
                                            }}
                                          >
                                            <ArrowDown size={13} />
                                          </ActionIcon>
                                          <ActionIcon
                                            size="sm"
                                            variant="subtle"
                                            color="ptbError"
                                            disabled={activeChoices.length <= 2}
                                            aria-label="Remove choice"
                                            onClick={() => {
                                              const removed = activeChoices[idx];
                                              const nextList = activeChoices.filter((_, i) => i !== idx);
                                              if (isGraph && currentStep) {
                                                updateCurrentStep((step) => ({
                                                  ...step,
                                                  choices: nextList,
                                                  defaultChoiceId:
                                                    step.defaultChoiceId === removed?.choiceId
                                                      ? nextList[0]?.choiceId ?? ''
                                                      : step.defaultChoiceId,
                                                }));
                                              } else {
                                                updateDraft((cur) => ({
                                                  ...cur,
                                                  choices: nextList,
                                                  defaultChoiceId:
                                                    cur.defaultChoiceId === removed?.choiceId
                                                      ? nextList[0]?.choiceId ?? ''
                                                      : cur.defaultChoiceId,
                                                }));
                                              }
                                              setSelectedChoiceIdx((prev) =>
                                                prev > idx
                                                  ? prev - 1
                                                  : Math.min(prev, Math.max(0, nextList.length - 1)),
                                              );
                                            }}
                                          >
                                            <Trash2 size={13} />
                                          </ActionIcon>
                                        </>
                                      )}
                                    </Group>
                                  </Table.Td>
                                </Table.Tr>
                              );
                            })}
                          </Table.Tbody>
                        </Table>
                      </Table.ScrollContainer>

                      {selectedChoice && (
                        <Paper withBorder p="sm" radius="sm">
                          <Stack gap="sm">
                            <Text fw={700} size="xs">
                              Editing Choice #{selectedChoiceIdx + 1}: {selectedChoice.label}
                            </Text>
                            <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                              <TextInput
                                size="xs"
                                label="Choice ID"
                                disabled={isStructural}
                                maxLength={40}
                                value={selectedChoice.choiceId}
                                onChange={(e) => {
                                  const nextId = e.currentTarget.value;
                                  const prevId = selectedChoice.choiceId;
                                  if (isGraph && currentStep) {
                                    updateCurrentStep((step) => ({
                                      ...step,
                                      choices: step.choices.map((c, i) =>
                                        i === selectedChoiceIdx ? { ...c, choiceId: nextId } : c,
                                      ),
                                      defaultChoiceId:
                                        step.defaultChoiceId === prevId ? nextId : step.defaultChoiceId,
                                    }));
                                  } else {
                                    updateDraft((cur) => ({
                                      ...cur,
                                      choices: cur.choices.map((c, i) =>
                                        i === selectedChoiceIdx ? { ...c, choiceId: nextId } : c,
                                      ),
                                      defaultChoiceId:
                                        cur.defaultChoiceId === prevId ? nextId : cur.defaultChoiceId,
                                    }));
                                  }
                                }}
                              />
                              <TextInput
                                size="xs"
                                label="Choice Label"
                                maxLength={80}
                                value={selectedChoice.label}
                                onChange={(e) =>
                                  updateSelectedChoice({ label: e.currentTarget.value })
                                }
                              />
                              {isGraph && (
                                <Select
                                  size="xs"
                                  label="Next Step"
                                  allowDeselect={false}
                                  data={draft.steps
                                    .filter((s) => s.stepId !== currentStep?.stepId)
                                    .map((s) => ({
                                      value: s.stepId,
                                      label: `${s.stepId} (${s.type})`,
                                    }))}
                                  value={selectedChoice.nextStepId || null}
                                  onChange={(v) => updateSelectedChoice({ nextStepId: v })}
                                />
                              )}
                            </SimpleGrid>

                            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                              <Textarea
                                size="xs"
                                label="Choice Story"
                                minRows={2}
                                maxLength={1000}
                                value={selectedChoice.story}
                                onChange={(e) =>
                                  updateSelectedChoice({ story: e.currentTarget.value })
                                }
                              />
                              <TextInput
                                size="xs"
                                label="Choice Hint (shown to voters)"
                                maxLength={160}
                                value={selectedChoice.hint}
                                onChange={(e) =>
                                  updateSelectedChoice({ hint: e.currentTarget.value })
                                }
                              />
                            </SimpleGrid>

                            {!isStructural && (
                              <>
                                <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="xs">
                                  <NumberInput
                                    size="xs"
                                    label="Success Modifier (%)"
                                    min={-50}
                                    max={50}
                                    allowDecimal={false}
                                    value={selectedChoice.successChanceModifierPercent}
                                    onChange={(v) =>
                                      typeof v === 'number' &&
                                      updateSelectedChoice({ successChanceModifierPercent: v })
                                    }
                                  />
                                  <NumberInput
                                    size="xs"
                                    label="Reward Multiplier (%)"
                                    min={10}
                                    max={300}
                                    allowDecimal={false}
                                    value={selectedChoice.rewardMultiplierPercent}
                                    onChange={(v) =>
                                      typeof v === 'number' &&
                                      updateSelectedChoice({ rewardMultiplierPercent: v })
                                    }
                                  />
                                  <NumberInput
                                    size="xs"
                                    label="Loss Multiplier (%)"
                                    min={0}
                                    max={300}
                                    allowDecimal={false}
                                    value={selectedChoice.riskMultiplierPercent}
                                    onChange={(v) =>
                                      typeof v === 'number' &&
                                      updateSelectedChoice({ riskMultiplierPercent: v })
                                    }
                                  />
                                </SimpleGrid>

                                <Group gap="md" wrap="wrap">
                                  <Checkbox
                                    size="xs"
                                    label="Reveals Rarity"
                                    checked={selectedChoice.revealsRarity}
                                    onChange={(e) =>
                                      updateSelectedChoice({
                                        revealsRarity: e.currentTarget.checked,
                                      })
                                    }
                                  />
                                  <Checkbox
                                    size="xs"
                                    label="Ends Without Reward"
                                    checked={selectedChoice.endsWithoutReward}
                                    onChange={(e) =>
                                      updateSelectedChoice({
                                        endsWithoutReward: e.currentTarget.checked,
                                      })
                                    }
                                  />
                                  {!isGraph && (
                                    <Checkbox
                                      size="xs"
                                      label="Continues Event"
                                      checked={selectedChoice.continuesEvent}
                                      onChange={(e) =>
                                        updateSelectedChoice({
                                          continuesEvent: e.currentTarget.checked,
                                        })
                                      }
                                    />
                                  )}
                                </Group>

                                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                                  <Select
                                    size="xs"
                                    label="Target Route (optional)"
                                    allowDeselect={false}
                                    data={[
                                      { value: '', label: 'Keep current route' },
                                      ...allRoutes.map((r) => ({ value: r, label: r })),
                                    ]}
                                    value={selectedChoice.targetRoute ?? ''}
                                    onChange={(v) =>
                                      updateSelectedChoice({ targetRoute: v || null })
                                    }
                                  />
                                  {!isGraph && (
                                    <TextInput
                                      size="xs"
                                      label="Granted Flag (legacy)"
                                      maxLength={40}
                                      value={selectedChoice.grantsFlag}
                                      onChange={(e) =>
                                        updateSelectedChoice({ grantsFlag: e.currentTarget.value })
                                      }
                                    />
                                  )}
                                </SimpleGrid>

                                <StarshipShipEffectEditor
                                  label="Choice Ship Effect"
                                  allowCost
                                  value={selectedChoice.shipEffect}
                                  onChange={(eff) => updateSelectedChoice({ shipEffect: eff })}
                                />
                                <StarshipShipUpgradeEditor
                                  label="When Chosen"
                                  value={selectedChoice.grantedUpgrade}
                                  onChange={(upg) => updateSelectedChoice({ grantedUpgrade: upg })}
                                />
                              </>
                            )}
                          </Stack>
                        </Paper>
                      )}
                    </Stack>
                  )}
                </Stack>
              </Tabs.Panel>

              {/* SUB-TAB 3: STORIES & LOOT WORDING */}
              <Tabs.Panel value="stories">
                <Stack gap="sm">
                  <Paper withBorder p="xs" radius="sm">
                    <Group gap={6} wrap="wrap">
                      <Text size="xs" fw={600}>Story Tokens:</Text>
                      {STARSHIP_STORY_TOKENS.map((t) => (
                        <Tooltip key={t.token} label={t.help}>
                          <Badge size="xs" variant="light" ff="monospace">
                            {t.token}
                          </Badge>
                        </Tooltip>
                      ))}
                    </Group>
                  </Paper>

                  <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                    <Textarea
                      label="Success Story"
                      minRows={3}
                      maxLength={1000}
                      value={draft.successStory}
                      onChange={(e) => {
                        const val = e.currentTarget.value;
                        updateDraft((cur) => ({ ...cur, successStory: val }));
                      }}
                    />
                    <Textarea
                      label="Failure Story"
                      minRows={3}
                      maxLength={1000}
                      value={draft.failureStory}
                      onChange={(e) => {
                        const val = e.currentTarget.value;
                        updateDraft((cur) => ({ ...cur, failureStory: val }));
                      }}
                    />
                  </SimpleGrid>

                  <Accordion variant="separated">
                    <Accordion.Item value="graduated">
                      <Accordion.Control>
                        <Text size="xs" fw={600}>
                          Optional Graduated Outcome Stories (Crit Success / Partial / Neutral / Crit Failure)
                        </Text>
                      </Accordion.Control>
                      <Accordion.Panel>
                        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                          <Textarea
                            size="xs"
                            label="Critical Success Story"
                            minRows={2}
                            maxLength={1000}
                            value={draft.criticalSuccessStory ?? ''}
                            onChange={(e) => {
                              const val = e.currentTarget.value;
                              updateDraft((cur) => ({ ...cur, criticalSuccessStory: val }));
                            }}
                          />
                          <Textarea
                            size="xs"
                            label="Partial Success Story"
                            minRows={2}
                            maxLength={1000}
                            value={draft.partialSuccessStory ?? ''}
                            onChange={(e) => {
                              const val = e.currentTarget.value;
                              updateDraft((cur) => ({ ...cur, partialSuccessStory: val }));
                            }}
                          />
                          <Textarea
                            size="xs"
                            label="Neutral Story"
                            minRows={2}
                            maxLength={1000}
                            value={draft.neutralStory ?? ''}
                            onChange={(e) => {
                              const val = e.currentTarget.value;
                              updateDraft((cur) => ({ ...cur, neutralStory: val }));
                            }}
                          />
                          <Textarea
                            size="xs"
                            label="Critical Failure Story"
                            minRows={2}
                            maxLength={1000}
                            value={draft.criticalFailureStory ?? ''}
                            onChange={(e) => {
                              const val = e.currentTarget.value;
                              updateDraft((cur) => ({ ...cur, criticalFailureStory: val }));
                            }}
                          />
                        </SimpleGrid>
                      </Accordion.Panel>
                    </Accordion.Item>
                  </Accordion>

                  {effectiveProfile && effectiveProfile.tiers.length > 0 && (
                    <>
                      <Divider label="Loot Wording by Rarity Tier ({loot})" labelPosition="left" />
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="xs">
                        {effectiveProfile.tiers.map((tier) => (
                          <TextInput
                            key={tier.id || tier.name}
                            size="xs"
                            label={`${tier.name} Loot Wording`}
                            maxLength={160}
                            value={draft.lootByTier?.[tier.name] ?? ''}
                            onChange={(e) => {
                              const val = e.currentTarget.value;
                              updateDraft((cur) => ({
                                ...cur,
                                lootByTier: { ...(cur.lootByTier ?? {}), [tier.name]: val },
                              }));
                            }}
                          />
                        ))}
                      </SimpleGrid>
                    </>
                  )}
                </Stack>
              </Tabs.Panel>

              {/* SUB-TAB 4: REWARDS & SHIP EFFECTS */}
              {!isStructural && (
                <Tabs.Panel value="rewards">
                  <Stack gap="md">
                    <Group align="flex-end" gap="sm" wrap="wrap">
                      <Select
                        size="xs"
                        label="Reward Profile"
                        allowDeselect={false}
                        data={[
                          { value: '', label: 'No rewards' },
                          ...settings.rewardProfiles.map((p) => ({ value: p.id, label: p.name })),
                          ...(ownedProfile
                            ? [{ value: ownedProfile.id, label: `${ownedProfile.name} (new)` }]
                            : []),
                        ]}
                        value={draft.rewardProfileId ?? ''}
                        onChange={(v) =>
                          updateDraft((cur) => ({ ...cur, rewardProfileId: v ?? '' }))
                        }
                        style={{ flex: 1, minWidth: 220 }}
                      />
                      <Button
                        size="xs"
                        variant="light"
                        leftSection={<Plus size={13} />}
                        disabled={Boolean(ownedProfile)}
                        onClick={() => {
                          const suffix = Date.now().toString(36);
                          const slugBudget = Math.max(1, 80 - 6 - suffix.length - 1);
                          const safeSlug = (draft.eventType || 'event')
                            .slice(0, slugBudget)
                            .replace(/-+$/, '');
                          const nameBudget = 80 - ' Rewards'.length;
                          const safeTitle = (draft.title.trim() || 'Event').slice(0, nameBudget);
                          const created: StarshipRewardProfileDto = {
                            id: `event-${safeSlug || 'custom'}-${suffix}`,
                            name: `${safeTitle} Rewards`,
                            eventType: '',
                            enabled: true,
                            successChancePercent: 70,
                            tiers: [
                              {
                                id: 'common',
                                name: 'Common',
                                weight: 1,
                                color: '#2ec4b6',
                                enabled: true,
                                rewards: [],
                                actions: [],
                              },
                            ],
                            failureActions: [],
                            caps: [],
                            lossRules: [],
                          };
                          setOwnedProfile(created);
                          updateDraft((cur) => ({ ...cur, rewardProfileId: created.id }));
                        }}
                      >
                        Create Event Reward Profile
                      </Button>
                    </Group>

                    {activeOwnedProfile && (
                      <Paper withBorder p="sm" radius="sm">
                        <StarshipRewardProfileEditor
                          profile={activeOwnedProfile}
                          pointTypes={pointTypes}
                          actions={actions}
                          onChange={(next) => {
                            editorDraftRevRef.current += 1;
                            previewSeqRef.current += 1;
                            setOwnedProfile(next);
                            setPreviewResult(null);
                          }}
                        />
                      </Paper>
                    )}

                    <Divider label="Optional Odds Overrides (leave blank to inherit)" labelPosition="left" />
                    <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="xs">
                      <NumberInput
                        size="xs"
                        label="Success Chance (%)"
                        placeholder="Default"
                        min={0}
                        max={100}
                        allowDecimal={false}
                        value={draft.successChancePercent ?? ''}
                        onChange={(v) =>
                          updateDraft((cur) => ({
                            ...cur,
                            successChancePercent: typeof v === 'number' ? v : null,
                          }))
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="Crit Success Share (%)"
                        placeholder="Ship default"
                        min={0}
                        max={100}
                        allowDecimal={false}
                        value={draft.criticalSuccessSharePercent ?? ''}
                        onChange={(v) =>
                          updateDraft((cur) => ({
                            ...cur,
                            criticalSuccessSharePercent: typeof v === 'number' ? v : null,
                          }))
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="Partial Success Band (pp)"
                        placeholder="Ship default"
                        min={0}
                        max={100}
                        allowDecimal={false}
                        value={draft.partialSuccessBandPercent ?? ''}
                        onChange={(v) =>
                          updateDraft((cur) => ({
                            ...cur,
                            partialSuccessBandPercent: typeof v === 'number' ? v : null,
                          }))
                        }
                      />
                      <NumberInput
                        size="xs"
                        label="Crit Failure Share (%)"
                        placeholder="Ship default"
                        min={0}
                        max={100}
                        allowDecimal={false}
                        value={draft.criticalFailureSharePercent ?? ''}
                        onChange={(v) =>
                          updateDraft((cur) => ({
                            ...cur,
                            criticalFailureSharePercent: typeof v === 'number' ? v : null,
                          }))
                        }
                      />
                    </SimpleGrid>

                    <Divider label="Immediate Ship Resource Changes (One-Time Hull & Supplies)" labelPosition="left" />
                    <Stack gap="xs">
                      <StarshipShipEffectEditor
                        label="Success Ship Effect"
                        value={draft.shipSuccessEffect}
                        onChange={(eff) => updateDraft((cur) => ({ ...cur, shipSuccessEffect: eff }))}
                      />
                      <StarshipShipEffectEditor
                        label="Failure Ship Effect"
                        value={draft.shipFailureEffect}
                        fallback={metadata.defaultShipFailureEffects[draft.eventType]}
                        onChange={(eff) => updateDraft((cur) => ({ ...cur, shipFailureEffect: eff }))}
                      />
                      <Accordion variant="separated">
                        <Accordion.Item value="grad-effects">
                          <Accordion.Control>
                            <Text size="xs" fw={600}>
                              Graduated Outcome Ship Effects (Crit Success / Partial / Crit Failure)
                            </Text>
                          </Accordion.Control>
                          <Accordion.Panel>
                            <Stack gap="xs">
                              <StarshipShipEffectEditor
                                label="Critical Success Ship Effect"
                                value={draft.shipCriticalSuccessEffect}
                                onChange={(eff) =>
                                  updateDraft((cur) => ({ ...cur, shipCriticalSuccessEffect: eff }))
                                }
                              />
                              <StarshipShipEffectEditor
                                label="Partial Success Ship Effect"
                                value={draft.shipPartialSuccessEffect}
                                onChange={(eff) =>
                                  updateDraft((cur) => ({ ...cur, shipPartialSuccessEffect: eff }))
                                }
                              />
                              <StarshipShipEffectEditor
                                label="Critical Failure Ship Effect"
                                value={draft.shipCriticalFailureEffect}
                                onChange={(eff) =>
                                  updateDraft((cur) => ({ ...cur, shipCriticalFailureEffect: eff }))
                                }
                              />
                            </Stack>
                          </Accordion.Panel>
                        </Accordion.Item>
                      </Accordion>
                    </Stack>

                    <Divider label="Persistent Voyage Ship Upgrade" labelPosition="left" />
                    <StarshipShipUpgradeEditor
                      label="on Critical Success"
                      value={draft.criticalSuccessUpgrade}
                      onChange={(upg) =>
                        updateDraft((cur) => ({ ...cur, criticalSuccessUpgrade: upg }))
                      }
                    />
                  </Stack>
                </Tabs.Panel>
              )}

              {/* SUB-TAB 5: VALIDATE & PREVIEW */}
              <Tabs.Panel value="preview">
                <Stack gap="sm">
                  <Group align="flex-end" gap="sm">
                    <NumberInput
                      size="xs"
                      label="Sample Seed"
                      min={-2147483648}
                      max={2147483647}
                      allowDecimal={false}
                      value={sampleSeed}
                      onChange={(v) => {
                        if (typeof v === 'number') {
                          previewSeqRef.current += 1;
                          setSampleSeed(v);
                          setPreviewResult(null);
                        }
                      }}
                      w={140}
                    />
                    <Button
                      size="xs"
                      leftSection={<Eye size={14} />}
                      loading={previewMutation.isPending}
                      disabled={previewMutation.isPending}
                      onClick={triggerPreview}
                    >
                      Validate & Preview Event
                    </Button>
                  </Group>

                  {previewResult && previewResult.valid && (
                    <Stack gap="sm">
                      <Alert color="ptbSuccess" icon={<Check size={15} />} py="xs">
                        Event configuration is valid!
                        {previewResult.shipSummary ? ` (${previewResult.shipSummary})` : ''}
                      </Alert>
                      <Paper withBorder p="sm" radius="sm">
                        <Text fw={700} size="sm">{previewResult.renderedTitle}</Text>
                        <Text size="xs" mt={4}>{previewResult.renderedDescription}</Text>
                        {previewResult.sampleSuccessStory && (
                          <Text size="xs" c="ptbSuccess" mt={6}>
                            <b>On Success:</b> {previewResult.sampleSuccessStory}
                          </Text>
                        )}
                        {previewResult.sampleFailureStory && (
                          <Text size="xs" c="ptbWarning" mt={2}>
                            <b>On Failure:</b> {previewResult.sampleFailureStory}
                          </Text>
                        )}
                      </Paper>

                      {previewResult.reachablePaths.length > 0 && (
                        <Paper withBorder p="sm" radius="sm">
                          <Text fw={600} size="xs" mb={6}>
                            Reachable Paths ({previewResult.reachablePaths.length})
                          </Text>
                          <Stack gap={4}>
                            {previewResult.reachablePaths.map((p, i) => (
                              <Text key={`rp-${i}`} size="xs" ff="monospace">
                                {p}
                              </Text>
                            ))}
                          </Stack>
                        </Paper>
                      )}

                      {previewResult.choices.length > 0 && (
                        <Table striped verticalSpacing={4} className="ptb-table">
                          <Table.Thead>
                            <Table.Tr>
                              <Table.Th>Step</Table.Th>
                              <Table.Th>Option</Table.Th>
                              <Table.Th>Effect</Table.Th>
                              <Table.Th>Story</Table.Th>
                            </Table.Tr>
                          </Table.Thead>
                          <Table.Tbody>
                            {previewResult.choices.map((c, idx) => (
                              <Table.Tr key={`pc-${idx}`}>
                                <Table.Td><Text size="xs">{c.stepId}</Text></Table.Td>
                                <Table.Td>
                                  <Text size="xs" fw={c.isDefault ? 700 : 400}>
                                    {c.label}{c.isDefault ? ' (default)' : ''}
                                  </Text>
                                </Table.Td>
                                <Table.Td>
                                  <Text size="xs" c="dimmed">
                                    {c.effect}{c.nextStepId ? ` -> ${c.nextStepId}` : ''}
                                  </Text>
                                </Table.Td>
                                <Table.Td><Text size="xs">{c.story}</Text></Table.Td>
                              </Table.Tr>
                            ))}
                          </Table.Tbody>
                        </Table>
                      )}
                    </Stack>
                  )}
                </Stack>
              </Tabs.Panel>
            </Tabs>
          </Stack>
        )}
      </Modal>

      {/* Guided Starter Template Picker Modal */}
      <Modal
        opened={templateModalOpen}
        onClose={() => setTemplateModalOpen(false)}
        title="Create New Starship Event"
        size="xl"
        centered
      >
        <Stack gap="md">
          <Text size="sm" c="dimmed">
            Pick a guided starter template to pre-wire steps, choices, ship effects, and sample stories, or start by cloning any existing event in your catalog.
          </Text>
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            <Paper withBorder p="sm" radius="sm" className="ptb-surface">
              <Stack gap="xs" justify="space-between" h="100%">
                <div>
                  <Group justify="space-between" mb={4} wrap="wrap" gap={4}>
                    <Text fw={700} size="sm">Blank Event (From Scratch)</Text>
                    <Badge size="xs" variant="light" color="gray">Advanced</Badge>
                  </Group>
                  <Text size="xs" c="dimmed" mb={6}>
                    Empty event with no pre-filled steps, choices, stories, or loot tiers. Full manual control for experienced authors.
                  </Text>
                  <Group gap={4} wrap="wrap">
                    <Badge size="xs" variant="outline" color="gray">Empty canvas</Badge>
                    <Badge size="xs" variant="outline" color="gray">Custom steps or legacy choices</Badge>
                  </Group>
                </div>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<Plus size={13} />}
                  onClick={openBlankEvent}
                >
                  Create Blank Event
                </Button>
              </Stack>
            </Paper>
            {STARSHIP_EVENT_TEMPLATES.map((tpl) => (
              <Paper key={tpl.id} withBorder p="sm" radius="sm" className="ptb-surface">
                <Stack gap="xs" justify="space-between" h="100%">
                  <div>
                    <Group justify="space-between" mb={4} wrap="wrap" gap={4}>
                      <Text fw={700} size="sm">{tpl.name}</Text>
                      <Badge size="xs" variant="light">{tpl.badge}</Badge>
                    </Group>
                    <Text size="xs" c="dimmed" mb={6}>{tpl.summary}</Text>
                    <Group gap={4} wrap="wrap">
                      {tpl.features.map((feat) => (
                        <Badge key={feat} size="xs" variant="outline" color="gray">
                          {feat}
                        </Badge>
                      ))}
                    </Group>
                  </div>
                  <Button
                    size="xs"
                    variant="light"
                    leftSection={<Sparkles size={13} />}
                    onClick={() => openTemplate(tpl)}
                  >
                    Use Template
                  </Button>
                </Stack>
              </Paper>
            ))}
          </SimpleGrid>

          {settings.eventCatalog.filter((e) => !structuralSet.has(e.eventType.toLowerCase())).length > 0 && (
            <>
              <Divider label="Or Clone an Existing Event as Your Starting Point" labelPosition="left" />
              <Group gap="xs" wrap="wrap">
                {settings.eventCatalog
                  .filter((e) => !structuralSet.has(e.eventType.toLowerCase()))
                  .map((ev) => (
                    <Button
                      key={ev.eventType}
                      size="compact-xs"
                      variant="outline"
                      leftSection={<Copy size={12} />}
                      onClick={() => {
                        duplicateEvent(ev);
                        setTemplateModalOpen(false);
                      }}
                    >
                      {ev.title}
                    </Button>
                  ))}
              </Group>
            </>
          )}
        </Stack>
      </Modal>

      {/* Import JSON Modal */}
      <Modal
        opened={importModalOpen}
        onClose={() => {
          if (!importMutation.isPending) setImportModalOpen(false);
        }}
        closeOnClickOutside={!importMutation.isPending}
        closeOnEscape={!importMutation.isPending}
        withCloseButton={!importMutation.isPending}
        title="Import Starship Events (JSON)"
        size="lg"
        centered
      >
        <Stack gap="sm">
          <Text size="xs" c="dimmed">
            Paste exported single-event JSON or a catalog JSON export (up to 256 KiB per import; split larger catalogs into batches).
          </Text>
          <Textarea
            minRows={8}
            placeholder='{ "events": [ ... ] }'
            value={importJson}
            onChange={(e) => setImportJson(e.currentTarget.value)}
            styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }}
          />
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={importMutation.isPending}
              onClick={() => setImportModalOpen(false)}
            >
              Cancel
            </Button>
            <Button
              leftSection={<Upload size={14} />}
              loading={importMutation.isPending}
              disabled={!importJson.trim() || catalogBusy}
              onClick={() => {
                if (catalogBusy) return;
                const byteLength = new TextEncoder().encode(importJson).length;
                if (byteLength > 262144) {
                  notifications.show({
                    color: 'ptbError',
                    message: `Import payload is ${Math.ceil(byteLength / 1024)} KiB, which exceeds the 256 KiB limit. Split the catalog into smaller batches.`,
                  });
                  return;
                }
                const token = onBeginMutation();
                importMutation.mutate({ json: importJson, token });
              }}
            >
              Import Events
            </Button>
          </Group>
        </Stack>
      </Modal>

      {/* Delete Event Confirm Modal */}
      <Modal
        opened={Boolean(deleteTarget)}
        onClose={() => {
          if (!deleteMutation.isPending) setDeleteTarget(null);
        }}
        closeOnClickOutside={!deleteMutation.isPending}
        closeOnEscape={!deleteMutation.isPending}
        withCloseButton={!deleteMutation.isPending}
        title="Delete Custom Event"
        centered
        size="sm"
      >
        <Stack gap="md">
          <Text size="sm">
            Delete custom event <b>{deleteTarget}</b>? This cannot be undone.
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={deleteMutation.isPending}
              onClick={() => setDeleteTarget(null)}
            >
              Cancel
            </Button>
            <Button
              color="ptbError"
              loading={deleteMutation.isPending}
              disabled={catalogBusy}
              onClick={() => {
                if (!deleteTarget || catalogBusy) return;
                const token = onBeginMutation();
                deleteMutation.mutate({ eventType: deleteTarget, token });
              }}
            >
              Delete Event
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
