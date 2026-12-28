import {
  Alert,
  Autocomplete,
  Badge,
  Button,
  Group,
  Modal,
  MultiSelect,
  NumberInput,
  Paper,
  ScrollArea,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Text,
  TextInput,
  UnstyledButton,
} from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { ArrowLeft, ChevronRight, Plus, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchTriggerMetadata,
  type ActionsWorkspaceBootstrapDto,
  type ActionTriggerDto,
  type SaveTriggerPayload,
  type TriggerCatalogItemDto,
  type TriggerCategoryDto,
} from '../../../../api/actionsAdminApi';
import { QuickCreateCommandForm } from './QuickCreateCommandForm';
import { TwitchEventTriggerPanel, type TwitchEventConfigModel } from './TwitchEventTriggerPanel';
import { triggerDisplayName } from './actionSummaries';

function tryParseJsonObject(raw?: string | null): { data: Record<string, unknown>; error: string | null } {
  if (!raw || !raw.trim()) return { data: {}, error: null };
  try {
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
      return { data: {}, error: 'Existing trigger configuration has an invalid JSON shape; defaults were loaded.' };
    }
    return { data: parsed as Record<string, unknown>, error: null };
  } catch {
    return { data: {}, error: 'Existing trigger configuration could not be parsed as JSON; defaults were loaded.' };
  }
}

function asString(v: unknown, fallback = ''): string {
  return typeof v === 'string' ? v : fallback;
}

function asStringArray(v: unknown): string[] {
  return Array.isArray(v) ? v.filter((x): x is string => typeof x === 'string') : [];
}

function asNumberArray(v: unknown): number[] {
  return Array.isArray(v) ? v.map(Number).filter((n) => Number.isFinite(n)) : [];
}

function asNullableNumber(v: unknown): number | null {
  return typeof v === 'number' && Number.isFinite(v) ? v : null;
}

const ACCIDENT_NAME_TO_NUM: Record<string, number> = {
  LineSnapped: 1,
  RodSnapped: 2,
  ReelJammed: 3,
  TackleBoxLost: 4,
  NetBroken: 5,
};

const ACCIDENT_NUM_TO_NAME: Record<number, string> = {
  1: 'LineSnapped',
  2: 'RodSnapped',
  3: 'ReelJammed',
  4: 'TackleBoxLost',
  5: 'NetBroken',
};

function normalizeAccidentTypes(raw: unknown): string[] {
  if (!Array.isArray(raw)) return [];
  const result: string[] = [];
  for (const item of raw) {
    if (typeof item === 'number' && ACCIDENT_NUM_TO_NAME[item]) {
      result.push(ACCIDENT_NUM_TO_NAME[item]);
    } else if (typeof item === 'string') {
      const asNum = Number(item);
      if (Number.isInteger(asNum) && ACCIDENT_NUM_TO_NAME[asNum]) {
        result.push(ACCIDENT_NUM_TO_NAME[asNum]);
      } else if (ACCIDENT_NAME_TO_NUM[item]) {
        result.push(item);
      }
    }
  }
  return Array.from(new Set(result));
}

function stripTriggerPrefix(fullName: string, canonicalPrefix: string, fallback: string): string {
  if (fullName.toLowerCase().startsWith(canonicalPrefix.toLowerCase())) {
    return fullName.slice(canonicalPrefix.length) || fallback;
  }
  const legacyColonPrefix = `${canonicalPrefix.replace(/\.$/, '')}:`;
  if (fullName.toLowerCase().startsWith(legacyColonPrefix.toLowerCase())) {
    return fullName.slice(legacyColonPrefix.length) || fallback;
  }
  return fallback;
}

const TWITCH_BOUND_PAIRS: Array<[keyof TwitchEventConfigModel, keyof TwitchEventConfigModel, string]> = [
  ['MinAmount', 'MaxAmount', 'Amount'],
  ['MinViewers', 'MaxViewers', 'Viewers'],
  ['MinGiftAmount', 'MaxGiftAmount', 'Gift Amount'],
  ['MinAdDuration', 'MaxAdDuration', 'Ad Duration'],
  ['MinCumulativeMonths', 'MaxCumulativeMonths', 'Cumulative Months'],
  ['MinCommunityGiftCount', 'MaxCommunityGiftCount', 'Community Gift Count'],
  ['MinRaidViewers', 'MaxRaidViewers', 'Raid Viewers'],
  ['MinCharityAmount', 'MaxCharityAmount', 'Charity Amount'],
  ['MinBitsBadgeTier', 'MaxBitsBadgeTier', 'Bits Badge Tier'],
  ['MinWatchStreak', 'MaxWatchStreak', 'Watch Streak'],
];

function getTwitchValidationError(cfg: TwitchEventConfigModel): string | null {
  if (!cfg.EventName) return 'Select a Twitch event.';
  if (cfg.EventName === 'ChannelChatNotification' && (cfg.NoticeTypes ?? []).length === 0) {
    return 'Select at least one Chat Notification notice type.';
  }
  for (const [minKey, maxKey, label] of TWITCH_BOUND_PAIRS) {
    const minVal = cfg[minKey];
    const maxVal = cfg[maxKey];
    if (typeof minVal === 'number' && typeof maxVal === 'number' && minVal > maxVal) {
      return `${label}: minimum (${minVal}) cannot be greater than maximum (${maxVal}).`;
    }
  }
  return null;
}

function sanitizeTwitchConfig(cfg: TwitchEventConfigModel): TwitchEventConfigModel {
  const trimList = (arr?: string[]) =>
    arr ? arr.map((s) => s.trim()).filter((s) => s.length > 0) : undefined;
  return {
    ...cfg,
    RewardTitles: trimList(cfg.RewardTitles),
    CustomPowerUpTitles: trimList(cfg.CustomPowerUpTitles),
    CustomPowerUpRewardIds: trimList(cfg.CustomPowerUpRewardIds),
  };
}

