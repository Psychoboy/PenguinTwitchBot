import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Container,
  Group,
  Modal,
  NumberInput,
  Select,
  Skeleton,
  Stack,
  Switch,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Pencil, Play, Plus, Search, Square, Trash2, Volume2 } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  createAudioCommand,
  deleteAudioCommand,
  fetchAudioCommandsAdmin,
  RANK_OPTIONS,
  updateAudioCommand,
  type AudioCommandAdminDto,
} from '../../../api/commandsAdminApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { RankBadge } from '../../../components/RankBadge';

const EMPTY_AUDIO: Omit<AudioCommandAdminDto, 'id' | 'previewUrl'> = {
  commandName: '',
  audioFile: '',
  category: '',
  description: '',
  minimumRank: 'Viewer',
  cost: 0,
  pointTypeId: null,
  userCooldown: 0,
  globalCooldown: 0,
  disabled: false,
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
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<(Omit<AudioCommandAdminDto, 'id' | 'previewUrl'> & { id?: string; sessionId: number }) | null>(null);
  const sessionSeqRef = useRef(0);
  const openEditor = (draft: Omit<AudioCommandAdminDto, 'id' | 'previewUrl'> & { id?: string }) => {
    sessionSeqRef.current += 1;
    setEditing({ ...draft, sessionId: sessionSeqRef.current });
  };
  const [playingId, setPlayingId] = useState<string | null>(null);
  const audioRef = useRef<HTMLAudioElement | null>(null);

  useEffect(() => {
    return () => {
      audioRef.current?.pause();
      audioRef.current = null;
    };
  }, []);

  const query = useQuery({ queryKey: ['admin-audio-commands'], queryFn: ({ signal }) => fetchAudioCommandsAdmin(signal) });
  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['admin-audio-commands'] });

  const saveMutation = useMutation({
    mutationFn: async (cmd: Omit<AudioCommandAdminDto, 'id' | 'previewUrl'> & { id?: string; sessionId: number }) => {
      if (cmd.id) await updateAudioCommand(cmd.id, cmd);
      else await createAudioCommand(cmd);
    },
    onSuccess: (_data, vars) => {
      setEditing((prev) => (prev && prev.sessionId === vars.sessionId ? null : prev));
      notifications.show({ title: 'Saved', message: 'Audio command saved.', color: 'ptbSuccess' });
      invalidate();
    },
    onError: (err) => notifications.show({ title: 'Save Failed', message: err instanceof Error ? err.message : 'Error', color: 'ptbError' }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteAudioCommand(id),
    onSuccess: () => {
      notifications.show({ title: 'Deleted', message: 'Audio command removed.', color: 'ptbInfo' });
      invalidate();
    },
  });

  const togglePlay = (cmd: AudioCommandAdminDto) => {
    if (playingId === cmd.id) {
      audioRef.current?.pause();
      setPlayingId(null);
      return;
    }
    if (!cmd.previewUrl) return;
    audioRef.current?.pause();
    const audio = new Audio(cmd.previewUrl);
    audio.onended = () => {
      if (audioRef.current === audio) {
        setPlayingId(null);
      }
    };
    audioRef.current = audio;
    setPlayingId(cmd.id);
    void audio.play().catch(() => {
      if (audioRef.current === audio) {
        setPlayingId(null);
      }
    });
  };

  const raw = query.data?.commands;
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (raw ?? []).filter((c) => !term || c.commandName.toLowerCase().includes(term) || c.audioFile.toLowerCase().includes(term));
  }, [raw, search]);

  if (query.isLoading) return <Container size="xl" py="md"><Skeleton height={240} /></Container>;
  if (query.isError || !query.data) return <Container size="xl" py="md"><Alert color="ptbError" icon={<AlertCircle size={16} />}>{query.error instanceof Error ? query.error.message : 'Error'}</Alert></Container>;

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" wrap="wrap">
          <Group gap="xs">
            <Volume2 size={24} color="var(--ptb-primary)" />
            <Title order={2}>Audio Commands</Title>
            <Badge color="ptbInfo" variant="light">{filtered.length}</Badge>
          </Group>
          <Group gap="xs">
            <TextInput size="xs" placeholder="Search..." leftSection={<Search size={14} />} value={search} onChange={(e) => setSearch(e.currentTarget.value)} />
            <Button size="xs" leftSection={<Plus size={14} />} onClick={() => openEditor({ ...EMPTY_AUDIO })}>New Audio Command</Button>
          </Group>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          <Table.ScrollContainer minWidth={600}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Preview</Table.Th>
                  <Table.Th>Command</Table.Th>
                  <Table.Th>Audio File</Table.Th>
                  <Table.Th>Rank</Table.Th>
                  <Table.Th>Status</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {filtered.map((c) => (
                  <Table.Tr key={c.id}>
                    <Table.Td>
                      <ActionIcon
                        size="sm"
                        variant={playingId === c.id ? 'filled' : 'light'}
                        disabled={!c.previewUrl}
                        onClick={() => togglePlay(c)}
                        aria-label={`Preview ${c.commandName}`}
                      >
                        {playingId === c.id ? <Square size={12} /> : <Play size={12} />}
                      </ActionIcon>
                    </Table.Td>
                    <Table.Td><Text size="xs" fw={600}>!{c.commandName}</Text></Table.Td>
                    <Table.Td><Text size="xs">{c.audioFile}</Text></Table.Td>
                    <Table.Td><RankBadge rank={c.minimumRank} /></Table.Td>
                    <Table.Td><Badge size="xs" color={c.disabled ? 'gray' : 'ptbSuccess'}>{c.disabled ? 'Disabled' : 'Enabled'}</Badge></Table.Td>
                    <Table.Td ta="right">
                      <Group gap={4} justify="flex-end">
                        <ActionIcon size="sm" variant="subtle" onClick={() => openEditor({ ...c })} aria-label={`Edit ${c.commandName}`}><Pencil size={14} /></ActionIcon>
                        <ActionIcon size="sm" variant="subtle" color="ptbError" onClick={() => deleteMutation.mutate(c.id)} aria-label={`Delete ${c.commandName}`}><Trash2 size={14} /></ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Card>
      </Stack>

      <Modal opened={Boolean(editing)} onClose={() => setEditing(null)} title={editing?.id ? 'Edit Audio Command' : 'New Audio Command'} centered size="lg">
        {editing && (
          <Stack gap="sm">
            <TextInput label="Command Name" required value={editing.commandName} onChange={(e) => setEditing({ ...editing, commandName: e.currentTarget.value })} />
            <Select
              label="Audio File"
              searchable
              required
              data={query.data.availableAudioFiles}
              value={editing.audioFile || null}
              onChange={(v) => setEditing({ ...editing, audioFile: v ?? '' })}
            />
            <Group grow>
              <TextInput label="Category" value={editing.category} onChange={(e) => setEditing({ ...editing, category: e.currentTarget.value })} />
              <Select label="Minimum Rank" data={[...RANK_OPTIONS]} value={editing.minimumRank} onChange={(v) => v && setEditing({ ...editing, minimumRank: v })} />
            </Group>
            <Group grow>
              <NumberInput label="Cost" min={0} value={editing.cost} onChange={(v) => setEditing({ ...editing, cost: typeof v === 'number' ? v : 0 })} />
              <Select label="Point Type" clearable data={query.data.pointTypes.map((p) => ({ value: p.id, label: p.name }))} value={editing.pointTypeId ?? null} onChange={(v) => setEditing({ ...editing, pointTypeId: v })} />
            </Group>
            <Group grow>
              <NumberInput label="User Cooldown (s)" min={0} value={editing.userCooldown} onChange={(v) => setEditing({ ...editing, userCooldown: typeof v === 'number' ? v : 0 })} />
              <NumberInput label="Global Cooldown (s)" min={0} value={editing.globalCooldown} onChange={(v) => setEditing({ ...editing, globalCooldown: typeof v === 'number' ? v : 0 })} />
            </Group>
            <Switch label="Disabled" checked={editing.disabled} onChange={(e) => setEditing({ ...editing, disabled: e.currentTarget.checked })} />
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setEditing(null)}>Cancel</Button>
              <Button loading={saveMutation.isPending} disabled={!editing.commandName.trim() || !editing.audioFile} onClick={() => saveMutation.mutate(editing)}>Save</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
