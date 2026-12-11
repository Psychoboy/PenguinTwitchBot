import {
  ActionIcon,
  Alert,
  Autocomplete,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  FileButton,
  Grid,
  Group,
  Modal,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  Textarea,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ChevronDown,
  ChevronRight,
  Folder,
  Play,
  Plus,
  Save,
  Search,
  Square,
  Trash2,
  Upload,
  Volume2,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  createAudioCommand,
  deleteAudioCommand,
  fetchAudioCommandsAdmin,
  updateAudioCommand,
  uploadAudioCommandFile,
  type AudioCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { BaseCommandFields, DEFAULT_BASE_COMMAND_FIELDS } from './BaseCommandFields';
import { HelpButton } from '../../../components/help/HelpButton';

type AudioCommandDraft = Omit<AudioCommandAdminDto, 'id' | 'previewUrl'> & { id?: string };

const EMPTY_AUDIO: AudioCommandDraft = {
  commandName: '',
  audioFile: '',
  ...DEFAULT_BASE_COMMAND_FIELDS,
};

export function AudioCommandsAdminPage() {
  return (
    <AdminAccessGuard>
      <AudioCommandsAdminContent />
    </AdminAccessGuard>
  );
}

function AudioCommandsAdminContent() {
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const initialId = searchParams.get('commandId');

  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState<string | null>(null);
  const [expandedCategories, setExpandedCategories] = useState<Record<string, boolean>>({});
  const [selectedId, setSelectedId] = useState<string | null>(initialId);
  const [isNew, setIsNew] = useState(false);
  const [draft, setDraft] = useState<AudioCommandDraft | null>(null);
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);

  const [isPreviewPlaying, setIsPreviewPlaying] = useState(false);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const previewSeqRef = useRef(0);
  const resetFileInputRef = useRef<() => void>(null);

  const stopPreview = () => {
    audioRef.current?.pause();
    audioRef.current = null;
    setIsPreviewPlaying(false);
  };

  useEffect(() => {
    return () => {
      audioRef.current?.pause();
      audioRef.current = null;
    };
  }, []);

  const query = useQuery({
    queryKey: ['admin-audio-commands'],
    queryFn: ({ signal }) => fetchAudioCommandsAdmin(signal),
  });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-audio-commands'] });

  const commands = useMemo(() => query.data?.commands ?? [], [query.data]);
  const selectedCommand = useMemo(
    () => (isNew ? null : commands.find((c) => c.id === selectedId) ?? null),
    [isNew, commands, selectedId],
  );

  const currentDraft: AudioCommandDraft | null = isNew
    ? draft
    : draft && draft.id === selectedCommand?.id
      ? draft
      : selectedCommand
        ? {
            id: selectedCommand.id,
            commandName: selectedCommand.commandName,
            audioFile: selectedCommand.audioFile,
            category: selectedCommand.category,
            description: selectedCommand.description,
            minimumRank: selectedCommand.minimumRank,
            specificRanks: selectedCommand.specificRanks,
            specificUserOnly: selectedCommand.specificUserOnly,
            specificUsersOnly: selectedCommand.specificUsersOnly,
            cost: selectedCommand.cost,
            pointTypeId: selectedCommand.pointTypeId,
            userCooldown: selectedCommand.userCooldown,
            userCooldownMax: selectedCommand.userCooldownMax,
            globalCooldown: selectedCommand.globalCooldown,
            globalCooldownMax: selectedCommand.globalCooldownMax,
            disabled: selectedCommand.disabled,
            sayCooldown: selectedCommand.sayCooldown,
            sayRankRequirement: selectedCommand.sayRankRequirement,
            excludeFromUi: selectedCommand.excludeFromUi,
            sourceOnly: selectedCommand.sourceOnly,
          }
        : null;

  const selectCommand = (c: AudioCommandAdminDto) => {
    stopPreview();
    setIsNew(false);
    setSelectedId(c.id);
    setDraft(null);
    setSearchParams({ commandId: c.id }, { replace: true });
  };

  const startNew = () => {
    stopPreview();
    setIsNew(true);
    setSelectedId(null);
    setDraft({ ...EMPTY_AUDIO });
    setSearchParams({}, { replace: true });
  };

  const cancelEdit = () => {
    stopPreview();
    setIsNew(false);
    setSelectedId(null);
    setDraft(null);
    setSearchParams({}, { replace: true });
  };

  const updateDraft = (patch: Partial<AudioCommandDraft>) => {
    if (!currentDraft) return;
    if (patch.audioFile !== undefined && patch.audioFile !== currentDraft.audioFile) {
      stopPreview();
    }
    setDraft({ ...currentDraft, ...patch });
  };

  const resolvePreviewUrl = (audioFile: string): string | null => {
    if (!audioFile) return null;
    const map = query.data?.audioFilePreviewUrls;
    if (map) {
      if (map[audioFile]) return map[audioFile];
      const key = Object.keys(map).find((k) => k.toLowerCase() === audioFile.toLowerCase());
      if (key) return map[key];
    }
    if (selectedCommand && selectedCommand.audioFile.toLowerCase() === audioFile.toLowerCase() && selectedCommand.previewUrl) {
      return selectedCommand.previewUrl;
    }
    return null;
  };

  const togglePreview = () => {
    if (isPreviewPlaying) {
      stopPreview();
      return;
    }
    if (!currentDraft?.audioFile) return;
    const url = resolvePreviewUrl(currentDraft.audioFile);
    if (!url) {
      notifications.show({
        title: 'Audio Not Found',
        message: `Could not locate audio file for '${currentDraft.audioFile}' on the server.`,
        color: 'ptbWarning',
      });
      return;
    }
    previewSeqRef.current += 1;
    const audio = new Audio(`${url}?t=${previewSeqRef.current}`);
    audio.onended = () => {
      if (audioRef.current === audio) {
        setIsPreviewPlaying(false);
      }
    };
    audioRef.current = audio;
    setIsPreviewPlaying(true);
    void audio.play().catch(() => {
      if (audioRef.current === audio) {
        setIsPreviewPlaying(false);
      }
    });
  };

  const uploadMutation = useMutation({
    mutationFn: (file: File) => uploadAudioCommandFile(file),
    onSuccess: (res) => {
      resetFileInputRef.current?.();
      notifications.show({
        title: 'Uploaded',
        message: `Sound file '${res.fileName}' uploaded and verified successfully!`,
        color: 'ptbSuccess',
      });
      if (currentDraft) {
        updateDraft({ audioFile: res.baseName });
      }
      invalidate();
    },
    onError: (err) => {
      resetFileInputRef.current?.();
      notifications.show({
        title: 'Upload Failed',
        message: err instanceof Error ? err.message : 'Failed to upload audio file.',
        color: 'ptbError',
      });
    },
  });

  const saveMutation = useMutation({
    mutationFn: async (cmd: AudioCommandDraft) => {
      if (cmd.id) {
        await updateAudioCommand(cmd.id, cmd);
      } else {
        await createAudioCommand(cmd);
      }
    },
    onSuccess: (_data, vars) => {
      notifications.show({
        title: 'Saved',
        message: vars.id
          ? `Audio command '!${vars.commandName}' updated successfully.`
          : `Audio command '!${vars.commandName}' created successfully.`,
        color: 'ptbSuccess',
      });
      invalidate();
      cancelEdit();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteAudioCommand(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Audio command deleted successfully.', color: 'ptbInfo' });
      setConfirmDeleteOpen(false);
      invalidate();
      cancelEdit();
    },
    onError: (err) => notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const categories = useMemo(
    () => Array.from(new Set(commands.map((c) => c.category.trim()).filter(Boolean))).sort((a, b) => a.localeCompare(b)),
    [commands],
  );

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return commands.filter((c) => {
      const matchesSearch =
        !term ||
        c.commandName.toLowerCase().includes(term) ||
        c.description.toLowerCase().includes(term) ||
        c.audioFile.toLowerCase().includes(term) ||
        c.category.toLowerCase().includes(term);
      const matchesCat = !categoryFilter || c.category.trim() === categoryFilter;
      return matchesSearch && matchesCat;
    });
  }, [commands, search, categoryFilter]);

  const grouped = useMemo(() => {
    const map = new Map<string, AudioCommandAdminDto[]>();
    for (const c of filtered) {
      const cat = c.category.trim() || 'None';
      const arr = map.get(cat) ?? [];
      arr.push(c);
      map.set(cat, arr);
    }
    return Array.from(map.entries()).sort(([a], [b]) => a.localeCompare(b));
  }, [filtered]);

  const selectedCategory = selectedCommand ? selectedCommand.category.trim() || 'None' : null;
  const isCategoryOpen = (cat: string) => {
    if (search.trim() || categoryFilter) return true;
    if (expandedCategories[cat] !== undefined) return expandedCategories[cat];
    return cat === selectedCategory;
  };
  const toggleCategory = (cat: string) => {
    setExpandedCategories((prev) => ({ ...prev, [cat]: !isCategoryOpen(cat) }));
  };

  const canSave = Boolean(
    currentDraft &&
    currentDraft.commandName.trim() &&
    currentDraft.audioFile.trim() &&
    !(currentDraft.cost > 0 && !currentDraft.pointTypeId),
  );
  const saveDisabledReason = !currentDraft
    ? ''
    : !currentDraft.commandName.trim()
      ? 'Command name is required before saving.'
      : !currentDraft.audioFile.trim()
        ? 'Audio file is required before saving.'
        : currentDraft.cost > 0 && !currentDraft.pointTypeId
          ? 'Point type is required when cost is greater than 0.'
          : '';

  if (query.isLoading) return <Container fluid py="md"><Skeleton height={360} /></Container>;
  if (query.isError || !query.data) return <Container fluid py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  const audioFileOptions = Array.from(
    new Set([
      ...query.data.availableAudioFiles,
      ...(currentDraft?.audioFile ? [currentDraft.audioFile] : []),
    ]),
  ).sort((a, b) => a.localeCompare(b));

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Volume2 size={24} color="var(--ptb-primary)" />
            <Stack gap={0}>
              <Title order={2}>Audio Commands</Title>
              <Text size="xs" c="dimmed">Manage audio commands for the bot.</Text>
            </Stack>
            <HelpButton topic="audio-commands" />
          </Group>
        </Group>

        <Grid gap="md" align="stretch">
          {/* Left Panel: Grouped Audio Commands List */}
          <Grid.Col span={{ base: 12, md: 4 }}>
            <Card withBorder className="ptb-surface" padding="sm" style={{ height: 'calc(100vh - 150px)', minHeight: 540, display: 'flex', flexDirection: 'column' }}>
              <Stack gap="xs" style={{ flex: 1, minHeight: 0 }}>
                <Group justify="space-between" wrap="nowrap">
                  <Text fw={700} size="sm">Audio Commands ({commands.length})</Text>
                  <Tooltip label="New Audio Command">
                    <ActionIcon variant="filled" size="sm" onClick={startNew} aria-label="New Audio Command">
                      <Plus size={14} />
                    </ActionIcon>
                  </Tooltip>
                </Group>

                <TextInput
                  size="xs"
                  placeholder="Search commands"
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => setSearch(e.currentTarget.value)}
                />

                <Select
                  size="xs"
                  placeholder="All Categories"
                  clearable
                  data={categories}
                  value={categoryFilter}
                  onChange={setCategoryFilter}
                />

                <Divider />

                <Stack gap={4} style={{ flex: 1, overflowY: 'auto', minHeight: 0 }}>
                  {grouped.length === 0 ? (
                    <Text size="xs" c="dimmed" ta="center" py="md">No audio commands found</Text>
                  ) : (
                    grouped.map(([cat, items]) => {
                      const open = isCategoryOpen(cat);
                      return (
                        <Stack key={cat} gap={2}>
                          <UnstyledButton
                            onClick={() => toggleCategory(cat)}
                            style={{
                              padding: '6px 8px',
                              borderRadius: 6,
                              background: 'rgba(255,255,255,0.03)',
                            }}
                          >
                            <Group justify="space-between" wrap="nowrap">
                              <Group gap={6} wrap="nowrap">
                                {open ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                                <Folder size={13} color="var(--ptb-primary)" />
                                <Text size="xs" fw={600} lineClamp={1}>{cat}</Text>
                              </Group>
                              <Badge size="xs" variant="light">{items.length}</Badge>
                            </Group>
                          </UnstyledButton>

                          {open && (
                            <Stack gap={2} pl="sm">
                              {items.map((c) => {
                                const isSelected = !isNew && selectedId === c.id;
                                return (
                                  <UnstyledButton
                                    key={c.id}
                                    onClick={() => selectCommand(c)}
                                    style={{
                                      padding: '6px 8px',
                                      borderRadius: 6,
                                      border: isSelected ? '1px solid var(--ptb-primary)' : '1px solid transparent',
                                      background: isSelected ? 'rgba(0, 212, 255, 0.08)' : 'transparent',
                                    }}
                                  >
                                    <Stack gap={3}>
                                      <Text size="sm" fw={600} lineClamp={1}>!{c.commandName}</Text>
                                      <Group gap={4} wrap="wrap">
                                        <Badge size="xs" color={c.disabled ? 'ptbError' : 'ptbSuccess'}>
                                          {c.disabled ? 'Disabled' : 'Enabled'}
                                        </Badge>
                                        <Badge size="xs" color="ptbInfo" variant="light" leftSection={<Volume2 size={10} />}>
                                          {c.audioFile}
                                        </Badge>
                                      </Group>
                                    </Stack>
                                  </UnstyledButton>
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

          {/* Right Panel: Inline Audio Command Editor */}
          <Grid.Col span={{ base: 12, md: 8 }}>
            <Card withBorder className="ptb-surface" padding="md" style={{ height: 'calc(100vh - 150px)', minHeight: 540, overflowY: 'auto' }}>
              {!currentDraft ? (
                <Stack align="center" justify="center" h="100%" gap="xs">
                  <Volume2 size={42} color="var(--ptb-text-secondary)" />
                  <Text size="md" fw={600} c="dimmed">Select an audio command to view details</Text>
                  <Text size="xs" c="dimmed">Or create a new command to get started</Text>
                </Stack>
              ) : (
                <Paper withBorder p="md" radius="sm">
                  <Stack gap="md">
                    <Stack gap={4}>
                      <Group justify="space-between" wrap="wrap" gap="xs">
                        <Title order={4}>
                          {isNew ? 'New Audio Command' : `Edit Command: !${currentDraft.commandName}`}
                        </Title>
                        <Group gap="xs">
                          <Button
                            size="xs"
                            leftSection={<Save size={14} />}
                            loading={saveMutation.isPending}
                            disabled={!canSave}
                            onClick={() => saveMutation.mutate(currentDraft)}
                          >
                            Save
                          </Button>
                          {!isNew && selectedCommand && (
                            <Button
                              size="xs"
                              color="ptbError"
                              leftSection={<Trash2 size={14} />}
                              onClick={() => setConfirmDeleteOpen(true)}
                            >
                              Delete
                            </Button>
                          )}
                          <Button size="xs" variant="default" onClick={cancelEdit}>
                            Cancel
                          </Button>
                        </Group>
                      </Group>
                      {!canSave && saveDisabledReason && (
                        <Text size="xs" c="red">{saveDisabledReason}</Text>
                      )}
                    </Stack>

                    <Divider />

                    {/* Basic Information */}
                    <Stack gap="xs">
                      <Text fw={700} size="sm" c="var(--ptb-primary)">Basic Information</Text>
                      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
                        <TextInput
                          label="Command Name"
                          description="Do not include the ! prefix"
                          inputWrapperOrder={['label', 'input', 'description', 'error']}
                          leftSection={<Text size="sm" fw={700}>!</Text>}
                          required
                          value={currentDraft.commandName}
                          error={!currentDraft.commandName.trim() ? 'Command name is required.' : undefined}
                          onChange={(e) => updateDraft({ commandName: e.currentTarget.value })}
                        />
                        <Autocomplete
                          label="Category"
                          description="Organize commands into categories"
                          inputWrapperOrder={['label', 'input', 'description', 'error']}
                          placeholder="Select or type a category"
                          data={categories}
                          value={currentDraft.category}
                          onChange={(v) => updateDraft({ category: v })}
                        />
                      </SimpleGrid>

                      {/* Audio File Picker with Preview + Upload */}
                      <Stack gap={4}>
                        <Group align="flex-end" gap="xs" wrap="nowrap">
                          <Select
                            label="Audio File"
                            placeholder="Type to search audio files..."
                            leftSection={<Volume2 size={14} />}
                            searchable
                            clearable
                            required
                            style={{ flex: 1, minWidth: 0 }}
                            data={audioFileOptions}
                            value={currentDraft.audioFile || null}
                            onChange={(v) => updateDraft({ audioFile: v ?? '' })}
                          />
                          <Tooltip label={isPreviewPlaying ? 'Stop Preview' : 'Preview Audio'}>
                            <ActionIcon
                              size="lg"
                              variant="filled"
                              color={isPreviewPlaying ? 'ptbError' : 'cyan'}
                              disabled={!currentDraft.audioFile || uploadMutation.isPending}
                              onClick={togglePreview}
                              aria-label={isPreviewPlaying ? 'Stop Preview' : 'Preview Audio'}
                            >
                              {isPreviewPlaying ? <Square size={16} /> : <Play size={16} />}
                            </ActionIcon>
                          </Tooltip>
                          <FileButton
                            resetRef={resetFileInputRef}
                            accept=".mp3,.wav,.ogg,.aac,.webm,.opus,.m4a"
                            onChange={(file) => {
                              if (file) {
                                stopPreview();
                                uploadMutation.mutate(file);
                              }
                            }}
                          >
                            {(props) => (
                              <Button
                                {...props}
                                variant="outline"
                                size="sm"
                                leftSection={<Upload size={14} />}
                                loading={uploadMutation.isPending}
                              >
                                Upload Sound
                              </Button>
                            )}
                          </FileButton>
                        </Group>
                        <Text size="xs" c="dimmed">
                          Select the audio file to play when command is triggered or upload a new one
                        </Text>
                      </Stack>

                      <Textarea
                        label="Description"
                        description="Describe what this command does"
                        inputWrapperOrder={['label', 'input', 'description', 'error']}
                        minRows={3}
                        autosize
                        value={currentDraft.description}
                        onChange={(e) => updateDraft({ description: e.currentTarget.value })}
                      />
                    </Stack>

                    <BaseCommandFields
                      value={currentDraft}
                      onChange={(patch) => updateDraft(patch)}
                      pointTypes={query.data.pointTypes}
                      requirePointTypeWhenCostPositive
                    />
                  </Stack>
                </Paper>
              )}
            </Card>
          </Grid.Col>
        </Grid>
      </Stack>

      <Modal
        opened={confirmDeleteOpen}
        onClose={() => setConfirmDeleteOpen(false)}
        title="Delete Audio Command"
        centered
      >
        <Stack gap="md">
          <Text size="sm">
            Are you sure you want to delete the audio command <strong>!{selectedCommand?.commandName}</strong>? This cannot be undone.
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirmDeleteOpen(false)}>Cancel</Button>
            <Button
              color="ptbError"
              loading={deleteMutation.isPending}
              onClick={() => selectedCommand && deleteMutation.mutate(selectedCommand.id)}
            >
              Delete
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Container>
  );
}
