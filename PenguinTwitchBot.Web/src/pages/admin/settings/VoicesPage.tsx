import {
  ActionIcon,
  Affix,
  Alert,
  Badge,
  Button,
  Card,
  CloseButton,
  Container,
  Group,
  Loader,
  NumberInput,
  Paper,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  TextInput,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Bolt, Cloud, Cpu, HardDrive, Mic, Plus, RefreshCw, Search, Trash2, UserPlus, Users, Volume2 } from 'lucide-react';
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import {
  assignUserVoice,
  deletePiperModel,
  deleteRegisteredVoice,
  deleteUserVoice,
  deleteVoicePreview,
  fetchGoogleVoices,
  fetchKokoroVoices,
  fetchPiperVoices,
  fetchVoicesState,
  previewVoice,
  refreshGoogleVoices,
  registerVoice,
  updateKokoroThreads,
  VOICE_PREVIEW_TEXT_MAX,
  type GoogleVoiceCatalogDto,
  type PiperCachedModelDto,
  type PiperVoiceDto,
  type RegisteredVoiceDto,
  type UserVoiceDto,
  type VoiceDto,
  type VoicesStateDto,
} from '../../../api/settingsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { RelativeTime } from '../../../components/RelativeTime';
import { StatTile } from '../../../components/StatTile';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { formatBytes } from '../../../utils/format';
import { HelpButton } from '../../../components/help/HelpButton';

const STATE_KEY = ['admin-voices'];
const KOKORO_KEY = ['admin-voices-kokoro'];
const PIPER_KEY = ['admin-voices-piper'];
const GOOGLE_KEY = ['admin-voices-google'];
const PREVIEW_CLEANUP_DELAY_MS = 15000;
const ALL = 'all';
const GOOGLE_NOT_CONFIGURED = 'Google Cloud credentials are not configured';

type EngineId = 'Piper' | 'Kokoro' | 'Google';

interface EngineMeta {
  label: string;
  resource: string;
  color: string;
  icon: ReactNode;
  summary: string;
  facts: [string, string][];
}

const ENGINES: Record<EngineId, EngineMeta> = {
  Piper: {
    label: 'Piper',
    resource: 'Light',
    color: 'ptbSuccess',
    icon: <Bolt size={18} />,
    summary: 'Fast local voices with a low CPU footprint. Models download automatically the first time they are used.',
    facts: [
      ['Speed', 'About 0.2s to 0.5s'],
      ['CPU', 'Low'],
      ['Storage', 'About 20MB per model'],
      ['Offline', 'Yes, after first download'],
    ],
  },
  Kokoro: {
    label: 'Kokoro',
    resource: 'Heavy',
    color: 'ptbSecondary',
    icon: <Cpu size={18} />,
    summary: 'The most natural sounding local voices. Synthesis is CPU intensive, so it is capped to a set number of threads.',
    facts: [
      ['Speed', 'About 3s to 6s on CPU'],
      ['CPU', 'High, thread capped'],
      ['Storage', 'Bundled with the bot'],
      ['Offline', 'Yes'],
    ],
  },
  Google: {
    label: 'Google Cloud',
    resource: 'Cloud',
    color: 'ptbPrimary',
    icon: <Cloud size={18} />,
    summary: 'Cloud synthesis that uses no local CPU. Requires Google Cloud credentials and an internet connection.',
    facts: [
      ['Speed', 'About 0.5s to 1s'],
      ['CPU', 'None'],
      ['Storage', 'None'],
      ['Offline', 'No'],
    ],
  },
};

const ENGINE_ORDER: EngineId[] = ['Piper', 'Kokoro', 'Google'];

function engineMeta(type: string): EngineMeta | undefined {
  return ENGINES[type as EngineId];
}

function voiceKey(v: VoiceDto): string {
  return `${v.type}|${v.name}`;
}

function googleTier(name: string): string {
  return name.split('-')[2] ?? 'Other';
}

function EngineBadge({ type, withResource = false }: { type: string; withResource?: boolean }) {
  const meta = engineMeta(type);
  return (
    <Group gap={4} wrap="nowrap">
      <Badge size="sm" variant="light" color={meta?.color ?? 'gray'}>{meta?.label ?? type}</Badge>
      {withResource && meta && <Badge size="xs" variant="outline" color="gray">{meta.resource}</Badge>}
    </Group>
  );
}

interface VoiceUsage {
  inPool: boolean;
  viewers: number;
}

function buildUsage(state: VoicesStateDto | undefined): Map<string, VoiceUsage> {
  const map = new Map<string, VoiceUsage>();
  const get = (v: VoiceDto) => {
    const key = voiceKey(v);
    let u = map.get(key);
    if (!u) {
      u = { inPool: false, viewers: 0 };
      map.set(key, u);
    }
    return u;
  };
  state?.registeredVoices.forEach((v) => (get(v).inPool = true));
  state?.userVoices.forEach((v) => (get(v).viewers += 1));
  return map;
}

function UsageBadges({ usage }: { usage: VoiceUsage | undefined }) {
  if (!usage || (!usage.inPool && usage.viewers === 0)) return <Text size="xs" c="dimmed">Unused</Text>;
  return (
    <Group gap={4} wrap="nowrap">
      {usage.inPool && <Badge size="xs" variant="light" color="ptbPrimary">In pool</Badge>}
      {usage.viewers > 0 && (
        <Badge size="xs" variant="light" color="gray" leftSection={<Users size={10} />}>
          {usage.viewers} {usage.viewers === 1 ? 'viewer' : 'viewers'}
        </Badge>
      )}
    </Group>
  );
}

interface PreviewState {
  url: string;
  voice: VoiceDto;
}

