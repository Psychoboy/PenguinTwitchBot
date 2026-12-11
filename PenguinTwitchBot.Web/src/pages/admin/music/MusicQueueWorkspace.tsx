import {
  ActionIcon,
  Alert,
  Anchor,
  Autocomplete,
  Badge,
  Button,
  Card,
  Checkbox,
  Divider,
  Grid,
  Group,
  Modal,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowUp,
  Ban,
  Check,
  Clock,
  Download,
  Eye,
  Heart,
  History,
  Link as LinkIcon,
  ListMusic,
  ListPlus,
  ListX,
  Music,
  Play,
  Plus,
  RefreshCw,
  Search,
  Star,
  Trash2,
} from 'lucide-react';
import { useMemo, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import {
  addAdminSongRequest,
  banSong,
  cooldownCurrentSong,
  cooldownSongById,
  createMusicPlaylist,
  deleteMusicPlaylist,
  fetchMusicManagerState,
  importYouTubePlaylist,
  moveSongRequestToNext,
  queuePlaylistSong,
  refreshUnplayedSongs,
  removeAdminSongRequest,
  setMusicPlaylistSelection,
  stealCurrentSong,
  stealSongById,
  type MusicManagerStateDto,
  type MusicPlaylistSummaryDto,
  type SongItemDto,
} from '../../../api/musicApi';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useYtHub } from '../../../realtime/useYtHub';
import { RemoveFromPlaylistsModal } from './RemoveFromPlaylistsModal';

interface MusicQueueWorkspaceProps {
  /** Optional embedded player element (used by MusicPlayerPage in the top-right slot) */
  playerSlot?: ReactNode;
  /** Whether playlist create/import/delete/view controls should be shown */
  allowPlaylistManagement?: boolean;
}