interface DefaultCommandTriggerConfig {
  DefaultCommandName?: string;
  EventType?: string;
  PrizeLabel?: string;
  Placements?: number[];
  MinPlacement?: number | null;
  MaxPlacement?: number | null;
  RacingGameModes?: string[];
  RacingOutcomeFilter?: string;
  MinKnockouts?: number | null;
  GolfHoleInOneFilter?: string;
}

interface TriggerEditorModalProps {
  opened: boolean;
  initial?: ActionTriggerDto | null;
  bootstrap: ActionsWorkspaceBootstrapDto;
  saving: boolean;
  onClose: () => void;
  onSave: (payload: SaveTriggerPayload, existingId?: string) => void;
  allowedTriggerTypes?: readonly string[] | null;
  allowedTwitchEventNames?: readonly string[] | null;
}

const PRIZE_LABEL_EVENTS = new Set(['WheelSpin.Result', 'UfoClaw.Result']);

const RACING_EVENTS = new Set([
  'Racing.End', 'Racing.Win', 'Racing.Podium', 'Racing.Wreck', 'Racing.DerbyKnockout',
  'Racing.Start', 'Racing.Complete', 'Racing.LobbyOpened', 'Racing.TimeTrialComplete',
]);

const RACER_EVENTS = new Set(['Racing.End', 'Racing.Win', 'Racing.Podium', 'Racing.Wreck', 'Racing.DerbyKnockout']);
const RACING_OUTCOME_OPTIONS = [
  { value: 'Any', label: 'Any Outcome' },
  { value: 'Survived', label: 'Survived Only' },
  { value: 'Totaled', label: 'Totaled / Eliminated Only' },
  { value: 'CleanRace', label: 'Clean Race Only (0 Wrecks)' },
];
const TIME_TRIAL_OUTCOME_OPTIONS = RACING_OUTCOME_OPTIONS.filter((o) => o.value === 'Any' || o.value === 'CleanRace');

const GOLF_SHOT_EVENTS = new Set(['Golf.Bullseye', 'Golf.Win', 'Golf.Lose']);

const METADATA_DEPENDENT_TYPES = new Set([
  'TwitchEvent', 'StreamTimerZero', 'CreditsCompleted', 'FishCatch', 'FishingItemBroken', 'FishingAccident',
]);

