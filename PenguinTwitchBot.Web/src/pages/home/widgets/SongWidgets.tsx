import {
  ActionIcon,
  Alert,
  Anchor,
  Button,
  Card,
  Divider,
  Group,
  Skeleton,
  Stack,
  Table,
  Text,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, ListMusic, Music, Timer, TrendingUp } from 'lucide-react';
import { useMemo, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import {
  addSongToCooldown,
  fetchSongRequestsState,
  fetchTopRequestedSongs,
  type SongItemDto,
  type SongRequestsStateDto,
} from '../../../api/musicApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';
import { useYtHub } from '../../../realtime/useYtHub';

const TOP_SONGS_SHOWN = 5;

function useCooldownMutation() {
  return useMutation({
    mutationFn: ({ songId, title, source }: { songId: string; title: string; source: string }) =>
      addSongToCooldown(songId, title, source),
    onSuccess: (res) => notifications.show({ title: 'Cooldown Added', message: res.message, color: 'ptbSuccess' }),
    onError: (err) =>
      notifications.show({
        title: 'Failed to add cooldown',
        message: err instanceof Error ? err.message : 'Unexpected error',
        color: 'ptbError',
      }),
  });
}

function WidgetHeader({ icon, title }: { icon: ReactNode; title: string }) {
  return (
    <Group justify="space-between" wrap="nowrap">
      <Group gap="xs" wrap="nowrap">
        {icon}
        <Text fw={600} size="lg">
          {title}
        </Text>
      </Group>
      <Button component={Link} to="/songrequests" variant="subtle" size="xs" rightSection={<ArrowRight size={14} />}>
        View All
      </Button>
    </Group>
  );
}

export function SongRequestsWidget({ title, songLimit }: { title: string | null; songLimit: number | null }) {
  const queryClient = useQueryClient();
  const { isEditorOrStreamer } = useAppBootstrap();
  const cooldownMutation = useCooldownMutation();
  const limit = songLimit && songLimit > 0 ? songLimit : 5;

  const query = useQuery({
    queryKey: ['song-requests-state'],
    queryFn: ({ signal }) => fetchSongRequestsState(signal),
  });

  const handlers = useMemo(
    () => ({
      onQueue: (songs: SongItemDto[]) =>
        queryClient.setQueryData<SongRequestsStateDto>(['song-requests-state'], (prev) =>
          prev ? { ...prev, queue: songs } : prev
        ),
      onReconnected: () => void queryClient.invalidateQueries({ queryKey: ['song-requests-state'] }),
    }),
    [queryClient]
  );
  useYtHub(handlers);

  const songs = (query.data?.queue ?? []).slice(0, limit);
  const commandName = query.data?.songRequestCommandName;

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <WidgetHeader icon={<ListMusic size={20} color="var(--ptb-secondary)" />} title={title?.trim() || 'Next 5 Song Requests'} />
        <Divider color="var(--ptb-divider)" />
        {query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load song requests" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.isLoading ? (
          <Skeleton height={160} />
        ) : songs.length === 0 ? (
          <Alert color="ptbInfo" icon={<Music size={16} />}>
            <Stack gap={4}>
              <Text size="sm">No songs in the queue.</Text>
              {commandName && (
                <Text size="xs">
                  Request one in chat with <code>!{commandName} &lt;song title or YouTube link&gt;</code>.
                </Text>
              )}
              <Anchor component={Link} to="/commands" size="xs">
                View all chat commands
              </Anchor>
            </Stack>
          </Alert>
        ) : (
          <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Title</Table.Th>
                <Table.Th>Length</Table.Th>
                <Table.Th>Requested By</Table.Th>
                {isEditorOrStreamer && <Table.Th>Actions</Table.Th>}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {songs.map((song, idx) => (
                <Table.Tr key={`${song.songId}-${idx}`}>
                  <Table.Td>{song.title}</Table.Td>
                  <Table.Td>{song.duration}</Table.Td>
                  <Table.Td>{song.requestedBy}</Table.Td>
                  {isEditorOrStreamer && (
                    <Table.Td>
                      <Tooltip label="Add to Cooldown">
                        <ActionIcon
                          variant="subtle"
                          color="ptbWarning"
                          aria-label={`Add ${song.title} to cooldown`}
                          onClick={() =>
                            cooldownMutation.mutate({ songId: song.songId, title: song.title, source: 'Song Queue UI' })
                          }
                        >
                          <Timer size={16} />
                        </ActionIcon>
                      </Tooltip>
                    </Table.Td>
                  )}
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
      </Stack>
    </Card>
  );
}

export function TopRequestedSongsWidget({ title, months }: { title: string | null; months: number | null }) {
  const { isEditorOrStreamer } = useAppBootstrap();
  const cooldownMutation = useCooldownMutation();
  const monthsValue = months ?? 3;

  const query = useQuery({
    queryKey: ['song-requests-top', monthsValue, 1, TOP_SONGS_SHOWN],
    queryFn: ({ signal }) => fetchTopRequestedSongs(monthsValue, 1, TOP_SONGS_SHOWN, signal),
  });

  const songs = query.data?.items ?? [];

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <WidgetHeader icon={<TrendingUp size={20} color="var(--ptb-success)" />} title={title?.trim() || 'Top 5 Requested Songs'} />
        <Divider color="var(--ptb-divider)" />
        {query.isError && !query.data ? (
          <QueryErrorAlert title="Could not load top songs" error={query.error} onRetry={() => void query.refetch()} />
        ) : query.isLoading ? (
          <Skeleton height={160} />
        ) : songs.length === 0 ? (
          <Text size="sm" c="dimmed">
            No song requests recorded yet.
          </Text>
        ) : (
          <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Rank</Table.Th>
                <Table.Th>Title</Table.Th>
                <Table.Th>Length</Table.Th>
                <Table.Th>Times Requested</Table.Th>
                {isEditorOrStreamer && <Table.Th>Actions</Table.Th>}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {songs.map((song) => (
                <Table.Tr key={`${song.ranking}-${song.songId}`}>
                  <Table.Td>#{song.ranking}</Table.Td>
                  <Table.Td>
                    <Anchor href={`https://youtu.be/${encodeURIComponent(song.songId)}`} target="_blank" rel="noreferrer" size="sm">
                      {song.title}
                    </Anchor>
                  </Table.Td>
                  <Table.Td>{song.duration}</Table.Td>
                  <Table.Td>{song.requestedCount}</Table.Td>
                  {isEditorOrStreamer && (
                    <Table.Td>
                      <Tooltip label="Add to Cooldown">
                        <ActionIcon
                          variant="subtle"
                          color="ptbWarning"
                          aria-label={`Add ${song.title} to cooldown`}
                          onClick={() =>
                            cooldownMutation.mutate({ songId: song.songId, title: song.title, source: 'Top Requests UI' })
                          }
                        >
                          <Timer size={16} />
                        </ActionIcon>
                      </Tooltip>
                    </Table.Td>
                  )}
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
      </Stack>
    </Card>
  );
}
