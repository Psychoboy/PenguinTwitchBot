import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Checkbox,
  Divider,
  Grid,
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
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowDown,
  ArrowUp,
  Eye,
  EyeOff,
  Gift,
  GripVertical,
  Lock,
  MessageSquare,
  Palette,
  Plus,
  RefreshCw,
  RotateCcw,
  Sparkles,
  Trash2,
  Users,
  Zap,
} from 'lucide-react';
import { useRef, useState } from 'react';
import {
  controlUfoClaw,
  fetchUfoClawState,
  saveUfoClawSettings,
  type UfoClawEntryDto,
  type UfoClawPrizeSetDto,
  type UfoClawSettingsDto,
} from '../../../api/ufoClawApi';
import { MediaUrlPicker } from '../../../components/MediaUrlPicker';
import { useDragReorder } from '../../../hooks/useDragReorder';
import { dbToGain, gainToDb } from './shared/audioDecibels';
import { DecibelVolumeSlider } from './shared/DecibelVolumeSlider';
import { GameOutcomeAutomationPanel } from './shared/GameOutcomeAutomationPanel';
import { OverlayGameLayout } from './shared/OverlayGameLayout';
import { UfoClawMessagesEditor } from './UfoClawMessagesEditor';

function newClientId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID().replace(/-/g, '');
  }
  return `${Date.now().toString(16)}${Math.random().toString(16).slice(2, 14)}`;
}

function formatChance(set: UfoClawPrizeSetDto, entry: UfoClawEntryDto): string {
  const total = set.entries
    .filter((item) => item.enabled && item.weight > 0)
    .reduce((sum, item) => sum + item.weight, 0);
  const pct = entry.enabled && total > 0 ? (Math.max(0, entry.weight) / total) * 100 : 0;
  return `${pct.toFixed(1)}%`;
}

