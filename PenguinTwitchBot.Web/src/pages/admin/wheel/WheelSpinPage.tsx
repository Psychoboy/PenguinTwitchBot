import {
  Accordion,
  ActionIcon,
  Badge,
  Button,
  Checkbox,
  Divider,
  Group,
  NumberInput,
  Paper,
  Select,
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
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowDown,
  ArrowUp,
  Copy,
  Disc3,
  Eye,
  EyeOff,
  GripVertical,
  History,
  Lock,
  Play,
  Plus,
  RotateCcw,
  RotateCw,
  Settings,
  Shuffle,
  Trash2,
  Users,
  X,
  Zap,
} from 'lucide-react';
import { useRef, useState } from 'react';
import {
  createWheel,
  deleteWheel,
  fetchWheelsState,
  hideOverlayWheel,
  resetWheelWinners,
  saveWheelSpinSettings,
  showPreviewWheel,
  showSavedWheel,
  spinOverlayWheel,
  triggerViewerWheelAction,
  updateWheel,
  type SaveWheelPayload,
  type WheelDto,
  type WheelSpinSettingsDto,
  type WheelsStateDto,
} from '../../../api/liveToolsApi';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { useDragReorder } from '../../../hooks/useDragReorder';
import { dbToGain, gainToDb } from '../games/shared/audioDecibels';
import { DecibelVolumeSlider } from '../games/shared/DecibelVolumeSlider';
import { GameOutcomeAutomationPanel } from '../games/shared/GameOutcomeAutomationPanel';
import { PrizeWinnersPanel } from '../games/shared/PrizeWinnersPanel';
import { OverlayGameLayout } from '../games/shared/OverlayGameLayout';

interface EditableSlice {
  _key: string;
  id?: string;
  label: string;
  weight: number | string;
  enabled: boolean;
  backgroundColor: string | null;
}

interface WheelDraft {
  id: string | null;
  name: string;
  winningMessage: string;
  removeWinners: boolean;
  slices: EditableSlice[];
}

