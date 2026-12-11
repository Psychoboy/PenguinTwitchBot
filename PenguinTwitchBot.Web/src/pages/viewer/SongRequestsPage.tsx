import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Container,
  Divider,
  Group,
  Pagination,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  Text,
  Title,
  Tooltip,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  Clock,
  History,
  ListMusic,
  Music,
  PlayCircle,
  Timer,
  TrendingUp,
  User,
} from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { fetchAppBootstrap } from '../../api/appApi';
import {
  addSongToCooldown,
  fetchSongRequestsState,
  fetchTopRequestedSongs,
  type SongItemDto,
  type SongRequestsStateDto,
} from '../../api/musicApi';
import { createInfiniteReconnectPolicy, INITIAL_RETRY_DELAYS_MS } from '../../realtime/reconnectPolicy';

const MONTHS_OPTIONS = [
  { value: '1', label: '1 Month' },
  { value: '3', label: '3 Months' },
  { value: '6', label: '6 Months' },
  { value: '12', label: '12 Months' },
  { value: '0', label: 'All Time' },
];

const PAGE_SIZE_OPTIONS = ['10', '25', '50', '100'];

function ytLink(songId: string): string {
  return `https://youtu.be/${encodeURIComponent(songId)}`;
}

export function SongRequestsPage() {
  const queryClient = useQueryClient();
  const [months, setMonths] = useState(3);
  const [requestedPage, setRequestedPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [knownTotalPages, setKnownTotalPages] = useState<number | null>(null);

  const bootstrapQuery = useQuery({
    queryKey: ['app-bootstrap'],
    queryFn: ({ signal }) => fetchAppBootstrap(signal),
    staleTime: 60 * 1000,
  });

  const canManageCooldown =
    bootstrapQuery.data?.user.roles.some((r) => {
      const lower = r.toLowerCase();
      return lower === 'streamer' || lower === 'editor';
    }) ?? false;

  const hubBufferRef = useRef<{
    currentSong?: { gen: number; value: SongItemDto | null };
    queue?: { gen: number; value: SongItemDto[] };
    recentlyPlayed?: { gen: number; value: SongItemDto[] };
    generation: number;
  }>({ generation: 0 });

  const stateQuery = useQuery({
    queryKey: ['song-requests-state'],
    queryFn: async ({ signal }) => {
      const genAtStart = hubBufferRef.current.generation;
      const fresh = await fetchSongRequestsState(signal);
      const buf = hubBufferRef.current;
      const merged: SongRequestsStateDto = { ...fresh };
      if (buf.currentSong && buf.currentSong.gen > genAtStart) {
        merged.currentSong = buf.currentSong.value;
      }
      if (buf.queue && buf.queue.gen > genAtStart) {
        merged.queue = buf.queue.value;
      }
      if (buf.recentlyPlayed && buf.recentlyPlayed.gen > genAtStart) {
        merged.recentlyPlayed = buf.recentlyPlayed.value;
      }
      return merged;
    },
  });

  const page = knownTotalPages !== null ? Math.min(requestedPage, knownTotalPages) : requestedPage;

  const topQuery = useQuery({
    queryKey: ['song-requests-top', months, page, pageSize],
    queryFn: async ({ signal }) => {
      const res = await fetchTopRequestedSongs(months, page, pageSize, signal);
      const nextTotal = Math.max(1, Math.ceil(res.totalCount / res.pageSize));
      setKnownTotalPages(nextTotal);
      if (page > nextTotal) {
        setRequestedPage(nextTotal);
      }
      return res;
    },
    placeholderData: (prev) => prev,
  });

  useEffect(() => {
    let active = true;
    let retryTimer: ReturnType<typeof setTimeout> | null = null;
    let retryAttempt = 0;

    const connection = new HubConnectionBuilder()
      .withUrl('/ythub')
      .withAutomaticReconnect(createInfiniteReconnectPolicy())
      .configureLogging(LogLevel.Warning)
      .build();

    const onCurrentSong = (song: SongItemDto | null) => {
      if (!active) return;
      const gen = ++hubBufferRef.current.generation;
      hubBufferRef.current.currentSong = { gen, value: song };
      queryClient.setQueryData<SongRequestsStateDto>(['song-requests-state'], (prev) =>
        prev ? { ...prev, currentSong: song } : prev
      );
    };

    const onQueue = (songs: SongItemDto[]) => {
      if (!active) return;
      const gen = ++hubBufferRef.current.generation;
      hubBufferRef.current.queue = { gen, value: songs };
      queryClient.setQueryData<SongRequestsStateDto>(['song-requests-state'], (prev) =>
        prev ? { ...prev, queue: songs } : prev
      );
    };

    const onLastPlayed = (songs: SongItemDto[]) => {
      if (!active) return;
      const reversed = [...songs].reverse();
      const gen = ++hubBufferRef.current.generation;
      hubBufferRef.current.recentlyPlayed = { gen, value: reversed };
      queryClient.setQueryData<SongRequestsStateDto>(['song-requests-state'], (prev) =>
        prev ? { ...prev, recentlyPlayed: reversed } : prev
      );
    };

    connection.on('CurrentSongUpdate', onCurrentSong);
    connection.on('CurrentSongRequests', onQueue);
    connection.on('LastPlayedSongs', onLastPlayed);
    connection.onreconnected(() => {
      if (active) {
        void queryClient.invalidateQueries({ queryKey: ['song-requests-state'] });
      }
    });

    const startWithRetry = async () => {
      if (!active) return;
      try {
        await connection.start();
        if (!active) return;
        const hadRetried = retryAttempt > 0;
        retryAttempt = 0;
        if (hadRetried) {
          void queryClient.invalidateQueries({ queryKey: ['song-requests-state'] });
        }
      } catch {
        if (!active) return;
        const delay = INITIAL_RETRY_DELAYS_MS[Math.min(retryAttempt, INITIAL_RETRY_DELAYS_MS.length - 1)];
        retryAttempt += 1;
        retryTimer = setTimeout(() => {
          retryTimer = null;
          void startWithRetry();
        }, delay);
      }
    };

    void startWithRetry();

    return () => {
      active = false;
      if (retryTimer !== null) {
        clearTimeout(retryTimer);
        retryTimer = null;
      }
      connection.off('CurrentSongUpdate', onCurrentSong);
      connection.off('CurrentSongRequests', onQueue);
      connection.off('LastPlayedSongs', onLastPlayed);
      void connection.stop();
    };
  }, [queryClient]);

  const cooldownMutation = useMutation({
    mutationFn: ({ songId, title, source }: { songId: string; title: string; source: string }) =>
      addSongToCooldown(songId, title, source),
    onSuccess: (res) => {
      notifications.show({ title: 'Cooldown Added', message: res.message, color: 'ptbSuccess' });
    },
    onError: (err) => {
      notifications.show({
        title: 'Failed to add cooldown',
        message: err instanceof Error ? err.message : 'Unexpected error',
        color: 'ptbError',
      });
    },
  });

  const state = stateQuery.data;
  const topData = topQuery.data;
  const totalPages = topData ? Math.max(1, Math.ceil(topData.totalCount / topData.pageSize)) : 1;
  const displayPage = Math.min(topData?.page ?? page, totalPages);
  const rangeStart = topData && topData.totalCount > 0 ? (displayPage - 1) * topData.pageSize + 1 : 0;
  const rangeEnd = topData ? Math.min(displayPage * topData.pageSize, topData.totalCount) : 0;

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <Group gap="xs">
          <ListMusic size={24} />
          <Title order={2}>Song Requests</Title>
        </Group>

        {stateQuery.isError && (
          <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load song requests">
            {stateQuery.error instanceof Error ? stateQuery.error.message : 'Unexpected error'}
          </Alert>
        )}

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Group gap="xs">
              <PlayCircle size={20} color="var(--ptb-success)" />
              <Text fw={600} size="lg">
                Now Playing
              </Text>
            </Group>
            <Divider color="var(--ptb-divider)" />
            {stateQuery.isLoading ? (
              <Stack gap="xs">
                <Skeleton height={24} width="65%" />
                <Skeleton height={18} width="40%" />
              </Stack>
            ) : state?.currentSong ? (
              <Group justify="space-between" align="center" wrap="wrap" gap="sm">
                <Stack gap={4}>
                  <Group gap="xs">
                    <Music size={16} />
                    <Anchor href={ytLink(state.currentSong.songId)} target="_blank" rel="noreferrer" fw={600}>
                      {state.currentSong.title}
                    </Anchor>
                  </Group>
                  <Group gap="md">
                    <Group gap={6}>
                      <User size={14} />
                      <Text size="sm" c="dimmed">
                        Requested by <strong>{state.currentSong.requestedBy}</strong>
                      </Text>
                    </Group>
                    <Group gap={6}>
                      <Clock size={14} />
                      <Text size="sm" c="dimmed">
                        {state.currentSong.duration}
                      </Text>
                    </Group>
                  </Group>
                </Stack>
                {canManageCooldown && (
                  <Button
                    size="xs"
                    color="ptbWarning"
                    leftSection={<Timer size={14} />}
                    loading={cooldownMutation.isPending}
                    onClick={() =>
                      cooldownMutation.mutate({
                        songId: state.currentSong!.songId,
                        title: state.currentSong!.title,
                        source: 'Now Playing UI',
                      })
                    }
                  >
                    Add to Cooldown
                  </Button>
                )}
              </Group>
            ) : (
              <Text size="sm" c="dimmed">
                No song is currently playing.
              </Text>
            )}
          </Stack>
        </Card>

        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="sm">
              <Group justify="space-between">
                <Group gap="xs">
                  <ListMusic size={18} />
                  <Text fw={600}>Song Queue</Text>
                </Group>
                {state && (
                  <Badge variant="light" color="ptbPrimary">
                    {state.queue.length}
                  </Badge>
                )}
              </Group>
              <Divider color="var(--ptb-divider)" />
              {stateQuery.isLoading ? (
                <Skeleton height={140} />
              ) : state && state.queue.length > 0 ? (
                <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Title</Table.Th>
                      <Table.Th>Length</Table.Th>
                      <Table.Th>Requested By</Table.Th>
                      {canManageCooldown && <Table.Th>Actions</Table.Th>}
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {state.queue.map((song, idx) => (
                      <Table.Tr key={`${song.songId}-${idx}`}>
                        <Table.Td>{song.title}</Table.Td>
                        <Table.Td>{song.duration}</Table.Td>
                        <Table.Td>{song.requestedBy}</Table.Td>
                        {canManageCooldown && (
                          <Table.Td>
                            <Tooltip label="Add to Cooldown">
                              <ActionIcon
                                variant="subtle"
                                color="ptbWarning"
                                aria-label={`Add ${song.title} to cooldown`}
                                onClick={() =>
                                  cooldownMutation.mutate({
                                    songId: song.songId,
                                    title: song.title,
                                    source: 'Song Queue UI',
                                  })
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
              ) : (
                <Stack gap={4}>
                  <Text size="sm" c="dimmed">
                    No songs in the queue.
                  </Text>
                  {state?.songRequestCommandName && (
                    <Text size="xs" c="dimmed">
                      Request one in chat with <code>!{state.songRequestCommandName} &lt;song title or YouTube link&gt;</code>.
                    </Text>
                  )}
                  <Anchor component={Link} to="/commands" size="xs">
                    View all chat commands
                  </Anchor>
                </Stack>
              )}
            </Stack>
          </Card>

          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="sm">
              <Group gap="xs">
                <History size={18} />
                <Text fw={600}>Recently Played Songs</Text>
              </Group>
              <Divider color="var(--ptb-divider)" />
              {stateQuery.isLoading ? (
                <Skeleton height={140} />
              ) : state && state.recentlyPlayed.length > 0 ? (
                <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Title</Table.Th>
                      <Table.Th>Requested By</Table.Th>
                      <Table.Th>Duration</Table.Th>
                      {canManageCooldown && <Table.Th>Actions</Table.Th>}
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {state.recentlyPlayed.map((song, idx) => (
                      <Table.Tr key={`${song.songId}-${idx}`}>
                        <Table.Td>
                          <Anchor href={ytLink(song.songId)} target="_blank" rel="noreferrer" size="sm">
                            {song.title}
                          </Anchor>
                        </Table.Td>
                        <Table.Td>{song.requestedBy}</Table.Td>
                        <Table.Td>{song.duration}</Table.Td>
                        {canManageCooldown && (
                          <Table.Td>
                            <Tooltip label="Add to Cooldown">
                              <ActionIcon
                                variant="subtle"
                                color="ptbWarning"
                                aria-label={`Add ${song.title} to cooldown`}
                                onClick={() =>
                                  cooldownMutation.mutate({
                                    songId: song.songId,
                                    title: song.title,
                                    source: 'Recently Played UI',
                                  })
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
              ) : (
                <Text size="sm" c="dimmed">
                  No recently played songs.
                </Text>
              )}
            </Stack>
          </Card>
        </SimpleGrid>

        <Card withBorder className="ptb-surface" padding="md">
          <Stack gap="sm">
            <Group justify="space-between" wrap="wrap" gap="sm">
              <Group gap="xs">
                <TrendingUp size={18} />
                <Text fw={600}>Top Requested Songs</Text>
              </Group>
              <Select
                size="xs"
                w={140}
                allowDeselect={false}
                data={MONTHS_OPTIONS}
                value={String(months)}
                onChange={(val) => {
                  if (val !== null) {
                    setMonths(Number(val));
                    setRequestedPage(1);
                  }
                }}
                aria-label="Timeframe"
              />
            </Group>
            <Divider color="var(--ptb-divider)" />
            {topQuery.isLoading ? (
              <Skeleton height={160} />
            ) : topQuery.isError ? (
              <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load top requested songs">
                <Group justify="space-between" align="center" gap="sm" wrap="wrap">
                  <Text size="sm">
                    {topQuery.error instanceof Error ? topQuery.error.message : 'Unexpected error'}
                  </Text>
                  <Button size="xs" variant="light" color="ptbError" onClick={() => void topQuery.refetch()}>
                    Retry
                  </Button>
                </Group>
              </Alert>
            ) : topData && topData.items.length > 0 ? (
              <>
                <Table highlightOnHover verticalSpacing="xs" className="ptb-table">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Rank</Table.Th>
                      <Table.Th>Title</Table.Th>
                      <Table.Th>Length</Table.Th>
                      <Table.Th ta="right">Times Requested</Table.Th>
                      {canManageCooldown && <Table.Th>Actions</Table.Th>}
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {topData.items.map((song) => (
                      <Table.Tr key={`${song.ranking}-${song.songId}`}>
                        <Table.Td>
                          <Badge variant="light" color={song.ranking <= 3 ? 'ptbWarning' : 'ptbPrimary'}>
                            #{song.ranking}
                          </Badge>
                        </Table.Td>
                        <Table.Td>
                          <Anchor href={ytLink(song.songId)} target="_blank" rel="noreferrer" size="sm">
                            {song.title}
                          </Anchor>
                        </Table.Td>
                        <Table.Td>{song.duration}</Table.Td>
                        <Table.Td ta="right">
                          <Text fw={600} size="sm">
                            {song.requestedCount}
                          </Text>
                        </Table.Td>
                        {canManageCooldown && (
                          <Table.Td>
                            <Tooltip label="Add to Cooldown">
                              <ActionIcon
                                variant="subtle"
                                color="ptbWarning"
                                aria-label={`Add ${song.title} to cooldown`}
                                onClick={() =>
                                  cooldownMutation.mutate({
                                    songId: song.songId,
                                    title: song.title,
                                    source: 'Top Requests UI',
                                  })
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
                <Group justify="space-between" align="center" mt="xs" gap="sm" wrap="wrap">
                  <Group gap="xs" align="center">
                    <Text size="xs" c="dimmed">
                      Rows:
                    </Text>
                    <Select
                      size="xs"
                      w={72}
                      allowDeselect={false}
                      data={PAGE_SIZE_OPTIONS}
                      value={String(pageSize)}
                      onChange={(val) => {
                        if (val) {
                          setPageSize(Number(val));
                          setRequestedPage(1);
                        }
                      }}
                      aria-label="Rows per page"
                    />
                    <Text size="xs" c="dimmed">
                      {rangeStart}-{rangeEnd} of {topData.totalCount}
                    </Text>
                  </Group>
                  {totalPages > 1 && (
                    <Pagination value={displayPage} onChange={setRequestedPage} total={totalPages} size="xs" />
                  )}
                </Group>
              </>
            ) : (
              <Text size="sm" c="dimmed">
                No song requests found for this time period.
              </Text>
            )}
          </Stack>
        </Card>
      </Stack>
    </Container>
  );
}