function useVoicePreview() {
  const [preview, setPreview] = useState<PreviewState | null>(null);
  const [loadingKey, setLoadingKey] = useState<string | null>(null);
  const currentUrl = useRef<string | null>(null);
  const mounted = useRef(true);

  const discard = useCallback((url: string | null) => {
    if (url) void deleteVoicePreview(url).catch(() => undefined);
  }, []);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
      discard(currentUrl.current);
      currentUrl.current = null;
    };
  }, [discard]);

  const start = async (voice: VoiceDto, text: string) => {
    discard(currentUrl.current);
    currentUrl.current = null;
    setPreview(null);
    setLoadingKey(voiceKey(voice));
    try {
      const { url } = await previewVoice(voice, text);
      if (!mounted.current) {
        discard(url);
        return;
      }
      currentUrl.current = url;
      setPreview({ url, voice });
    } catch (err) {
      if (mounted.current) {
        notifications.show({
          title: 'Preview Failed',
          message: err instanceof Error ? err.message : 'Error generating preview.',
          color: 'ptbError',
        });
      }
    } finally {
      if (mounted.current) setLoadingKey(null);
    }
  };

  const close = () => {
    discard(currentUrl.current);
    currentUrl.current = null;
    setPreview(null);
  };

  const ended = () => {
    const url = currentUrl.current;
    if (!url) return;
    window.setTimeout(() => {
      if (mounted.current && currentUrl.current === url) close();
    }, PREVIEW_CLEANUP_DELAY_MS);
  };

  return { preview, loadingKey, start, close, ended };
}

interface VoiceActions {
  usage: Map<string, VoiceUsage>;
  googleConfigured: boolean;
  previewLoadingKey: string | null;
  preview: (voice: VoiceDto) => void;
  addToPool: (voice: VoiceDto) => void;
  addingKey: string | null;
  assign: (voice: VoiceDto) => void;
}

function blockedReason(voice: VoiceDto, actions: VoiceActions): string | null {
  if (voice.type === 'Google' && !actions.googleConfigured) return GOOGLE_NOT_CONFIGURED;
  if ('isCompatible' in voice && !(voice as PiperVoiceDto).isCompatible) return 'This model is not compatible with the Piper engine';
  return null;
}

function PreviewButton({ voice, actions }: { voice: VoiceDto; actions: VoiceActions }) {
  const blocked = blockedReason(voice, actions);
  const loading = actions.previewLoadingKey === voiceKey(voice);
  return (
    <Tooltip label={blocked ?? 'Preview voice'}>
      <ActionIcon
        size="sm"
        variant="subtle"
        color="ptbInfo"
        disabled={Boolean(blocked) || actions.previewLoadingKey !== null}
        onClick={() => actions.preview(voice)}
        aria-label={`Preview ${voice.name}`}
      >
        {loading ? <Loader size={14} /> : <Volume2 size={15} />}
      </ActionIcon>
    </Tooltip>
  );
}

export function VoicesPage() {
  return (
    <AdminAccessGuard>
      <VoicesContent />
    </AdminAccessGuard>
  );
}

type RemoveTarget = { kind: 'registered'; voice: RegisteredVoiceDto } | { kind: 'user'; voice: UserVoiceDto };

