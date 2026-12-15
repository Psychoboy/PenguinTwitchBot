import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Divider,
  Grid,
  Group,
  Modal,
  NumberInput,
  Paper,
  Progress,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Tabs,
  Text,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Compass,
  FlaskConical,
  Gift,
  History,
  MessageSquare,
  Palette,
  Play,
  RefreshCw,
  Rocket,
  RotateCcw,
  Route,
  Save,
  SkipForward,
  Sparkles,
  Square,
  Users,
} from 'lucide-react';
import { useRef, useState } from 'react';
import {
  assignStarshipCrewRole,
  clearStarshipCrewRole,
  CONTROL_RANK_OPTIONS,
  type CrewRoleId,
  fetchStarshipAdminState,
  resetStarshipAll,
  saveStarshipSection,
  triggerStarshipLiveControl,
  type StarshipAdminStateDto,
  type StarshipExpeditionSettingsDto,
  type StarshipExpeditionSnapshotDto,
  type StarshipSectionKey,
  type StarshipShipUpgradeDto,
} from '../../../api/starshipApi';
import { ConfirmResetDefaultsModal } from './shared/ConfirmResetDefaultsModal';
import { OverlayGameLayout } from './shared/OverlayGameLayout';
import { StarshipAppearanceAudioTab } from './starship/StarshipAppearanceAudioTab';
import { StarshipCrewRolesTab } from './starship/StarshipCrewRolesTab';
import { StarshipEventCatalogTab } from './starship/StarshipEventCatalogTab';
import { StarshipHistoryTab } from './starship/StarshipHistoryTab';
import { StarshipLiveCrewRolesPanel } from './starship/StarshipLiveCrewRolesPanel';
import { StarshipMessagesTab } from './starship/StarshipMessagesTab';
import { StarshipRewardProfilesTab } from './starship/StarshipRewardProfilesTab';
import { StarshipRoutesSectorsTab } from './starship/StarshipRoutesSectorsTab';
import { StarshipShipSettingsEditor } from './starship/StarshipShipControls';
import { StarshipTestBalanceTab } from './starship/StarshipTestBalanceTab';

export function describeShipUpgrade(upgrade: StarshipShipUpgradeDto): string {
  const parts: string[] = [];
  if (upgrade.successChanceBonusPercent > 0) parts.push(`+${upgrade.successChanceBonusPercent}% success`);
  if (upgrade.travelSuppliesDiscount > 0) parts.push(`-${upgrade.travelSuppliesDiscount} travel supplies`);
  if (upgrade.hullDamageReductionPercent > 0) parts.push(`-${upgrade.hullDamageReductionPercent}% hull damage`);
  if (upgrade.pointLossReductionPercent > 0) parts.push(`-${upgrade.pointLossReductionPercent}% point loss`);
  if (upgrade.rewardBonusPercent > 0) parts.push(`+${upgrade.rewardBonusPercent}% rewards`);
  return parts.length > 0 ? `${upgrade.name} (${parts.join(', ')})` : upgrade.name;
}

const STATUS_NAMES: Record<number, string> = {
  0: 'Cruising',
  1: 'Event Open',
  2: 'Returned',
  3: 'Aborted',
  4: 'Boarding',
};

function isLiveStatus(snapshot?: StarshipExpeditionSnapshotDto | null): boolean {
  if (!snapshot) return false;
  return snapshot.status === 0 || snapshot.status === 1 || snapshot.status === 4;
}