function makeSliceKey(): string {
  return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 9)}`;
}

function wheelToDraft(w: WheelDto): WheelDraft {
  return {
    id: w.id,
    name: w.name,
    winningMessage: w.winningMessage,
    removeWinners: w.removeWinners,
    slices: w.properties.map((p) => ({
      _key: p.id || makeSliceKey(),
      id: p.id,
      label: p.label,
      weight: p.weight,
      enabled: p.enabled,
      backgroundColor: p.backgroundColor ?? null,
    })),
  };
}

function parseWeight(val: number | string): number {
  const num = typeof val === 'number' ? val : Number.parseFloat(val);
  return Number.isFinite(num) ? Math.max(0.1, num) : 1;
}

function newSlice(label: string, weight = 1): EditableSlice {
  return { _key: makeSliceKey(), label, weight, enabled: true, backgroundColor: null };
}

function draftToPayload(draft: WheelDraft): SaveWheelPayload {
  return {
    name: draft.name.trim(),
    winningMessage: draft.winningMessage.trim(),
    removeWinners: draft.removeWinners,
    properties: draft.slices.map(({ id, label, weight, enabled, backgroundColor }) => ({
      id,
      label,
      weight: parseWeight(weight),
      enabled,
      backgroundColor,
    })),
  };
}

function formatSliceChance(available: EditableSlice[], slice: EditableSlice): string {
  const weightOf = (s: EditableSlice) => (s.enabled && available.includes(s) ? parseWeight(s.weight) : 0);
  const total = available.reduce((sum, s) => sum + weightOf(s), 0);
  const pct = total > 0 ? (weightOf(slice) / total) * 100 : 0;
  return `${pct.toFixed(1)}%`;
}

export function WheelSpinPage() {
  const queryClient = useQueryClient();
  const [activeTab, setActiveTab] = useState<string | null>('wheels');
  const [mode, setMode] = useState<string>('wheels');
  const [selectedWheelId, setSelectedWheelId] = useState<string | null>(null);
  const [creatingNew, setCreatingNew] = useState(false);
  const [draftState, setDraftState] = useState<{ draft: WheelDraft; rev: number; session: number } | null>(null);
  const [sliceLabel, setSliceLabel] = useState('');
  const [sliceWeight, setSliceWeight] = useState<number | string>(1);
  const [bulkText, setBulkText] = useState('');
  const [settingsDraft, setSettingsDraft] = useState<WheelSpinSettingsDto | null>(null);
  const [confirmReset, setConfirmReset] = useState<WheelDto | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<WheelDto | null>(null);

  const nextRevRef = useRef(0);
  const sessionRef = useRef(1);
  const saveSeqRef = useRef(0);

  const query = useQuery({
    queryKey: ['wheels-state'],
    queryFn: ({ signal }) => fetchWheelsState(signal),
    // Winners are recorded when the overlay stops, after the Spin request has returned.
    refetchInterval: (q) => (q.state.data?.wheels.some((w) => w.removeWinners) ? 2000 : false),
  });

  const data = query.data;
  const wheels = data?.wheels ?? [];
  const effectiveSelectedWheel = creatingNew
    ? null
    : wheels.find((w) => w.id === selectedWheelId) ?? wheels[0] ?? null;

  const currentDraft: WheelDraft =
    draftState?.draft ??
    (effectiveSelectedWheel
      ? wheelToDraft(effectiveSelectedWheel)
      : { id: null, name: '', winningMessage: '', removeWinners: false, slices: [] });

  const wonIds = new Set(effectiveSelectedWheel?.properties.filter((p) => p.won).map((p) => p.id));
  const availableSlices = currentDraft.slices.filter(
    (s) => !(currentDraft.removeWinners && s.id && wonIds.has(s.id)),
  );

  const patchDraft = (updater: (cur: WheelDraft) => WheelDraft) => {
    setDraftState((prev) => {
      const base = prev?.draft ?? currentDraft;
      nextRevRef.current += 1;
      return {
        draft: updater(base),
        rev: nextRevRef.current,
        session: sessionRef.current,
      };
    });
  };

  const selectWheel = (id: string | null) => {
    sessionRef.current += 1;
    setCreatingNew(false);
    setSelectedWheelId(id);
    setDraftState(null);
    setSliceLabel('');
    setSliceWeight(1);
    setBulkText('');
  };

  const startNewWheel = () => {
    sessionRef.current += 1;
    nextRevRef.current += 1;
    setCreatingNew(true);
    setSelectedWheelId(null);
    setDraftState({
      draft: { id: null, name: '', winningMessage: '', removeWinners: false, slices: [] },
      rev: nextRevRef.current,
      session: sessionRef.current,
    });
    setSliceLabel('');
    setSliceWeight(1);
    setBulkText('');
  };

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['wheels-state'] });

  const saveMutation = useMutation({
    mutationFn: (vars: { toSave: WheelDraft; rev: number | null; session: number; seq: number }) => {
      const payload = draftToPayload(vars.toSave);
      return vars.toSave.id ? updateWheel(vars.toSave.id, payload) : createWheel(payload);
    },
    onSuccess: (saved, vars) => {
      queryClient.setQueryData<WheelsStateDto>(['wheels-state'], (prev) => {
        if (!prev) return prev;
        const exists = prev.wheels.some((w) => w.id === saved.id);
        return {
          ...prev,
          wheels: exists
            ? prev.wheels.map((w) => (w.id === saved.id ? saved : w))
            : [...prev.wheels, saved],
        };
      });

      notifications.show({
        title: 'Wheel Saved',
        message: `Saved wheel '${saved.name}'.`,
        color: 'ptbSuccess',
      });

      if (vars.seq === saveSeqRef.current && vars.session === sessionRef.current) {
        setCreatingNew(false);
        setSelectedWheelId(saved.id);
        setDraftState((prev) => {
          if (!prev || (vars.rev !== null && prev.rev === vars.rev && prev.session === vars.session)) {
            return null;
          }
          return {
            ...prev,
            draft: { ...prev.draft, id: saved.id },
          };
        });
      }
      invalidate();
    },
    onError: (err) => {
      notifications.show({
        title: 'Save Failed',
        message: err instanceof Error ? err.message : 'Error saving wheel.',
        color: 'ptbError',
      });
    },
  });

  const settingsMutation = useMutation({
    mutationFn: (settings: WheelSpinSettingsDto) => saveWheelSpinSettings(settings),
    onSuccess: (saved, sent) => {
      queryClient.setQueryData<WheelsStateDto>(['wheels-state'], (prev) => prev && { ...prev, settings: saved });
      setSettingsDraft((cur) => (cur === sent ? null : cur));
      notifications.show({ message: 'Wheel settings saved.', color: 'ptbSuccess' });
    },
    onError: (err) => {
      notifications.show({
        title: 'Save Failed',
        message: err instanceof Error ? err.message : 'Error saving wheel settings.',
        color: 'ptbError',
      });
    },
  });

  const resetMutation = useMutation({
    mutationFn: (id: string) => resetWheelWinners(id),
    onSuccess: () => {
      setConfirmReset(null);
      notifications.show({
        title: 'Winners Reset',
        message: 'If the wheel is on screen, click Show to put the slices back.',
        color: 'ptbSuccess',
      });
      invalidate();
    },
    onError: (err) => {
      notifications.show({
        title: 'Reset Failed',
        message: err instanceof Error ? err.message : 'Error resetting winners.',
        color: 'ptbError',
      });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteWheel(id),
    onSuccess: (_, deletedId) => {
      setConfirmDelete(null);
      queryClient.setQueryData<WheelsStateDto>(['wheels-state'], (prev) => {
        if (!prev) return prev;
        return { ...prev, wheels: prev.wheels.filter((w) => w.id !== deletedId) };
      });
      setSelectedWheelId((cur) => (cur === deletedId ? null : cur));
      setDraftState((prev) => (prev && prev.draft.id === deletedId ? null : prev));
      notifications.show({ title: 'Wheel Deleted', message: 'Wheel removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) => {
      notifications.show({
        title: 'Delete Failed',
        message: err instanceof Error ? err.message : 'Error deleting wheel.',
        color: 'ptbError',
      });
    },
  });

  const overlayMutation = useMutation({
    mutationFn: async (fn: () => Promise<void>) => fn(),
    onError: (err) => {
      notifications.show({
        title: 'Overlay Action Failed',
        message: err instanceof Error ? err.message : 'Overlay action failed.',
        color: 'ptbError',
      });
    },
  });

  const sliceDrag = useDragReorder(currentDraft.slices, (reordered) => {
    patchDraft((cur) => ({ ...cur, slices: reordered }));
  });

  const addSingleSlice = () => {
    if (!sliceLabel.trim()) return;
    const nextSlice = newSlice(sliceLabel.trim(), parseWeight(sliceWeight));
    patchDraft((cur) => ({ ...cur, slices: [...cur.slices, nextSlice] }));
    setSliceLabel('');
    setSliceWeight(1);
  };

  const addBulkSlices = () => {
    const added: EditableSlice[] = bulkText
      .split('\n')
      .map((line) => line.trim())
      .filter(Boolean)
      .map((label) => newSlice(label));
    if (added.length > 0) {
      patchDraft((cur) => ({ ...cur, slices: [...cur.slices, ...added] }));
      setBulkText('');
    }
  };

  const shuffleSlices = () => {
    patchDraft((cur) => {
      const next = [...cur.slices];
      for (let i = next.length - 1; i > 0; i -= 1) {
        const j = Math.floor(Math.random() * (i + 1));
        [next[i], next[j]] = [next[j], next[i]];
      }
      return { ...cur, slices: next };
    });
  };

  const updateSlice = (key: string, patch: Partial<EditableSlice>) => {
    patchDraft((cur) => ({
      ...cur,
      slices: cur.slices.map((item) => (item._key === key ? { ...item, ...patch } : item)),
    }));
  };

  const moveSlice = (index: number, direction: -1 | 1) => {
    patchDraft((cur) => {
      const dest = index + direction;
      if (dest < 0 || dest >= cur.slices.length) return cur;
      const next = [...cur.slices];
      const [moved] = next.splice(index, 1);
      next.splice(dest, 0, moved);
      return { ...cur, slices: next };
    });
  };

  const enabled = data?.featureEnabled ?? true;
  const fullOverlayUrl = data ? `${window.location.origin}${data.overlayUrl}` : '';
  const settings = settingsDraft ?? data?.settings;
  const onSettingsTab = activeTab === 'settings';
  const patchSettings = (patch: Partial<WheelSpinSettingsDto>) => {
    if (settings) setSettingsDraft({ ...settings, ...patch });
  };
  const canSave = Boolean(currentDraft.name.trim() && currentDraft.winningMessage.trim());

  return (
    <OverlayGameLayout
      helpTopic="wheelspin"
      title="Wheel Spins"
      description="Manage interactive weighted prize wheels and live viewer name wheels displayed on your stream overlay."
      icon={Disc3}
      featureEnabled={enabled}
      disabledMessage="Wheel Spin is currently disabled. Controls are inactive until the feature is enabled in Bot Settings."
      isLoading={query.isLoading}
      error={!query.data && query.error}
      onRetry={() => void query.refetch()}
      overlayUrl={data?.overlayUrl}
      onSave={() => {
        if (onSettingsTab) {
          if (settings) settingsMutation.mutate(settings);
          return;
        }
        if (!canSave || saveMutation.isPending) return;
        saveSeqRef.current += 1;
        saveMutation.mutate({
          toSave: currentDraft,
          rev: draftState?.rev ?? null,
          session: sessionRef.current,
          seq: saveSeqRef.current,
        });
      }}
      saving={onSettingsTab ? settingsMutation.isPending : saveMutation.isPending}
      saveDisabled={onSettingsTab ? !settings || settingsMutation.isPending : !canSave || saveMutation.isPending}
      saveLabel={onSettingsTab ? 'Save Settings' : 'Save Wheel'}
      headerActions={
        data && (
          <Button
            size="sm"
            variant="outline"
            leftSection={<Copy size={14} />}
            onClick={async () => {
              let copied = false;
              if (navigator.clipboard?.writeText) {
                try {
                  await navigator.clipboard.writeText(fullOverlayUrl);
                  copied = true;
                } catch {
                  copied = false;
                }
              }
              if (!copied) {
                const legacyCopy = (window as unknown as { copyToClipboard?: (text: string) => Promise<boolean> | boolean }).copyToClipboard;
                if (typeof legacyCopy === 'function') {
                  try {
                    copied = Boolean(await legacyCopy(fullOverlayUrl));
                  } catch {
                    copied = false;
                  }
                }
              }
              notifications.show({
                title: copied ? 'Copied' : 'OBS URL',
                message: copied ? 'OBS URL copied to clipboard.' : fullOverlayUrl,
                color: 'ptbInfo',
              });
            }}
          >
            Copy OBS URL
          </Button>
        )
      }
    >
      {data && (
        <Stack gap="md">
          {/* Live Control Bar (aligned with UFO Claw) */}
          <Paper withBorder p="md" radius="sm" className="ptb-surface">
            <Group gap="sm" align="flex-end" wrap="wrap">
              <Select
                size="xs"
                label="Mode"
                allowDeselect={false}
                data={[
                  { value: 'wheels', label: 'Prize Wheels' },
                  { value: 'viewers', label: 'Viewer Name Wheel' },
                ]}
                value={mode}
                onChange={(v) => {
                  if (!v) return;
                  setMode(v);
                  if (v === 'viewers') setActiveTab('viewers');
                  else if (activeTab === 'viewers') setActiveTab('wheels');
                }}
                style={{ minWidth: 160, maxWidth: 220 }}
              />

              {mode === 'wheels' && (
                <Select
                  size="xs"
                  label="Active Wheel"
                  allowDeselect={false}
                  placeholder="Select a saved wheel..."
                  data={wheels.map((w) => ({
                    value: w.id,
                    label: `${w.name} (${w.properties.length})`,
                  }))}
                  value={effectiveSelectedWheel?.id ?? null}
                  onChange={(v) => v && selectWheel(v)}
                  style={{ minWidth: 200, maxWidth: 300 }}
                />
              )}

              {mode === 'wheels' ? (
                <>
                  <Button
                    size="xs"
                    variant="default"
                    leftSection={<Eye size={14} />}
                    disabled={!enabled || !effectiveSelectedWheel}
                    loading={overlayMutation.isPending}
                    onClick={() =>
                      effectiveSelectedWheel &&
                      overlayMutation.mutate(() => showSavedWheel(effectiveSelectedWheel.id))
                    }
                  >
                    Show
                  </Button>
                  <Button
                    size="xs"
                    color="ptbPrimary"
                    leftSection={<Play size={14} />}
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(spinOverlayWheel)}
                  >
                    Spin
                  </Button>
                  <Button
                    size="xs"
                    variant="default"
                    leftSection={<EyeOff size={14} />}
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(hideOverlayWheel)}
                  >
                    Hide
                  </Button>
                </>
              ) : (
                <>
                  <Button
                    size="xs"
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('open'))}
                  >
                    Open Viewer Wheel
                  </Button>
                  <Button
                    size="xs"
                    color="ptbSuccess"
                    leftSection={<Eye size={14} />}
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('show'))}
                  >
                    Show Viewer Wheel
                  </Button>
                  <Button
                    size="xs"
                    color="ptbInfo"
                    leftSection={<RotateCw size={14} />}
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('spin'))}
                  >
                    Spin Viewer Wheel
                  </Button>
                  <Button
                    size="xs"
                    color="ptbWarning"
                    leftSection={<Lock size={14} />}
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('close'))}
                  >
                    Close Viewer Wheel
                  </Button>
                  <Button
                    size="xs"
                    color="ptbError"
                    variant="outline"
                    leftSection={<EyeOff size={14} />}
                    disabled={!enabled}
                    loading={overlayMutation.isPending}
                    onClick={() => overlayMutation.mutate(hideOverlayWheel)}
                  >
                    Hide
                  </Button>
                </>
              )}

              <Badge color="ptbPrimary" variant="light">
                {wheels.length} {wheels.length === 1 ? 'Wheel' : 'Wheels'}
              </Badge>
            </Group>
          </Paper>

          {/* Main Tabs */}
          <Tabs value={activeTab} onChange={setActiveTab} keepMounted={false}>
            <Tabs.List mb="md">
              <Tabs.Tab value="wheels" leftSection={<Disc3 size={14} />}>
                Prize Wheels ({wheels.length})
              </Tabs.Tab>
              <Tabs.Tab value="viewers" leftSection={<Users size={14} />}>
                Viewer Name Wheel
              </Tabs.Tab>
              <Tabs.Tab value="settings" leftSection={<Settings size={14} />}>
                Settings
              </Tabs.Tab>
              <Tabs.Tab value="history" leftSection={<History size={14} />}>
                History
              </Tabs.Tab>
              <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>
                Automation
              </Tabs.Tab>
            </Tabs.List>

            {/* TAB 1: PRIZE WHEELS */}
            <Tabs.Panel value="wheels">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="md">
                  <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                    <Group gap="xs" wrap="wrap">
                      <Button size="xs" leftSection={<Plus size={14} />} onClick={startNewWheel}>
                        New Wheel
                      </Button>
                      {effectiveSelectedWheel && (
                        <Button
                          size="xs"
                          variant="outline"
                          color="ptbError"
                          leftSection={<Trash2 size={14} />}
                          onClick={() => setConfirmDelete(effectiveSelectedWheel)}
                        >
                          Delete Wheel
                        </Button>
                      )}
                    </Group>

                    <Group gap="xs" wrap="wrap">
                      <Button
                        size="xs"
                        variant="outline"
                        leftSection={<Eye size={13} />}
                        disabled={!enabled || !availableSlices.some((s) => s.enabled)}
                        onClick={() => overlayMutation.mutate(() => showPreviewWheel(draftToPayload({ ...currentDraft, slices: availableSlices })))}
                      >
                        Preview Draft
                      </Button>
                      <Button
                        size="xs"
                        variant="outline"
                        leftSection={<Shuffle size={13} />}
                        disabled={currentDraft.slices.length < 2}
                        onClick={shuffleSlices}
                      >
                        Shuffle Slices
                      </Button>
                    </Group>
                  </Group>

                  <Group align="flex-start" gap="md" wrap="wrap">
                    <TextInput
                      label="Wheel Name"
                      required
                      value={currentDraft.name}
                      onChange={(e) => {
                        const value = e.currentTarget.value;
                        patchDraft((cur) => ({ ...cur, name: value }));
                      }}
                      style={{ flex: 1, minWidth: 220 }}
                    />
                    <TextInput
                      label="Winning Message"
                      required
                      description="{label} is replaced with the winning slice."
                      value={currentDraft.winningMessage}
                      onChange={(e) => {
                        const value = e.currentTarget.value;
                        patchDraft((cur) => ({ ...cur, winningMessage: value }));
                      }}
                      style={{ flex: 2, minWidth: 280 }}
                    />
                  </Group>

                  <Group gap="md" align="center" wrap="wrap">
                    <Switch
                      label="Remove winners until reset"
                      checked={currentDraft.removeWinners}
                      onChange={(e) => {
                        const removeWinners = e.currentTarget.checked;
                        patchDraft((cur) => ({ ...cur, removeWinners }));
                      }}
                    />
                    <Button
                      size="xs"
                      variant="outline"
                      color="ptbWarning"
                      leftSection={<RotateCcw size={14} />}
                      disabled={wonIds.size === 0}
                      onClick={() => setConfirmReset(effectiveSelectedWheel)}
                    >
                      Reset Winners
                    </Button>
                  </Group>

                  {currentDraft.id && (
                    <Text size="xs" c="dimmed" ff="monospace">
                      Wheel ID: {currentDraft.id}
                    </Text>
                  )}

                  <Divider label={`Wheel Slices (${currentDraft.slices.length})`} labelPosition="left" />

                  <Group align="flex-end" gap="xs" wrap="wrap">
                    <TextInput
                      size="xs"
                      label="Slice Label"
                      value={sliceLabel}
                      onChange={(e) => setSliceLabel(e.currentTarget.value)}
                      onKeyDown={(e) => {
                        if (e.key === 'Enter') {
                          e.preventDefault();
                          addSingleSlice();
                        }
                      }}
                      style={{ flex: 1, minWidth: 200 }}
                    />
                    <NumberInput
                      size="xs"
                      label="Weight"
                      min={0.1}
                      step={0.25}
                      value={sliceWeight}
                      onChange={setSliceWeight}
                      w={100}
                    />
                    <Button size="xs" leftSection={<Plus size={14} />} onClick={addSingleSlice}>
                      Add Slice
                    </Button>
                  </Group>

                  {currentDraft.slices.length > 0 ? (
                    <Table.ScrollContainer minWidth={720}>
                      <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                        <Table.Thead>
                          <Table.Tr>
                            <Table.Th w={32} />
                            <Table.Th w={70}>Enabled</Table.Th>
                            <Table.Th>Label</Table.Th>
                            <Table.Th w={110}>Weight</Table.Th>
                            <Table.Th w={80}>Chance</Table.Th>
                            <Table.Th w={90}>Color</Table.Th>
                            <Table.Th w={110} />
                          </Table.Tr>
                        </Table.Thead>
                        <Table.Tbody>
                          {currentDraft.slices.map((slice, idx) => (
                            <Table.Tr key={slice._key} {...sliceDrag.getItemProps(idx)}>
                              <Table.Td>
                                <span
                                  {...sliceDrag.getHandleProps(idx)}
                                  title="Drag to reorder"
                                  style={{ cursor: 'grab', display: 'inline-flex', alignItems: 'center' }}
                                >
                                  <GripVertical size={15} />
                                </span>
                              </Table.Td>
                              <Table.Td>
                                <Checkbox
                                  aria-label="Enable slice"
                                  checked={slice.enabled}
                                  onChange={(e) => updateSlice(slice._key, { enabled: e.currentTarget.checked })}
                                />
                              </Table.Td>
                              <Table.Td>
                                <Group gap="xs" wrap="nowrap">
                                  <TextInput
                                    size="xs"
                                    aria-label="Slice label"
                                    value={slice.label}
                                    onChange={(e) => updateSlice(slice._key, { label: e.currentTarget.value })}
                                    style={{ flex: 1 }}
                                  />
                                  {!availableSlices.includes(slice) && (
                                    <Badge size="xs" color="gray" variant="light">
                                      Won
                                    </Badge>
                                  )}
                                </Group>
                              </Table.Td>
                              <Table.Td>
                                <NumberInput
                                  size="xs"
                                  aria-label="Slice weight"
                                  min={0.1}
                                  step={0.25}
                                  value={slice.weight}
                                  onChange={(weight) => updateSlice(slice._key, { weight })}
                                />
                              </Table.Td>
                              <Table.Td>
                                <Text size="xs" fw={600}>
                                  {formatSliceChance(availableSlices, slice)}
                                </Text>
                              </Table.Td>
                              <Table.Td>
                                <Group gap={4} wrap="nowrap" align="center">
                                  <Tooltip label={slice.backgroundColor ?? 'Automatic color'}>
                                    <input
                                      type="color"
                                      aria-label="Slice color"
                                      value={slice.backgroundColor ?? '#808080'}
                                      onChange={(e) => updateSlice(slice._key, { backgroundColor: e.currentTarget.value })}
                                      style={{
                                        width: 38,
                                        height: 30,
                                        border: 'none',
                                        background: 'transparent',
                                        cursor: 'pointer',
                                        opacity: slice.backgroundColor ? 1 : 0.35,
                                      }}
                                    />
                                  </Tooltip>
                                  {slice.backgroundColor && (
                                    <Tooltip label="Use automatic color">
                                      <ActionIcon
                                        size="sm"
                                        variant="subtle"
                                        aria-label="Clear slice color"
                                        onClick={() => updateSlice(slice._key, { backgroundColor: null })}
                                      >
                                        <X size={14} />
                                      </ActionIcon>
                                    </Tooltip>
                                  )}
                                </Group>
                              </Table.Td>
                              <Table.Td>
                                <Group gap={4} wrap="nowrap">
                                  <Tooltip label="Move up">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      disabled={idx === 0}
                                      aria-label="Move slice up"
                                      onClick={() => moveSlice(idx, -1)}
                                    >
                                      <ArrowUp size={14} />
                                    </ActionIcon>
                                  </Tooltip>
                                  <Tooltip label="Move down">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      disabled={idx === currentDraft.slices.length - 1}
                                      aria-label="Move slice down"
                                      onClick={() => moveSlice(idx, 1)}
                                    >
                                      <ArrowDown size={14} />
                                    </ActionIcon>
                                  </Tooltip>
                                  <Tooltip label="Remove slice">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      color="ptbError"
                                      aria-label={`Remove slice ${slice.label}`}
                                      onClick={() =>
                                        patchDraft((cur) => ({
                                          ...cur,
                                          slices: cur.slices.filter((_, i) => i !== idx),
                                        }))
                                      }
                                    >
                                      <Trash2 size={14} />
                                    </ActionIcon>
                                  </Tooltip>
                                </Group>
                              </Table.Td>
                            </Table.Tr>
                          ))}
                        </Table.Tbody>
                      </Table>
                    </Table.ScrollContainer>
                  ) : (
                    <Text size="sm" c="dimmed">
                      No slices yet. Add slices above or use Bulk Add Slices below.
                    </Text>
                  )}

                  <Accordion variant="contained">
                    <Accordion.Item value="bulk">
                      <Accordion.Control>
                        <Text size="xs" fw={600}>
                          Bulk Add Slices
                        </Text>
                      </Accordion.Control>
                      <Accordion.Panel>
                        <Stack gap="xs">
                          <Textarea
                            size="xs"
                            minRows={3}
                            placeholder="One slice label per line"
                            value={bulkText}
                            onChange={(e) => setBulkText(e.currentTarget.value)}
                          />
                          <Group>
                            <Button size="xs" onClick={addBulkSlices} disabled={!bulkText.trim()}>
                              Add Slices
                            </Button>
                          </Group>
                        </Stack>
                      </Accordion.Panel>
                    </Accordion.Item>
                  </Accordion>
                </Stack>
              </Paper>
            </Tabs.Panel>

            {/* TAB 2: VIEWER NAME WHEEL */}
            <Tabs.Panel value="viewers">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="sm">
                  <Group gap="xs">
                    <Users size={18} color="var(--ptb-primary)" />
                    <Text fw={700} size="sm">
                      Viewer Name Wheel Controls
                    </Text>
                  </Group>
                  <Text size="sm" c="dimmed">
                    Allows viewers to enter in chat while open, then displays and spins the viewer roster live on stream.
                  </Text>
                  <Group gap="xs" wrap="wrap" pt={4}>
                    <Button
                      size="xs"
                      disabled={!enabled}
                      loading={overlayMutation.isPending}
                      onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('open'))}
                    >
                      Open Viewer Wheel
                    </Button>
                    <Button
                      size="xs"
                      color="ptbSuccess"
                      leftSection={<Eye size={14} />}
                      disabled={!enabled}
                      loading={overlayMutation.isPending}
                      onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('show'))}
                    >
                      Show Viewer Wheel
                    </Button>
                    <Button
                      size="xs"
                      color="ptbInfo"
                      leftSection={<RotateCw size={14} />}
                      disabled={!enabled}
                      loading={overlayMutation.isPending}
                      onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('spin'))}
                    >
                      Spin Viewer Wheel
                    </Button>
                    <Button
                      size="xs"
                      color="ptbWarning"
                      leftSection={<Lock size={14} />}
                      disabled={!enabled}
                      loading={overlayMutation.isPending}
                      onClick={() => overlayMutation.mutate(() => triggerViewerWheelAction('close'))}
                    >
                      Close Viewer Wheel
                    </Button>
                    <Button
                      size="xs"
                      color="ptbError"
                      variant="outline"
                      leftSection={<EyeOff size={14} />}
                      disabled={!enabled}
                      loading={overlayMutation.isPending}
                      onClick={() => overlayMutation.mutate(hideOverlayWheel)}
                    >
                      Hide Overlay Wheel
                    </Button>
                  </Group>
                </Stack>
              </Paper>
            </Tabs.Panel>

            {/* TAB 3: SETTINGS */}
            <Tabs.Panel value="settings">
              {settings && (
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Stack gap="md" maw={480}>
                    <Text size="sm" c="dimmed">
                      These settings apply to every wheel, including the viewer name wheel, from the next spin.
                    </Text>
                    <NumberInput
                      label="Spin Duration (Seconds)"
                      min={3}
                      max={60}
                      value={settings.spinSeconds}
                      onChange={(v) => typeof v === 'number' && patchSettings({ spinSeconds: v })}
                    />
                    <Divider />
                    <Switch
                      label="Tick sound"
                      checked={settings.soundEnabled}
                      onChange={(e) => patchSettings({ soundEnabled: e.currentTarget.checked })}
                    />
                    <DecibelVolumeSlider
                      label="Volume"
                      valueDb={gainToDb(settings.volume)}
                      onChange={(db) => patchSettings({ volume: dbToGain(db) })}
                      disabled={!settings.soundEnabled}
                    />
                    <Divider />
                    <Switch
                      label="Auto-hide after result"
                      checked={settings.autoHide}
                      onChange={(e) => patchSettings({ autoHide: e.currentTarget.checked })}
                    />
                    <NumberInput
                      label="Auto-hide Delay (Seconds)"
                      min={1}
                      max={60}
                      disabled={!settings.autoHide}
                      value={settings.autoHideSeconds}
                      onChange={(v) => typeof v === 'number' && patchSettings({ autoHideSeconds: v })}
                    />
                  </Stack>
                </Paper>
              )}
            </Tabs.Panel>

            <Tabs.Panel value="history">
              <PrizeWinnersPanel game="wheel" sourceLabel="Wheel" />
            </Tabs.Panel>

            {/* TAB 4: AUTOMATION */}
            <Tabs.Panel value="automation">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <GameOutcomeAutomationPanel
                  defaultCommandName="spinwheel"
                  gameTitle="Wheel Spin"
                  enabled={activeTab === 'automation'}
                />
              </Paper>
            </Tabs.Panel>
          </Tabs>
        </Stack>
      )}

      <ConfirmDialog
        opened={Boolean(confirmReset)}
        title="Reset Winners"
        message={<>Put every winning slice back on <strong>{confirmReset?.name}</strong>?</>}
        confirmLabel="Reset Winners"
        pending={resetMutation.isPending}
        onConfirm={() => confirmReset && resetMutation.mutate(confirmReset.id)}
        onClose={() => setConfirmReset(null)}
      />
      <ConfirmDialog
        opened={Boolean(confirmDelete)}
        title="Delete Wheel"
        message={<>Delete <strong>{confirmDelete?.name}</strong>? This cannot be undone.</>}
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmDelete && deleteMutation.mutate(confirmDelete.id)}
        onClose={() => setConfirmDelete(null)}
      />
    </OverlayGameLayout>
  );
}
