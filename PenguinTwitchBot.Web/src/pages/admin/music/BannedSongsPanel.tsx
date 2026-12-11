import {
  ActionIcon,
  Alert,
  Anchor,
  Button,
  Card,
  Group,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Ban, RefreshCw, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { banSong, fetchBannedSongs, unbanSong } from '../../../api/musicApi';
import { formatLocalDateTime } from '../../fishing/fishingHelpers';

export function BannedSongsPanel() {
  const queryClient = useQueryClient();
  const [songInput, setSongInput] = useState('');
  const [title, setTitle] = useState('');
  const [reason, setReason] = useState('');
  const [search, setSearch] = useState('');

  const query = useQuery({
    queryKey: ['music-banned'],
    queryFn: ({ signal }) => fetchBannedSongs(signal),
  });

  const banMutation = useMutation({
    mutationFn: () => banSong(songInput.trim(), title.trim() || undefined, reason.trim() || undefined),
    onSuccess: (banned) => {
      setSongInput('');
      setTitle('');
      setReason('');
      notifications.show({ title: 'Song Banned', message: `Banned ${banned.songId}`, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-banned'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Ban Failed',
        message: err instanceof Error ? err.message : 'Unable to ban song.',
        color: 'ptbError',
      });
    },
  });

  const unbanMutation = useMutation({
    mutationFn: (id: string) => unbanSong(id),
    onSuccess: () => {
      notifications.show({ title: 'Ban Removed', message: 'Removed song ban.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-banned'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Unban Failed',
        message: err instanceof Error ? err.message : 'Unable to unban song.',
        color: 'ptbError',
      });
    },
  });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (query.data ?? []).filter((s) => {
      if (!term) return true;
      return (
        s.title.toLowerCase().includes(term) ||
        s.songId.toLowerCase().includes(term) ||
        s.reason.toLowerCase().includes(term)
      );
    });
  }, [query.data, search]);

  return (
    <Stack gap="md">
      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Title order={5}>Ban a Song</Title>
          <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }} spacing="sm">
            <TextInput
              size="xs"
              label="YouTube URL or Video ID"
              placeholder="URL or 11-char ID"
              value={songInput}
              onChange={(e) => setSongInput(e.currentTarget.value)}
            />
            <TextInput
              size="xs"
              label="Title (optional)"
              value={title}
              onChange={(e) => setTitle(e.currentTarget.value)}
            />
            <TextInput
              size="xs"
              label="Reason (optional)"
              value={reason}
              onChange={(e) => setReason(e.currentTarget.value)}
            />
            <Group align="flex-end">
              <Button
                size="xs"
                color="ptbError"
                leftSection={<Ban size={14} />}
                loading={banMutation.isPending}
                disabled={!songInput.trim()}
                onClick={() => banMutation.mutate()}
                fullWidth
              >
                Ban
              </Button>
            </Group>
          </SimpleGrid>
        </Stack>
      </Card>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" align="center" wrap="wrap" gap="xs">
            <Title order={5}>Banned Songs ({query.data?.length ?? 0})</Title>
            <Group gap="xs">
              <TextInput
                size="xs"
                placeholder="Search banned songs..."
                leftSection={<Search size={14} />}
                value={search}
                onChange={(e) => setSearch(e.currentTarget.value)}
              />
              <ActionIcon
                variant="subtle"
                onClick={() => void query.refetch()}
                aria-label="Refresh banned songs"
              >
                <RefreshCw size={16} />
              </ActionIcon>
            </Group>
          </Group>

          {query.isLoading ? (
            <Skeleton height={160} />
          ) : query.isError ? (
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              {query.error instanceof Error ? query.error.message : 'Unable to load banned songs.'}
            </Alert>
          ) : filtered.length === 0 ? (
            <Text size="sm" c="dimmed">No songs are banned.</Text>
          ) : (
            <Table.ScrollContainer minWidth={620}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Title</Table.Th>
                    <Table.Th>Song ID</Table.Th>
                    <Table.Th>Reason</Table.Th>
                    <Table.Th>Banned By</Table.Th>
                    <Table.Th>Banned At</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {filtered.map((song) => (
                    <Table.Tr key={song.id}>
                      <Table.Td>{song.title || '(unknown)'}</Table.Td>
                      <Table.Td>
                        <Anchor href={`https://youtu.be/${song.songId}`} target="_blank" rel="noreferrer" size="xs">
                          {song.songId}
                        </Anchor>
                      </Table.Td>
                      <Table.Td><Text size="xs">{song.reason || '-'}</Text></Table.Td>
                      <Table.Td><Text size="xs">{song.bannedBy}</Text></Table.Td>
                      <Table.Td><Text size="xs" c="dimmed">{formatLocalDateTime(song.bannedAtUtc)}</Text></Table.Td>
                      <Table.Td ta="right">
                        <Tooltip label="Remove ban">
                          <ActionIcon
                            color="ptbError"
                            variant="subtle"
                            onClick={() => unbanMutation.mutate(song.id)}
                            aria-label={`Unban ${song.songId}`}
                          >
                            <Trash2 size={15} />
                          </ActionIcon>
                        </Tooltip>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Stack>
      </Card>
    </Stack>
  );
}
