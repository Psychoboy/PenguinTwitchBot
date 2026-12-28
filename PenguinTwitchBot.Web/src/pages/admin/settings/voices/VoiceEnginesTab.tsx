import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Group,
  NumberInput,
  Paper,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Text,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, RefreshCw, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import {
  deletePiperModel,
  fetchGoogleVoices,
  fetchKokoroVoices,
  fetchPiperVoices,
  refreshGoogleVoices,
  updateKokoroThreads,
  type GoogleVoiceCatalogDto,
  type PiperCachedModelDto,
  type PiperVoiceDto,
  type VoicesStateDto,
} from '../../../../api/settingsAdminApi';
import { ConfirmDialog } from '../../../../components/ConfirmDialog';
import { RelativeTime } from '../../../../components/RelativeTime';
import { formatBytes } from '../../../../utils/format';
import { KOKORO_KEY, PIPER_KEY, GOOGLE_KEY, GOOGLE_NOT_CONFIGURED, ENGINES, ENGINE_ORDER, googleTier, UsageBadges, type EngineId, type VoiceActions } from './voiceShared';
import { LibraryCard } from './VoiceLibrary';

export function EnginesTab({ state, actions, onChanged }: { state: VoicesStateDto; actions: VoiceActions; onChanged: () => void }) {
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

export function EngineProfile({ id }: { id: EngineId }) {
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

export function PiperPanel({ state, actions, onChanged }: { state: VoicesStateDto; actions: VoiceActions; onChanged: () => void }) {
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

export function PiperStatus({ voice }: { voice: PiperVoiceDto }) {
  if (!voice.isCompatible) return <Badge size="sm" variant="light" color="ptbError">Incompatible</Badge>;
  if (voice.isDownloaded) return <Badge size="sm" variant="light" color="ptbSuccess">Downloaded</Badge>;
  return <Badge size="sm" variant="light" color="gray">Downloads on use</Badge>;
}

export function KokoroPanel({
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
              inputWrapperOrder={['label', 'description', 'input', 'error']}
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

export function GooglePanel({ state, actions, onChanged }: { state: VoicesStateDto; actions: VoiceActions; onChanged: () => void }) {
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
