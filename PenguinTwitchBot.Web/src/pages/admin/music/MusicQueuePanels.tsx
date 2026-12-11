import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Checkbox,
  Divider,
  Group,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
  Tooltip,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import {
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
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import type {
  MusicManagerStateDto,
  MusicPlaylistSummaryDto,
  RecentlyPlayedSongDto,
  SongItemDto,
} from '../../../api/musicApi';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';

export type SongRef = Pick<SongItemDto, 'songId' | 'title'>;

interface NowPlayingCardProps {
  song: SongItemDto | null | undefined;
  inBackupPlaylist: boolean;
  stealPending: boolean;
  cooldownPending: boolean;
  banPending: boolean;
  onSteal: () => void;
  onCooldown: () => void;
  onBan: (song: SongRef) => void;
}

export function NowPlayingCard({
  song,
  inBackupPlaylist,
  stealPending,
  cooldownPending,
  banPending,
  onSteal,
  onCooldown,
  onBan,
}: NowPlayingCardProps) {
  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group gap="xs" align="center">
          <Play size={16} color="var(--ptb-success)" />
          <Title order={5}>Now Playing</Title>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {song ? (
          <Stack gap="xs">
            <Anchor href={`https://youtu.be/${song.songId}`} target="_blank" rel="noreferrer" fw={600}>
              {song.title}
            </Anchor>
            <Group gap="xs" wrap="wrap">
              <Badge size="xs" variant="light">
                {song.duration}
              </Badge>
              {song.requestedBy && (
                <Badge size="xs" variant="outline" color="ptbInfo">
                  Requested by {song.requestedBy}
                </Badge>
              )}
            </Group>
            <Group gap="xs" wrap="wrap" pt={4}>
              {inBackupPlaylist ? (
                <Button size="compact-xs" variant="light" disabled leftSection={<Check size={12} />}>
                  Already in Playlist
                </Button>
              ) : (
                <Button
                  size="compact-xs"
                  color="ptbSuccess"
                  leftSection={<Heart size={12} />}
                  loading={stealPending}
                  onClick={onSteal}
                >
                  Steal Song
                </Button>
              )}
              <Button
                size="compact-xs"
                variant="outline"
                color="ptbWarning"
                leftSection={<Clock size={12} />}
                loading={cooldownPending}
                onClick={onCooldown}
              >
                Add to Cooldown
              </Button>
              <Button
                size="compact-xs"
                variant="outline"
                color="ptbError"
                leftSection={<Ban size={12} />}
                loading={banPending}
                onClick={() => onBan(song)}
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
}

interface AddSongCardProps {
  value: string;
  pending: boolean;
  onChange: (value: string) => void;
  onSubmit: (url: string) => void;
}

export function AddSongCard({ value, pending, onChange, onSubmit }: AddSongCardProps) {
  return (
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
          value={value}
          onChange={(e) => onChange(e.currentTarget.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && value.trim() && !pending) {
              onSubmit(value.trim());
            }
          }}
        />
        <Button
          size="xs"
          fullWidth
          leftSection={<Plus size={14} />}
          loading={pending}
          disabled={!value.trim() || pending}
          onClick={() => {
            if (!pending && value.trim()) {
              onSubmit(value.trim());
            }
          }}
        >
          Add Song Request
        </Button>
      </Stack>
    </Card>
  );
}

interface SongRequestsCardProps {
  songs: SongItemDto[];
  onMoveNext: (songId: string) => void;
  onBan: (song: SongRef) => void;
  onRemove: (songId: string) => void;
}

export function SongRequestsCard({ songs, onMoveNext, onBan, onRemove }: SongRequestsCardProps) {
  return (
    <Card withBorder className="ptb-surface" padding="md" h="100%">
      <Stack gap="sm">
        <Group justify="space-between" align="center">
          <Group gap="xs" align="center">
            <ListMusic size={16} color="var(--ptb-primary)" />
            <Title order={5}>Song Requests</Title>
          </Group>
          <Badge size="sm" variant="light" color="ptbInfo">
            {songs.length}
          </Badge>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {songs.length === 0 ? (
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
                {songs.map((song, idx) => (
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
                            onClick={() => onMoveNext(song.songId)}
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
                            onClick={() => onBan(song)}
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
                            onClick={() => onRemove(song.songId)}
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
}

interface RecentlyPlayedCardProps {
  songs: RecentlyPlayedSongDto[];
  pendingQueueSongIds: string[];
  onQueue: (songId: string) => void;
  onSteal: (songId: string) => void;
  onCooldown: (song: SongRef) => void;
  onBan: (song: SongRef) => void;
  onRemoveFromPlaylists: (song: SongRef) => void;
}

export function RecentlyPlayedCard({
  songs,
  pendingQueueSongIds,
  onQueue,
  onSteal,
  onCooldown,
  onBan,
  onRemoveFromPlaylists,
}: RecentlyPlayedCardProps) {
  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" align="center">
          <Group gap="xs" align="center">
            <History size={16} color="var(--ptb-warning)" />
            <Title order={5}>Recently Played Songs</Title>
          </Group>
          <Badge size="sm" variant="light" color="ptbInfo">
            {songs.length}
          </Badge>
        </Group>
        <Divider color="var(--ptb-divider)" />
        {songs.length === 0 ? (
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
                {songs.map((song, idx) => (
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
                            onClick={() => onQueue(song.songId)}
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
                              onClick={() => onSteal(song.songId)}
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
                            onClick={() => onCooldown(song)}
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
                            onClick={() => onBan(song)}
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
                            onClick={() => onRemoveFromPlaylists(song)}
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
  );
}

interface PlaylistsPanelProps {
  data: MusicManagerStateDto;
  allowManagement: boolean;
  selectionPending: boolean;
  refreshPending: boolean;
  onImport: () => void;
  onCreate: () => void;
  onRefreshUnplayed: () => void;
  onSelectionChange: (selection: { defaultId: string; additional: string[] }) => void;
  onDelete: (playlist: MusicPlaylistSummaryDto) => void;
}

export function PlaylistsPanel({
  data,
  allowManagement,
  selectionPending,
  refreshPending,
  onImport,
  onCreate,
  onRefreshUnplayed,
  onSelectionChange,
  onDelete,
}: PlaylistsPanelProps) {
  return (
    <Stack gap="sm">
      {allowManagement && (
        <Group grow gap="xs">
          <Button
            size="xs"
            color="ptbError"
            leftSection={<Download size={14} />}
            onClick={onImport}
          >
            Import YouTube
          </Button>
          <Button size="xs" leftSection={<Plus size={14} />} onClick={onCreate}>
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
                  loading={refreshPending}
                  onClick={onRefreshUnplayed}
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
                              disabled={isDefault || selectionPending}
                              onClick={() =>
                                onSelectionChange({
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
                                disabled={selectionPending}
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
                                  onSelectionChange({
                                    defaultId: data.defaultPlaylistId,
                                    additional: nextAdd,
                                  });
                                }}
                                aria-label={`Include ${pl.name}`}
                              />
                            </Tooltip>
                          )}

                          {allowManagement && (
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
                                  onClick={() => onDelete(pl)}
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
  );
}

interface ActivePlaylistCardProps {
  playlistName: string | null | undefined;
  songs: SongItemDto[];
  pendingQueueSongIds: string[];
  onQueue: (songId: string) => void;
  onRemoveFromPlaylists: (song: SongRef) => void;
}

export function ActivePlaylistCard({
  playlistName,
  songs: activeSongs,
  pendingQueueSongIds,
  onQueue,
  onRemoveFromPlaylists,
}: ActivePlaylistCardProps) {
  const [playlistSearch, setPlaylistSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(playlistSearch, 250);
  const [playlistPage, setPlaylistPage] = useState(1);
  const [playlistPageSize, setPlaylistPageSize] = useState(25);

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

  return (
    <Card withBorder className="ptb-surface" padding="md">
      <Stack gap="sm">
        <Group justify="space-between" align="center" wrap="wrap" gap="xs">
          <Group gap="xs" align="center">
            <Music size={16} color="var(--ptb-primary)" />
            <Title order={5}>{playlistName ?? 'Active Playlist'}</Title>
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
                              onClick={() => onQueue(song.songId)}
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
                              onClick={() => onRemoveFromPlaylists(song)}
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
  );
}
