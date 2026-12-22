import {
  ActionIcon,
  Autocomplete,
  Avatar,
  Badge,
  Button,
  Checkbox,
  FileInput,
  Group,
  Image,
  Modal,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Coins,
  Edit,
  Fish,
  Link2,
  RotateCcw,
  Unlink,
  Play,
  Plus,
  Search,
  Square,
  Trash2,
  Upload,
  Volume2,
  X,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  calculateRarityFromGold,
  createFishType,
  deleteFishSound,
  deleteFishType,
  FISH_RARITY_OPTIONS,
  fetchPeopleFishState,
  getRarityMeta,
  linkFishToPerson,
  PEOPLE_FISH_ROLE_LABELS,
  PERSON_FISH_OVERRIDES,
  resetPeopleFish,
  unlinkFishFromPerson,
  type PeopleFishStateDto,
  testCatchOnOverlay,
  updateFishType,
  uploadFishImage,
  uploadFishSound,
  type FishingSettingsDto,
  type FishTypeAdminDto,
} from '../../../api/fishingAdminApi';
import { dbToGain, gainToDb } from '../games/shared/audioDecibels';
import { DecibelVolumeSlider } from '../games/shared/DecibelVolumeSlider';
import { PEOPLE_FISH_QUERY_KEY } from './FishingPeopleFishTab';

interface FishingFishTypesTabProps {
  fishTypes: FishTypeAdminDto[];
  settings: FishingSettingsDto;
  onRefresh: () => void;
}

interface FishDraft {
  id: string | null;
  name: string;
  rarity: number;
  baseWeight: number | string;
  baseGold: number | string;
  enabled: boolean;
  categories: string[];
  imageFileName?: string | null;
  largeImageUrl?: string | null;
  customSoundUrl?: string | null;
  customSoundVolumeDb: number;
  personUserId?: string | null;
  personRole?: string | null;
  personOverrides: number;
}

interface CompletedMediaSteps {
  image: boolean;
  removeSound: boolean;
  sound: boolean;
}

class PartialFishSaveError extends Error {
  constructor(
    readonly persisted: FishTypeAdminDto,
    readonly completed: CompletedMediaSteps,
    cause: unknown,
  ) {
    super(cause instanceof Error ? cause.message : 'Media upload failed.');
  }
}