export function TriggerEditorModal({
  opened,
  initial,
  bootstrap,
  saving,
  onClose,
  onSave,
  allowedTriggerTypes,
  allowedTwitchEventNames,
}: TriggerEditorModalProps) {
  const isEditMode = Boolean(initial);
  const metaQuery = useQuery({
    queryKey: ['admin-actions-trigger-metadata'],
    queryFn: ({ signal }) => fetchTriggerMetadata(signal),
    enabled: opened,
  });

  const [step, setStep] = useState<'category' | 'item' | 'configure'>(isEditMode ? 'configure' : 'category');
  const [selectedCategory, setSelectedCategory] = useState<TriggerCategoryDto | null>(null);
  const [searchText, setSearchText] = useState('');
  const [minigameGroupId, setMinigameGroupId] = useState<string | null>(null);

  const parsedInit = useMemo(() => tryParseJsonObject(initial?.configuration), [initial]);
  const initRaw = parsedInit.data;
  const initTwitchCfg = initRaw as Partial<TwitchEventConfigModel>;

  const [type, setType] = useState(initial?.type ?? 'Command');
  const [name, setName] = useState(initial?.name ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [commandId, setCommandId] = useState<string | null>(initial?.commandId ?? null);
  const [keywordId, setKeywordId] = useState<string | null>(initial?.keywordId ?? null);
  const [timerGroupId, setTimerGroupId] = useState<string | null>(initial?.timerGroupId ?? null);
  const [defaultCommandId, setDefaultCommandId] = useState<string | null>(initial?.defaultCommandId ?? null);
  const [defaultEventType, setDefaultEventType] = useState<string>(asString(initRaw.EventType));
  const [creating, setCreating] = useState(false);
  const [createdCommands, setCreatedCommands] = useState<{ id: string; name: string }[]>([]);
  const [createdKeywords, setCreatedKeywords] = useState<{ id: string; name: string }[]>([]);
  const withCreated = (options: { id: string; name: string }[], created: { id: string; name: string }[]) => [
    ...options,
    ...created.filter((c) => !options.some((o) => o.id === c.id)),
  ];
  const commandOptions = withCreated(bootstrap.actionCommands, createdCommands);
  const keywordOptions = withCreated(bootstrap.keywords, createdKeywords);

  // Twitch Event
  const [twitchConfig, setTwitchConfig] = useState<TwitchEventConfigModel>({
    ...initTwitchCfg,
    EventName: asString(initRaw.EventName, initial?.type === 'TwitchEvent' ? initial.name : ''),
  });

  // Racing / Golf / Prize filters on DefaultCommand
  const [prizeLabel, setPrizeLabel] = useState(asString(initRaw.PrizeLabel));
  const [racingPlacements, setRacingPlacements] = useState<string[]>(asNumberArray(initRaw.Placements).map(String));
  const [racingMinPlacement, setRacingMinPlacement] = useState<number | null>(asNullableNumber(initRaw.MinPlacement));
  const [racingMaxPlacement, setRacingMaxPlacement] = useState<number | null>(asNullableNumber(initRaw.MaxPlacement));
  const [racingGameModes, setRacingGameModes] = useState<string[]>(asStringArray(initRaw.RacingGameModes));
  const [racingOutcomeFilter, setRacingOutcomeFilter] = useState<string>(asString(initRaw.RacingOutcomeFilter, 'Any'));
  const [racingMinKnockouts, setRacingMinKnockouts] = useState<number | null>(asNullableNumber(initRaw.MinKnockouts));
  const [golfHoleInOneFilter, setGolfHoleInOneFilter] = useState<string>(asString(initRaw.GolfHoleInOneFilter, 'Any'));
  const isRacerEvent = RACER_EVENTS.has(defaultEventType);
  const outcomeOptions = isRacerEvent
    ? RACING_OUTCOME_OPTIONS
    : defaultEventType === 'Racing.TimeTrialComplete' ? TIME_TRIAL_OUTCOME_OPTIONS : [];
  const supportsOutcome = outcomeOptions.length > 0;

  // Fishing configs
  const [fishTypeIds, setFishTypeIds] = useState<string[]>(asStringArray(initRaw.FishTypeIds));
  const [fishCategories, setFishCategories] = useState<string[]>(asStringArray(initRaw.Categories));
  const [fishRarities, setFishRarities] = useState<string[]>(asStringArray(initRaw.Rarities));
  const [fishLuckyCasts, setFishLuckyCasts] = useState<string[]>(asStringArray(initRaw.LuckyCasts));
  const [fishMinStars, setFishMinStars] = useState<number>(asNullableNumber(initRaw.MinStars) ?? 0);
  const [fishMinWeight, setFishMinWeight] = useState<number>(asNullableNumber(initRaw.MinWeight) ?? 0);
  const [fishMinGold, setFishMinGold] = useState<number>(asNullableNumber(initRaw.MinGold) ?? 0);
  const [fishRequireActiveTournament, setFishRequireActiveTournament] = useState<boolean>(Boolean(initRaw.RequireActiveTournament));

  const [tourneyRequireEligible, setTourneyRequireEligible] = useState<boolean>(
    typeof initRaw.RequireEligibleTournamentFish === 'boolean' ? initRaw.RequireEligibleTournamentFish : true,
  );
  const [tourneyRequireQualifying, setTourneyRequireQualifying] = useState<boolean>(Boolean(initRaw.RequireQualifyingPosition));
  const [tourneyMaxPlaceOverride, setTourneyMaxPlaceOverride] = useState<number>(asNullableNumber(initRaw.QualifyingPlacementOverride) ?? 0);

  const [brokenSlots, setBrokenSlots] = useState<string[]>(asStringArray(initRaw.EquipmentSlots));
  const preservedBrokenShopItemIds = useMemo(
    () => (Array.isArray(initRaw.ShopItemIds) ? initRaw.ShopItemIds : []),
    [initRaw.ShopItemIds],
  );
  const [accidentTypes, setAccidentTypes] = useState<string[]>(normalizeAccidentTypes(initRaw.AccidentTypes));

  // StreamTimerZero & CreditsCompleted
  const meta = metaQuery.data;
  const visibleItems = useMemo(() => {
    const allowedEvents = allowedTwitchEventNames?.map((e) => e.toLowerCase());
    return (meta?.items ?? []).filter(
      (i) =>
        (!allowedTriggerTypes || allowedTriggerTypes.includes(i.type)) &&
        (!allowedEvents || i.type !== 'TwitchEvent' || allowedEvents.includes((i.twitchEventName ?? '').toLowerCase())),
    );
  }, [meta, allowedTriggerTypes, allowedTwitchEventNames]);
  const visibleCategories = useMemo(
    () => (meta?.categories ?? []).filter((c) => visibleItems.some((i) => i.categoryId === c.id)),
    [meta, visibleItems],
  );
  const visibleTwitchEvents = useMemo(() => {
    const allowedEvents = allowedTwitchEventNames?.map((e) => e.toLowerCase());
    return (meta?.twitchEvents ?? []).filter((e) => !allowedEvents || allowedEvents.includes(e.name.toLowerCase()));
  }, [meta, allowedTwitchEventNames]);
  const zeroPrefix = meta?.streamTimerZeroPrefix ?? 'StreamTimer.Zero.';
  const creditsPrefix = meta?.creditsCompletedPrefix ?? 'Credits.Completed.';

  const initialStreamTimerName = useMemo(() => {
    if (initial?.type === 'StreamTimerZero') {
      return stripTriggerPrefix(initial.name, 'StreamTimer.Zero.', 'Default');
    }
    return 'Default';
  }, [initial]);

  const initialCreditsProfileName = useMemo(() => {
    if (initial?.type === 'CreditsCompleted') {
      return stripTriggerPrefix(initial.name, 'Credits.Completed.', '*');
    }
    return '*';
  }, [initial]);

  const [streamTimerName, setStreamTimerName] = useState<string>(initialStreamTimerName);
  const [creditsProfileName, setCreditsProfileName] = useState<string>(initialCreditsProfileName);

  const getCanonicalDefaultCmdName = (d: { name: string; canonicalName?: string | null }) =>
    (d.canonicalName ?? d.name).replace(/^!/, '').toLowerCase();

  const selectCatalogItem = (item: TriggerCatalogItemDto) => {
    setType(item.type);
    setCreating(false);
    setStep('configure');

    if (item.type === 'TwitchEvent' && item.twitchEventName) {
      setTwitchConfig({ EventName: item.twitchEventName });
      setName(item.twitchEventName);
    } else if (item.type === 'DefaultCommand' && item.defaultCommandName) {
      const target = item.defaultCommandName.toLowerCase();
      const dc =
        bootstrap.defaultCommands.find((d) => getCanonicalDefaultCmdName(d) === target) ??
        bootstrap.defaultCommands.find((d) => d.name.replace(/^!/, '').toLowerCase() === target);
      setDefaultCommandId(dc?.id ?? null);
      setDefaultEventType(item.defaultCommandEventType ?? '');
      setName(item.displayName);
    } else if (item.type === 'FishingTournamentCatch') {
      setName('FishingTournament.EligibleCatch');
    } else if (item.type === 'FishingTournamentStart') {
      setName('FishingTournament.Start');
    } else if (item.type === 'FishingTournamentEnd') {
      setName('FishingTournament.End');
    } else if (item.type === 'FishCatch') {
      setName('Fishing.FishCaught');
    } else if (item.type === 'FishingItemBroken') {
      setName('Fishing.ItemBroken');
    } else if (item.type === 'FishingAccident') {
      setName('Fishing.Accident');
    } else if (item.type === 'BannedSongRequest') {
      setName('Song.BannedRequest');
    } else if (item.type === 'Manual') {
      setName('Manual');
    } else {
      setName('');
    }
  };

  const categoryItems = visibleItems.filter((i) => i.categoryId === selectedCategory?.id);
  const isMinigameCategory = selectedCategory?.id === 'minigames';
  const minigameGroups = (meta?.minigameTriggerGroups ?? []).filter((g) => categoryItems.some((i) => i.minigameGroupId === g.id));
  const choosingMinigame = isMinigameCategory && !minigameGroupId;
  const selectedMinigame = minigameGroups.find((g) => g.id === minigameGroupId);
  const prizeLabels = meta?.prizeLabels[defaultEventType] ?? [];
  const unknownPrizeLabel =
    prizeLabel.trim() !== '' && prizeLabels.length > 0 && !prizeLabels.some((l) => l.toLowerCase() === prizeLabel.trim().toLowerCase());
  const selectedDefaultCommand = bootstrap.defaultCommands.find((d) => d.id === defaultCommandId) ?? null;
  const availableDefaultEventTypes = useMemo(() => {
    if (!meta || !selectedDefaultCommand) return [];
    const canonical = getCanonicalDefaultCmdName(selectedDefaultCommand);
    const display = selectedDefaultCommand.name.replace(/^!/, '').toLowerCase();
    const fromCatalog = meta.items
      .filter(
        (i) =>
          i.type === 'DefaultCommand' &&
          i.defaultCommandEventType &&
          (i.defaultCommandName?.toLowerCase() === canonical || i.defaultCommandName?.toLowerCase() === display),
      )
      .map((i) => ({ value: i.defaultCommandEventType!, label: i.displayName }));
    if (defaultEventType && !fromCatalog.some((e) => e.value === defaultEventType)) {
      fromCatalog.push({ value: defaultEventType, label: defaultEventType });
    }
    return fromCatalog;
  }, [meta, selectedDefaultCommand, defaultEventType]);

  const allFishCategories = useMemo(() => {
    const set = new Set<string>();
    for (const f of meta?.fishTypes ?? []) {
      for (const c of f.categories) set.add(c);
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [meta]);

  const searchResults = useMemo(() => {
    const term = searchText.trim().toLowerCase();
    if (!term) return [];
    return visibleItems.filter(
      (i) =>
        i.displayName.toLowerCase().includes(term) ||
        i.description.toLowerCase().includes(term) ||
        i.categoryName.toLowerCase().includes(term),
    );
  }, [visibleItems, searchText]);

  const twitchValidationError = useMemo(
    () => (type === 'TwitchEvent' ? getTwitchValidationError(twitchConfig) : null),
    [type, twitchConfig],
  );

  const metadataUnavailableForType = METADATA_DEPENDENT_TYPES.has(type) && !meta;

  const canSubmit = useMemo(() => {
    if (step !== 'configure') return false;
    if (metadataUnavailableForType) return false;
    if (type === 'Command') return Boolean(commandId);
    if (type === 'Keyword') return Boolean(keywordId);
    if (type === 'Timer') return Boolean(timerGroupId);
    if (type === 'TwitchEvent') return !twitchValidationError;
    if (type === 'DefaultCommand') return Boolean(defaultCommandId && defaultEventType);
    if (type === 'StreamTimerZero') return Boolean(streamTimerName.trim());
    if (type === 'CreditsCompleted') return Boolean(creditsProfileName.trim());
    return Boolean(name.trim() || type);
  }, [step, metadataUnavailableForType, type, commandId, keywordId, timerGroupId, twitchValidationError, defaultCommandId, defaultEventType, streamTimerName, creditsProfileName, name]);

  const handleSubmit = () => {
    if (!canSubmit) return;

    let finalName = name.trim() || type;
    let configuration = '';

    if (type === 'TwitchEvent') {
      const cleaned = sanitizeTwitchConfig(twitchConfig);
      finalName = cleaned.EventName;
      configuration = JSON.stringify(cleaned);
    } else if (type === 'DefaultCommand' && selectedDefaultCommand) {
      const canonicalName = (selectedDefaultCommand.canonicalName ?? selectedDefaultCommand.name).replace(/^!/, '');
      const cfg: DefaultCommandTriggerConfig = {
        DefaultCommandName: canonicalName,
        EventType: defaultEventType,
      };
      if (PRIZE_LABEL_EVENTS.has(defaultEventType) && prizeLabel.trim()) {
        cfg.PrizeLabel = prizeLabel.trim();
      }
      if (RACING_EVENTS.has(defaultEventType)) {
        if (isRacerEvent) {
          if (racingPlacements.length > 0) cfg.Placements = racingPlacements.map(Number);
          if (racingMinPlacement != null) cfg.MinPlacement = racingMinPlacement;
          if (racingMaxPlacement != null) cfg.MaxPlacement = racingMaxPlacement;
        }
        if (racingGameModes.length > 0) cfg.RacingGameModes = racingGameModes;
        if (racingOutcomeFilter !== 'Any' && outcomeOptions.some((o) => o.value === racingOutcomeFilter)) cfg.RacingOutcomeFilter = racingOutcomeFilter;
        if (isRacerEvent && racingMinKnockouts != null) cfg.MinKnockouts = racingMinKnockouts;
      }
      if (GOLF_SHOT_EVENTS.has(defaultEventType) && golfHoleInOneFilter !== 'Any') {
        cfg.GolfHoleInOneFilter = golfHoleInOneFilter;
      }
      configuration = JSON.stringify(cfg);
      finalName = `${selectedDefaultCommand.name.replace(/^!/, '')} - ${defaultEventType}`;
    } else if (type === 'FishCatch') {
      finalName = 'Fishing.FishCaught';
      configuration = JSON.stringify({
        FishTypeIds: fishTypeIds,
        Categories: fishCategories,
        Rarities: fishRarities,
        LuckyCasts: fishLuckyCasts,
        MinStars: fishMinStars,
        MinWeight: fishMinWeight,
        MinGold: fishMinGold,
        RequireActiveTournament: fishRequireActiveTournament,
      });
    } else if (type === 'FishingTournamentCatch') {
      finalName = 'FishingTournament.EligibleCatch';
      configuration = JSON.stringify({
        RequireEligibleTournamentFish: tourneyRequireEligible,
        RequireQualifyingPosition: tourneyRequireQualifying,
        QualifyingPlacementOverride: tourneyMaxPlaceOverride,
      });
    } else if (type === 'FishingTournamentStart') {
      finalName = 'FishingTournament.Start';
    } else if (type === 'FishingTournamentEnd') {
      finalName = 'FishingTournament.End';
    } else if (type === 'FishingItemBroken') {
      finalName = 'Fishing.ItemBroken';
      configuration = JSON.stringify({ EquipmentSlots: brokenSlots, ShopItemIds: preservedBrokenShopItemIds });
    } else if (type === 'FishingAccident') {
      finalName = 'Fishing.Accident';
      const numericAccidents = accidentTypes
        .map((a) => ACCIDENT_NAME_TO_NUM[a])
        .filter((n): n is number => typeof n === 'number');
      configuration = JSON.stringify({ AccidentTypes: numericAccidents });
    } else if (type === 'StreamTimerZero') {
      const trimmedTimer = streamTimerName.trim() || 'Default';
      finalName =
        isEditMode && initial?.type === 'StreamTimerZero' && trimmedTimer === initialStreamTimerName
          ? initial.name
          : `${zeroPrefix}${trimmedTimer}`;
    } else if (type === 'CreditsCompleted') {
      const trimmedProfile = creditsProfileName.trim() || '*';
      finalName =
        isEditMode && initial?.type === 'CreditsCompleted' && trimmedProfile === initialCreditsProfileName
          ? initial.name
          : `${creditsPrefix}${trimmedProfile}`;
    } else if (type === 'BannedSongRequest') {
      finalName = 'Song.BannedRequest';
    }

    onSave(
      {
        name: finalName,
        type,
        configuration,
        enabled,
        commandId: type === 'Command' ? commandId : null,
        defaultCommandId: type === 'DefaultCommand' ? defaultCommandId : null,
        keywordId: type === 'Keyword' ? keywordId : null,
        timerGroupId: type === 'Timer' ? timerGroupId : null,
      },
      initial?.id,
    );
  };

  return (
    <Modal
      opened={opened}
      onClose={onClose}
      title={isEditMode ? `Edit Trigger: ${initial ? triggerDisplayName(initial) : ''}` : 'Add Trigger'}
      centered
      size="lg"
    >
      {metaQuery.isLoading ? (
        <Skeleton height={240} />
      ) : (
        <Stack gap="md">
          {metaQuery.isError && (
            <Alert color="ptbError" variant="light">
              <Group justify="space-between" wrap="wrap" gap="xs">
                <Text size="xs">Failed to load trigger metadata. Some trigger options are unavailable.</Text>
                <Button size="xs" variant="light" color="ptbError" onClick={() => void metaQuery.refetch()}>
                  Retry
                </Button>
              </Group>
            </Alert>
          )}
          {parsedInit.error && (
            <Alert color="ptbWarning" variant="light">
              <Text size="xs">{parsedInit.error}</Text>
            </Alert>
          )}
          {step === 'category' && meta && (
            <Stack gap="sm">
              <Text size="xs" c="dimmed">Choose a category or search for a trigger</Text>
              <TextInput
                size="xs"
                placeholder="Search triggers..."
                leftSection={<Search size={14} />}
                value={searchText}
                onChange={(e) => setSearchText(e.currentTarget.value)}
              />
              <ScrollArea.Autosize mah={400}>
                <Stack gap="xs">
                  {searchText.trim() ? (
                    searchResults.length === 0 ? (
                      <Text size="xs" c="dimmed" ta="center" py="md">No matching triggers found.</Text>
                    ) : (
                      searchResults.map((item) => (
                        <UnstyledButton key={item.id} onClick={() => selectCatalogItem(item)}>
                          <Paper withBorder p="xs" radius="xs">
                            <Group justify="space-between" wrap="nowrap">
                              <Stack gap={2}>
                                <Group gap="xs">
                                  <Text size="sm" fw={600}>{item.displayName}</Text>
                                  <Badge size="xs" variant="outline">{item.categoryName}</Badge>
                                </Group>
                                <Text size="xs" c="dimmed">{item.description}</Text>
                              </Stack>
                              <ChevronRight size={15} />
                            </Group>
                          </Paper>
                        </UnstyledButton>
                      ))
                    )
                  ) : (
                    visibleCategories.map((cat) => (
                      <UnstyledButton
                        key={cat.id}
                        onClick={() => {
                          setSelectedCategory(cat);
                          setMinigameGroupId(null);
                          setStep('item');
                        }}
                      >
                        <Paper withBorder p="sm" radius="xs">
                          <Group justify="space-between" wrap="nowrap">
                            <Stack gap={2}>
                              <Text size="sm" fw={700}>{cat.name}</Text>
                              <Text size="xs" c="dimmed">{cat.description}</Text>
                            </Stack>
                            <ChevronRight size={16} />
                          </Group>
                        </Paper>
                      </UnstyledButton>
                    ))
                  )}
                </Stack>
              </ScrollArea.Autosize>
            </Stack>
          )}

          {step === 'item' && selectedCategory && meta && (
            <Stack gap="sm">
              <Text size="sm" fw={700}>
                {choosingMinigame ? 'Minigames: choose a game' : `${selectedMinigame?.title ?? selectedCategory.name} Triggers`}
              </Text>
              <ScrollArea.Autosize mah={400}>
                <Stack gap="xs">
                  {choosingMinigame && minigameGroups.map((g) => (
                    <UnstyledButton key={g.id} onClick={() => setMinigameGroupId(g.id)}>
                      <Paper withBorder p="sm" radius="xs">
                        <Group justify="space-between" wrap="nowrap">
                          <Stack gap={2}>
                            <Text size="sm" fw={700}>{g.title}</Text>
                            <Text size="xs" c="dimmed">{g.description}</Text>
                          </Stack>
                          <ChevronRight size={16} />
                        </Group>
                      </Paper>
                    </UnstyledButton>
                  ))}
                  {!choosingMinigame && categoryItems
                    .filter((i) => !isMinigameCategory || i.minigameGroupId === minigameGroupId)
                    .map((item) => (
                      <UnstyledButton key={item.id} onClick={() => selectCatalogItem(item)}>
                        <Paper withBorder p="xs" radius="xs">
                          <Group justify="space-between" wrap="nowrap">
                            <Stack gap={2}>
                              <Text size="sm" fw={600}>{item.displayName}</Text>
                              <Text size="xs" c="dimmed">{item.description}</Text>
                            </Stack>
                            <ChevronRight size={15} />
                          </Group>
                        </Paper>
                      </UnstyledButton>
                    ))}
                </Stack>
              </ScrollArea.Autosize>
            </Stack>
          )}

          {step === 'configure' && (
            <ScrollArea.Autosize mah="65vh" pr="xs">
              <Stack gap="sm">
                {type === 'Command' && (
                  <>
                    <Select
                      label="Select Command"
                      required
                      searchable
                      clearable
                      disabled={creating}
                      error={!commandId && !creating ? 'Select an Action Command before saving.' : undefined}
                      data={commandOptions.map((c) => ({ value: c.id, label: c.name }))}
                      value={commandId}
                      onChange={(v) => {
                        setCommandId(v);
                        const match = commandOptions.find((c) => c.id === v);
                        if (match) setName(match.name);
                      }}
                    />
                    {creating ? (
                      <QuickCreateCommandForm
                        kind="command"
                        existingNames={commandOptions.map((c) => c.name)}
                        onCancel={() => setCreating(false)}
                        onCreated={(c) => {
                          setCreatedCommands((prev) => [...prev, c]);
                          setCommandId(c.id);
                          setName(c.name);
                          setCreating(false);
                        }}
                      />
                    ) : (
                      <Group justify="space-between">
                        <Text size="sm" c="dimmed">Or create a new command</Text>
                        <Button size="xs" variant="light" leftSection={<Plus size={14} />} onClick={() => setCreating(true)}>
                          Create New
                        </Button>
                      </Group>
                    )}
                    <TextInput label="Trigger Name" readOnly value={name} />
                  </>
                )}

                {type === 'Keyword' && (
                  <>
                    <Select
                      label="Select Keyword"
                      required
                      searchable
                      clearable
                      disabled={creating}
                      error={!keywordId && !creating ? 'Select a Keyword before saving.' : undefined}
                      data={keywordOptions.map((k) => ({ value: k.id, label: k.name }))}
                      value={keywordId}
                      onChange={(v) => {
                        setKeywordId(v);
                        const match = keywordOptions.find((k) => k.id === v);
                        if (match) setName(match.name);
                      }}
                    />
                    {creating ? (
                      <QuickCreateCommandForm
                        kind="keyword"
                        existingNames={keywordOptions.map((k) => k.name)}
                        onCancel={() => setCreating(false)}
                        onCreated={(k) => {
                          setCreatedKeywords((prev) => [...prev, k]);
                          setKeywordId(k.id);
                          setName(k.name);
                          setCreating(false);
                        }}
                      />
                    ) : (
                      <Group justify="space-between">
                        <Text size="sm" c="dimmed">Or create a new keyword</Text>
                        <Button size="xs" variant="light" leftSection={<Plus size={14} />} onClick={() => setCreating(true)}>
                          Create New
                        </Button>
                      </Group>
                    )}
                    <TextInput label="Trigger Name" readOnly value={name} />
                  </>
                )}

                {type === 'Timer' && (
                  <>
                    <Select
                      label="Select Timer Group"
                      required
                      searchable
                      clearable
                      error={!timerGroupId ? 'Select a Timer Group before saving.' : undefined}
                      data={bootstrap.timerGroups.map((t) => ({ value: t.id, label: t.name }))}
                      value={timerGroupId}
                      onChange={(v) => {
                        setTimerGroupId(v);
                        const match = bootstrap.timerGroups.find((t) => t.id === v);
                        if (match) setName(match.name);
                      }}
                    />
                    <TextInput label="Trigger Name" readOnly value={name} />
                  </>
                )}

                {type === 'TwitchEvent' && meta && (
                  <>
                    <TwitchEventTriggerPanel
                      events={visibleTwitchEvents}
                      channelPointRewards={meta.channelPointRewards}
                      customPowerUps={meta.customPowerUps}
                      config={twitchConfig}
                      onChange={(next) => {
                        setTwitchConfig(next);
                        setName(next.EventName);
                      }}
                    />
                    {twitchValidationError && (
                      <Alert color="ptbError" variant="light">
                        <Text size="xs">{twitchValidationError}</Text>
                      </Alert>
                    )}
                  </>
                )}

                {type === 'DefaultCommand' && (
                  <>
                    <Select
                      label="Select Default Command"
                      required
                      searchable
                      data={bootstrap.defaultCommands.map((c) => ({ value: c.id, label: c.name }))}
                      value={defaultCommandId}
                      onChange={(v) => {
                        setDefaultCommandId(v);
                        setDefaultEventType('');
                      }}
                    />
                    {selectedDefaultCommand && (
                      <Select
                        label="Select Event Type"
                        required
                        searchable
                        data={availableDefaultEventTypes}
                        value={defaultEventType || null}
                        onChange={(v) => setDefaultEventType(v ?? '')}
                      />
                    )}
                    {PRIZE_LABEL_EVENTS.has(defaultEventType) && (
                      <Autocomplete
                        label="Prize Filter (Optional)"
                        description={prizeLabels.length > 0
                          ? 'Pick a saved prize label or type one. Leave empty for any prize.'
                          : 'Only run for this exact prize label (case-insensitive). Leave empty for any prize.'}
                        inputWrapperOrder={['label', 'input', 'description', 'error']}
                        data={prizeLabels}
                        value={prizeLabel}
                        onChange={setPrizeLabel}
                        error={unknownPrizeLabel ? 'No saved prize has this label.' : undefined}
                      />
                    )}
                    {RACING_EVENTS.has(defaultEventType) && (
                      <Paper withBorder p="sm" radius="sm">
                        <Stack gap="xs">
                          <Text size="xs" fw={700}>Racing Trigger Filters (Optional)</Text>
                          {isRacerEvent && (
                            <>
                              <MultiSelect
                                size="xs"
                                label="Specific Placements"
                                placeholder="Any placement"
                                data={Array.from({ length: 16 }, (_, i) => ({ value: String(i + 1), label: `Place #${i + 1}` }))}
                                value={racingPlacements}
                                onChange={setRacingPlacements}
                              />
                              <SimpleGrid cols={2} spacing="xs">
                                <NumberInput size="xs" label="Min Placement (>=)" min={1} max={32} allowDecimal={false} value={racingMinPlacement ?? ''} onChange={(v) => setRacingMinPlacement(typeof v === 'number' ? v : null)} />
                                <NumberInput size="xs" label="Max Placement (<=)" min={1} max={32} allowDecimal={false} value={racingMaxPlacement ?? ''} onChange={(v) => setRacingMaxPlacement(typeof v === 'number' ? v : null)} />
                              </SimpleGrid>
                            </>
                          )}
                          <SimpleGrid cols={supportsOutcome ? 2 : 1} spacing="xs">
                            <MultiSelect
                              size="xs"
                              label="Game Mode Filter"
                              placeholder="All modes"
                              data={[
                                { value: 'GrandPrix', label: 'Grand Prix' },
                                { value: 'DestructionDerby', label: 'Destruction Derby' },
                                { value: 'Elimination', label: 'Elimination' },
                                { value: 'TimeTrial', label: 'Time Trial' },
                              ]}
                              value={racingGameModes}
                              onChange={setRacingGameModes}
                            />
                            {supportsOutcome && (
                            <Select
                              size="xs"
                              label="Outcome Status"
                              data={outcomeOptions}
                              value={outcomeOptions.some((o) => o.value === racingOutcomeFilter) ? racingOutcomeFilter : 'Any'}
                              onChange={(v) => setRacingOutcomeFilter(v ?? 'Any')}
                            />
                            )}
                          </SimpleGrid>
                          {isRacerEvent && (
                            <NumberInput size="xs" label="Min Knockouts Required" min={1} max={20} allowDecimal={false} value={racingMinKnockouts ?? ''} onChange={(v) => setRacingMinKnockouts(typeof v === 'number' ? v : null)} />
                          )}
                        </Stack>
                      </Paper>
                    )}
                    {GOLF_SHOT_EVENTS.has(defaultEventType) && (
                      <Select
                        size="xs"
                        label="Hole-in-One Filter"
                        data={[
                          { value: 'Any', label: 'Either (Any Shot)' },
                          { value: 'HoleInOne', label: 'Hole-in-One Only' },
                          { value: 'NotHoleInOne', label: 'Not a Hole-in-One' },
                        ]}
                        value={golfHoleInOneFilter}
                        onChange={(v) => setGolfHoleInOneFilter(v ?? 'Any')}
                      />
                    )}
                  </>
                )}

                {type === 'FishCatch' && meta && (
                  <>
                    <Alert color="ptbInfo" variant="light" py="xs">
                      Fires whenever a fish is caught. Leave filters empty to match any catch.
                    </Alert>
                    <MultiSelect
                      label="Specific Fish Types"
                      placeholder="All fish types"
                      searchable
                      data={meta.fishTypes.map((f) => ({ value: f.id, label: `${f.name} (${f.rarity})` }))}
                      value={fishTypeIds}
                      onChange={setFishTypeIds}
                    />
                    {allFishCategories.length > 0 && (
                      <MultiSelect label="Category Filter" placeholder="Any category" data={allFishCategories} value={fishCategories} onChange={setFishCategories} />
                    )}
                    <MultiSelect label="Rarity Filter" placeholder="Any rarity" data={meta.fishRarities} value={fishRarities} onChange={setFishRarities} />
                    <MultiSelect
                      label="Lucky Cast Filter"
                      placeholder="Any catch"
                      data={[
                        { value: 'DoubleCatch', label: 'Double Catch (the bonus fish)' },
                        { value: 'Predator', label: 'Predator (ate the first fish)' },
                      ]}
                      value={fishLuckyCasts}
                      onChange={setFishLuckyCasts}
                    />
                    <SimpleGrid cols={3} spacing="xs">
                      <NumberInput label="Min Stars" min={0} max={3} allowDecimal={false} value={fishMinStars} onChange={(v) => setFishMinStars(typeof v === 'number' ? v : 0)} />
                      <NumberInput label="Min Weight (kg)" min={0} value={fishMinWeight} onChange={(v) => setFishMinWeight(typeof v === 'number' ? v : 0)} />
                      <NumberInput label="Min Gold" min={0} allowDecimal={false} value={fishMinGold} onChange={(v) => setFishMinGold(typeof v === 'number' ? v : 0)} />
                    </SimpleGrid>
                    <Switch label="Only fire when fish is eligible for an active tournament" checked={fishRequireActiveTournament} onChange={(e) => setFishRequireActiveTournament(e.currentTarget.checked)} />
                  </>
                )}

                {type === 'FishingTournamentCatch' && (
                  <>
                    <Switch label="Require Eligible Tournament Fish" checked={tourneyRequireEligible} onChange={(e) => setTourneyRequireEligible(e.currentTarget.checked)} />
                    <Switch label="Require Reward-Qualifying Position" checked={tourneyRequireQualifying} onChange={(e) => setTourneyRequireQualifying(e.currentTarget.checked)} />
                    <NumberInput
                      label="Qualifying Max Place Override"
                      description="0 uses reward-rule placements; values above 0 force a top-N cutoff."
                      min={0}
                      allowDecimal={false}
                      value={tourneyMaxPlaceOverride}
                      onChange={(v) => setTourneyMaxPlaceOverride(typeof v === 'number' ? v : 0)}
                    />
                  </>
                )}

                {type === 'FishingTournamentStart' && (
                  <Alert color="ptbInfo" variant="light">Fires when any fishing tournament starts.</Alert>
                )}

                {type === 'FishingTournamentEnd' && (
                  <Alert color="ptbInfo" variant="light">Fires when a fishing tournament ends and reward winners are computed.</Alert>
                )}

                {type === 'FishingItemBroken' && meta && (
                  <MultiSelect
                    label="Equipment Slot Filter"
                    description="Leave empty to trigger on any slot"
                    data={meta.equipmentSlots}
                    value={brokenSlots}
                    onChange={setBrokenSlots}
                  />
                )}

                {type === 'FishingAccident' && meta && (
                  <MultiSelect
                    label="Accident Types Filter"
                    description="Leave empty to trigger on all accidents"
                    data={meta.accidentTypes}
                    value={accidentTypes}
                    onChange={setAccidentTypes}
                  />
                )}

                {type === 'StreamTimerZero' && meta && (
                  <>
                    <Alert color="ptbInfo" variant="light" py="xs">
                      Fires when the selected stream timer counts down to zero. Adds <code>%timerName%</code>.
                    </Alert>
                    <Select
                      label="Timer"
                      data={meta.streamTimerNames}
                      value={streamTimerName}
                      onChange={(v) => setStreamTimerName(v ?? 'Default')}
                    />
                  </>
                )}

                {type === 'CreditsCompleted' && meta && (
                  <>
                    <Alert color="ptbInfo" variant="light" py="xs">
                      Fires when the Stream Credits overlay finishes rolling. Adds <code>%creditsProfile%</code>, <code>%totalEntries%</code>, <code>%totalSections%</code>.
                    </Alert>
                    <Select
                      label="Credits Profile"
                      data={[
                        { value: '*', label: 'Any Profile (*)' },
                        ...meta.creditProfileNames.map((p) => ({ value: p, label: p })),
                      ]}
                      value={creditsProfileName}
                      onChange={(v) => setCreditsProfileName(v ?? '*')}
                    />
                  </>
                )}

                {type === 'BannedSongRequest' && (
                  <Alert color="ptbInfo" variant="light">
                    Fires whenever someone requests a song that is on the banned songs list.
                  </Alert>
                )}

                {type === 'Manual' && (
                  <>
                    <Alert color="ptbInfo" variant="light">
                      Fires manually when triggered from the dashboard or via an API call.
                    </Alert>
                    <TextInput label="Trigger Name" required value={name} onChange={(e) => setName(e.currentTarget.value)} />
                  </>
                )}

                <Switch label="Enabled" checked={enabled} onChange={(e) => setEnabled(e.currentTarget.checked)} />
              </Stack>
            </ScrollArea.Autosize>
          )}

          <Group justify="space-between" pt="xs">
            <div>
              {!isEditMode && step !== 'category' && (
                <Button
                  size="xs"
                  variant="subtle"
                  leftSection={<ArrowLeft size={14} />}
                  onClick={() => {
                    if (step === 'item' && minigameGroupId) setMinigameGroupId(null);
                    else setStep(step === 'configure' && selectedCategory ? 'item' : 'category');
                  }}
                >
                  Back
                </Button>
              )}
            </div>
            <Group gap="xs">
              <Button variant="default" onClick={onClose}>Cancel</Button>
              {step === 'configure' && (
                <Button loading={saving} disabled={!canSubmit} onClick={handleSubmit}>
                  {isEditMode ? 'Update Trigger' : 'Add Trigger'}
                </Button>
              )}
            </Group>
          </Group>
        </Stack>
      )}
    </Modal>
  );
}
