import {
  Alert,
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
import { ArrowLeft, ChevronRight, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  fetchTriggerMetadata,
  type ActionsWorkspaceBootstrapDto,
  type ActionTriggerDto,
  type SaveTriggerPayload,
  type TriggerCatalogItemDto,
  type TriggerCategoryDto,
} from '../../../../api/actionsAdminApi';
import { TwitchEventTriggerPanel, type TwitchEventConfigModel } from './TwitchEventTriggerPanel';

function tryParseJson<T>(raw?: string | null): Partial<T> {
  if (!raw || !raw.trim()) return {};
  try {
    return JSON.parse(raw) as Partial<T>;
  } catch {
    return {};
  }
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

interface FishCatchConfig {
  FishTypeIds?: string[];
  Categories?: string[];
  Rarities?: string[];
  MinStars?: number;
  MinWeight?: number;
  MinGold?: number;
  RequireActiveTournament?: boolean;
}

interface FishingTournamentCatchConfig {
  RequireEligibleTournamentFish?: boolean;
  RequireQualifyingPosition?: boolean;
  QualifyingPlacementOverride?: number;
}

interface FishingItemBrokenConfig {
  EquipmentSlots?: string[];
}

interface FishingAccidentConfig {
  AccidentTypes?: string[];
}

interface TriggerEditorModalProps {
  opened: boolean;
  initial?: ActionTriggerDto | null;
  bootstrap: ActionsWorkspaceBootstrapDto;
  saving: boolean;
  onClose: () => void;
  onSave: (payload: SaveTriggerPayload, existingId?: string) => void;
}

const RACING_EVENTS = new Set([
  'RacingEnd', 'RacingWin', 'RacingPodium', 'RacingWreck', 'RacingDerbyKnockout',
  'RacingStart', 'RacingComplete', 'RacingLobbyOpened', 'RacingTimeTrialComplete',
]);

const GOLF_SHOT_EVENTS = new Set(['GolfBullseye', 'GolfWin', 'GolfLose']);

export function TriggerEditorModal({
  opened,
  initial,
  bootstrap,
  saving,
  onClose,
  onSave,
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

  const initDefaultCfg = useMemo(() => tryParseJson<DefaultCommandTriggerConfig>(initial?.configuration), [initial]);
  const initTwitchCfg = useMemo(() => tryParseJson<TwitchEventConfigModel>(initial?.configuration), [initial]);
  const initFishCfg = useMemo(() => tryParseJson<FishCatchConfig>(initial?.configuration), [initial]);
  const initTourneyCfg = useMemo(() => tryParseJson<FishingTournamentCatchConfig>(initial?.configuration), [initial]);
  const initBrokenCfg = useMemo(() => tryParseJson<FishingItemBrokenConfig>(initial?.configuration), [initial]);
  const initAccidentCfg = useMemo(() => tryParseJson<FishingAccidentConfig>(initial?.configuration), [initial]);

  const [type, setType] = useState(initial?.type ?? 'Command');
  const [name, setName] = useState(initial?.name ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [commandId, setCommandId] = useState<string | null>(initial?.commandId ?? null);
  const [keywordId, setKeywordId] = useState<string | null>(initial?.keywordId ?? null);
  const [timerGroupId, setTimerGroupId] = useState<string | null>(initial?.timerGroupId ?? null);
  const [defaultCommandId, setDefaultCommandId] = useState<string | null>(initial?.defaultCommandId ?? null);
  const [defaultEventType, setDefaultEventType] = useState<string>(initDefaultCfg.EventType ?? '');

  // Twitch Event
  const [twitchConfig, setTwitchConfig] = useState<TwitchEventConfigModel>({
    EventName: initTwitchCfg.EventName ?? (initial?.type === 'TwitchEvent' ? initial.name : ''),
    ...initTwitchCfg,
  });

  // Racing / Golf / Prize filters on DefaultCommand
  const [prizeLabel, setPrizeLabel] = useState(initDefaultCfg.PrizeLabel ?? '');
  const [racingPlacements, setRacingPlacements] = useState<string[]>((initDefaultCfg.Placements ?? []).map(String));
  const [racingMinPlacement, setRacingMinPlacement] = useState<number | null>(initDefaultCfg.MinPlacement ?? null);
  const [racingMaxPlacement, setRacingMaxPlacement] = useState<number | null>(initDefaultCfg.MaxPlacement ?? null);
  const [racingGameModes, setRacingGameModes] = useState<string[]>(initDefaultCfg.RacingGameModes ?? []);
  const [racingOutcomeFilter, setRacingOutcomeFilter] = useState<string>(initDefaultCfg.RacingOutcomeFilter ?? 'Any');
  const [racingMinKnockouts, setRacingMinKnockouts] = useState<number | null>(initDefaultCfg.MinKnockouts ?? null);
  const [golfHoleInOneFilter, setGolfHoleInOneFilter] = useState<string>(initDefaultCfg.GolfHoleInOneFilter ?? 'Any');

  // Fishing configs
  const [fishTypeIds, setFishTypeIds] = useState<string[]>(initFishCfg.FishTypeIds ?? []);
  const [fishCategories, setFishCategories] = useState<string[]>(initFishCfg.Categories ?? []);
  const [fishRarities, setFishRarities] = useState<string[]>(initFishCfg.Rarities ?? []);
  const [fishMinStars, setFishMinStars] = useState<number>(initFishCfg.MinStars ?? 0);
  const [fishMinWeight, setFishMinWeight] = useState<number>(initFishCfg.MinWeight ?? 0);
  const [fishMinGold, setFishMinGold] = useState<number>(initFishCfg.MinGold ?? 0);
  const [fishRequireActiveTournament, setFishRequireActiveTournament] = useState<boolean>(Boolean(initFishCfg.RequireActiveTournament));

  const [tourneyRequireEligible, setTourneyRequireEligible] = useState<boolean>(initTourneyCfg.RequireEligibleTournamentFish ?? true);
  const [tourneyRequireQualifying, setTourneyRequireQualifying] = useState<boolean>(Boolean(initTourneyCfg.RequireQualifyingPosition));
  const [tourneyMaxPlaceOverride, setTourneyMaxPlaceOverride] = useState<number>(initTourneyCfg.QualifyingPlacementOverride ?? 0);

  const [brokenSlots, setBrokenSlots] = useState<string[]>(initBrokenCfg.EquipmentSlots ?? []);
  const [accidentTypes, setAccidentTypes] = useState<string[]>(initAccidentCfg.AccidentTypes ?? []);

  // StreamTimerZero & CreditsCompleted
  const meta = metaQuery.data;
  const zeroPrefix = meta?.streamTimerZeroPrefix ?? 'StreamTimer.Zero:';
  const creditsPrefix = meta?.creditsCompletedPrefix ?? 'Credits.Completed:';

  const [streamTimerName, setStreamTimerName] = useState<string>(() => {
    if (initial?.type === 'StreamTimerZero' && initial.name.includes(':')) {
      return initial.name.slice(initial.name.indexOf(':') + 1) || 'Default';
    }
    return 'Default';
  });
  const [creditsProfileName, setCreditsProfileName] = useState<string>(() => {
    if (initial?.type === 'CreditsCompleted' && initial.name.includes(':')) {
      return initial.name.slice(initial.name.indexOf(':') + 1) || '*';
    }
    return '*';
  });

  const selectCatalogItem = (item: TriggerCatalogItemDto) => {
    setType(item.type);
    setStep('configure');

    if (item.type === 'TwitchEvent' && item.twitchEventName) {
      setTwitchConfig({ EventName: item.twitchEventName });
      setName(item.twitchEventName);
    } else if (item.type === 'DefaultCommand' && item.defaultCommandName) {
      const dc = bootstrap.defaultCommands.find(
        (d) => d.name.replace(/^!/, '').toLowerCase() === item.defaultCommandName!.toLowerCase(),
      );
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

  const selectedDefaultCommand = bootstrap.defaultCommands.find((d) => d.id === defaultCommandId) ?? null;
  const availableDefaultEventTypes = useMemo(() => {
    if (!meta || !selectedDefaultCommand) return [];
    const cmdName = selectedDefaultCommand.name.replace(/^!/, '').toLowerCase();
    const fromCatalog = meta.items
      .filter((i) => i.type === 'DefaultCommand' && i.defaultCommandName?.toLowerCase() === cmdName && i.defaultCommandEventType)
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
    if (!term || !meta) return [];
    return meta.items.filter(
      (i) =>
        i.displayName.toLowerCase().includes(term) ||
        i.description.toLowerCase().includes(term) ||
        i.categoryName.toLowerCase().includes(term),
    );
  }, [meta, searchText]);

  const canSubmit = useMemo(() => {
    if (step !== 'configure') return false;
    if (type === 'Command') return Boolean(commandId);
    if (type === 'Keyword') return Boolean(keywordId);
    if (type === 'Timer') return Boolean(timerGroupId);
    if (type === 'TwitchEvent') return Boolean(twitchConfig.EventName);
    if (type === 'DefaultCommand') return Boolean(defaultCommandId && defaultEventType);
    if (type === 'StreamTimerZero') return Boolean(streamTimerName.trim());
    if (type === 'CreditsCompleted') return Boolean(creditsProfileName.trim());
    return Boolean(name.trim() || type);
  }, [step, type, commandId, keywordId, timerGroupId, twitchConfig.EventName, defaultCommandId, defaultEventType, streamTimerName, creditsProfileName, name]);

  const handleSubmit = () => {
    if (!canSubmit) return;

    let finalName = name.trim() || type;
    let configuration = '';

    if (type === 'TwitchEvent') {
      finalName = twitchConfig.EventName;
      configuration = JSON.stringify(twitchConfig);
    } else if (type === 'DefaultCommand' && selectedDefaultCommand) {
      const cfg: DefaultCommandTriggerConfig = {
        DefaultCommandName: selectedDefaultCommand.name.replace(/^!/, ''),
        EventType: defaultEventType,
      };
      if ((defaultEventType === 'WheelSpinResult' || defaultEventType === 'UfoClawResult') && prizeLabel.trim()) {
        cfg.PrizeLabel = prizeLabel.trim();
      }
      if (RACING_EVENTS.has(defaultEventType)) {
        if (racingPlacements.length > 0) cfg.Placements = racingPlacements.map(Number);
        if (racingMinPlacement != null) cfg.MinPlacement = racingMinPlacement;
        if (racingMaxPlacement != null) cfg.MaxPlacement = racingMaxPlacement;
        if (racingGameModes.length > 0) cfg.RacingGameModes = racingGameModes;
        if (racingOutcomeFilter && racingOutcomeFilter !== 'Any') cfg.RacingOutcomeFilter = racingOutcomeFilter;
        if (racingMinKnockouts != null) cfg.MinKnockouts = racingMinKnockouts;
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
      configuration = JSON.stringify({ EquipmentSlots: brokenSlots, ShopItemIds: [] });
    } else if (type === 'FishingAccident') {
      finalName = 'Fishing.Accident';
      configuration = JSON.stringify({ AccidentTypes: accidentTypes });
    } else if (type === 'StreamTimerZero') {
      finalName = `${zeroPrefix}${streamTimerName.trim() || 'Default'}`;
    } else if (type === 'CreditsCompleted') {
      finalName = `${creditsPrefix}${creditsProfileName.trim() || '*'}`;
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
      title={isEditMode ? `Edit Trigger: ${initial?.name}` : 'Add Trigger'}
      centered
      size="lg"
    >
      {metaQuery.isLoading ? (
        <Skeleton height={240} />
      ) : (
        <Stack gap="md">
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
                    meta.categories.map((cat) => (
                      <UnstyledButton
                        key={cat.id}
                        onClick={() => {
                          setSelectedCategory(cat);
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
              <Text size="sm" fw={700}>{selectedCategory.name} Triggers</Text>
              <ScrollArea.Autosize mah={400}>
                <Stack gap="xs">
                  {meta.items
                    .filter((i) => i.categoryId === selectedCategory.id)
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
                      error={!commandId ? 'Select an Action Command before saving.' : undefined}
                      data={bootstrap.actionCommands.map((c) => ({ value: c.id, label: c.name }))}
                      value={commandId}
                      onChange={(v) => {
                        setCommandId(v);
                        const match = bootstrap.actionCommands.find((c) => c.id === v);
                        if (match) setName(match.name.startsWith('!') ? match.name : `!${match.name}`);
                      }}
                    />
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
                      error={!keywordId ? 'Select a Keyword before saving.' : undefined}
                      data={bootstrap.keywords.map((k) => ({ value: k.id, label: k.name }))}
                      value={keywordId}
                      onChange={(v) => {
                        setKeywordId(v);
                        const match = bootstrap.keywords.find((k) => k.id === v);
                        if (match) setName(match.name);
                      }}
                    />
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
                  <TwitchEventTriggerPanel
                    events={meta.twitchEvents}
                    channelPointRewards={meta.channelPointRewards}
                    config={twitchConfig}
                    onChange={(next) => {
                      setTwitchConfig(next);
                      setName(next.EventName);
                    }}
                  />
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
                    {(defaultEventType === 'WheelSpinResult' || defaultEventType === 'UfoClawResult') && (
                      <TextInput
                        label="Prize Label Filter (Optional)"
                        description="Leave empty to fire on any prize outcome."
                        value={prizeLabel}
                        onChange={(e) => setPrizeLabel(e.currentTarget.value)}
                      />
                    )}
                    {RACING_EVENTS.has(defaultEventType) && (
                      <Paper withBorder p="sm" radius="sm">
                        <Stack gap="xs">
                          <Text size="xs" fw={700}>Racing Trigger Filters (Optional)</Text>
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
                          <SimpleGrid cols={2} spacing="xs">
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
                            <Select
                              size="xs"
                              label="Outcome Status"
                              data={[
                                { value: 'Any', label: 'Any Outcome' },
                                { value: 'Survived', label: 'Survived Only' },
                                { value: 'Totaled', label: 'Totaled / Eliminated Only' },
                                { value: 'CleanRace', label: 'Clean Race Only (0 Wrecks)' },
                              ]}
                              value={racingOutcomeFilter}
                              onChange={(v) => setRacingOutcomeFilter(v ?? 'Any')}
                            />
                          </SimpleGrid>
                          <NumberInput size="xs" label="Min Knockouts Required" min={1} max={20} allowDecimal={false} value={racingMinKnockouts ?? ''} onChange={(v) => setRacingMinKnockouts(typeof v === 'number' ? v : null)} />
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
                  onClick={() => setStep(step === 'configure' && selectedCategory ? 'item' : 'category')}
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