export function FishingFishTypesTab({
  fishTypes,
  settings,
  onRefresh,
}: FishingFishTypesTabProps) {
  const [search, setSearch] = useState('');
  const [draft, setDraft] = useState<FishDraft | null>(null);
  const [categoryInput, setCategoryInput] = useState('');
  const [pendingImageFile, setPendingImageFile] = useState<File | null>(null);
  const [pendingSoundFile, setPendingSoundFile] = useState<File | null>(null);
  const [removeExistingSound, setRemoveExistingSound] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState<FishTypeAdminDto | null>(null);
  const [playingPreview, setPlayingPreview] = useState(false);
  const [linkTarget, setLinkTarget] = useState<FishTypeAdminDto | null>(null);
  const [linkUserId, setLinkUserId] = useState<string | null>(null);
  const queryClient = useQueryClient();
  const peopleQuery = useQuery({
    queryKey: PEOPLE_FISH_QUERY_KEY,
    queryFn: ({ signal }) => fetchPeopleFishState(signal),
    enabled: Boolean(linkTarget),
  });

  const audioRef = useRef<HTMLAudioElement | null>(null);
  const editorSessionRef = useRef(0);
  const draftRevRef = useRef(0);

  const stopPreview = () => {
    if (audioRef.current) {
      audioRef.current.pause();
      audioRef.current.currentTime = 0;
      audioRef.current = null;
    }
    setPlayingPreview(false);
  };

  useEffect(() => () => stopPreview(), []);

  const allCategories = useMemo(() => {
    const set = new Set<string>();
    for (const f of fishTypes) {
      for (const c of f.categories) {
        if (c.trim()) set.add(c.trim());
      }
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [fishTypes]);

  const filteredFish = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return fishTypes;
    return fishTypes.filter(
      (f) =>
        f.name.toLowerCase().includes(q) ||
        getRarityMeta(f.rarity).label.toLowerCase().includes(q) ||
        f.categories.some((c) => c.toLowerCase().includes(q)),
    );
  }, [fishTypes, search]);

  const closeModal = () => {
    stopPreview();
    editorSessionRef.current += 1;
    setDraft(null);
    setCategoryInput('');
    setPendingImageFile(null);
    setPendingSoundFile(null);
    setRemoveExistingSound(false);
  };

  const openCreate = () => {
    stopPreview();
    editorSessionRef.current += 1;
    draftRevRef.current += 1;
    setDraft({
      id: null,
      name: '',
      rarity: calculateRarityFromGold(10, settings),
      baseWeight: 5.0,
      baseGold: 10,
      enabled: true,
      categories: [],
      customSoundVolumeDb: gainToDb(settings.soundVolume ?? 0.8),
      personOverrides: 0,
    });
    setCategoryInput('');
    setPendingImageFile(null);
    setPendingSoundFile(null);
    setRemoveExistingSound(false);
  };

  const openEdit = (fish: FishTypeAdminDto) => {
    stopPreview();
    editorSessionRef.current += 1;
    draftRevRef.current += 1;
    setDraft({
      id: fish.id,
      name: fish.name,
      rarity: fish.rarity,
      baseWeight: fish.baseWeight,
      baseGold: fish.baseGold,
      enabled: fish.enabled,
      categories: [...fish.categories],
      imageFileName: fish.imageFileName,
      largeImageUrl: fish.largeImageUrl,
      customSoundUrl: fish.customSoundUrl,
      customSoundVolumeDb:
        fish.customSoundVolumeDb ?? gainToDb(settings.soundVolume ?? 0.8),
      personUserId: fish.personUserId,
      personRole: fish.personRole,
      personOverrides: fish.personOverrides ?? 0,
    });
    setCategoryInput('');
    setPendingImageFile(null);
    setPendingSoundFile(null);
    setRemoveExistingSound(false);
  };

  const patchDraft = (patch: Partial<FishDraft>) => {
    draftRevRef.current += 1;
    setDraft((prev) => (prev ? { ...prev, ...patch } : prev));
  };

  const saveMutation = useMutation({
    mutationFn: async (vars: {
      snapshot: FishDraft;
      imageFile: File | null;
      soundFile: File | null;
      removeSound: boolean;
      sessionId: number;
      draftRev: number;
    }) => {
      const weight =
        typeof vars.snapshot.baseWeight === 'number'
          ? vars.snapshot.baseWeight
          : Number.parseFloat(String(vars.snapshot.baseWeight)) || 0;
      const gold =
        typeof vars.snapshot.baseGold === 'number'
          ? vars.snapshot.baseGold
          : Number.parseInt(String(vars.snapshot.baseGold), 10) || 1;
      const hasSound =
        Boolean(vars.soundFile) ||
        (Boolean(vars.snapshot.customSoundUrl) && !vars.removeSound);

      const payload = {
        name: vars.snapshot.name.trim(),
        rarity: vars.snapshot.rarity,
        baseWeight: Math.max(0, weight),
        baseGold: Math.max(1, gold),
        enabled: vars.snapshot.enabled,
        categories: vars.snapshot.categories,
        customSoundVolumeDb: hasSound ? vars.snapshot.customSoundVolumeDb : null,
      };

      let saved = vars.snapshot.id
        ? await updateFishType(vars.snapshot.id, payload)
        : await createFishType(payload);

      const completed: CompletedMediaSteps = { image: false, removeSound: false, sound: false };
      try {
        if (vars.imageFile) {
          saved = await uploadFishImage(saved.id, vars.imageFile);
          completed.image = true;
        }
        if (vars.removeSound && !vars.soundFile && vars.snapshot.customSoundUrl) {
          saved = await deleteFishSound(saved.id);
          completed.removeSound = true;
        }
        if (vars.soundFile) {
          saved = await uploadFishSound(saved.id, vars.soundFile, vars.snapshot.customSoundVolumeDb);
          completed.sound = true;
        }
      } catch (err) {
        throw new PartialFishSaveError(saved, completed, err);
      }
      return { saved, completed };
    },
    onSuccess: ({ saved, completed }, vars) => {
      notifications.show({
        color: 'ptbSuccess',
        message: `Fish type '${saved.name}' saved.`,
      });
      onRefresh();
      if (vars.sessionId === editorSessionRef.current) {
        if (vars.draftRev === draftRevRef.current) {
          closeModal();
        } else {
          adoptPersistedFish(saved, completed, vars);
        }
      }
    },
    onError: (err, vars) => {
      if (err instanceof PartialFishSaveError) {
        notifications.show({
          color: 'ptbWarning',
          message: `Fish '${err.persisted.name}' was saved, but a media step failed: ${err.message}`,
        });
        onRefresh();
        if (vars.sessionId === editorSessionRef.current) {
          adoptPersistedFish(err.persisted, err.completed, vars);
        }
        return;
      }
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to save fish type.',
      });
    },
  });

  function adoptPersistedFish(
    saved: FishTypeAdminDto,
    completed: CompletedMediaSteps,
    vars: { imageFile: File | null; soundFile: File | null; removeSound: boolean },
  ) {
    setDraft((prev) =>
      prev
        ? {
            ...prev,
            id: saved.id,
            imageFileName: saved.imageFileName,
            largeImageUrl: saved.largeImageUrl,
            customSoundUrl: saved.customSoundUrl,
          }
        : prev,
    );
    if (completed.image) setPendingImageFile((cur) => (cur === vars.imageFile ? null : cur));
    if (completed.sound) setPendingSoundFile((cur) => (cur === vars.soundFile ? null : cur));
    if (completed.removeSound || completed.sound) setRemoveExistingSound(false);
  }

  const deleteMutation = useMutation({
    mutationFn: (fish: FishTypeAdminDto) => deleteFishType(fish.id),
    onSuccess: (_, fish) => {
      setDeleteTarget(null);
      notifications.show({ color: 'ptbInfo', message: `Deleted fish '${fish.name}'.` });
      onRefresh();
    },
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to delete fish type.',
      }),
  });

  const personMutation = useMutation({
    mutationFn: (vars: {
      action: () => Promise<PeopleFishStateDto>;
      fishId: string;
      done: string;
      close?: boolean;
      resetFields?: number;
      sessionId: number;
    }) => vars.action(),
    onSuccess: (state, vars) => {
      queryClient.setQueryData(PEOPLE_FISH_QUERY_KEY, state);
      notifications.show({ color: 'ptbSuccess', message: vars.done });
      onRefresh();
      if (vars.close) {
        setLinkTarget(null);
        if (vars.sessionId === editorSessionRef.current) closeModal();
        return;
      }
      const fish = state.people.find((p) => p.fish?.id === vars.fishId)?.fish;
      if (!fish || vars.sessionId !== editorSessionRef.current) return;
      // Only the reset fields take the saved values, so other unsaved edits in the form are kept.
      const reset = (flag: number) => vars.resetFields === undefined || (vars.resetFields & flag) !== 0;
      draftRevRef.current += 1;
      setDraft((prev) =>
        prev && prev.id === fish.id
          ? {
              ...prev,
              ...(reset(PERSON_FISH_OVERRIDES.name) && { name: fish.name }),
              ...(reset(PERSON_FISH_OVERRIDES.rarity) && { rarity: fish.rarity }),
              ...(reset(PERSON_FISH_OVERRIDES.weight) && { baseWeight: fish.baseWeight }),
              ...(reset(PERSON_FISH_OVERRIDES.gold) && { baseGold: fish.baseGold }),
              ...(reset(PERSON_FISH_OVERRIDES.category) && { categories: [...fish.categories] }),
              imageFileName: fish.imageFileName,
              largeImageUrl: fish.largeImageUrl,
              personOverrides: fish.personOverrides ?? 0,
            }
          : prev,
      );
    },
    onError: (err) =>
      notifications.show({ color: 'ptbError', message: err instanceof Error ? err.message : 'Something went wrong.' }),
  });

  const resetField = (flag?: number) => {
    if (!draft?.id) return;
    const id = draft.id;
    personMutation.mutate({
      action: () => resetPeopleFish(id, flag),
      fishId: id,
      done: flag ? 'Reset to the role default.' : `'${draft.name}' reset to defaults.`,
      resetFields: flag,
      sessionId: editorSessionRef.current,
    });
  };

  const overrideLabel = (text: string, flag: number) =>
    draft?.personUserId && (draft.personOverrides & flag) !== 0 ? (
      <Group gap={6} component="span" wrap="nowrap">
        <span>{text}</span>
        <Badge size="xs" variant="outline" color="ptbWarning">Edited</Badge>
        <Button
          size="compact-xs"
          variant="subtle"
          leftSection={<RotateCcw size={10} />}
          loading={personMutation.isPending}
          onClick={() => resetField(flag)}
        >
          Reset
        </Button>
      </Group>
    ) : (
      text
    );

  const linkOptions = useMemo(
    () =>
      (peopleQuery.data?.people ?? []).map((p) => ({
        value: p.userId,
        label: `${p.displayName || p.username}${p.role ? ` (${PEOPLE_FISH_ROLE_LABELS[p.role] ?? p.role})` : ''}`,
      })),
    [peopleQuery.data],
  );

  const testCatchMutation = useMutation({
    mutationFn: testCatchOnOverlay,
    onSuccess: (_, vars) =>
      notifications.show({
        color: 'ptbInfo',
        message: `Queued test catch for '${vars.name}' on the overlay.`,
      }),
    onError: (err) =>
      notifications.show({
        color: 'ptbError',
        message: err instanceof Error ? err.message : 'Failed to send test catch.',
      }),
  });

  const addCategory = (raw?: string) => {
    const val = (raw ?? categoryInput).trim();
    if (!val || !draft) return;
    if (!draft.categories.some((c) => c.toLowerCase() === val.toLowerCase())) {
      patchDraft({ categories: [...draft.categories, val] });
    }
    setCategoryInput('');
  };

  const toggleSoundPreview = () => {
    if (playingPreview) {
      stopPreview();
      return;
    }
    if (!draft) return;
    const url = pendingSoundFile
      ? URL.createObjectURL(pendingSoundFile)
      : draft.customSoundUrl;
    if (!url) return;
    const audio = new Audio(url);
    audio.volume = dbToGain(draft.customSoundVolumeDb);
    audioRef.current = audio;
    setPlayingPreview(true);
    audio.onended = () => {
      if (pendingSoundFile) URL.revokeObjectURL(url);
      if (audioRef.current === audio) {
        audioRef.current = null;
        setPlayingPreview(false);
      }
    };
    audio.play().catch(() => {
      if (pendingSoundFile) URL.revokeObjectURL(url);
      if (audioRef.current === audio) {
        audioRef.current = null;
        setPlayingPreview(false);
      }
      notifications.show({ color: 'ptbError', message: 'Could not play audio preview.' });
    });
  };

  const showCustomVolume =
    Boolean(pendingSoundFile) ||
    (Boolean(draft?.customSoundUrl) && !removeExistingSound);

  return (
    <Stack gap="md">
      <Paper withBorder p="md" radius="sm" className="ptb-surface">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Button size="xs" leftSection={<Plus size={14} />} onClick={openCreate}>
              Add Fish Type
            </Button>
            <TextInput
              size="xs"
              placeholder="Search fish by name, rarity, or category..."
              leftSection={<Search size={13} />}
              value={search}
              onChange={(e) => setSearch(e.currentTarget.value)}
              style={{ width: 280 }}
            />
          </Group>

          <Table.ScrollContainer minWidth={720}>
            <Table striped highlightOnHover verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Image</Table.Th>
                  <Table.Th>Name</Table.Th>
                  <Table.Th>Rarity</Table.Th>
                  <Table.Th>Base Weight</Table.Th>
                  <Table.Th>Base Gold</Table.Th>
                  <Table.Th>Categories</Table.Th>
                  <Table.Th>Enabled</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filteredFish.length === 0 ? (
                  <Table.Tr>
                    <Table.Td colSpan={8}>
                      <Text size="sm" c="dimmed" ta="center" py="md">
                        {fishTypes.length === 0
                          ? 'No fish types configured yet.'
                          : 'No fish match your search.'}
                      </Text>
                    </Table.Td>
                  </Table.Tr>
                ) : (
                  filteredFish.map((fish) => {
                    const rarityMeta = getRarityMeta(fish.rarity);
                    return (
                      <Table.Tr key={fish.id}>
                        <Table.Td>
                          {fish.smallImageUrl ? (
                            <Avatar src={fish.smallImageUrl} size={42} radius="sm" alt={fish.name} />
                          ) : (
                            <Avatar size={42} radius="sm">
                              <Fish size={18} />
                            </Avatar>
                          )}
                        </Table.Td>
                        <Table.Td>
                          <Group gap={6} wrap="nowrap">
                            <Text size="xs" fw={700}>{fish.name}</Text>
                            {fish.personUserId && (
                              <Badge size="xs" variant="light" color="ptbInfo">
                                {PEOPLE_FISH_ROLE_LABELS[fish.personRole ?? ''] ?? 'Person'}
                              </Badge>
                            )}
                          </Group>
                        </Table.Td>
                        <Table.Td>
                          <Badge size="xs" variant="light" color={rarityMeta.color}>
                            {rarityMeta.label}
                          </Badge>
                        </Table.Td>
                        <Table.Td>
                          <Text size="xs">{fish.baseWeight.toFixed(2)} kg</Text>
                        </Table.Td>
                        <Table.Td>
                          <Group gap={4} wrap="nowrap">
                            <Coins size={13} color="var(--mantine-color-yellow-5)" />
                            <Text size="xs" fw={600}>{fish.baseGold}</Text>
                          </Group>
                        </Table.Td>
                        <Table.Td>
                          <Group gap={4} wrap="wrap">
                            {fish.categories.map((cat) => (
                              <Badge key={cat} size="xs" variant="outline" color="gray">
                                {cat}
                              </Badge>
                            ))}
                          </Group>
                        </Table.Td>
                        <Table.Td>
                          <Checkbox checked={fish.enabled} readOnly size="xs" aria-label="Enabled" />
                        </Table.Td>
                        <Table.Td ta="right">
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <Tooltip label="Test catch on overlay">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbInfo"
                                aria-label={`Test catch ${fish.name}`}
                                loading={testCatchMutation.isPending}
                                onClick={() =>
                                  testCatchMutation.mutate({
                                    name: fish.name,
                                    rarity: fish.rarity,
                                    baseWeight: fish.baseWeight,
                                    baseGold: fish.baseGold,
                                    imageFileName: fish.imageFileName,
                                  })
                                }
                              >
                                <Play size={14} />
                              </ActionIcon>
                            </Tooltip>
                            <Tooltip label="Edit fish">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                aria-label={`Edit ${fish.name}`}
                                onClick={() => openEdit(fish)}
                              >
                                <Edit size={14} />
                              </ActionIcon>
                            </Tooltip>
                            {!fish.personUserId && (
                              <Tooltip label="Link to person">
                                <ActionIcon
                                  size="sm"
                                  variant="subtle"
                                  aria-label={`Link ${fish.name} to a person`}
                                  onClick={() => {
                                    setLinkUserId(null);
                                    setLinkTarget(fish);
                                  }}
                                >
                                  <Link2 size={14} />
                                </ActionIcon>
                              </Tooltip>
                            )}
                            {!fish.personUserId && (
                              <Tooltip label="Delete fish">
                                <ActionIcon
                                  size="sm"
                                  variant="subtle"
                                  color="ptbError"
                                  aria-label={`Delete ${fish.name}`}
                                  onClick={() => setDeleteTarget(fish)}
                                >
                                  <Trash2 size={14} />
                                </ActionIcon>
                              </Tooltip>
                            )}
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    );
                  })
                )}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      </Paper>

      {/* Add / Edit Fish Type Modal */}
      <Modal
        opened={Boolean(draft)}
        onClose={() => {
          if (!saveMutation.isPending) closeModal();
        }}
        closeOnClickOutside={false}
        closeOnEscape={!saveMutation.isPending}
        withCloseButton={!saveMutation.isPending}
        title={draft?.id ? `Edit Fish: ${draft.name}` : 'Add Fish Type'}
        size="lg"
        centered
      >
        {draft && (
          <Stack gap="sm">
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <TextInput
                size="xs"
                label={overrideLabel('Fish Name', PERSON_FISH_OVERRIDES.name)}
                required
                value={draft.name}
                onChange={(e) => patchDraft({ name: e.currentTarget.value })}
              />
              <Select
                size="xs"
                label={overrideLabel('Rarity', PERSON_FISH_OVERRIDES.rarity)}
                allowDeselect={false}
                data={FISH_RARITY_OPTIONS.map((o) => ({ value: o.value, label: o.label }))}
                value={String(draft.rarity)}
                onChange={(v) => v !== null && patchDraft({ rarity: Number.parseInt(v, 10) })}
              />
              <NumberInput
                size="xs"
                label={overrideLabel('Base Weight (kg)', PERSON_FISH_OVERRIDES.weight)}
                description="Actual weight varies 0.8x to 1.13x of base, modified by stars (0.01 kg floor)."
                min={0}
                step={0.01}
                decimalScale={2}
                value={draft.baseWeight}
                onChange={(v) => patchDraft({ baseWeight: v })}
              />
              <NumberInput
                size="xs"
                label={overrideLabel('Base Gold', PERSON_FISH_OVERRIDES.gold)}
                description={draft.personUserId ? undefined : 'Rarity auto-updates based on gold thresholds.'}
                min={1}
                allowDecimal={false}
                value={draft.baseGold}
                onChange={(v) => {
                  const nextGold = typeof v === 'number' ? v : Number.parseInt(String(v), 10);
                  if (!draft.personUserId && Number.isFinite(nextGold) && nextGold >= 1) {
                    patchDraft({
                      baseGold: v,
                      rarity: calculateRarityFromGold(nextGold, settings),
                    });
                  } else {
                    patchDraft({ baseGold: v });
                  }
                }}
              />
            </SimpleGrid>

            <Stack gap="xs">
              <Group gap="xs" align="flex-end" wrap="nowrap">
                <Autocomplete
                  size="xs"
                  label={overrideLabel('Categories', PERSON_FISH_OVERRIDES.category)}
                  placeholder="Type or pick a category..."
                  data={allCategories}
                  value={categoryInput}
                  onChange={setCategoryInput}
                  onOptionSubmit={(val) => addCategory(val)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      addCategory();
                    }
                  }}
                  style={{ flex: 1 }}
                />
                <Button size="xs" variant="light" onClick={() => addCategory()}>
                  Add
                </Button>
              </Group>
              {draft.categories.length > 0 && (
                <Group gap={6} wrap="wrap">
                  {draft.categories.map((cat) => (
                    <Badge
                      key={cat}
                      size="sm"
                      variant="light"
                      rightSection={
                        <ActionIcon
                          size="xs"
                          variant="transparent"
                          aria-label={`Remove category ${cat}`}
                          onClick={() =>
                            patchDraft({
                              categories: draft.categories.filter((c) => c !== cat),
                            })
                          }
                        >
                          <X size={11} />
                        </ActionIcon>
                      }
                    >
                      {cat}
                    </Badge>
                  ))}
                </Group>
              )}
            </Stack>

            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <Stack gap="xs">
                <FileInput
                  size="xs"
                  label={overrideLabel(
                    draft.personUserId ? 'Fish Image (replaces their Twitch avatar)' : 'Fish Image (optional, max 10 MB)',
                    PERSON_FISH_OVERRIDES.image,
                  )}
                  placeholder="Choose PNG, JPG, GIF, or WebP..."
                  accept=".png,.jpg,.jpeg,.gif,.webp"
                  leftSection={<Upload size={13} />}
                  clearable
                  value={pendingImageFile}
                  onChange={(file) => {
                    draftRevRef.current += 1;
                    setPendingImageFile(file);
                  }}
                />
                {draft.largeImageUrl && !pendingImageFile && (
                  <Group gap="xs" align="center">
                    <Image src={draft.largeImageUrl} w={84} h={84} radius="sm" fit="contain" alt={draft.name} />
                    <Text size="xs" c="dimmed" ff="monospace">
                      {draft.imageFileName}
                    </Text>
                  </Group>
                )}
              </Stack>

              <Stack gap="xs">
                <FileInput
                  size="xs"
                  label="Custom Catch Sound (optional, max 10 MB)"
                  placeholder="Choose MP3, WAV, OGG, or WebM..."
                  accept=".mp3,.wav,.ogg,.webm"
                  leftSection={<Volume2 size={13} />}
                  clearable
                  value={pendingSoundFile}
                  onChange={(file) => {
                    stopPreview();
                    draftRevRef.current += 1;
                    setPendingSoundFile(file);
                    if (file) setRemoveExistingSound(false);
                  }}
                />
                {draft.customSoundUrl && !removeExistingSound && !pendingSoundFile && (
                  <Group gap="xs">
                    <Badge size="xs" variant="light" color="ptbInfo">
                      Custom sound active
                    </Badge>
                    <Button
                      size="compact-xs"
                      variant="subtle"
                      leftSection={playingPreview ? <Square size={11} /> : <Play size={11} />}
                      onClick={toggleSoundPreview}
                    >
                      {playingPreview ? 'Stop' : 'Preview'}
                    </Button>
                    <Button
                      size="compact-xs"
                      variant="subtle"
                      color="ptbError"
                      onClick={() => {
                        stopPreview();
                        draftRevRef.current += 1;
                        setRemoveExistingSound(true);
                      }}
                    >
                      Remove
                    </Button>
                  </Group>
                )}
                {pendingSoundFile && (
                  <Button
                    size="compact-xs"
                    variant="subtle"
                    leftSection={playingPreview ? <Square size={11} /> : <Play size={11} />}
                    onClick={toggleSoundPreview}
                    style={{ alignSelf: 'flex-start' }}
                  >
                    {playingPreview ? 'Stop Preview' : 'Preview Pending Sound'}
                  </Button>
                )}
                {showCustomVolume && (
                  <DecibelVolumeSlider
                    label="Custom Sound Volume"
                    valueDb={draft.customSoundVolumeDb}
                    onChange={(db) => {
                      patchDraft({ customSoundVolumeDb: db });
                      if (audioRef.current) audioRef.current.volume = dbToGain(db);
                    }}
                  />
                )}
              </Stack>
            </SimpleGrid>

            {draft.personUserId ? (
              <Group justify="space-between" gap="xs" wrap="wrap">
                <Text size="xs" c="dimmed" style={{ flex: 1, minWidth: 220 }}>
                  {PEOPLE_FISH_ROLE_LABELS[draft.personRole ?? ''] ?? 'People'} fish: the People Fish sync turns it on and off
                  and keeps it up to date. Fields you change here stay as you set them until you reset them.
                </Text>
                <Group gap="xs">
                  <Button
                    size="xs"
                    variant="light"
                    leftSection={<RotateCcw size={13} />}
                    disabled={draft.personOverrides === 0}
                    loading={personMutation.isPending}
                    onClick={() => resetField()}
                  >
                    Reset to defaults
                  </Button>
                  <Button
                    size="xs"
                    variant="subtle"
                    color="ptbError"
                    leftSection={<Unlink size={13} />}
                    loading={personMutation.isPending}
                    onClick={() => {
                      const id = draft.id!;
                      personMutation.mutate({
                        action: () => unlinkFishFromPerson(id),
                        fishId: id,
                        done: `'${draft.name}' is a normal fish again.`,
                        close: true,
                        sessionId: editorSessionRef.current,
                      });
                    }}
                  >
                    Unlink from person
                  </Button>
                </Group>
              </Group>
            ) : (
              <Switch
                size="xs"
                label="Enabled (can be caught by players)"
                checked={draft.enabled}
                onChange={(e) => patchDraft({ enabled: e.currentTarget.checked })}
              />
            )}

            <Group justify="space-between" pt="xs">
              <div>
                {draft.name.trim() && (
                  <Button
                    size="xs"
                    variant="outline"
                    leftSection={<Play size={13} />}
                    loading={testCatchMutation.isPending}
                    onClick={() =>
                      testCatchMutation.mutate({
                        name: draft.name.trim(),
                        rarity: draft.rarity,
                        baseWeight:
                          typeof draft.baseWeight === 'number'
                            ? draft.baseWeight
                            : Number.parseFloat(String(draft.baseWeight)) || 1.5,
                        baseGold:
                          typeof draft.baseGold === 'number'
                            ? draft.baseGold
                            : Number.parseInt(String(draft.baseGold), 10) || 25,
                        imageFileName: draft.imageFileName,
                        overrideCustomVolumeDb: showCustomVolume ? draft.customSoundVolumeDb : null,
                        suppressCustomSound: removeExistingSound && !pendingSoundFile,
                      })
                    }
                  >
                    Test Catch on Overlay
                  </Button>
                )}
              </div>
              <Group gap="xs">
                <Button
                  size="xs"
                  variant="default"
                  disabled={saveMutation.isPending}
                  onClick={closeModal}
                >
                  Cancel
                </Button>
                <Button
                  size="xs"
                  loading={saveMutation.isPending}
                  disabled={!draft.name.trim() || saveMutation.isPending}
                  onClick={() =>
                    saveMutation.mutate({
                      snapshot: draft,
                      imageFile: pendingImageFile,
                      soundFile: pendingSoundFile,
                      removeSound: removeExistingSound,
                      sessionId: editorSessionRef.current,
                      draftRev: draftRevRef.current,
                    })
                  }
                >
                  Save Fish
                </Button>
              </Group>
            </Group>
          </Stack>
        )}
      </Modal>

      <Modal
        opened={Boolean(linkTarget)}
        onClose={() => !personMutation.isPending && setLinkTarget(null)}
        title={`Link ${linkTarget?.name ?? ''} to a person`}
        size="md"
        centered
      >
        <Stack gap="sm">
          <Text size="sm">
            It becomes their people fish. It keeps its name, image, rarity, gold and catches, and you can reset any of them
            to the role defaults later. A fish the sync already made for them is turned off.
          </Text>
          <Select
            size="xs"
            label="Person"
            placeholder={peopleQuery.isLoading ? 'Loading...' : 'Search moderators, VIPs and subscribers'}
            searchable
            data={linkOptions}
            value={linkUserId}
            onChange={setLinkUserId}
          />
          <Group justify="flex-end" gap="xs">
            <Button size="xs" variant="default" disabled={personMutation.isPending} onClick={() => setLinkTarget(null)}>
              Cancel
            </Button>
            <Button
              size="xs"
              leftSection={<Link2 size={13} />}
              disabled={!linkUserId}
              loading={personMutation.isPending}
              onClick={() => {
                if (!linkTarget || !linkUserId) return;
                const id = linkTarget.id;
                const userId = linkUserId;
                personMutation.mutate({
                  action: () => linkFishToPerson(id, userId),
                  fishId: id,
                  done: `'${linkTarget.name}' is linked.`,
                  close: true,
                  sessionId: -1,
                });
              }}
            >
              Link
            </Button>
          </Group>
        </Stack>
      </Modal>

      {/* Delete Fish Confirmation Modal */}
      <Modal
        opened={Boolean(deleteTarget)}
        onClose={() => {
          if (!deleteMutation.isPending) setDeleteTarget(null);
        }}
        closeOnClickOutside={!deleteMutation.isPending}
        closeOnEscape={!deleteMutation.isPending}
        withCloseButton={!deleteMutation.isPending}
        title="Delete Fish Type"
        size="sm"
        centered
      >
        <Stack gap="md">
          <Text size="sm">
            Delete fish type <b>{deleteTarget?.name}</b>? This cannot be undone.
          </Text>
          <Group justify="flex-end" gap="xs">
            <Button
              size="xs"
              variant="default"
              disabled={deleteMutation.isPending}
              onClick={() => setDeleteTarget(null)}
            >
              Cancel
            </Button>
            <Button
              size="xs"
              color="ptbError"
              loading={deleteMutation.isPending}
              disabled={deleteMutation.isPending}
              onClick={() => deleteTarget && deleteMutation.mutate(deleteTarget)}
            >
              Delete Fish
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