function VoicesContent() {
  const queryClient = useQueryClient();
  const preview = useVoicePreview();
  const [previewText, setPreviewText] = useState('');
  const [assignTarget, setAssignTarget] = useState<{ voice: VoiceDto | null } | null>(null);
  const [removeTarget, setRemoveTarget] = useState<RemoveTarget | null>(null);

  const stateQuery = useQuery({ queryKey: STATE_KEY, queryFn: ({ signal }) => fetchVoicesState(signal) });
  const state = stateQuery.data;
  const usage = useMemo(() => buildUsage(state), [state]);
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: STATE_KEY });

  const registerMutation = useMutation({
    mutationFn: (voice: VoiceDto) => registerVoice(voice),
    onSuccess: (_, voice) => {
      notifications.show({ title: 'Voice Added', message: `${voice.name} added to the voice pool.`, color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Add Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const removeMutation = useMutation({
    mutationFn: (target: RemoveTarget) =>
      target.kind === 'registered' ? deleteRegisteredVoice(target.voice.id) : deleteUserVoice(target.voice.id),
    onSuccess: () => {
      setRemoveTarget(null);
      notifications.show({ title: 'Voice Removed', message: 'Voice removed.', color: 'ptbInfo' });
      invalidate();
    },
    onError: (err) =>
      notifications.show({ title: 'Remove Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const actions: VoiceActions = {
    usage,
    googleConfigured: state?.google.configured ?? false,
    previewLoadingKey: preview.loadingKey,
    preview: (voice) => void preview.start(voice, previewText),
    addToPool: (voice) => registerMutation.mutate(voice),
    addingKey: registerMutation.isPending && registerMutation.variables ? voiceKey(registerMutation.variables) : null,
    assign: (voice) => setAssignTarget({ voice }),
  };

  return (
    <Container fluid py="sm" pb={140}>
      <Stack gap="md">
        <Group justify="space-between" align="flex-end" wrap="wrap">
          <Stack gap={2}>
            <Group gap="xs">
              <Mic size={26} color="var(--ptb-primary)" />
              <Title order={2}>Text-to-Speech Voices</Title>
              <HelpButton topic="voices" />
            </Group>
            <Text size="xs" c="dimmed">
              Choose the voices used for TTS, give viewers their own voice, and manage the engines that produce them.
            </Text>
          </Stack>
          <Button leftSection={<UserPlus size={14} />} disabled={!state} onClick={() => setAssignTarget({ voice: null })}>
            Assign Viewer Voice
          </Button>
        </Group>

        {state && !state.ttsEnabled && (
          <Alert color="ptbWarning" title="Text-to-Speech is disabled">
            Voices can still be managed, but nothing will be spoken until the Text-to-Speech feature is enabled.
          </Alert>
        )}

        {stateQuery.isLoading ? (
          <Skeleton height={320} />
        ) : stateQuery.isError || !state ? (
          <QueryErrorAlert title="Could not load voices" error={stateQuery.error} onRetry={() => void stateQuery.refetch()} />
        ) : (
          <Tabs defaultValue="in-use" keepMounted={false}>
            <Tabs.List mb="md">
              <Tabs.Tab value="in-use" leftSection={<Users size={14} />}>In Use</Tabs.Tab>
              <Tabs.Tab value="engines" leftSection={<HardDrive size={14} />}>Engines</Tabs.Tab>
            </Tabs.List>
            <Tabs.Panel value="in-use">
              <InUseTab state={state} actions={actions} onRemove={setRemoveTarget} onAssign={() => setAssignTarget({ voice: null })} />
            </Tabs.Panel>
            <Tabs.Panel value="engines">
              <EnginesTab state={state} actions={actions} onChanged={invalidate} />
            </Tabs.Panel>
          </Tabs>
        )}
      </Stack>

      <PreviewBar
        text={previewText}
        onTextChange={setPreviewText}
        preview={preview.preview}
        onClose={preview.close}
        onEnded={preview.ended}
      />

      {assignTarget && state && (
        <AssignVoiceDialog
          initialVoice={assignTarget.voice}
          googleConfigured={state.google.configured}
          userVoices={state.userVoices}
          onClose={() => setAssignTarget(null)}
          onAssigned={() => {
            setAssignTarget(null);
            invalidate();
          }}
        />
      )}

      <ConfirmDialog
        opened={Boolean(removeTarget)}
        title="Remove Voice"
        message={
          removeTarget?.kind === 'user' ? (
            <>Remove the <strong>{removeTarget.voice.name}</strong> voice assigned to <strong>{removeTarget.voice.username}</strong>? If they have no other voices, they will use the pool.</>
          ) : (
            <>Remove <strong>{removeTarget?.voice.name}</strong> from the voice pool?</>
          )
        }
        confirmLabel="Remove"
        pending={removeMutation.isPending}
        onConfirm={() => removeTarget && removeMutation.mutate(removeTarget)}
        onClose={() => setRemoveTarget(null)}
      />
    </Container>
  );
}

function PreviewBar({
  text,
  onTextChange,
  preview,
  onClose,
  onEnded,
}: {
  text: string;
  onTextChange: (v: string) => void;
  preview: PreviewState | null;
  onClose: () => void;
  onEnded: () => void;
}) {
  return (
    <Affix position={{ bottom: 16, right: 16 }} zIndex={150}>
      <Paper withBorder shadow="md" p="sm" radius="md" className="ptb-surface" w="min(520px, calc(100vw - 32px))">
        <Stack gap={6}>
          <Group justify="space-between" wrap="nowrap" gap="xs">
            <Group gap={6} wrap="nowrap" style={{ minWidth: 0 }}>
              <Volume2 size={16} color="var(--ptb-primary)" />
              {preview ? (
                <Text size="sm" truncate="end">
                  Preview: <strong>{preview.voice.name}</strong>
                </Text>
              ) : (
                <Text size="sm" c="dimmed">Press a speaker icon to preview a voice</Text>
              )}
              {preview && <EngineBadge type={preview.voice.type} />}
            </Group>
            {preview && <CloseButton size="sm" onClick={onClose} aria-label="Close preview" />}
          </Group>
          {preview && (
            <audio key={preview.url} controls autoPlay src={preview.url} onEnded={onEnded} style={{ width: '100%', height: 36 }} />
          )}
          <TextInput
            size="xs"
            placeholder="Custom preview sentence (optional)"
            maxLength={VOICE_PREVIEW_TEXT_MAX}
            value={text}
            onChange={(e) => onTextChange(e.currentTarget.value)}
            aria-label="Custom preview sentence"
            rightSection={text ? <CloseButton size="xs" onClick={() => onTextChange('')} aria-label="Clear preview sentence" /> : null}
          />
        </Stack>
      </Paper>
    </Affix>
  );
}

function InUseTab({
  state,
  actions,
  onRemove,
  onAssign,
}: {
  state: VoicesStateDto;
  actions: VoiceActions;
  onRemove: (target: RemoveTarget) => void;
  onAssign: () => void;
}) {
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const googleInUse = [...state.registeredVoices, ...state.userVoices].filter((v) => v.type === 'Google').length;
  const piperInUse = [...state.registeredVoices, ...state.userVoices].some((v) => v.type === 'Piper');
  const piperQuery = useQuery({ queryKey: PIPER_KEY, queryFn: ({ signal }) => fetchPiperVoices(signal), enabled: piperInUse });
  const incompatibleInUse = useMemo(() => {
    const incompatible = new Set((piperQuery.data ?? []).filter((v) => !v.isCompatible).map((v) => v.name));
    return [...new Set([...state.registeredVoices, ...state.userVoices].filter((v) => v.type === 'Piper' && incompatible.has(v.name)).map((v) => v.name))];
  }, [piperQuery.data, state.registeredVoices, state.userVoices]);
  const enginesInPool = new Set(state.registeredVoices.map((v) => v.type));
  const cachedBytes = state.piperCachedModels.reduce((sum, m) => sum + m.sizeBytes, 0);

  const viewers = useMemo(() => {
    const term = search.trim().toLowerCase();
    return state.userVoices.filter((v) => !term || v.username.toLowerCase().includes(term) || v.name.toLowerCase().includes(term));
  }, [state.userVoices, search]);
  const totalPages = Math.max(1, Math.ceil(viewers.length / pageSize));
  const currentPage = Math.min(page, totalPages);
  const pageRows = viewers.slice((currentPage - 1) * pageSize, currentPage * pageSize);

  const googleWarning = (v: VoiceDto) =>
    v.type === 'Google' && !actions.googleConfigured ? (
      <Tooltip label={GOOGLE_NOT_CONFIGURED}>
        <AlertTriangle size={14} color="var(--mantine-color-ptbWarning-6)" aria-label="Google not configured" />
      </Tooltip>
    ) : null;

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 2, md: 4 }} spacing="md">
        <StatTile
          label="Pool Voices"
          value={state.registeredVoices.length}
          hint={enginesInPool.size > 0 ? [...enginesInPool].map((t) => engineMeta(t)?.label ?? t).join(', ') : 'Pool is empty'}
        />
        <StatTile label="Viewer Voices" value={state.userVoices.length} hint="Viewers with their own voice" />
        <StatTile label="Piper Models" value={state.piperCachedModels.length} hint={`${formatBytes(cachedBytes)} cached`} />
        <StatTile
          label="Google Voices"
          value={state.google.configured ? state.google.voiceCount : 'Off'}
          color={state.google.configured ? undefined : 'dimmed'}
          hint={state.google.configured ? 'Cached voice list' : 'Credentials not configured'}
        />
      </SimpleGrid>

      {googleInUse > 0 && !state.google.configured && (
        <Alert color="ptbWarning" icon={<AlertTriangle size={16} />} title="Google voices are in use without credentials">
          {googleInUse} {googleInUse === 1 ? 'voice relies' : 'voices rely'} on Google Cloud, which is not configured. They cannot be spoken until credentials are added.
        </Alert>
      )}

      {incompatibleInUse.length > 0 && (
        <Alert color="ptbWarning" icon={<AlertTriangle size={16} />} title="Some Piper voices in use cannot be spoken">
          {incompatibleInUse.join(', ')} {incompatibleInUse.length === 1 ? 'is' : 'are'} not compatible with the Piper engine, so messages using {incompatibleInUse.length === 1 ? 'it' : 'them'} are skipped. Remove {incompatibleInUse.length === 1 ? 'it' : 'them'} from the pool and viewers.
        </Alert>
      )}

      {state.registeredVoices.length === 0 && (
        <Alert color="ptbInfo" variant="light">
          The voice pool is empty. Open the Engines tab and add voices to the pool so TTS has something to speak with.
        </Alert>
      )}

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Stack gap={2}>
            <Title order={5}>Voice Pool</Title>
            <Text size="xs" c="dimmed">Voices picked from for viewers without their own voice and for standard TTS alerts.</Text>
          </Stack>
          {state.registeredVoices.length > 0 && (
            <Table.ScrollContainer minWidth={640}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Voice</Table.Th>
                    <Table.Th>Engine</Table.Th>
                    <Table.Th>Language</Table.Th>
                    <Table.Th>Sex</Table.Th>
                    <Table.Th>Also Used By</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {state.registeredVoices.map((v) => {
                    const viewersUsing = actions.usage.get(voiceKey(v))?.viewers ?? 0;
                    return (
                      <Table.Tr key={v.id}>
                        <Table.Td>
                          <Group gap={6} wrap="nowrap">
                            <Text size="sm" fw={600}>{v.name}</Text>
                            {googleWarning(v)}
                          </Group>
                        </Table.Td>
                        <Table.Td><EngineBadge type={v.type} withResource /></Table.Td>
                        <Table.Td><Text size="sm">{v.languageCode || '-'}</Text></Table.Td>
                        <Table.Td><Text size="sm">{v.sex}</Text></Table.Td>
                        <Table.Td>
                          <Text size="xs" c="dimmed">{viewersUsing > 0 ? `${viewersUsing} ${viewersUsing === 1 ? 'viewer' : 'viewers'}` : 'None'}</Text>
                        </Table.Td>
                        <Table.Td>
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <PreviewButton voice={v} actions={actions} />
                            <Tooltip label="Remove from pool">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => onRemove({ kind: 'registered', voice: v })} aria-label={`Remove ${v.name}`}>
                                <Trash2 size={15} />
                              </ActionIcon>
                            </Tooltip>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    );
                  })}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Stack>
      </Card>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap">
            <Stack gap={2}>
              <Title order={5}>Viewer Voices</Title>
              <Text size="xs" c="dimmed">Viewers who always speak with a specific voice.</Text>
            </Stack>
            <Group gap="xs">
              <TextInput
                size="xs"
                w={220}
                placeholder="Search viewers or voices"
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
                aria-label="Search viewer voices"
              />
              <Button size="xs" variant="light" leftSection={<UserPlus size={14} />} onClick={onAssign}>Assign</Button>
            </Group>
          </Group>
          {state.userVoices.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="md">No viewers have their own voice yet.</Text>
          ) : viewers.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="md">No viewer voices match your search.</Text>
          ) : (
            <>
              <Table.ScrollContainer minWidth={640}>
                <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Viewer</Table.Th>
                      <Table.Th>Voice</Table.Th>
                      <Table.Th>Engine</Table.Th>
                      <Table.Th>Language</Table.Th>
                      <Table.Th ta="right">Actions</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {pageRows.map((v) => (
                      <Table.Tr key={v.id}>
                        <Table.Td><Text size="sm" fw={600}>{v.username}</Text></Table.Td>
                        <Table.Td>
                          <Group gap={6} wrap="nowrap">
                            <Text size="sm">{v.name}</Text>
                            {googleWarning(v)}
                          </Group>
                        </Table.Td>
                        <Table.Td><EngineBadge type={v.type} withResource /></Table.Td>
                        <Table.Td><Text size="sm">{v.languageCode || '-'}</Text></Table.Td>
                        <Table.Td>
                          <Group gap={4} justify="flex-end" wrap="nowrap">
                            <PreviewButton voice={v} actions={actions} />
                            <Tooltip label="Remove viewer voice">
                              <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => onRemove({ kind: 'user', voice: v })} aria-label={`Remove ${v.username}`}>
                                <Trash2 size={15} />
                              </ActionIcon>
                            </Tooltip>
                          </Group>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
              <TablePaginationFooter
                page={currentPage}
                pageSize={pageSize}
                totalCount={viewers.length}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
                compact
                labelPrefix="viewer voices"
              />
            </>
          )}
        </Stack>
      </Card>
    </Stack>
  );
}

function EnginesTab({ state, actions, onChanged }: { state: VoicesStateDto; actions: VoiceActions; onChanged: () => void }) {
  const [engine, setEngine] = useState<EngineId>('Piper');
  const cachedBytes = state.piperCachedModels.reduce((sum, m) => sum + m.sizeBytes, 0);
  const status: Record<EngineId, { text: string; ok: boolean }> = {
    Piper: { text: `${state.piperCachedModels.length} models cached, ${formatBytes(cachedBytes)}`, ok: true },
    Kokoro: { text: `${state.kokoroThreads} of ${state.maxKokoroThreads} CPU threads`, ok: true },
    Google: state.google.configured
      ? { text: `${state.google.voiceCount} voices cached`, ok: true }
      : { text: 'Not configured', ok: false },
  };

  return (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 1, sm: 3 }} spacing="md">
        {ENGINE_ORDER.map((id) => {
          const meta = ENGINES[id];
          const active = id === engine;
          return (
            <UnstyledButton key={id} onClick={() => setEngine(id)} aria-pressed={active} aria-label={`${meta.label} engine`}>
              <Card
                withBorder
                className="ptb-surface"
                padding="sm"
                style={{ borderColor: active ? `var(--mantine-color-${meta.color}-6)` : undefined, borderWidth: active ? 2 : 1 }}
              >
                <Group justify="space-between" wrap="nowrap">
                  <Group gap="xs" wrap="nowrap">
                    {meta.icon}
                    <Text fw={700}>{meta.label}</Text>
                  </Group>
                  <Badge size="sm" variant="light" color={meta.color}>{meta.resource}</Badge>
                </Group>
                <Text size="xs" c={status[id].ok ? 'dimmed' : 'ptbWarning'} mt={4}>{status[id].text}</Text>
              </Card>
            </UnstyledButton>
          );
        })}
      </SimpleGrid>

      <EngineProfile id={engine} />

      {engine === 'Piper' && <PiperPanel state={state} actions={actions} onChanged={onChanged} />}
      {engine === 'Kokoro' && (
        <KokoroPanel
          key={state.kokoroThreads}
          threads={state.kokoroThreads}
          maxThreads={state.maxKokoroThreads}
          actions={actions}
          onSaved={onChanged}
        />
      )}
      {engine === 'Google' && <GooglePanel state={state} actions={actions} onChanged={onChanged} />}
    </Stack>
  );
}

function EngineProfile({ id }: { id: EngineId }) {
  const meta = ENGINES[id];
  return (
    <Paper withBorder className="ptb-surface" p="md" radius="sm">
      <Group justify="space-between" align="flex-start" wrap="wrap" gap="md">
        <Stack gap={4} maw={520}>
          <Group gap="xs">
            {meta.icon}
            <Title order={4}>{meta.label}</Title>
            <Badge variant="light" color={meta.color}>{meta.resource}</Badge>
          </Group>
          <Text size="sm" c="dimmed">{meta.summary}</Text>
        </Stack>
        <SimpleGrid cols={{ base: 2, sm: 4 }} spacing="lg">
          {meta.facts.map(([label, value]) => (
            <Stack key={label} gap={0}>
              <Text size="xs" c="dimmed" tt="uppercase" fw={700}>{label}</Text>
              <Text size="sm">{value}</Text>
            </Stack>
          ))}
        </SimpleGrid>
      </Group>
    </Paper>
  );
}

function PiperPanel({ state, actions, onChanged }: { state: VoicesStateDto; actions: VoiceActions; onChanged: () => void }) {
  const queryClient = useQueryClient();
  const [confirmModel, setConfirmModel] = useState<PiperCachedModelDto | null>(null);
  const [showIncompatible, setShowIncompatible] = useState(false);
  const query = useQuery({ queryKey: PIPER_KEY, queryFn: ({ signal }) => fetchPiperVoices(signal) });
  const incompatibleKeys = useMemo(
    () => new Set((query.data ?? []).filter((v) => !v.isCompatible).map((v) => v.name)),
    [query.data]
  );
  const visibleQuery = {
    ...query,
    data: showIncompatible ? query.data : query.data?.filter((v) => v.isCompatible),
  };

  const deleteMutation = useMutation({
    mutationFn: (model: PiperCachedModelDto) => deletePiperModel(model.key),
    onSuccess: (_, model) => {
      setConfirmModel(null);
      notifications.show({ title: 'Model Deleted', message: `Removed ${model.key} (${formatBytes(model.sizeBytes)}).`, color: 'ptbInfo' });
      void queryClient.invalidateQueries({ queryKey: PIPER_KEY });
      onChanged();
    },
    onError: (err) =>
      notifications.show({ title: 'Delete Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const totalBytes = state.piperCachedModels.reduce((sum, m) => sum + m.sizeBytes, 0);
  const confirmUsage = confirmModel ? actions.usage.get(`Piper|${confirmModel.key}`) : undefined;

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" wrap="wrap">
            <Stack gap={2}>
              <Title order={5}>Downloaded Models</Title>
              <Text size="xs" c="dimmed">Models stored on disk. Deleted models download again automatically the next time they are used.</Text>
            </Stack>
            <Badge variant="light" color="gray">{formatBytes(totalBytes)} total</Badge>
          </Group>
          {state.piperCachedModels.length === 0 ? (
            <Text size="sm" c="dimmed" ta="center" py="sm">No models downloaded yet.</Text>
          ) : (
            <Table.ScrollContainer minWidth={520}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Model</Table.Th>
                    <Table.Th>Size</Table.Th>
                    <Table.Th>Usage</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {state.piperCachedModels.map((m) => (
                    <Table.Tr key={m.key}>
                      <Table.Td>
                        <Group gap={6} wrap="nowrap">
                          <Text size="sm" fw={600}>{m.key}</Text>
                          {incompatibleKeys.has(m.key) && (
                            <Tooltip label="This model cannot be used by the Piper engine. Delete it to free the space.">
                              <Badge size="xs" variant="light" color="ptbError">Incompatible</Badge>
                            </Tooltip>
                          )}
                        </Group>
                      </Table.Td>
                      <Table.Td><Text size="sm">{formatBytes(m.sizeBytes)}</Text></Table.Td>
                      <Table.Td><UsageBadges usage={actions.usage.get(`Piper|${m.key}`)} /></Table.Td>
                      <Table.Td>
                        <Group justify="flex-end">
                          <Tooltip label="Delete downloaded model">
                            <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => setConfirmModel(m)} aria-label={`Delete model ${m.key}`}>
                              <Trash2 size={15} />
                            </ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Stack>
      </Card>

      <LibraryCard
        title="Piper Voices"
        description="Every Piper voice available to download. Voices the engine cannot use are hidden unless you choose to show them."
        query={visibleQuery}
        actions={actions}
        toolbar={
          incompatibleKeys.size > 0 && (
            <Switch
              size="xs"
              label={`Show incompatible (${incompatibleKeys.size})`}
              checked={showIncompatible}
              onChange={(e) => setShowIncompatible(e.currentTarget.checked)}
            />
          )
        }
        extraColumn={{ header: 'Status', render: (v) => <PiperStatus voice={v as PiperVoiceDto} /> }}
      />

      <ConfirmDialog
        opened={Boolean(confirmModel)}
        title="Delete Downloaded Model"
        message={
          <Stack gap="xs">
            <Text size="sm">
              Delete <strong>{confirmModel?.key}</strong> and free {formatBytes(confirmModel?.sizeBytes ?? 0)}?
            </Text>
            {confirmUsage && (confirmUsage.inPool || confirmUsage.viewers > 0) && (
              <Alert color="ptbWarning" variant="light">
                {confirmUsage.inPool ? 'Used by the voice pool' : 'Used'}
                {confirmUsage.viewers > 0 ? ` ${confirmUsage.inPool ? 'and' : 'by'} ${confirmUsage.viewers} ${confirmUsage.viewers === 1 ? 'viewer' : 'viewers'}` : ''}.
                {' '}It will download again automatically the next time it is spoken, which delays that message.
              </Alert>
            )}
          </Stack>
        }
        confirmLabel="Delete"
        pending={deleteMutation.isPending}
        onConfirm={() => confirmModel && deleteMutation.mutate(confirmModel)}
        onClose={() => setConfirmModel(null)}
      />
    </Stack>
  );
}

function PiperStatus({ voice }: { voice: PiperVoiceDto }) {
  if (!voice.isCompatible) return <Badge size="sm" variant="light" color="ptbError">Incompatible</Badge>;
  if (voice.isDownloaded) return <Badge size="sm" variant="light" color="ptbSuccess">Downloaded</Badge>;
  return <Badge size="sm" variant="light" color="gray">Downloads on use</Badge>;
}

function KokoroPanel({
  threads,
  maxThreads,
  actions,
  onSaved,
}: {
  threads: number;
  maxThreads: number;
  actions: VoiceActions;
  onSaved: () => void;
}) {
  const max = Math.max(1, maxThreads);
  const [value, setValue] = useState<number>(threads);
  const clamp = (n: number) => Math.min(max, Math.max(1, Math.round(n)));
  const query = useQuery({ queryKey: KOKORO_KEY, queryFn: ({ signal }) => fetchKokoroVoices(signal), staleTime: Infinity });

  const saveMutation = useMutation({
    mutationFn: (n: number) => updateKokoroThreads(n),
    onSuccess: (_, n) => {
      notifications.show({ title: 'Saved', message: `Kokoro will use up to ${n} CPU threads.`, color: 'ptbSuccess' });
      onSaved();
    },
    onError: (err) =>
      notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Group justify="space-between" align="flex-end" wrap="wrap" gap="md">
          <Stack gap={2} maw={560}>
            <Title order={5}>CPU Thread Cap</Title>
            <Text size="xs" c="dimmed">
              The most CPU threads Kokoro may use while speaking. Lower values keep streaming and games smooth; higher values speak sooner.
            </Text>
          </Stack>
          <Group align="flex-end" gap="sm">
            <NumberInput
              label="Threads"
              description={`1 to ${max}, 2 to 4 recommended`}
              min={1}
              max={max}
              allowDecimal={false}
              allowNegative={false}
              w={200}
              value={value}
              disabled={saveMutation.isPending}
              onChange={(v) => typeof v === 'number' && setValue(v)}
              onBlur={() => setValue((v) => clamp(v))}
            />
            <Button loading={saveMutation.isPending} disabled={clamp(value) === threads} onClick={() => saveMutation.mutate(clamp(value))}>
              Save
            </Button>
          </Group>
        </Group>
      </Card>

      <LibraryCard
        title="Kokoro Voices"
        description="Voices bundled with the Kokoro engine."
        query={query}
        actions={actions}
      />
    </Stack>
  );
}

function GooglePanel({ state, actions, onChanged }: { state: VoicesStateDto; actions: VoiceActions; onChanged: () => void }) {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: GOOGLE_KEY, queryFn: ({ signal }) => fetchGoogleVoices(signal) });

  const refreshMutation = useMutation({
    mutationFn: refreshGoogleVoices,
    onSuccess: (catalog) => {
      queryClient.setQueryData<GoogleVoiceCatalogDto>(GOOGLE_KEY, catalog);
      notifications.show({ title: 'Google Voices Refreshed', message: `${catalog.voices.length} voices cached.`, color: 'ptbSuccess' });
      onChanged();
    },
  });

  const voicesQuery = {
    data: query.data?.voices,
    isLoading: query.isLoading,
    isError: query.isError,
    error: query.error,
    refetch: query.refetch,
  };
  const refreshedUtc = query.data?.refreshedUtc ?? state.google.refreshedUtc;

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" align="flex-start" wrap="wrap" gap="md">
            <Group gap="xl" wrap="wrap">
              <Stack gap={0}>
                <Text size="xs" c="dimmed" tt="uppercase" fw={700}>Credentials</Text>
                {state.google.configured ? (
                  <Badge variant="light" color="ptbSuccess" mt={4}>Configured</Badge>
                ) : (
                  <Badge variant="light" color="ptbWarning" mt={4}>Not configured</Badge>
                )}
              </Stack>
              <Stack gap={0}>
                <Text size="xs" c="dimmed" tt="uppercase" fw={700}>Cached Voices</Text>
                <Text size="sm" fw={600}>{query.data?.voices.length ?? state.google.voiceCount}</Text>
              </Stack>
              <Stack gap={0}>
                <Text size="xs" c="dimmed" tt="uppercase" fw={700}>Last Refreshed</Text>
                <RelativeTime value={refreshedUtc} size="sm" fw={600} />
              </Stack>
            </Group>
            <Tooltip label={GOOGLE_NOT_CONFIGURED} disabled={state.google.configured}>
              <Button
                leftSection={<RefreshCw size={14} />}
                variant="light"
                loading={refreshMutation.isPending}
                disabled={!state.google.configured}
                onClick={() => refreshMutation.mutate()}
              >
                Refresh from Google
              </Button>
            </Tooltip>
          </Group>
          <Text size="xs" c="dimmed">
            The voice list is stored by the bot so this page does not call Google every time. Refresh it when Google adds new voices.
          </Text>
          {!state.google.configured && (
            <Alert color="ptbWarning" variant="light" icon={<AlertTriangle size={16} />}>
              Add a Google Cloud service account key to enable these voices. The last cached list is shown, but voices cannot be previewed, added or assigned until then.
            </Alert>
          )}
          {refreshMutation.isError && (
            <Alert color="ptbError" variant="light" title="Refresh failed" withCloseButton onClose={() => refreshMutation.reset()}>
              {refreshMutation.error instanceof Error ? refreshMutation.error.message : 'Google did not return a voice list.'} The previous list is still in use.
            </Alert>
          )}
        </Stack>
      </Card>

      <LibraryCard
        title="Google Voices"
        description="Voices from the cached Google Cloud list."
        query={voicesQuery}
        actions={actions}
        emptyText={
          state.google.configured
            ? 'No Google voices are cached yet. Use Refresh from Google to load them.'
            : 'No Google voices are cached.'
        }
        tierOf={googleTier}
      />
    </Stack>
  );
}

interface LibraryQuery<T extends VoiceDto> {
  data: T[] | undefined;
  isLoading: boolean;
  isError: boolean;
  error: unknown;
  refetch: () => unknown;
}

interface LibraryCardProps<T extends VoiceDto> {
  title: string;
  description: string;
  query: LibraryQuery<T>;
  actions: VoiceActions;
  extraColumn?: { header: string; render: (voice: T) => ReactNode };
  emptyText?: string;
  tierOf?: (name: string) => string;
  toolbar?: ReactNode;
}

function distinct(values: string[]): string[] {
  return [...new Set(values.filter(Boolean))].sort((a, b) => a.localeCompare(b));
}

function LibraryCard<T extends VoiceDto>({ title, description, query, actions, extraColumn, emptyText, tierOf, toolbar }: LibraryCardProps<T>) {
  const [search, setSearch] = useState('');
  const [language, setLanguage] = useState(ALL);
  const [sex, setSex] = useState(ALL);
  const [tier, setTier] = useState(ALL);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);

  const voices = useMemo(() => query.data ?? [], [query.data]);
  const languages = useMemo(() => distinct(voices.map((v) => v.languageCode ?? '')), [voices]);
  const sexes = useMemo(() => distinct(voices.map((v) => v.sex)), [voices]);
  const tiers = useMemo(() => (tierOf ? distinct(voices.map((v) => tierOf(v.name))) : []), [voices, tierOf]);

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return voices.filter(
      (v) =>
        (!term || v.name.toLowerCase().includes(term) || (v.languageCode ?? '').toLowerCase().includes(term)) &&
        (language === ALL || v.languageCode === language) &&
        (sex === ALL || v.sex === sex) &&
        (tier === ALL || !tierOf || tierOf(v.name) === tier)
    );
  }, [voices, search, language, sex, tier, tierOf]);

  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, totalPages);
  const pageRows = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);
  const filterChanged = <V,>(setter: (v: V) => void) => (v: V) => {
    setter(v);
    setPage(1);
  };
  const selectData = (label: string, values: string[]) => [{ value: ALL, label }, ...values.map((v) => ({ value: v, label: v }))];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap">
          <Stack gap={2}>
            <Title order={5}>{title}</Title>
            <Text size="xs" c="dimmed">{description}</Text>
          </Stack>
          {voices.length > 0 && <Badge variant="light" color="gray">{filtered.length} of {voices.length}</Badge>}
        </Group>
        {voices.length > 0 && (
          <Group gap="sm" wrap="wrap">
            <TextInput
              size="xs"
              w={220}
              placeholder="Search voices"
              leftSection={<Search size={14} />}
              value={search}
              onChange={(e) => filterChanged(setSearch)(e.currentTarget.value)}
              aria-label={`Search ${title}`}
            />
            {languages.length > 1 && (
              <Select
                size="xs"
                w={160}
                searchable
                allowDeselect={false}
                data={selectData('All languages', languages)}
                value={language}
                onChange={(v) => filterChanged(setLanguage)(v ?? ALL)}
                aria-label={`${title} language`}
              />
            )}
            {sexes.length > 1 && (
              <Select
                size="xs"
                w={130}
                allowDeselect={false}
                data={selectData('Any sex', sexes)}
                value={sex}
                onChange={(v) => filterChanged(setSex)(v ?? ALL)}
                aria-label={`${title} sex`}
              />
            )}
            {tiers.length > 1 && (
              <Select
                size="xs"
                w={150}
                allowDeselect={false}
                data={selectData('All tiers', tiers)}
                value={tier}
                onChange={(v) => filterChanged(setTier)(v ?? ALL)}
                aria-label={`${title} tier`}
              />
            )}
            {toolbar}
          </Group>
        )}
        {query.isLoading ? (
          <Skeleton height={240} />
        ) : query.isError ? (
          <QueryErrorAlert title={`Could not load ${title.toLowerCase()}`} error={query.error} onRetry={() => void query.refetch()} />
        ) : voices.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="md">{emptyText ?? 'No voices available.'}</Text>
        ) : filtered.length === 0 ? (
          <Text size="sm" c="dimmed" ta="center" py="md">No voices match the current filters.</Text>
        ) : (
          <>
            <Table.ScrollContainer minWidth={760}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Voice</Table.Th>
                    <Table.Th>Language</Table.Th>
                    <Table.Th>Sex</Table.Th>
                    {tierOf && <Table.Th>Tier</Table.Th>}
                    {extraColumn && <Table.Th>{extraColumn.header}</Table.Th>}
                    <Table.Th>Usage</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {pageRows.map((v) => (
                    <LibraryRow key={voiceKey(v)} voice={v} actions={actions} extraColumn={extraColumn} tierOf={tierOf} />
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <TablePaginationFooter
              page={currentPage}
              pageSize={pageSize}
              totalCount={filtered.length}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size);
                setPage(1);
              }}
              compact
              labelPrefix={title}
            />
          </>
        )}
      </Stack>
    </Card>
  );
}

function LibraryRow<T extends VoiceDto>({
  voice,
  actions,
  extraColumn,
  tierOf,
}: {
  voice: T;
  actions: VoiceActions;
  extraColumn?: { header: string; render: (voice: T) => ReactNode };
  tierOf?: (name: string) => string;
}) {
  const usage = actions.usage.get(voiceKey(voice));
  const blocked = blockedReason(voice, actions);
  const inPool = usage?.inPool ?? false;
  return (
    <Table.Tr style={{ opacity: blocked ? 0.65 : 1 }}>
      <Table.Td><Text size="sm" fw={600}>{voice.name}</Text></Table.Td>
      <Table.Td><Text size="sm">{voice.languageCode || '-'}</Text></Table.Td>
      <Table.Td><Text size="sm">{voice.sex}</Text></Table.Td>
      {tierOf && <Table.Td><Badge size="sm" variant="outline" color="gray">{tierOf(voice.name)}</Badge></Table.Td>}
      {extraColumn && <Table.Td>{extraColumn.render(voice)}</Table.Td>}
      <Table.Td><UsageBadges usage={usage} /></Table.Td>
      <Table.Td>
        <Group gap={4} justify="flex-end" wrap="nowrap">
          <PreviewButton voice={voice} actions={actions} />
          <Tooltip label={blocked ?? (inPool ? 'Already in the voice pool' : 'Add to the voice pool')}>
            <ActionIcon
              size="sm"
              variant="subtle"
              disabled={Boolean(blocked) || inPool}
              loading={actions.addingKey === voiceKey(voice)}
              onClick={() => actions.addToPool(voice)}
              aria-label={`Add ${voice.name} to pool`}
            >
              <Plus size={15} />
            </ActionIcon>
          </Tooltip>
          <Tooltip label={blocked ?? 'Assign to a viewer'}>
            <ActionIcon
              size="sm"
              variant="subtle"
              disabled={Boolean(blocked)}
              onClick={() => actions.assign(voice)}
              aria-label={`Assign ${voice.name} to a viewer`}
            >
              <UserPlus size={15} />
            </ActionIcon>
          </Tooltip>
        </Group>
      </Table.Td>
    </Table.Tr>
  );
}

function AssignVoiceDialog({
  initialVoice,
  googleConfigured,
  userVoices,
  onClose,
  onAssigned,
}: {
  initialVoice: VoiceDto | null;
  googleConfigured: boolean;
  userVoices: UserVoiceDto[];
  onClose: () => void;
  onAssigned: () => void;
}) {
  const [username, setUsername] = useState('');
  const [selectedKey, setSelectedKey] = useState<string | null>(initialVoice ? voiceKey(initialVoice) : null);

  const piper = useQuery({ queryKey: PIPER_KEY, queryFn: ({ signal }) => fetchPiperVoices(signal) });
  const kokoro = useQuery({ queryKey: KOKORO_KEY, queryFn: ({ signal }) => fetchKokoroVoices(signal), staleTime: Infinity });
  const google = useQuery({ queryKey: GOOGLE_KEY, queryFn: ({ signal }) => fetchGoogleVoices(signal) });

  const lookup = useMemo(() => {
    const map = new Map<string, VoiceDto>();
    if (initialVoice) map.set(voiceKey(initialVoice), initialVoice);
    [...(piper.data ?? []), ...(kokoro.data ?? []), ...(google.data?.voices ?? [])].forEach((v) => map.set(voiceKey(v), v));
    return map;
  }, [initialVoice, piper.data, kokoro.data, google.data]);

  const data = useMemo(() => {
    const option = (v: VoiceDto, disabled = false) => ({
      value: voiceKey(v),
      label: `${v.name}${v.languageCode ? ` (${v.languageCode}, ${v.sex})` : ` (${v.sex})`}`,
      disabled,
    });
    return [
      { group: 'Piper (Light)', items: (piper.data ?? []).map((v) => option(v, !v.isCompatible)) },
      { group: 'Kokoro (Heavy)', items: (kokoro.data ?? []).map((v) => option(v)) },
      {
        group: googleConfigured ? 'Google Cloud' : 'Google Cloud (not configured)',
        items: (google.data?.voices ?? []).map((v) => option(v, !googleConfigured)),
      },
    ].filter((g) => g.items.length > 0);
  }, [piper.data, kokoro.data, google.data, googleConfigured]);

  const loading = piper.isLoading || kokoro.isLoading || google.isLoading;
  const voice = selectedKey ? lookup.get(selectedKey) ?? null : null;

  const mutation = useMutation({
    mutationFn: () => assignUserVoice(username.trim(), voice!),
    onSuccess: () => {
      notifications.show({ title: 'Voice Assigned', message: `${voice?.name} assigned to ${username.trim()}.`, color: 'ptbSuccess' });
      onAssigned();
    },
    onError: (err) =>
      notifications.show({ title: 'Assign Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const normalized = username.trim().replace(/^@/, '').toLowerCase();
  const existing = normalized ? userVoices.filter((v) => v.username.toLowerCase() === normalized) : [];
  const duplicate = voice !== null && existing.some((v) => voiceKey(v) === voiceKey(voice));
  const validationError = !normalized
    ? 'Enter a viewer username.'
    : !voice
      ? 'Choose a voice.'
      : duplicate
        ? 'This viewer already has that voice.'
        : null;

  return (
    <EditorModal
      opened
      title="Assign Viewer Voice"
      size="md"
      pending={mutation.isPending}
      submitLabel="Assign Voice"
      validationError={validationError}
      onClose={onClose}
      onSubmit={() => mutation.mutate()}
    >
      <TextInput
        label="Viewer"
        description="Their Twitch username. Viewers can have several voices; one is picked at random each time they speak."
        required
        data-autofocus
        value={username}
        onChange={(e) => setUsername(e.currentTarget.value)}
      />
      <Select
        label="Voice"
        description="Grouped by engine, lightest first."
        placeholder={loading ? 'Loading voices...' : 'Search voices'}
        searchable
        allowDeselect={false}
        limit={100}
        nothingFoundMessage="No voices match"
        data={data}
        value={selectedKey}
        onChange={setSelectedKey}
        rightSection={loading ? <Loader size={14} /> : undefined}
      />
      {existing.length > 0 && (
        <Group gap={6}>
          <Text size="sm" c="dimmed">Current voices:</Text>
          {existing.map((v) => (
            <Badge key={v.id} size="sm" variant="light" color="gray">{v.name}</Badge>
          ))}
        </Group>
      )}
      {voice && (
        <Group gap="xs">
          <Text size="sm" c="dimmed">Engine:</Text>
          <EngineBadge type={voice.type} withResource />
        </Group>
      )}
    </EditorModal>
  );
}