export function UfoClawPage() {
  const queryClient = useQueryClient();
  const [activeTab, setActiveTab] = useState<string | null>('prizes');
  const [draft, setDraft] = useState<{ settings: UfoClawSettingsDto; rev: number } | null>(null);
  const [modeOverride, setModeOverride] = useState<string | null>(null);
  const [setIdOverride, setSetIdOverride] = useState<string | null>(null);
  const [confirmDeleteSetOpen, setConfirmDeleteSetOpen] = useState(false);
  const [confirmOpenEntriesOpen, setConfirmOpenEntriesOpen] = useState(false);
  const [confirmResetWinnersOpen, setConfirmResetWinnersOpen] = useState(false);

  const nextRevRef = useRef(0);
  const saveSeqRef = useRef(0);

  const query = useQuery({
    queryKey: ['admin-ufoclaw-state'],
    queryFn: ({ signal }) => fetchUfoClawState(signal),
    refetchInterval: 2000,
  });

  const data = query.data;
  const settings = draft?.settings ?? data?.settings ?? null;
  const mode = modeOverride ?? data?.mode ?? 'prizes';
  const rawSetId = setIdOverride ?? data?.prizeSetId ?? '';
  const selectedSet =
    settings?.prizeSets.find((s) => s.id === rawSetId) ?? settings?.prizeSets[0] ?? null;
  const selectedSetId = selectedSet?.id ?? '';

  const updateSettings = (updater: (current: UfoClawSettingsDto) => UfoClawSettingsDto) => {
    setDraft((prev) => {
      const base = prev?.settings ?? query.data?.settings;
      if (!base) return prev;
      nextRevRef.current += 1;
      return {
        settings: updater(base),
        rev: nextRevRef.current,
      };
    });
  };

  const updateSelectedSet = (updater: (set: UfoClawPrizeSetDto) => UfoClawPrizeSetDto) => {
    if (!selectedSetId) return;
    updateSettings((cur) => ({
      ...cur,
      prizeSets: cur.prizeSets.map((set) => (set.id === selectedSetId ? updater(set) : set)),
    }));
  };

  const saveMutation = useMutation({
    mutationFn: (vars: { settings: UfoClawSettingsDto; rev: number | null; seq: number }) =>
      saveUfoClawSettings(vars.settings),
    onSuccess: (updated, vars) => {
      if (vars.seq !== saveSeqRef.current) return;
      queryClient.setQueryData(['admin-ufoclaw-state'], updated);
      setDraft((prev) => {
        if (!prev || (vars.rev !== null && prev.rev === vars.rev)) return null;
        return prev;
      });
      notifications.show({ color: 'ptbSuccess', message: 'UFO claw settings saved.' });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save UFO claw settings.',
      });
    },
  });

  const controlMutation = useMutation({
    mutationFn: (vars: { operation: 'show' | 'hide' | 'grab' | 'open' | 'close' | 'reset'; mode?: string; prizeSetId?: string }) =>
      controlUfoClaw({
        operation: vars.operation,
        mode: vars.mode ?? mode,
        prizeSetId: vars.prizeSetId ?? selectedSetId,
      }),
    onSuccess: (updated, vars) => {
      queryClient.setQueryData(['admin-ufoclaw-state'], updated);
      if (vars.operation === 'open') {
        setModeOverride('viewers');
        setConfirmOpenEntriesOpen(false);
      }
      if (vars.operation === 'reset') {
        setConfirmResetWinnersOpen(false);
      }
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbWarning',
        message: err instanceof Error ? err.message : 'UFO Claw action failed.',
      });
    },
  });

  const busy = Boolean(data?.busy) || controlMutation.isPending;

  const entryDrag = useDragReorder(
    selectedSet?.entries ?? [],
    (reordered) => {
      updateSelectedSet((set) => ({ ...set, entries: reordered }));
    },
    !selectedSet,
  );

  const handleSave = () => {
    if (!settings || saveMutation.isPending) return;
    saveSeqRef.current += 1;
    saveMutation.mutate({
      settings,
      rev: draft?.rev ?? null,
      seq: saveSeqRef.current,
    });
  };

  const handleAddSet = () => {
    const id = newClientId();
    const newSet: UfoClawPrizeSetDto = { id, name: 'Prizes', entries: [] };
    updateSettings((cur) => ({ ...cur, prizeSets: [...cur.prizeSets, newSet] }));
    setSetIdOverride(id);
  };

  const handleConfirmDeleteSet = () => {
    if (!selectedSet) return;
    const remaining = (settings?.prizeSets ?? []).filter((s) => s.id !== selectedSet.id);
    updateSettings((cur) => ({
      ...cur,
      prizeSets: cur.prizeSets.filter((s) => s.id !== selectedSet.id),
    }));
    setSetIdOverride(remaining[0]?.id ?? '');
    setConfirmDeleteSetOpen(false);
  };

  const handleAddEntry = () => {
    const newEntry: UfoClawEntryDto = {
      id: newClientId(),
      label: 'Prize',
      value: '',
      weight: 1,
      enabled: true,
      color: '#2ec4b6',
      imageUrl: '',
    };
    updateSelectedSet((set) => ({ ...set, entries: [...set.entries, newEntry] }));
  };

  const handleUpdateEntry = (setId: string, entryId: string, patch: Partial<UfoClawEntryDto>) => {
    updateSettings((cur) => ({
      ...cur,
      prizeSets: cur.prizeSets.map((set) =>
        set.id === setId
          ? {
              ...set,
              entries: set.entries.map((item) => (item.id === entryId ? { ...item, ...patch } : item)),
            }
          : set,
      ),
    }));
  };

  const handleMoveEntry = (index: number, direction: -1 | 1) => {
    updateSelectedSet((set) => {
      const dest = index + direction;
      if (dest < 0 || dest >= set.entries.length) return set;
      const next = [...set.entries];
      const [moved] = next.splice(index, 1);
      next.splice(dest, 0, moved);
      return { ...set, entries: next };
    });
  };

  const handleRemoveEntry = (entryId: string) => {
    updateSelectedSet((set) => ({
      ...set,
      entries: set.entries.filter((item) => item.id !== entryId),
    }));
  };

  const handleOpenEntriesClick = () => {
    if ((data?.viewers.length ?? 0) > 0) {
      setConfirmOpenEntriesOpen(true);
      return;
    }
    controlMutation.mutate({ operation: 'open', mode: 'viewers', prizeSetId: selectedSetId });
  };

  const overlayUrl = data?.overlayKey
    ? `/ufo.html?key=${encodeURIComponent(data.overlayKey)}`
    : '/ufo.html';

  return (
    <OverlayGameLayout
      helpTopic="ufoclaw"
      title="UFO Claw"
      description="Interactive UFO claw machine overlay supporting weighted prize sets, live viewer draws, suspense drops, custom artwork, and automated win actions."
      icon={<Sparkles size={26} color="var(--ptb-primary)" />}
      featureEnabled={data?.dropGamesEnabled ?? true}
      isLoading={query.isLoading}
      error={
        query.isError
          ? query.error instanceof Error
            ? query.error.message
            : 'Failed to load UFO Claw settings.'
          : null
      }
      onRetry={() => void query.refetch()}
      overlayUrl={overlayUrl}
      onSave={handleSave}
      saving={saveMutation.isPending}
      saveDisabled={!settings || saveMutation.isPending}
      saveLabel="Save Settings"
    >
      {settings && data && (
        <Stack gap="md">
          {/* Live Control Bar */}
          <Paper withBorder p="md" radius="sm" className="ptb-surface">
            <Group gap="sm" align="flex-end" wrap="wrap">
              <Select
                size="xs"
                label="Mode"
                allowDeselect={false}
                data={[
                  { value: 'prizes', label: 'Prizes' },
                  { value: 'viewers', label: 'Viewers' },
                ]}
                value={mode}
                onChange={(v) => v && setModeOverride(v)}
                style={{ minWidth: 140, maxWidth: 200 }}
              />
              {mode === 'prizes' && (
                <Select
                  size="xs"
                  label="Prize Set"
                  allowDeselect={false}
                  data={settings.prizeSets.map((set) => ({ value: set.id, label: set.name || '(Unnamed Set)' }))}
                  value={selectedSetId || null}
                  onChange={(v) => v !== null && setSetIdOverride(v)}
                  style={{ minWidth: 180, maxWidth: 280 }}
                />
              )}
              <Button
                size="xs"
                variant="default"
                leftSection={<Eye size={14} />}
                loading={controlMutation.isPending}
                onClick={() => controlMutation.mutate({ operation: 'show' })}
              >
                Show
              </Button>
              <Button
                size="xs"
                variant="default"
                leftSection={<EyeOff size={14} />}
                loading={controlMutation.isPending}
                onClick={() => controlMutation.mutate({ operation: 'hide' })}
              >
                Hide
              </Button>
              <Button
                size="xs"
                color="ptbPrimary"
                leftSection={<Gift size={14} />}
                disabled={busy}
                loading={controlMutation.isPending}
                onClick={() => controlMutation.mutate({ operation: 'grab' })}
              >
                Grab
              </Button>
              <Button
                size="xs"
                variant="outline"
                color="ptbWarning"
                leftSection={<RotateCcw size={14} />}
                disabled={busy}
                onClick={() => setConfirmResetWinnersOpen(true)}
              >
                Reset Winners
              </Button>
              <Tooltip label="Refresh state">
                <ActionIcon
                  variant="subtle"
                  size="md"
                  aria-label="Refresh UFO Claw state"
                  onClick={() => void query.refetch()}
                >
                  <RefreshCw size={15} />
                </ActionIcon>
              </Tooltip>
              <Badge color={data.busy ? 'ptbWarning' : 'ptbSuccess'} variant="light">
                {data.busy ? 'Claw is busy' : 'Ready'} · {data.eligibleCount} eligible
              </Badge>
            </Group>
          </Paper>

          {data.completedGrab && (
            <Alert color="ptbSuccess" variant="light">
              Winner: <b>{data.completedGrab.winnerLabel}</b>
              {data.completedGrab.prizeSetName ? ` - ${data.completedGrab.prizeSetName}` : ''}
            </Alert>
          )}

          {/* Main Tabs */}
          <Tabs value={activeTab} onChange={setActiveTab} keepMounted={false}>
            <Tabs.List mb="md">
              <Tabs.Tab value="prizes" leftSection={<Gift size={14} />}>
                Prize Sets
              </Tabs.Tab>
              <Tabs.Tab value="viewers" leftSection={<Users size={14} />}>
                Viewer Entries ({data.viewers.length})
              </Tabs.Tab>
              <Tabs.Tab value="appearance" leftSection={<Palette size={14} />}>
                Appearance & Sound
              </Tabs.Tab>
              <Tabs.Tab value="messages" leftSection={<MessageSquare size={14} />}>
                Messages & Chat
              </Tabs.Tab>
              <Tabs.Tab value="automation" leftSection={<Zap size={14} />}>
                Automation
              </Tabs.Tab>
            </Tabs.List>

            {/* TAB 1: PRIZE SETS */}
            <Tabs.Panel value="prizes">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="md">
                  <Group gap="xs" wrap="wrap">
                    <Button size="xs" leftSection={<Plus size={14} />} onClick={handleAddSet}>
                      Add Prize Set
                    </Button>
                    {selectedSet && (
                      <Button
                        size="xs"
                        variant="outline"
                        color="ptbError"
                        leftSection={<Trash2 size={14} />}
                        onClick={() => setConfirmDeleteSetOpen(true)}
                      >
                        Delete Set
                      </Button>
                    )}
                  </Group>

                  {selectedSet ? (
                    <Stack gap="sm">
                      <Group align="flex-end" gap="md" wrap="wrap">
                        <TextInput
                          label="Set Name"
                          maxLength={200}
                          value={selectedSet.name}
                          onChange={(e) => {
                            const val = e.currentTarget.value;
                            updateSelectedSet((set) => ({ ...set, name: val }));
                          }}
                          style={{ flex: 1, minWidth: 220 }}
                        />
                        <Text size="xs" c="dimmed" ff="monospace" pb={8}>
                          Set ID: {selectedSet.id}
                        </Text>
                      </Group>

                      <Table.ScrollContainer minWidth={720}>
                        <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                          <Table.Thead>
                            <Table.Tr>
                              <Table.Th w={32} />
                              <Table.Th w={70}>Enabled</Table.Th>
                              <Table.Th>Prize</Table.Th>
                              <Table.Th>Value</Table.Th>
                              <Table.Th w={110}>Weight</Table.Th>
                              <Table.Th w={80}>Chance</Table.Th>
                              <Table.Th w={60}>Color</Table.Th>
                              <Table.Th w={110} />
                            </Table.Tr>
                          </Table.Thead>
                          {selectedSet.entries.map((entry, idx) => (
                            <Table.Tbody key={entry.id} {...entryDrag.getItemProps(idx)}>
                              <Table.Tr>
                                <Table.Td>
                                  <span
                                    {...entryDrag.getHandleProps(idx)}
                                    title="Drag to reorder"
                                    style={{ cursor: 'grab', display: 'inline-flex', alignItems: 'center' }}
                                  >
                                    <GripVertical size={15} />
                                  </span>
                                </Table.Td>
                                <Table.Td>
                                  <Checkbox
                                    aria-label="Enable prize"
                                    checked={entry.enabled}
                                    onChange={(e) =>
                                      handleUpdateEntry(selectedSet.id, entry.id, { enabled: e.currentTarget.checked })
                                    }
                                  />
                                </Table.Td>
                                <Table.Td>
                                  <TextInput
                                    size="xs"
                                    maxLength={300}
                                    aria-label="Prize label"
                                    value={entry.label}
                                    onChange={(e) =>
                                      handleUpdateEntry(selectedSet.id, entry.id, { label: e.currentTarget.value })
                                    }
                                  />
                                </Table.Td>
                                <Table.Td>
                                  <TextInput
                                    size="xs"
                                    aria-label="Prize value"
                                    value={entry.value}
                                    onChange={(e) =>
                                      handleUpdateEntry(selectedSet.id, entry.id, { value: e.currentTarget.value })
                                    }
                                  />
                                </Table.Td>
                                <Table.Td>
                                  <NumberInput
                                    size="xs"
                                    aria-label="Prize weight"
                                    min={0}
                                    max={1000000}
                                    step={0.25}
                                    value={entry.weight}
                                    onChange={(v) => {
                                      if (typeof v === 'number') {
                                        handleUpdateEntry(selectedSet.id, entry.id, { weight: v });
                                      }
                                    }}
                                  />
                                </Table.Td>
                                <Table.Td>
                                  <Text size="xs" fw={600}>
                                    {formatChance(selectedSet, entry)}
                                  </Text>
                                </Table.Td>
                                <Table.Td>
                                  <input
                                    type="color"
                                    aria-label="Prize color"
                                    value={entry.color || '#2ec4b6'}
                                    onChange={(e) =>
                                      handleUpdateEntry(selectedSet.id, entry.id, { color: e.currentTarget.value })
                                    }
                                    style={{ width: 38, height: 30, border: 'none', background: 'transparent', cursor: 'pointer' }}
                                  />
                                </Table.Td>
                                <Table.Td>
                                  <Group gap={4} wrap="nowrap">
                                    <Tooltip label="Move up">
                                      <ActionIcon
                                        size="sm"
                                        variant="subtle"
                                        disabled={idx === 0}
                                        aria-label="Move prize up"
                                        onClick={() => handleMoveEntry(idx, -1)}
                                      >
                                        <ArrowUp size={14} />
                                      </ActionIcon>
                                    </Tooltip>
                                    <Tooltip label="Move down">
                                      <ActionIcon
                                        size="sm"
                                        variant="subtle"
                                        disabled={idx === selectedSet.entries.length - 1}
                                        aria-label="Move prize down"
                                        onClick={() => handleMoveEntry(idx, 1)}
                                      >
                                        <ArrowDown size={14} />
                                      </ActionIcon>
                                    </Tooltip>
                                    <Tooltip label="Remove prize">
                                      <ActionIcon
                                        size="sm"
                                        variant="subtle"
                                        color="ptbError"
                                        aria-label="Remove prize"
                                        onClick={() => handleRemoveEntry(entry.id)}
                                      >
                                        <Trash2 size={14} />
                                      </ActionIcon>
                                    </Tooltip>
                                  </Group>
                                </Table.Td>
                              </Table.Tr>
                              <Table.Tr>
                                <Table.Td colSpan={8}>
                                  <MediaUrlPicker
                                    label="Prize Artwork"
                                    kind="image"
                                    value={entry.imageUrl ?? ''}
                                    entityKey={`ufoclaw-entry-${selectedSet.id}-${entry.id}`}
                                    onChange={(url) => handleUpdateEntry(selectedSet.id, entry.id, { imageUrl: url })}
                                  />
                                </Table.Td>
                              </Table.Tr>
                            </Table.Tbody>
                          ))}
                        </Table>
                      </Table.ScrollContainer>

                      <Group>
                        <Button size="xs" variant="light" leftSection={<Plus size={14} />} onClick={handleAddEntry}>
                          Add Prize
                        </Button>
                      </Group>
                    </Stack>
                  ) : (
                    <Text size="sm" c="dimmed">
                      No prize sets configured. Click Add Prize Set to create one.
                    </Text>
                  )}
                </Stack>
              </Paper>
            </Tabs.Panel>

            {/* TAB 2: VIEWER ENTRIES */}
            <Tabs.Panel value="viewers">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <Stack gap="md">
                  <Group gap="sm" align="center" wrap="wrap">
                    <Button
                      size="xs"
                      leftSection={<Users size={14} />}
                      disabled={busy}
                      onClick={handleOpenEntriesClick}
                    >
                      Open Fresh Entries
                    </Button>
                    <Button
                      size="xs"
                      variant="outline"
                      color="ptbWarning"
                      leftSection={<Lock size={14} />}
                      loading={controlMutation.isPending}
                      onClick={() => controlMutation.mutate({ operation: 'close' })}
                    >
                      Close Entries
                    </Button>
                    <Badge color={data.entriesOpen ? 'ptbSuccess' : 'gray'} variant="light">
                      {data.entriesOpen ? 'Entries open' : 'Entries closed'} · {data.viewers.length} viewers
                    </Badge>
                  </Group>

                  <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Viewer</Table.Th>
                        <Table.Th>Eligibility</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {data.viewers.length === 0 ? (
                        <Table.Tr>
                          <Table.Td colSpan={2}>
                            <Text size="sm" c="dimmed" ta="center" py="sm">
                              No viewers entered yet.
                            </Text>
                          </Table.Td>
                        </Table.Tr>
                      ) : (
                        data.viewers.map((viewer) => (
                          <Table.Tr key={viewer.id}>
                            <Table.Td>{viewer.label}</Table.Td>
                            <Table.Td>
                              <Badge
                                size="xs"
                                color={viewer.alreadySelected ? 'gray' : 'ptbSuccess'}
                                variant="light"
                              >
                                {viewer.alreadySelected ? 'Already selected' : 'Eligible'}
                              </Badge>
                            </Table.Td>
                          </Table.Tr>
                        ))
                      )}
                    </Table.Tbody>
                  </Table>
                </Stack>
              </Paper>
            </Tabs.Panel>

            {/* TAB 3: APPEARANCE & SOUND */}
            <Tabs.Panel value="appearance">
              <Grid gap="md" align="flex-start">
                <Grid.Col span={{ base: 12, md: 6 }}>
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Text fw={700} size="sm">
                        Behavior, Physics & Layout
                      </Text>

                      <Group gap="md" wrap="wrap">
                        <Switch
                          label="Enable UFO Claw"
                          checked={settings.enabled}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateSettings((cur) => ({ ...cur, enabled: checked }));
                          }}
                        />
                        <Switch
                          label="Remove winners until reset"
                          checked={settings.removeWinners}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateSettings((cur) => ({ ...cur, removeWinners: checked }));
                          }}
                        />
                      </Group>

                      <Group gap="md" wrap="wrap">
                        <Switch
                          label="Suspense drop and re-catch"
                          checked={settings.tease}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateSettings((cur) => ({ ...cur, tease: checked }));
                          }}
                        />
                        <Switch
                          label="Auto-hide after reveal"
                          checked={settings.autoHide}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateSettings((cur) => ({ ...cur, autoHide: checked }));
                          }}
                        />
                        <Switch
                          label="Show prize pit background"
                          checked={settings.pitBackgroundEnabled}
                          onChange={(e) => {
                            const checked = e.currentTarget.checked;
                            updateSettings((cur) => ({ ...cur, pitBackgroundEnabled: checked }));
                          }}
                        />
                      </Group>

                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <NumberInput
                          label="Suspense chance (%)"
                          min={0}
                          max={100}
                          step={5}
                          allowDecimal={false}
                          value={settings.slipChancePercent}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, slipChancePercent: v }))
                          }
                        />
                        <NumberInput
                          label="Maximum suspense drops"
                          min={0}
                          max={5}
                          allowDecimal={false}
                          value={settings.maxSuspenseDrops}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, maxSuspenseDrops: v }))
                          }
                        />
                      </SimpleGrid>

                      <Divider />

                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <NumberInput
                          label="Left Safe Gap (design px)"
                          description="1920x1080 scene coordinates"
                          min={0}
                          max={800}
                          step={20}
                          allowDecimal={false}
                          value={settings.leftSafeGapPixels}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, leftSafeGapPixels: v }))
                          }
                        />
                        <NumberInput
                          label="Right Safe Gap (design px)"
                          description="1920x1080 scene coordinates"
                          min={0}
                          max={800}
                          step={20}
                          allowDecimal={false}
                          value={settings.rightSafeGapPixels}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, rightSafeGapPixels: v }))
                          }
                        />
                      </SimpleGrid>

                      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="sm">
                        <NumberInput
                          label="Grab Duration (Seconds)"
                          min={3}
                          max={120}
                          value={settings.durationSeconds}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, durationSeconds: v }))
                          }
                        />
                        <NumberInput
                          label="Reveal Hold (Seconds)"
                          min={1}
                          max={60}
                          value={settings.revealSeconds}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, revealSeconds: v }))
                          }
                        />
                        <NumberInput
                          label="Travel Speed"
                          min={0.25}
                          max={3}
                          step={0.25}
                          value={settings.movementSpeed}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            updateSettings((cur) => ({ ...cur, movementSpeed: v }))
                          }
                        />
                      </SimpleGrid>
                    </Stack>
                  </Paper>
                </Grid.Col>

                <Grid.Col span={{ base: 12, md: 6 }}>
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Text fw={700} size="sm">
                        Artwork & Sound Effects
                      </Text>

                      <Switch
                        label="Sound"
                        checked={settings.soundEnabled}
                        onChange={(e) => {
                          const checked = e.currentTarget.checked;
                          updateSettings((cur) => ({ ...cur, soundEnabled: checked }));
                        }}
                      />

                      <DecibelVolumeSlider
                        label="Volume"
                        valueDb={gainToDb(settings.volume)}
                        onChange={(db) =>
                          updateSettings((cur) => ({ ...cur, volume: dbToGain(db) }))
                        }
                        disabled={!settings.soundEnabled}
                      />

                      <MediaUrlPicker
                        label="UFO Artwork"
                        kind="image"
                        value={settings.vesselImageUrl ?? ''}
                        entityKey="ufoclaw-vessel"
                        onChange={(url) =>
                          updateSettings((cur) => ({ ...cur, vesselImageUrl: url }))
                        }
                      />

                      <MediaUrlPicker
                        label="Grab Sound"
                        kind="audio"
                        showPreview={false}
                        value={settings.grabSoundUrl ?? ''}
                        entityKey="ufoclaw-grab-sound"
                        onChange={(url) =>
                          updateSettings((cur) => ({ ...cur, grabSoundUrl: url }))
                        }
                      />

                      <MediaUrlPicker
                        label="Reveal Sound"
                        kind="audio"
                        showPreview={false}
                        value={settings.revealSoundUrl ?? ''}
                        entityKey="ufoclaw-reveal-sound"
                        onChange={(url) =>
                          updateSettings((cur) => ({ ...cur, revealSoundUrl: url }))
                        }
                      />
                    </Stack>
                  </Paper>
                </Grid.Col>
              </Grid>
            </Tabs.Panel>

            {/* TAB 4: MESSAGES & CHAT */}
            <Tabs.Panel value="messages">
              <Stack gap="md">
                <Paper withBorder p="md" radius="sm" className="ptb-surface">
                  <Group justify="space-between" align="center" wrap="wrap" gap="md">
                    <div>
                      <Text fw={700} size="sm">
                        Claw Chat Broadcasts
                      </Text>
                      <Text size="sm" c="dimmed">
                        Sends the announcements and results below to chat. If an action already posts the result, turn one of them off. Replies to !joinclaw are always sent unless you clear them.
                      </Text>
                    </div>
                    <Switch
                      label="Announce Claw Status in Chat"
                      checked={settings.announceSessionStatusInChat}
                      onChange={(e) => {
                        const checked = e.currentTarget.checked;
                        updateSettings((cur) => ({ ...cur, announceSessionStatusInChat: checked }));
                      }}
                    />
                  </Group>
                </Paper>
                <UfoClawMessagesEditor
                  messages={settings.messages}
                  defaultMessages={data.defaultMessages}
                  onChange={(messages) => updateSettings((cur) => ({ ...cur, messages }))}
                />
              </Stack>
            </Tabs.Panel>

            {/* TAB 5: AUTOMATION */}
            <Tabs.Panel value="automation">
              <Paper withBorder p="md" radius="sm" className="ptb-surface">
                <GameOutcomeAutomationPanel
                  defaultCommandName="joinclaw"
                  gameTitle="UFO Claw"
                  enabled={activeTab === 'automation'}
                />
              </Paper>
            </Tabs.Panel>
          </Tabs>
        </Stack>
      )}

      {/* Confirmation Modals */}
      <Modal
        opened={confirmDeleteSetOpen}
        onClose={() => setConfirmDeleteSetOpen(false)}
        title="Delete Prize Set"
        centered
        size="sm"
      >
        <Stack gap="md">
          <Text size="sm">
            Delete <b>{selectedSet?.name}</b>? Save settings to apply.
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button variant="default" onClick={() => setConfirmDeleteSetOpen(false)}>
              Cancel
            </Button>
            <Button color="ptbError" onClick={handleConfirmDeleteSet}>
              Delete
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal
        opened={confirmOpenEntriesOpen}
        onClose={() => {
          if (!controlMutation.isPending) setConfirmOpenEntriesOpen(false);
        }}
        closeOnClickOutside={!controlMutation.isPending}
        closeOnEscape={!controlMutation.isPending}
        withCloseButton={!controlMutation.isPending}
        title="Open Fresh Entries"
        centered
        size="sm"
      >
        <Stack gap="md">
          <Text size="sm">Clear the current viewer roster and removed winners?</Text>
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={controlMutation.isPending}
              onClick={() => setConfirmOpenEntriesOpen(false)}
            >
              Cancel
            </Button>
            <Button
              color="ptbPrimary"
              loading={controlMutation.isPending}
              onClick={() =>
                controlMutation.mutate({ operation: 'open', mode: 'viewers', prizeSetId: selectedSetId })
              }
            >
              Open Fresh
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal
        opened={confirmResetWinnersOpen}
        onClose={() => {
          if (!controlMutation.isPending) setConfirmResetWinnersOpen(false);
        }}
        closeOnClickOutside={!controlMutation.isPending}
        closeOnEscape={!controlMutation.isPending}
        withCloseButton={!controlMutation.isPending}
        title="Reset Winners"
        centered
        size="sm"
      >
        <Stack gap="md">
          <Text size="sm">Restore all removed entries in the current pool?</Text>
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={controlMutation.isPending}
              onClick={() => setConfirmResetWinnersOpen(false)}
            >
              Cancel
            </Button>
            <Button
              color="ptbWarning"
              loading={controlMutation.isPending}
              onClick={() => controlMutation.mutate({ operation: 'reset' })}
            >
              Reset
            </Button>
          </Group>
        </Stack>
      </Modal>
    </OverlayGameLayout>
  );
}