function mergeSavedSection(
  draftSettings: StarshipExpeditionSettingsDto,
  serverSettings: StarshipExpeditionSettingsDto,
  section: StarshipSectionKey,
): StarshipExpeditionSettingsDto {
  switch (section) {
    case 'expedition':
      return {
        ...draftSettings,
        legCount: serverSettings.legCount,
        minimumEventIntervalMinutes: serverSettings.minimumEventIntervalMinutes,
        maximumEventIntervalMinutes: serverSettings.maximumEventIntervalMinutes,
        stationIntervalLegs: serverSettings.stationIntervalLegs,
        eventVoteDurationSeconds: serverSettings.eventVoteDurationSeconds,
        boardingDurationSeconds: serverSettings.boardingDurationSeconds,
        gameEnabled: serverSettings.gameEnabled,
        activeCrewRewardsOnly: serverSettings.activeCrewRewardsOnly,
        controlCommandMinimumRank: serverSettings.controlCommandMinimumRank,
      };
    case 'ship-systems':
      return { ...draftSettings, shipSystems: serverSettings.shipSystems };
    case 'crew-roles':
      return { ...draftSettings, crewRoles: serverSettings.crewRoles };
    case 'routes':
      return {
        ...draftSettings,
        customRoutes: serverSettings.customRoutes,
        disabledBuiltInRoutes: serverSettings.disabledBuiltInRoutes,
        eventOnlyRoutes: serverSettings.eventOnlyRoutes,
      };
    case 'sectors':
      return {
        ...draftSettings,
        customSectors: serverSettings.customSectors,
        disabledBuiltInSectors: serverSettings.disabledBuiltInSectors,
      };
    case 'reward-profiles':
      return {
        ...draftSettings,
        rewardProfiles: serverSettings.rewardProfiles,
        eventRewardProfileIds: serverSettings.eventRewardProfileIds,
        eventCatalog: serverSettings.eventCatalog,
      };
    case 'appearance':
      return { ...draftSettings, appearance: serverSettings.appearance };
    case 'messages':
      return {
        ...draftSettings,
        announceSessionStatusInChat: serverSettings.announceSessionStatusInChat,
        sessionStartChatMessageTemplate: serverSettings.sessionStartChatMessageTemplate,
        sessionEndChatMessageTemplate: serverSettings.sessionEndChatMessageTemplate,
        messages: serverSettings.messages,
      };
    case 'audio':
      return {
        ...draftSettings,
        boardingOpenSound: serverSettings.boardingOpenSound,
        emergencyReturnSound: serverSettings.emergencyReturnSound,
        eventTypeOpenSounds: serverSettings.eventTypeOpenSounds,
      };
  }
}

