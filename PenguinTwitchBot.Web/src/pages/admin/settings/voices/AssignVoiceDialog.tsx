import {
  Badge,
  Group,
  Loader,
  Select,
  Text,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import {
  assignUserVoice,
  fetchGoogleVoices,
  fetchKokoroVoices,
  fetchPiperVoices,
  type UserVoiceDto,
  type VoiceDto,
} from '../../../../api/settingsAdminApi';
import { EditorModal } from '../../../../components/EditorModal';
import { KOKORO_KEY, PIPER_KEY, GOOGLE_KEY, voiceKey, EngineBadge } from './voiceShared';

export function AssignVoiceDialog({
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