export function MusicQueueWorkspace({
  playerSlot,
  allowPlaylistManagement = true,
}: MusicQueueWorkspaceProps) {
  const queryClient = useQueryClient();
  const [addUrl, setAddUrl] = useState('');
  const [playlistSearch, setPlaylistSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(playlistSearch, 250);
  const [playlistPage, setPlaylistPage] = useState(1);
  const [playlistPageSize, setPlaylistPageSize] = useState(25);
  const [newPlaylistOpen, setNewPlaylistOpen] = useState(false);
  const [newPlaylistName, setNewPlaylistName] = useState('');
  const [importOpen, setImportOpen] = useState(false);
  const [importName, setImportName] = useState('');
  const [importUrl, setImportUrl] = useState('');
  const [confirmDeletePl, setConfirmDeletePl] = useState<MusicPlaylistSummaryDto | null>(null);
  const [pendingQueueSongIds, setPendingQueueSongIds] = useState<string[]>([]);
  const [removeTarget, setRemoveTarget] = useState<{
    song: { songId: string; title: string };
    allowActiveFallback: boolean;
  } | null>(null);

  const stateQuery = useQuery({
    queryKey: ['music-manager-state'],
    queryFn: ({ signal }) => fetchMusicManagerState(signal),
  });

  useYtHub({
    onCurrentSong: () => {
      void queryClient.invalidateQueries({ queryKey: ['music-manager-state'] });
    },
    onQueue: (songs) => {
      queryClient.setQueryData<MusicManagerStateDto>(['music-manager-state'], (prev) =>
        prev ? { ...prev, songRequests: songs } : prev
      );
    },
    onLastPlayed: () => {
      void queryClient.invalidateQueries({ queryKey: ['music-manager-state'] });
    },
    onCurrentPlaylistUpdated: () => {
      void queryClient.invalidateQueries({ queryKey: ['music-manager-state'] });
    },
    onReconnected: () => {
      void queryClient.invalidateQueries({ queryKey: ['music-manager-state'] });
    },
  });

  const invalidateState = () => {
    void queryClient.invalidateQueries({ queryKey: ['music-manager-state'] });
  };

  const addRequestMutation = useMutation({
    mutationFn: (url: string) => addAdminSongRequest(url),
    onSuccess: (res) => {
      setAddUrl('');
      notifications.show({ title: 'Song Added', message: res.message, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Add Song Failed',
        message: err instanceof Error ? err.message : 'Unable to add song.',
        color: 'ptbError',
      });
    },
  });

  const priorityMutation = useMutation({
    mutationFn: (songId: string) => moveSongRequestToNext(songId),
    onSuccess: invalidateState,
    onError: (err) => {
      notifications.show({
        title: 'Priority Update Failed',
        message: err instanceof Error ? err.message : 'Unable to move song to next.',
        color: 'ptbError',
      });
    },
  });

  const removeRequestMutation = useMutation({
    mutationFn: (songId: string) => removeAdminSongRequest(songId),
    onSuccess: invalidateState,
    onError: (err) => {
      notifications.show({
        title: 'Remove Failed',
        message: err instanceof Error ? err.message : 'Unable to remove song request.',
        color: 'ptbError',
      });
    },
  });

  const banMutation = useMutation({
    mutationFn: ({ song, removeFromQueue }: { song: Pick<SongItemDto, 'songId' | 'title'>; removeFromQueue: boolean }) =>
      banSong(song.songId, song.title, 'Banned from music UI', removeFromQueue),
    onSuccess: (banned) => {
      notifications.show({
        title: 'Song Banned',
        message: `Banned '${banned.title || banned.songId}'.`,
        color: 'ptbSuccess',
      });
      invalidateState();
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

  const stealCurrentMutation = useMutation({
    mutationFn: stealCurrentSong,
    onSuccess: (res) => {
      notifications.show({ title: 'Song Stolen', message: res.message, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Steal Failed',
        message: err instanceof Error ? err.message : 'Unable to add song to default playlist.',
        color: 'ptbError',
      });
    },
  });

  const stealSongMutation = useMutation({
    mutationFn: (songId: string) => stealSongById(songId),
    onSuccess: (res) => {
      notifications.show({ title: 'Song Stolen', message: res.message, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Steal Failed',
        message: err instanceof Error ? err.message : 'Unable to add song to default playlist.',
        color: 'ptbError',
      });
    },
  });

  const cooldownCurrentMutation = useMutation({
    mutationFn: cooldownCurrentSong,
    onSuccess: (res) => {
      notifications.show({ title: 'Cooldown Added', message: res.message, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-cooldowns'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Cooldown Failed',
        message: err instanceof Error ? err.message : 'Unable to add song to cooldown.',
        color: 'ptbError',
      });
    },
  });

  const cooldownSongMutation = useMutation({
    mutationFn: ({ songId, title }: { songId: string; title: string }) => cooldownSongById(songId, title),
    onSuccess: (res) => {
      notifications.show({ title: 'Cooldown Added', message: res.message, color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-cooldowns'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Cooldown Failed',
        message: err instanceof Error ? err.message : 'Unable to add song to cooldown.',
        color: 'ptbError',
      });
    },
  });

  const selectionMutation = useMutation({
    mutationFn: async ({ defaultId, additional }: { defaultId: string | null; additional: string[] }) => {
      await setMusicPlaylistSelection(defaultId, additional);
      await queryClient.refetchQueries({ queryKey: ['music-manager-state'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Playlist Selection Failed',
        message: err instanceof Error ? err.message : 'Unable to update playlist selection.',
        color: 'ptbError',
      });
    },
  });

  const refreshUnplayedMutation = useMutation({
    mutationFn: refreshUnplayedSongs,
    onSuccess: () => {
      notifications.show({ title: 'Refreshed', message: 'Refreshed unplayed songs.', color: 'ptbInfo' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Refresh Failed',
        message: err instanceof Error ? err.message : 'Unable to refresh unplayed songs.',
        color: 'ptbError',
      });
    },
  });

  const createPlaylistMutation = useMutation({
    mutationFn: (name: string) => createMusicPlaylist(name),
    onSuccess: (res) => {
      setNewPlaylistOpen(false);
      setNewPlaylistName('');
      notifications.show({ title: 'Playlist Created', message: res.message, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Create Failed',
        message: err instanceof Error ? err.message : 'Unable to create playlist.',
        color: 'ptbError',
      });
    },
  });

  const importPlaylistMutation = useMutation({
    mutationFn: ({ name, url }: { name: string; url: string }) => importYouTubePlaylist(name, url),
    onSuccess: (res) => {
      setImportOpen(false);
      setImportName('');
      setImportUrl('');
      notifications.show({ title: 'Playlist Imported', message: res.message, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Import Failed',
        message: err instanceof Error ? err.message : 'Failed to import YouTube playlist.',
        color: 'ptbError',
      });
    },
  });

  const deletePlaylistMutation = useMutation({
    mutationFn: (playlistId: string) => deleteMusicPlaylist(playlistId),
    onSuccess: () => {
      setConfirmDeletePl(null);
      notifications.show({ title: 'Playlist Deleted', message: 'Playlist removed.', color: 'ptbInfo' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Delete Failed',
        message: err instanceof Error ? err.message : 'Unable to delete playlist.',
        color: 'ptbError',
      });
    },
  });

  const queueSongMutation = useMutation({
    mutationFn: (songId: string) => queuePlaylistSong(songId),
    onMutate: (songId) => {
      setPendingQueueSongIds((prev) => (prev.includes(songId) ? prev : [...prev, songId]));
    },
    onSuccess: (res) => {
      notifications.show({ title: 'Queued', message: res.message, color: 'ptbSuccess' });
      invalidateState();
    },
    onError: (err) => {
      notifications.show({
        title: 'Queue Failed',
        message: err instanceof Error ? err.message : 'Unable to queue song.',
        color: 'ptbError',
      });
    },
    onSettled: (_data, _error, songId) => {
      setPendingQueueSongIds((prev) => prev.filter((id) => id !== songId));
    },
  });

  const requestQueueSong = (songId: string) => {
    if (pendingQueueSongIds.includes(songId)) return;
    queueSongMutation.mutate(songId);
  };

  const rawActiveSongs = stateQuery.data?.currentPlaylist?.songs;
  const activeSongs = useMemo(() => rawActiveSongs ?? [], [rawActiveSongs]);
  const filteredPlaylistSongs = useMemo(() => {
    const term = debouncedSearch.trim().toLowerCase();
    if (!term) return activeSongs;
    return activeSongs.filter(
      (s) => s.title.toLowerCase().includes(term) || s.songId.toLowerCase().includes(term)
    );
  }, [activeSongs, debouncedSearch]);

  const totalPlaylistPages = Math.max(1, Math.ceil(filteredPlaylistSongs.length / playlistPageSize));
  const safePlaylistPage = Math.min(playlistPage, totalPlaylistPages);
  const pagedPlaylistSongs = useMemo(() => {
    const start = (safePlaylistPage - 1) * playlistPageSize;
    return filteredPlaylistSongs.slice(start, start + playlistPageSize);
  }, [filteredPlaylistSongs, safePlaylistPage, playlistPageSize]);

  if (stateQuery.isLoading) {
    return (
      <Stack gap="md">
        <Skeleton height={180} />
        <Skeleton height={240} />
      </Stack>
    );
  }

  if (stateQuery.isError || !stateQuery.data) {
    return (
      <Alert color="ptbError" icon={<AlertCircle size={16} />} title="Could not load music state">
        {stateQuery.error instanceof Error ? stateQuery.error.message : 'Unexpected error'}
      </Alert>
    );
  }

  const data = stateQuery.data;
  const currentSong = data.currentSong;

  const nowPlayingCard = (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group gap="xs" align="center">
          <Play size={16} color="var(--ptb-success)" />
          <Title order={5}>Now Playing</Title>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {currentSong ? (
          <Stack gap="xs">
            <Anchor href={`https://youtu.be/${currentSong.songId}`} target="_blank" rel="noreferrer" fw={600}>
              {currentSong.title}
            </Anchor>
            <Group gap="xs" wrap="wrap">
              <Badge size="xs" variant="light">
                {currentSong.duration}
              </Badge>
              {currentSong.requestedBy && (
                <Badge size="xs" variant="outline" color="ptbInfo">
                  Requested by {currentSong.requestedBy}
                </Badge>
              )}
            </Group>
            <Group gap="xs" wrap="wrap" pt={4}>
              {data.isCurrentSongInBackupPlaylist ? (
                <Button size="compact-xs" variant="light" disabled leftSection={<Check size={12} />}>
                  Already in Playlist
                </Button>
              ) : (
                <Button
                  size="compact-xs"
                  color="ptbSuccess"
                  leftSection={<Heart size={12} />}
                  loading={stealCurrentMutation.isPending}
                  onClick={() => stealCurrentMutation.mutate()}
                >
                  Steal Song
                </Button>
              )}
              <Button
                size="compact-xs"
                variant="outline"
                color="ptbWarning"
                leftSection={<Clock size={12} />}
                loading={cooldownCurrentMutation.isPending}
                onClick={() => cooldownCurrentMutation.mutate()}
              >
                Add to Cooldown
              </Button>
              <Button
                size="compact-xs"
                variant="outline"
                color="ptbError"
                leftSection={<Ban size={12} />}
                loading={banMutation.isPending}
                onClick={() => banMutation.mutate({ song: currentSong, removeFromQueue: false })}
              >
                Ban Song
              </Button>
            </Group>
          </Stack>
        ) : (
          <Text size="sm" c="dimmed">
            No song currently playing.
          </Text>
        )}
      </Stack>
    </Card>
  );

  const addSongCard = (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="xs">
        <Group gap="xs" align="center">
          <Plus size={16} color="var(--ptb-primary)" />
          <Title order={5}>Add Song</Title>
        </Group>
        <TextInput
          size="xs"
          label="Song URL"
          placeholder="YouTube URL or video ID"
          leftSection={<LinkIcon size={14} />}
          value={addUrl}
          onChange={(e) => setAddUrl(e.currentTarget.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && addUrl.trim() && !addRequestMutation.isPending) {
              addRequestMutation.mutate(addUrl.trim());
            }
          }}
        />
        <Button
          size="xs"
          fullWidth
          leftSection={<Plus size={14} />}
          loading={addRequestMutation.isPending}
          disabled={!addUrl.trim() || addRequestMutation.isPending}
          onClick={() => {
            if (!addRequestMutation.isPending && addUrl.trim()) {
              addRequestMutation.mutate(addUrl.trim());
            }
          }}
        >
          Add Song Request
        </Button>
      </Stack>
    </Card>
  );

  const songRequestsCard = (
    <Card withBorder className="ptb-surface" padding="md" h="100%">
      <Stack gap="sm">
        <Group justify="space-between" align="center">
          <Group gap="xs" align="center">
            <ListMusic size={16} color="var(--ptb-primary)" />
            <Title order={5}>Song Requests</Title>
          </Group>
          <Badge size="sm" variant="light" color="ptbInfo">
            {data.songRequests.length}
          </Badge>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {data.songRequests.length === 0 ? (
          <Alert variant="outline" color="ptbInfo" icon={<Music size={16} />}>
            No song requests in queue.
          </Alert>
        ) : (
          <Table.ScrollContainer minWidth={460}>
            <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Title</Table.Th>
                  <Table.Th>Length</Table.Th>
                  <Table.Th>Requested By</Table.Th>
                  <Table.Th ta="right">Actions</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.songRequests.map((song, idx) => (
                  <Table.Tr key={`${song.songId}-${idx}`}>
                    <Table.Td>
                      <Anchor href={`https://youtu.be/${song.songId}`} target="_blank" rel="noreferrer" size="xs">
                        {song.title}
                      </Anchor>
                    </Table.Td>
                    <Table.Td>
                      <Text size="xs">{song.duration}</Text>
                    </Table.Td>
                    <Table.Td>
                      <Text size="xs">{song.requestedBy ?? '-'}</Text>
                    </Table.Td>
                    <Table.Td>
                      <Group gap={4} justify="flex-end" wrap="nowrap">
                        <Tooltip label="Move to Next">
                          <ActionIcon
                            size="sm"
                            variant="subtle"
                            color="ptbWarning"
                            onClick={() => priorityMutation.mutate(song.songId)}
                            aria-label={`Move ${song.title} next`}
                          >
                            <ArrowUp size={14} />
                          </ActionIcon>
                        </Tooltip>
                        <Tooltip label="Ban & Remove">
                          <ActionIcon
                            size="sm"
                            variant="subtle"
                            color="ptbError"
                            onClick={() => banMutation.mutate({ song, removeFromQueue: true })}
                            aria-label={`Ban ${song.title}`}
                          >
                            <Ban size={14} />
                          </ActionIcon>
                        </Tooltip>
                        <Tooltip label="Remove from Queue">
                          <ActionIcon
                            size="sm"
                            variant="subtle"
                            color="ptbError"
                            onClick={() => removeRequestMutation.mutate(song.songId)}
                            aria-label={`Remove ${song.title}`}
                          >
                            <Trash2 size={14} />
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
  );

  return (
    <Stack gap="md">
      <Grid gap="md">
        {playerSlot ? (
          <>
            <Grid.Col span={{ base: 12, md: 4 }}>{nowPlayingCard}</Grid.Col>
            <Grid.Col span={{ base: 12, md: 8 }}>{playerSlot}</Grid.Col>
            <Grid.Col span={{ base: 12, md: 4 }}>{addSongCard}</Grid.Col>
            <Grid.Col span={{ base: 12, md: 8 }}>{songRequestsCard}</Grid.Col>
          </>
        ) : (
          <>
            <Grid.Col span={{ base: 12, md: 4 }}>
              <Stack gap="md">
                {nowPlayingCard}
                {addSongCard}
              </Stack>
            </Grid.Col>
            <Grid.Col span={{ base: 12, md: 8 }}>{songRequestsCard}</Grid.Col>
          </>
        )}
      </Grid>

      <Card withBorder className="ptb-surface" padding="md">
        <Stack gap="sm">
          <Group justify="space-between" align="center">
            <Group gap="xs" align="center">
              <History size={16} color="var(--ptb-warning)" />
              <Title order={5}>Recently Played Songs</Title>
            </Group>
            <Badge size="sm" variant="light" color="ptbInfo">
              {data.recentlyPlayed.length}
            </Badge>
          </Group>
          <Divider color="var(--ptb-divider)" />
          {data.recentlyPlayed.length === 0 ? (
            <Alert variant="outline" color="ptbInfo" icon={<History size={16} />}>
              No recently played songs yet.
            </Alert>
          ) : (
            <Table.ScrollContainer minWidth={560}>
              <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Title</Table.Th>
                    <Table.Th>Requested By</Table.Th>
                    <Table.Th>Length</Table.Th>
                    <Table.Th ta="right">Actions</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.recentlyPlayed.map((song, idx) => (
                    <Table.Tr key={`${song.songId}-${idx}`}>
                      <Table.Td>
                        <Anchor href={`https://youtu.be/${song.songId}`} target="_blank" rel="noreferrer" size="xs">
                          {song.title}
                        </Anchor>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{song.requestedBy ?? '-'}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Text size="xs">{song.duration}</Text>
                      </Table.Td>
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Add to Queue">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbPrimary"
                              disabled={pendingQueueSongIds.includes(song.songId)}
                              loading={pendingQueueSongIds.includes(song.songId)}
                              onClick={() => requestQueueSong(song.songId)}
                              aria-label={`Queue ${song.title}`}
                            >
                              <ListPlus size={14} />
                            </ActionIcon>
                          </Tooltip>
                          {song.isInBackupPlaylist ? (
                            <Tooltip label="Already in Default Playlist">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                disabled
                                aria-label={`${song.title} already in default playlist`}
                              >
                                <Check size={14} />
                              </ActionIcon>
                            </Tooltip>
                          ) : (
                            <Tooltip label="Steal Song to Default Playlist">
                              <ActionIcon
                                size="sm"
                                variant="subtle"
                                color="ptbSuccess"
                                onClick={() => stealSongMutation.mutate(song.songId)}
                                aria-label={`Steal ${song.title}`}
                              >
                                <Heart size={14} />
                              </ActionIcon>
                            </Tooltip>
                          )}
                          <Tooltip label="Add to Cooldown">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbWarning"
                              onClick={() => cooldownSongMutation.mutate({ songId: song.songId, title: song.title })}
                              aria-label={`Cooldown ${song.title}`}
                            >
                              <Clock size={14} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Ban Song">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbError"
                              onClick={() => banMutation.mutate({ song, removeFromQueue: false })}
                              aria-label={`Ban ${song.title}`}
                            >
                              <Ban size={14} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Remove from Playlist(s)">
                            <ActionIcon
                              size="sm"
                              variant="subtle"
                              color="ptbError"
                              onClick={() => setRemoveTarget({ song, allowActiveFallback: false })}
                              aria-label={`Remove ${song.title} from playlists`}
                            >
                              <ListX size={14} />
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

      <Grid gap="md">
        <Grid.Col span={{ base: 12, md: 4 }}>
          <Stack gap="sm">
            {allowPlaylistManagement && (
              <Group grow gap="xs">
                <Button
                  size="xs"
                  color="ptbError"
                  leftSection={<Download size={14} />}
                  onClick={() => setImportOpen(true)}
                >
                  Import YouTube
                </Button>
                <Button size="xs" leftSection={<Plus size={14} />} onClick={() => setNewPlaylistOpen(true)}>
                  New Playlist
                </Button>
              </Group>
            )}

            <Card withBorder className="ptb-surface" padding="md">
              <Stack gap="sm">
                <Group justify="space-between" align="center">
                  <Group gap="xs" align="center">
                    <ListMusic size={16} color="var(--ptb-warning)" />
                    <Title order={5}>Available Playlists</Title>
                  </Group>
                  <Group gap="xs" align="center">
                    <Tooltip label="Refresh unplayed songs">
                      <ActionIcon
                        size="sm"
                        variant="subtle"
                        loading={refreshUnplayedMutation.isPending}
                        onClick={() => refreshUnplayedMutation.mutate()}
                        aria-label="Refresh unplayed songs"
                      >
                        <RefreshCw size={14} />
                      </ActionIcon>
                    </Tooltip>
                    <Badge size="sm" variant="light" color="ptbInfo">
                      {data.playlists.length}
                    </Badge>
                  </Group>
                </Group>
                <Divider color="var(--ptb-divider)" />

                {data.playlists.length === 0 ? (
                  <Text size="sm" c="dimmed">
                    No playlists found.
                  </Text>
                ) : (
                  <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                    <Table.Thead>
                      <Table.Tr>
                        <Table.Th>Playlist Name</Table.Th>
                        <Table.Th ta="right">Actions</Table.Th>
                      </Table.Tr>
                    </Table.Thead>
                    <Table.Tbody>
                      {data.playlists.map((pl) => {
                        const isDefault = data.defaultPlaylistId === pl.id;
                        const isAdditional = data.additionalPlaylistIds.includes(pl.id);
                        return (
                          <Table.Tr key={pl.id}>
                            <Table.Td>
                              <Stack gap={0}>
                                <Text size="xs" fw={isDefault ? 700 : 500} truncate>
                                  {pl.name}
                                </Text>
                                <Text size="10px" c="dimmed">
                                  {pl.songCount} {pl.songCount === 1 ? 'song' : 'songs'}
                                </Text>
                              </Stack>
                            </Table.Td>
                            <Table.Td>
                              <Group gap={4} justify="flex-end" wrap="nowrap">
                                <Tooltip label={isDefault ? 'Default Playlist' : 'Set as Default Playlist'}>
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color={isDefault ? 'ptbWarning' : 'gray'}
                                    disabled={isDefault || selectionMutation.isPending}
                                    onClick={() =>
                                      selectionMutation.mutate({
                                        defaultId: pl.id,
                                        additional: data.additionalPlaylistIds.filter((x) => x !== pl.id),
                                      })
                                    }
                                    aria-label={isDefault ? `${pl.name} is default` : `Set ${pl.name} as default`}
                                  >
                                    <Star size={14} fill={isDefault ? 'currentColor' : 'none'} />
                                  </ActionIcon>
                                </Tooltip>

                                {isDefault ? (
                                  <Tooltip label="Default Playlist (included)">
                                    <ActionIcon
                                      size="sm"
                                      variant="subtle"
                                      color="ptbSuccess"
                                      disabled
                                      aria-label={`${pl.name} included as default`}
                                    >
                                      <Check size={14} />
                                    </ActionIcon>
                                  </Tooltip>
                                ) : (
                                  <Tooltip label={isAdditional ? 'Remove from Additional' : 'Add to Additional'}>
                                    <Checkbox
                                      size="xs"
                                      checked={isAdditional}
                                      disabled={selectionMutation.isPending}
                                      onChange={(e) => {
                                        if (!data.defaultPlaylistId) {
                                          notifications.show({
                                            title: 'Select Default First',
                                            message: 'Set a default playlist before enabling additional playlists.',
                                            color: 'ptbWarning',
                                          });
                                          return;
                                        }
                                        const checked = e.currentTarget.checked;
                                        const nextAdd = checked
                                          ? [...data.additionalPlaylistIds, pl.id]
                                          : data.additionalPlaylistIds.filter((x) => x !== pl.id);
                                        selectionMutation.mutate({
                                          defaultId: data.defaultPlaylistId,
                                          additional: nextAdd,
                                        });
                                      }}
                                      aria-label={`Include ${pl.name}`}
                                    />
                                  </Tooltip>
                                )}

                                {allowPlaylistManagement && (
                                  <>
                                    <Tooltip label="View Playlist">
                                      <ActionIcon
                                        component={Link}
                                        to={`/viewplaylist/${pl.id}`}
                                        size="sm"
                                        variant="subtle"
                                        color="ptbInfo"
                                        aria-label={`View ${pl.name}`}
                                      >
                                        <Eye size={14} />
                                      </ActionIcon>
                                    </Tooltip>
                                    <Tooltip label="Delete Playlist">
                                      <ActionIcon
                                        size="sm"
                                        variant="subtle"
                                        color="ptbError"
                                        onClick={() => setConfirmDeletePl(pl)}
                                        aria-label={`Delete ${pl.name}`}
                                      >
                                        <Trash2 size={14} />
                                      </ActionIcon>
                                    </Tooltip>
                                  </>
                                )}
                              </Group>
                            </Table.Td>
                          </Table.Tr>
                        );
                      })}
                    </Table.Tbody>
                  </Table>
                )}
              </Stack>
            </Card>
          </Stack>
        </Grid.Col>

        <Grid.Col span={{ base: 12, md: 8 }}>
          <Card withBorder className="ptb-surface" padding="md">
            <Stack gap="sm">
              <Group justify="space-between" align="center" wrap="wrap" gap="xs">
                <Group gap="xs" align="center">
                  <Music size={16} color="var(--ptb-primary)" />
                  <Title order={5}>{data.currentPlaylist?.name ?? 'Active Playlist'}</Title>
                  <Badge size="sm" variant="light" color="ptbInfo">
                    {filteredPlaylistSongs.length}
                  </Badge>
                </Group>
                <TextInput
                  size="xs"
                  placeholder="Search songs..."
                  leftSection={<Search size={14} />}
                  value={playlistSearch}
                  onChange={(e) => {
                    setPlaylistSearch(e.currentTarget.value);
                    setPlaylistPage(1);
                  }}
                  w={{ base: '100%', sm: 240 }}
                />
              </Group>
              <Divider color="var(--ptb-divider)" />

              {filteredPlaylistSongs.length === 0 ? (
                <Text size="sm" c="dimmed">
                  {activeSongs.length === 0
                    ? 'No songs in active playlist.'
                    : 'No songs match your search.'}
                </Text>
              ) : (
                <>
                  <Table.ScrollContainer minWidth={480}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Title</Table.Th>
                          <Table.Th>Length</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {pagedPlaylistSongs.map((song, idx) => (
                          <Table.Tr key={`${song.songId}-${idx}`}>
                            <Table.Td>
                              <Anchor
                                href={`https://youtu.be/${song.songId}`}
                                target="_blank"
                                rel="noreferrer"
                                size="xs"
                              >
                                {song.title}
                              </Anchor>
                            </Table.Td>
                            <Table.Td>
                              <Text size="xs">{song.duration}</Text>
                            </Table.Td>
                            <Table.Td>
                              <Group gap={4} justify="flex-end" wrap="nowrap">
                                <Tooltip label="Add to Queue">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbPrimary"
                                    disabled={pendingQueueSongIds.includes(song.songId)}
                                    loading={pendingQueueSongIds.includes(song.songId)}
                                    onClick={() => requestQueueSong(song.songId)}
                                    aria-label={`Queue ${song.title}`}
                                  >
                                    <ListPlus size={14} />
                                  </ActionIcon>
                                </Tooltip>
                                <Tooltip label="Remove from Playlist(s)">
                                  <ActionIcon
                                    size="sm"
                                    variant="subtle"
                                    color="ptbError"
                                    onClick={() => setRemoveTarget({ song, allowActiveFallback: true })}
                                    aria-label={`Remove ${song.title}`}
                                  >
                                    <Trash2 size={14} />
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
                    page={safePlaylistPage}
                    pageSize={playlistPageSize}
                    totalCount={filteredPlaylistSongs.length}
                    onPageChange={setPlaylistPage}
                    onPageSizeChange={(next) => {
                      setPlaylistPageSize(next);
                      setPlaylistPage(1);
                    }}
                    compact
                  />
                </>
              )}
            </Stack>
          </Card>
        </Grid.Col>
      </Grid>

      <RemoveFromPlaylistsModal
        song={removeTarget?.song ?? null}
        allowActiveFallback={removeTarget?.allowActiveFallback ?? false}
        onClose={() => setRemoveTarget(null)}
        onRemoved={invalidateState}
      />

      <Modal opened={newPlaylistOpen} onClose={() => setNewPlaylistOpen(false)} title="Create New Playlist" centered>
        <Stack gap="md">
          <TextInput
            label="Playlist Name"
            value={newPlaylistName}
            onChange={(e) => setNewPlaylistName(e.currentTarget.value)}
          />
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setNewPlaylistOpen(false)}>
              Cancel
            </Button>
            <Button
              loading={createPlaylistMutation.isPending}
              disabled={!newPlaylistName.trim()}
              onClick={() => createPlaylistMutation.mutate(newPlaylistName.trim())}
            >
              Create
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal opened={importOpen} onClose={() => setImportOpen(false)} title="Import YouTube Playlist" centered>
        <Stack gap="md">
          <Autocomplete
            label="Playlist Name"
            placeholder="Pick an existing playlist or type a new name"
            data={data.playlists.map((p) => p.name)}
            value={importName}
            onChange={setImportName}
          />
          <TextInput
            label="YouTube Playlist URL"
            placeholder="https://www.youtube.com/playlist?list=..."
            value={importUrl}
            onChange={(e) => setImportUrl(e.currentTarget.value)}
          />
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setImportOpen(false)}>
              Cancel
            </Button>
            <Button
              color="ptbError"
              loading={importPlaylistMutation.isPending}
              disabled={!importName.trim() || !importUrl.trim()}
              onClick={() => importPlaylistMutation.mutate({ name: importName.trim(), url: importUrl.trim() })}
            >
              Import
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal
        opened={Boolean(confirmDeletePl)}
        onClose={() => setConfirmDeletePl(null)}
        title="Delete Playlist"
        centered
      >
        {confirmDeletePl && (
          <Stack gap="md">
            <Text size="sm">
              Are you sure you want to delete <strong>{confirmDeletePl.name}</strong>? This cannot be undone!
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmDeletePl(null)}>
                Cancel
              </Button>
              <Button
                color="ptbError"
                loading={deletePlaylistMutation.isPending}
                onClick={() => deletePlaylistMutation.mutate(confirmDeletePl.id)}
              >
                Delete
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Stack>
  );
}