export function StarshipExpeditionPage() {
  const queryClient = useQueryClient();
  const [activeTab, setActiveTab] = useState<string | null>('voyage');
  const [draft, setDraft] = useState<{
    settings: StarshipExpeditionSettingsDto;
    sectionRevs: Partial<Record<StarshipSectionKey, number>>;
  } | null>(null);
  const [resetOpen, setResetOpen] = useState(false);
  const [stopConfirmOpen, setStopConfirmOpen] = useState(false);
  const [catalogPendingCount, setCatalogPendingCount] = useState(0);

  const nextRevRef = useRef(0);
  const mutationSeqRef = useRef(0);
  const liveSeqRef = useRef(0);

  const query = useQuery({
    queryKey: ['admin-starship-state'],
    queryFn: ({ signal }) => fetchStarshipAdminState(signal),
  });

  const data = query.data;
  const settings = draft?.settings ?? data?.settings ?? null;
  const live = data?.liveSnapshot ?? null;
  const liveActive = isLiveStatus(live);

  const patchSection = (
    section: StarshipSectionKey,
    updater:
      | Partial<StarshipExpeditionSettingsDto>
      | ((prev: StarshipExpeditionSettingsDto) => Partial<StarshipExpeditionSettingsDto>),
  ) => {
    setDraft((prev) => {
      const base = prev?.settings ?? query.data?.settings;
      if (!base) return prev;
      nextRevRef.current += 1;
      const patch = typeof updater === 'function' ? updater(base) : updater;
      return {
        settings: { ...base, ...patch },
        sectionRevs: { ...(prev?.sectionRevs ?? {}), [section]: nextRevRef.current },
      };
    });
  };

  const patchSettings = (patch: Partial<StarshipExpeditionSettingsDto>) => {
    const inferred: StarshipSectionKey =
      'shipSystems' in patch
        ? 'ship-systems'
        : 'customRoutes' in patch || 'disabledBuiltInRoutes' in patch || 'eventOnlyRoutes' in patch
          ? 'routes'
          : 'customSectors' in patch || 'disabledBuiltInSectors' in patch
            ? 'sectors'
            : 'rewardProfiles' in patch || 'eventRewardProfileIds' in patch || 'eventCatalog' in patch
              ? 'reward-profiles'
              : 'appearance' in patch
                ? 'appearance'
                : 'messages' in patch ||
                    'announceSessionStatusInChat' in patch ||
                    'sessionStartChatMessageTemplate' in patch ||
                    'sessionEndChatMessageTemplate' in patch
                  ? 'messages'
                  : 'boardingOpenSound' in patch ||
                      'emergencyReturnSound' in patch ||
                      'eventTypeOpenSounds' in patch
                    ? 'audio'
                    : 'expedition';
    patchSection(inferred, patch);
  };

  const setCachedAdminState = (updated: StarshipAdminStateDto, capturedLiveSeq: number) => {
    queryClient.setQueryData<StarshipAdminStateDto>(['admin-starship-state'], (prev) => {
      if (prev && liveSeqRef.current > capturedLiveSeq) {
        return { ...updated, liveSnapshot: prev.liveSnapshot };
      }
      return updated;
    });
  };

  const applyLiveSnapshot = (snapshot: StarshipExpeditionSnapshotDto | null) => {
    liveSeqRef.current += 1;
    queryClient.setQueryData<StarshipAdminStateDto>(['admin-starship-state'], (prev) => {
      if (!prev) return prev;
      const current = prev.liveSnapshot;
      const isStale = snapshot && current && Date.parse(snapshot.updatedAtUtc) < Date.parse(current.updatedAtUtc);
      return isStale ? prev : { ...prev, liveSnapshot: snapshot };
    });
  };

  const saveSectionMutation = useMutation({
    mutationFn: (vars: {
      section: StarshipSectionKey;
      label: string;
      payload: StarshipExpeditionSettingsDto;
      sectionRev: number | undefined;
      seq: number;
      liveSeq: number;
    }) => saveStarshipSection(vars.section, vars.payload),
    onSuccess: (updated, vars) => {
      if (vars.seq !== mutationSeqRef.current) return;
      setCachedAdminState(updated, vars.liveSeq);
      setDraft((prev) => {
        if (!prev) return null;
        const nextRevs = { ...prev.sectionRevs };
        const sectionUnchangedSinceSave = prev.sectionRevs[vars.section] === vars.sectionRev;
        if (sectionUnchangedSinceSave) {
          delete nextRevs[vars.section];
        }
        if (Object.keys(nextRevs).length === 0) {
          return null;
        }
        return {
          settings: sectionUnchangedSinceSave
            ? mergeSavedSection(prev.settings, updated.settings, vars.section)
            : prev.settings,
          sectionRevs: nextRevs,
        };
      });
      if (updated.warning) {
        notifications.show({ color: 'ptbWarning', message: updated.warning });
      }
      notifications.show({ color: 'ptbSuccess', message: `${vars.label} saved.` });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save Starship settings.',
      });
    },
  });

  const resetMutation = useMutation({
    mutationFn: (vars: { seq: number; liveSeq: number }) => {
      void vars.seq;
      void vars.liveSeq;
      return resetStarshipAll();
    },
    onSuccess: (updated, vars) => {
      if (vars.seq !== mutationSeqRef.current) return;
      setDraft(null);
      setResetOpen(false);
      setCachedAdminState(updated, vars.liveSeq);
      if (updated.warning) {
        notifications.show({ color: 'ptbWarning', message: updated.warning });
      }
      notifications.show({
        color: 'ptbWarning',
        message: 'All Starship settings reset to defaults.',
      });
    },
    onError: (err) => {
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to reset Starship settings.',
      });
    },
  });

  const liveControlMutation = useMutation({
    mutationFn: (action: 'start' | 'advance' | 'stop') => triggerStarshipLiveControl(action),
    onSuccess: (snapshot, action) => {
      applyLiveSnapshot(snapshot);
      if (action === 'stop') setStopConfirmOpen(false);
      notifications.show({
        color: action === 'stop' ? 'ptbWarning' : 'ptbSuccess',
        message:
          action === 'start'
            ? 'Starship Expedition started!'
            : action === 'advance'
              ? 'Expedition advanced.'
              : 'Starship Expedition stopped.',
      });
    },
    onError: (err, action) => {
      if (action === 'stop') {
        setStopConfirmOpen(false);
        void queryClient.invalidateQueries({ queryKey: ['admin-starship-state'] });
      }
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Live expedition action failed.',
      });
    },
  });

  const crewRoleMutation = useMutation({
    mutationFn: (
      vars: { kind: 'assign'; roleId: CrewRoleId; userId: string } | { kind: 'clear'; roleId: CrewRoleId; keepVacant: boolean },
    ) =>
      vars.kind === 'assign'
        ? assignStarshipCrewRole(vars.roleId, vars.userId)
        : clearStarshipCrewRole(vars.roleId, vars.keepVacant),
    onSuccess: (snapshot, vars) => {
      applyLiveSnapshot(snapshot);
      notifications.show({
        color: 'ptbSuccess',
        message: vars.kind === 'assign' ? 'Crew role assigned.' : 'Crew role cleared.',
      });
    },
    onError: (err) => {
      void queryClient.invalidateQueries({ queryKey: ['admin-starship-state'] });
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Crew role change failed.',
      });
    },
  });

  const busy = saveSectionMutation.isPending || resetMutation.isPending || catalogPendingCount > 0;

  const saveSection = (section: StarshipSectionKey, label: string) => {
    if (!settings || busy) return;
    mutationSeqRef.current += 1;
    saveSectionMutation.mutate({
      section,
      label,
      payload: settings,
      sectionRev: draft?.sectionRevs[section],
      seq: mutationSeqRef.current,
      liveSeq: liveSeqRef.current,
    });
  };

  const beginCatalogMutation = () => {
    mutationSeqRef.current += 1;
    setCatalogPendingCount((c) => c + 1);
    return { seq: mutationSeqRef.current, liveSeq: liveSeqRef.current };
  };

  const endCatalogMutation = () => {
    setCatalogPendingCount((c) => Math.max(0, c - 1));
  };

  const handleCatalogStateUpdated = (
    updated: StarshipAdminStateDto,
    token: { seq: number; liveSeq: number },
  ) => {
    if (token.seq !== mutationSeqRef.current) return;
    const prevServerProfileIds = new Set(
      (queryClient.getQueryData<StarshipAdminStateDto>(['admin-starship-state'])?.settings
        .rewardProfiles ?? []).map((p) => p.id.toLowerCase()),
    );
    setCachedAdminState(updated, token.liveSeq);
    setDraft((prev) => {
      if (!prev) return null;
      const keepDraftRewards = prev.sectionRevs['reward-profiles'] !== undefined;
      if (!keepDraftRewards) {
        return {
          ...prev,
          settings: {
            ...prev.settings,
            eventCatalog: updated.settings.eventCatalog,
            rewardProfiles: updated.settings.rewardProfiles,
          },
        };
      }
      // Merge newly persisted reward profiles (e.g. event-owned profiles created on save)
      // without overwriting local edits or restoring explicitly removed profiles.
      const draftIds = new Set(prev.settings.rewardProfiles.map((p) => p.id.toLowerCase()));
      const newlyPersisted = updated.settings.rewardProfiles.filter(
        (p) => !prevServerProfileIds.has(p.id.toLowerCase()) && !draftIds.has(p.id.toLowerCase()),
      );
      return {
        ...prev,
        settings: {
          ...prev.settings,
          eventCatalog: updated.settings.eventCatalog,
          rewardProfiles:
            newlyPersisted.length > 0
              ? [...prev.settings.rewardProfiles, ...newlyPersisted]
              : prev.settings.rewardProfiles,
        },
      };
    });
    if (updated.warning) {
      notifications.show({ color: 'ptbWarning', message: updated.warning });
    }
  };

  const overlayUrl = data?.overlayKey
    ? `/starship-status.html?key=${encodeURIComponent(data.overlayKey)}`
    : '/starship-status.html';

  return (
    <OverlayGameLayout
      helpTopic="starship-game"
      title="Starship Expedition"
      description="Cooperative multi-leg space voyage with crew voting, ship hull & supplies, branching events, reward profiles, and live overlays."
      icon={<Rocket size={26} color="var(--ptb-primary)" />}
      featureEnabled={data?.dropGamesEnabled ?? true}
      isLoading={query.isLoading}
      error={
        query.isError
          ? query.error instanceof Error
            ? query.error.message
            : 'Could not load Starship Expedition settings.'
          : null
      }
      onRetry={() => void query.refetch()}
      overlayUrl={overlayUrl}
      onSave={() => saveSection('expedition', 'Expedition configuration')}
      saving={saveSectionMutation.isPending}
      saveDisabled={!settings || busy}
      saveLabel="Save Voyage Config"
      headerActions={
        settings && (
          <>
            <Switch
              size="sm"
              label="Enable Starship"
              checked={settings.gameEnabled}
              onChange={(e) => patchSettings({ gameEnabled: e.currentTarget.checked })}
            />
            <Button
              size="sm"
              variant="outline"
              color="ptbError"
              leftSection={<RotateCcw size={14} />}
              disabled={busy}
              onClick={() => setResetOpen(true)}
            >
              Reset All
            </Button>
          </>
        )
      }
    >
      {settings && data && (
        <Stack gap="md">
          {/* Persistent Live Expedition Control Bar */}
          <Paper withBorder p="sm" radius="sm" className="ptb-surface">
            <Group justify="space-between" align="center" wrap="wrap" gap="sm">
              <Group gap="sm" wrap="wrap">
                <Badge color={liveActive ? 'ptbSuccess' : 'gray'} variant="light" size="md">
                  {live ? `${live.ship?.name || 'Starship'}: ${STATUS_NAMES[live.status] ?? live.status}` : 'No Active Voyage'}
                </Badge>
                {live && (
                  <Text size="xs" c="dimmed">
                    Leg {live.currentLeg}/{live.legCount} · {live.crew.length} crew
                  </Text>
                )}
                {live?.shipSystems?.integrationEnabled && (
                  <Group gap="xs">
                    <Text size="xs">
                      Hull <b>{live.shipSystems.hull}/{live.shipSystems.rules.maximumHull}</b>
                    </Text>
                    <Progress
                      value={(100 * live.shipSystems.hull) / Math.max(1, live.shipSystems.rules.maximumHull)}
                      color={live.shipSystems.hull <= live.shipSystems.rules.maximumHull / 4 ? 'ptbError' : 'ptbSuccess'}
                      w={64}
                      size="sm"
                    />
                    <Text size="xs">
                      Supplies <b>{live.shipSystems.supplies}/100</b>
                    </Text>
                    <Progress
                      value={live.shipSystems.supplies}
                      color={live.shipSystems.supplies === 0 ? 'ptbWarning' : 'ptbInfo'}
                      w={64}
                      size="sm"
                    />
                  </Group>
                )}
              </Group>

              <Group gap="xs" wrap="wrap">
                <Button
                  size="xs"
                  color="ptbSuccess"
                  leftSection={<Play size={13} />}
                  loading={liveControlMutation.isPending}
                  disabled={liveControlMutation.isPending || liveActive || !data.settings.gameEnabled}
                  onClick={() => liveControlMutation.mutate('start')}
                >
                  Start Voyage
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  leftSection={<SkipForward size={13} />}
                  loading={liveControlMutation.isPending}
                  disabled={liveControlMutation.isPending || !liveActive}
                  onClick={() => liveControlMutation.mutate('advance')}
                >
                  {live?.status === 4 ? 'Launch Now' : 'Advance Event'}
                </Button>
                <Button
                  size="xs"
                  variant="outline"
                  color="ptbError"
                  leftSection={<Square size={13} />}
                  disabled={liveControlMutation.isPending || !liveActive}
                  onClick={() => setStopConfirmOpen(true)}
                >
                  Stop
                </Button>
                <Tooltip label="Refresh live status">
                  <ActionIcon
                    size="md"
                    variant="subtle"
                    aria-label="Refresh live status"
                    onClick={() => void query.refetch()}
                  >
                    <RefreshCw size={14} />
                  </ActionIcon>
                </Tooltip>
              </Group>
            </Group>

            {live && (live.shipSystems?.integrationEnabled || live.voyageOutcome || live.returnReason) && (
              <Stack gap={4} mt="xs">
                {live.shipSystems?.integrationEnabled && (
                  <Text size="xs" c="dimmed">
                    Pending bonus +{live.shipSystems.pendingSuccessBonusPercent} pp | Active bonus +
                    {live.shipSystems.activeSuccessBonusPercent} pp
                  </Text>
                )}
                {live.shipSystems?.integrationEnabled && live.shipSystems.activeUpgrades.length > 0 && (
                  <Text size="xs" c="ptbSuccess">
                    Upgrades: {live.shipSystems.activeUpgrades.map(describeShipUpgrade).join(', ')}
                  </Text>
                )}
                {live.voyageOutcome && (
                  <Group gap="xs">
                    <Badge size="sm" color="ptbInfo" variant="light" tt="none">
                      Voyage: {live.voyageOutcome}
                    </Badge>
                  </Group>
                )}
                {live.returnReason && (
                  <Alert color="ptbWarning" variant="light" py={6}>
                    <Text size="xs">Return reason: {live.returnReason}</Text>
                  </Alert>
                )}
              </Stack>
            )}

            {liveActive && live?.crewRoles && (
              <>
                <Divider my="xs" />
                <StarshipLiveCrewRolesPanel
                  snapshot={live}
                  busy={crewRoleMutation.isPending}
                  onAssign={(roleId, userId) => crewRoleMutation.mutate({ kind: 'assign', roleId, userId })}
                  onClear={(roleId, keepVacant) => crewRoleMutation.mutate({ kind: 'clear', roleId, keepVacant })}
                />
              </>
            )}

            {live?.currentEvent && (
              <>
                <Divider my="xs" />
                <Group justify="space-between" wrap="wrap" gap="xs">
                  <div>
                    <Text size="xs" fw={700}>
                      Active Event: {live.currentEvent.title} ({live.currentEvent.sector})
                    </Text>
                    <Text size="xs" c="dimmed">{live.currentEvent.description}</Text>
                  </div>
                  <Badge size="xs" variant="outline">
                    Votes: {(live.currentEvent.votes ?? []).length} / {live.crew.length}
                  </Badge>
                </Group>
                {data.liveEventRewardPreview && (
                  <Alert color="ptbInfo" variant="light" py={6} mt="xs">
                    <Text size="xs">{data.liveEventRewardPreview}</Text>
                  </Alert>
                )}
              </>
            )}
          </Paper>

          {/* Clean 9-Tab Workspace */}
          <Tabs value={activeTab} onChange={setActiveTab} keepMounted={false}>
            <Tabs.List mb="md">
              <Tabs.Tab value="voyage" leftSection={<Compass size={14} />}>
                Voyage & Ship
              </Tabs.Tab>
              <Tabs.Tab value="crew-roles" leftSection={<Users size={14} />}>
                Crew Roles
              </Tabs.Tab>
              <Tabs.Tab value="events" leftSection={<Sparkles size={14} />}>
                Event Catalog ({settings.eventCatalog.length})
              </Tabs.Tab>
              <Tabs.Tab value="routes" leftSection={<Route size={14} />}>
                Routes & Sectors
              </Tabs.Tab>
              <Tabs.Tab value="rewards" leftSection={<Gift size={14} />}>
                Reward Profiles
              </Tabs.Tab>
              <Tabs.Tab value="test" leftSection={<FlaskConical size={14} />}>
                Test & Balance
              </Tabs.Tab>
              <Tabs.Tab value="appearance" leftSection={<Palette size={14} />}>
                Appearance & Audio
              </Tabs.Tab>
              <Tabs.Tab value="messages" leftSection={<MessageSquare size={14} />}>
                Messages & Automation
              </Tabs.Tab>
              <Tabs.Tab value="history" leftSection={<History size={14} />}>
                History
              </Tabs.Tab>
            </Tabs.List>

            {/* TAB 1: VOYAGE & SHIP SYSTEMS */}
            <Tabs.Panel value="voyage">
              <Grid gap="md" align="flex-start">
                <Grid.Col span={{ base: 12, lg: 6 }}>
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Group justify="space-between" align="center">
                        <Text fw={700} size="sm">Expedition Configuration</Text>
                        <Button
                          size="xs"
                          leftSection={<Save size={13} />}
                          loading={saveSectionMutation.isPending}
                          disabled={busy}
                          onClick={() => saveSection('expedition', 'Expedition configuration')}
                        >
                          Save Expedition Config
                        </Button>
                      </Group>

                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <NumberInput
                          label="Voyage Legs"
                          min={1}
                          max={data.metadata.maximumLegCount}
                          allowDecimal={false}
                          value={settings.legCount}
                          onChange={(v) => typeof v === 'number' && patchSettings({ legCount: v })}
                        />
                        <NumberInput
                          label="Base Stop Interval (Legs)"
                          description="Station stops spread through the voyage"
                          min={1}
                          max={data.metadata.maximumLegCount}
                          allowDecimal={false}
                          value={settings.stationIntervalLegs}
                          onChange={(v) =>
                            typeof v === 'number' && patchSettings({ stationIntervalLegs: v })
                          }
                        />
                        <NumberInput
                          label="Min Event Interval (Minutes)"
                          min={1}
                          max={data.metadata.maximumEventIntervalLimitMinutes}
                          allowDecimal={false}
                          value={settings.minimumEventIntervalMinutes}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            patchSettings({ minimumEventIntervalMinutes: v })
                          }
                        />
                        <NumberInput
                          label="Max Event Interval (Minutes)"
                          min={1}
                          max={data.metadata.maximumEventIntervalLimitMinutes}
                          allowDecimal={false}
                          value={settings.maximumEventIntervalMinutes}
                          onChange={(v) =>
                            typeof v === 'number' &&
                            patchSettings({ maximumEventIntervalMinutes: v })
                          }
                        />
                        <NumberInput
                          label="Event Vote Window (Seconds)"
                          min={10}
                          max={300}
                          allowDecimal={false}
                          value={settings.eventVoteDurationSeconds}
                          onChange={(v) =>
                            typeof v === 'number' && patchSettings({ eventVoteDurationSeconds: v })
                          }
                        />
                        <NumberInput
                          label="Crew Boarding Window (Seconds)"
                          min={10}
                          max={300}
                          allowDecimal={false}
                          value={settings.boardingDurationSeconds}
                          onChange={(v) =>
                            typeof v === 'number' && patchSettings({ boardingDurationSeconds: v })
                          }
                        />
                      </SimpleGrid>

                      <Switch
                        label="Only Reward Active Crew"
                        checked={settings.activeCrewRewardsOnly}
                        onChange={(e) =>
                          patchSettings({ activeCrewRewardsOnly: e.currentTarget.checked })
                        }
                      />

                      <Select
                        label="Control Command Minimum Rank"
                        description="Minimum rank to run !starship start, stop, and advance from chat."
                        allowDeselect={false}
                        data={CONTROL_RANK_OPTIONS}
                        value={String(settings.controlCommandMinimumRank)}
                        onChange={(v) =>
                          v !== null &&
                          patchSettings({ controlCommandMinimumRank: Number.parseInt(v, 10) })
                        }
                      />
                    </Stack>
                  </Paper>
                </Grid.Col>

                <Grid.Col span={{ base: 12, lg: 6 }}>
                  <Paper withBorder p="md" radius="sm" className="ptb-surface">
                    <Stack gap="sm">
                      <Group justify="flex-end">
                        <Button
                          size="xs"
                          leftSection={<Save size={13} />}
                          loading={saveSectionMutation.isPending}
                          disabled={busy}
                          onClick={() => saveSection('ship-systems', 'Ship systems')}
                        >
                          Save Ship Systems
                        </Button>
                      </Group>
                      <StarshipShipSettingsEditor
                        settings={settings.shipSystems}
                        onChange={(patch) =>
                          patchSection('ship-systems', (prev) => ({
                            shipSystems: { ...prev.shipSystems, ...patch },
                          }))
                        }
                      />
                    </Stack>
                  </Paper>
                </Grid.Col>
              </Grid>
            </Tabs.Panel>

            <Tabs.Panel value="crew-roles">
              <StarshipCrewRolesTab
                settings={settings.crewRoles}
                shipSystemsEnabled={settings.shipSystems.enabled}
                pointTypes={data.pointTypes}
                saving={busy}
                onChange={(patch) =>
                  patchSection('crew-roles', (prev) => ({ crewRoles: { ...prev.crewRoles, ...patch } }))
                }
                onSave={() => saveSection('crew-roles', 'Crew roles')}
              />
            </Tabs.Panel>

            {/* TAB 2: EVENT CATALOG & GUIDED BUILDER */}
            <Tabs.Panel value="events">
              <StarshipEventCatalogTab
                settings={settings}
                metadata={data.metadata}
                pointTypes={data.pointTypes}
                actions={data.actions}
                disabled={busy}
                onBeginMutation={beginCatalogMutation}
                onEndMutation={endCatalogMutation}
                onStateUpdated={handleCatalogStateUpdated}
              />
            </Tabs.Panel>

            {/* TAB 3: ROUTES & SECTORS */}
            <Tabs.Panel value="routes">
              <StarshipRoutesSectorsTab
                settings={settings}
                metadata={data.metadata}
                saving={busy}
                onPatch={patchSettings}
                onSaveRoutes={() => saveSection('routes', 'Routes')}
                onSaveSectors={() => saveSection('sectors', 'Sectors')}
              />
            </Tabs.Panel>

            {/* TAB 4: REWARD PROFILES */}
            <Tabs.Panel value="rewards">
              <StarshipRewardProfilesTab
                settings={settings}
                metadata={data.metadata}
                pointTypes={data.pointTypes}
                actions={data.actions}
                saving={busy}
                onPatch={patchSettings}
                onSave={() => saveSection('reward-profiles', 'Reward profiles')}
              />
            </Tabs.Panel>

            {/* TAB 5: TEST & BALANCE */}
            <Tabs.Panel value="test">
              <StarshipTestBalanceTab settings={settings} metadata={data.metadata} />
            </Tabs.Panel>

            {/* TAB 6: APPEARANCE & AUDIO */}
            <Tabs.Panel value="appearance">
              <StarshipAppearanceAudioTab
                settings={settings}
                metadata={data.metadata}
                saving={busy}
                onPatch={patchSettings}
                onSaveAppearance={() => saveSection('appearance', 'Appearance')}
                onSaveAudio={() => saveSection('audio', 'Audio settings')}
              />
            </Tabs.Panel>

            {/* TAB 7: MESSAGES & AUTOMATION */}
            <Tabs.Panel value="messages">
              <StarshipMessagesTab
                settings={settings}
                defaultMessages={data.defaultMessages}
                active={activeTab === 'messages'}
                saving={busy}
                onPatch={patchSettings}
                onSave={() => saveSection('messages', 'Messages')}
              />
            </Tabs.Panel>

            {/* TAB 8: HISTORY */}
            <Tabs.Panel value="history">
              <StarshipHistoryTab />
            </Tabs.Panel>
          </Tabs>
        </Stack>
      )}

      <ConfirmResetDefaultsModal
        opened={resetOpen}
        title="Reset Starship Settings"
        message="This permanently deletes all custom events and reward profiles and resets every Starship setting to its default. An active voyage and its unbanked rewards are not changed."
        loading={resetMutation.isPending}
        onCancel={() => setResetOpen(false)}
        onConfirm={() => {
          if (busy) return;
          mutationSeqRef.current += 1;
          resetMutation.mutate({ seq: mutationSeqRef.current, liveSeq: liveSeqRef.current });
        }}
      />

      <Modal
        opened={stopConfirmOpen}
        onClose={() => {
          if (!liveControlMutation.isPending) setStopConfirmOpen(false);
        }}
        closeOnClickOutside={!liveControlMutation.isPending}
        closeOnEscape={!liveControlMutation.isPending}
        withCloseButton={!liveControlMutation.isPending}
        title="Stop Starship Expedition"
        centered
        size="sm"
      >
        <Stack gap="md">
          <Alert color="ptbWarning" variant="light">
            Stop the active Starship Expedition? It will be marked aborted.
          </Alert>
          <Group justify="flex-end" gap="xs">
            <Button
              variant="default"
              disabled={liveControlMutation.isPending}
              onClick={() => setStopConfirmOpen(false)}
            >
              Keep Running
            </Button>
            <Button
              color="ptbError"
              loading={liveControlMutation.isPending}
              onClick={() => liveControlMutation.mutate('stop')}
            >
              Stop Expedition
            </Button>
          </Group>
        </Stack>
      </Modal>
    </OverlayGameLayout>
  );
}
