import {
  ActionIcon,
  Anchor,
  Badge,
  Card,
  Container,
  Group,
  Skeleton,
  Stack,
  Table,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ListMusic, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useParams } from 'react-router-dom';
import { fetchMusicPlaylist, removePlaylistSong, type SongItemDto } from '../../../api/musicApi';
import { AdminAccessGuard } from '../../../components/AdminAccessGuard';
import { PageHeader } from '../../../components/PageHeader';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

export function ViewPlaylistPage() {
  return (
    <AdminAccessGuard>
      <ViewPlaylistContent />
    </AdminAccessGuard>
  );
}

function ViewPlaylistContent() {
  const { id } = useParams<{ id: string }>();
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 250);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [confirmRemoveSong, setConfirmRemoveSong] = useState<SongItemDto | null>(null);

  const query = useQuery({
    queryKey: ['music-playlist', id],
    queryFn: ({ signal }) => fetchMusicPlaylist(id!, signal),
    enabled: Boolean(id),
  });

  const removeMutation = useMutation({
    mutationFn: (songId: string) => removePlaylistSong(songId, id),
    onSuccess: () => {
      setConfirmRemoveSong(null);
      notifications.show({ title: 'Removed', message: 'Song removed from playlist.', color: 'ptbSuccess' });
      void queryClient.invalidateQueries({ queryKey: ['music-playlist', id] });
      void queryClient.invalidateQueries({ queryKey: ['music-manager-state'] });
    },
    onError: (err) => {
      notifications.show({
        title: 'Remove Failed',
        message: err instanceof Error ? err.message : 'Unable to remove song.',
        color: 'ptbError',
      });
    },
  });

  const rawSongs = query.data?.songs;
  const songs = useMemo(() => rawSongs ?? [], [rawSongs]);
  const filteredSongs = useMemo(() => {
    const term = debouncedSearch.trim().toLowerCase();
    if (!term) return songs;
    return songs.filter(
      (s) => s.title.toLowerCase().includes(term) || s.songId.toLowerCase().includes(term)
    );
  }, [songs, debouncedSearch]);

  const totalPages = Math.max(1, Math.ceil(filteredSongs.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pagedSongs = useMemo(() => {
    const start = (safePage - 1) * pageSize;
    return filteredSongs.slice(start, start + pageSize);
  }, [filteredSongs, safePage, pageSize]);

  return (
    <Container fluid py="sm">
      <Stack gap="md">
        <PageHeader
          icon={ListMusic}
          title={query.data ? query.data.name : 'View Playlist'}
          helpTopic="playlists"
          back={{ to: '/music', label: 'Music Manager' }}
          badge={query.data && (
              <Badge size="sm" variant="light" color="ptbInfo">
                {filteredSongs.length} {filteredSongs.length === 1 ? 'song' : 'songs'}
              </Badge>
            )}
        />

        <Card withBorder className="ptb-surface" padding="md">
          {query.isLoading ? (
            <Skeleton height={220} />
          ) : query.isError && !query.data ? (
            <QueryErrorAlert title="Unable to load playlist" error={query.error} onRetry={() => void query.refetch()} />
          ) : !query.data || songs.length === 0 ? (
            <Text size="sm" c="dimmed">
              This playlist has no songs yet.
            </Text>
          ) : (
            <Stack gap="sm">
              <Group justify="flex-end">
                <TextInput
                  size="xs"
                  placeholder="Search songs..."
                  leftSection={<Search size={14} />}
                  value={search}
                  onChange={(e) => {
                    setSearch(e.currentTarget.value);
                    setPage(1);
                  }}
                  w={{ base: '100%', sm: 260 }}
                />
              </Group>

              {filteredSongs.length === 0 ? (
                <Text size="sm" c="dimmed">
                  No songs match your search.
                </Text>
              ) : (
                <>
                  <Table.ScrollContainer minWidth={560}>
                    <Table highlightOnHover striped verticalSpacing="xs" className="ptb-table">
                      <Table.Thead>
                        <Table.Tr>
                          <Table.Th>Title</Table.Th>
                          <Table.Th>Length</Table.Th>
                          <Table.Th>Song ID</Table.Th>
                          <Table.Th ta="right">Actions</Table.Th>
                        </Table.Tr>
                      </Table.Thead>
                      <Table.Tbody>
                        {pagedSongs.map((song, idx) => (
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
                              <Text size="xs" c="dimmed">
                                {song.songId}
                              </Text>
                            </Table.Td>
                            <Table.Td ta="right">
                              <Tooltip label="Remove from playlist">
                                <ActionIcon
                                  size="sm"
                                  variant="subtle"
                                  color="ptbError"
                                  onClick={() => setConfirmRemoveSong(song)}
                                  aria-label={`Remove ${song.title}`}
                                >
                                  <Trash2 size={14} />
                                </ActionIcon>
                              </Tooltip>
                            </Table.Td>
                          </Table.Tr>
                        ))}
                      </Table.Tbody>
                    </Table>
                  </Table.ScrollContainer>

                  <TablePaginationFooter
                    page={safePage}
                    pageSize={pageSize}
                    totalCount={filteredSongs.length}
                    onPageChange={setPage}
                    onPageSizeChange={(next) => {
                      setPageSize(next);
                      setPage(1);
                    }}
                    compact
                  />
                </>
              )}
            </Stack>
          )}
        </Card>
      </Stack>

      <ConfirmDialog
        opened={Boolean(confirmRemoveSong)}
        title="Remove Song"
        message={<>Remove <strong>{confirmRemoveSong?.title}</strong> from this playlist? Deleting cannot be undone.</>}
        confirmLabel="Remove"
        pending={removeMutation.isPending}
        onConfirm={() => confirmRemoveSong && removeMutation.mutate(confirmRemoveSong.songId)}
        onClose={() => setConfirmRemoveSong(null)}
      />
    </Container>
  );
}
