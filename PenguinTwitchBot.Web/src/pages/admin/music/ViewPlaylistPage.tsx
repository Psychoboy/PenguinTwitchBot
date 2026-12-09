import {
  ActionIcon,
  Alert,
  Anchor,
  Badge,
  Button,
  Card,
  Container,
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
import { AlertCircle, ArrowLeft, ListMusic, Lock, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { fetchMusicPlaylist, removePlaylistSong } from '../../../api/client';
import type { SongItemDto } from '../../../api/types';
import { TablePaginationFooter } from '../../../components/TablePaginationFooter';
import { useAppBootstrap } from '../../../hooks/useAppBootstrap';

export function ViewPlaylistPage() {
  const { id } = useParams<{ id: string }>();
  const queryClient = useQueryClient();
  const { isEditorOrStreamer, isLoading: authLoading } = useAppBootstrap();
  const [search, setSearch] = useState('');
  const [debouncedSearch] = useDebouncedValue(search, 250);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [confirmRemoveSong, setConfirmRemoveSong] = useState<SongItemDto | null>(null);

  const query = useQuery({
    queryKey: ['music-playlist', id],
    queryFn: ({ signal }) => fetchMusicPlaylist(id!, signal),
    enabled: Boolean(id && isEditorOrStreamer),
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

  if (!authLoading && !isEditorOrStreamer) {
    return (
      <Container size="sm" py="xl">
        <Alert color="ptbWarning" icon={<Lock size={16} />} title="Access Restricted">
          Only Streamers and Editors can view and edit playlists.
        </Alert>
      </Container>
    );
  }

  return (
    <Container size="xl" py="sm">
      <Stack gap="md">
        <Group justify="space-between" align="center" wrap="wrap">
          <Group gap="xs">
            <ListMusic size={24} color="var(--ptb-primary)" />
            <Title order={2}>{query.data ? query.data.name : 'View Playlist'}</Title>
            {query.data && (
              <Badge size="sm" variant="light" color="ptbInfo">
                {filteredSongs.length} {filteredSongs.length === 1 ? 'song' : 'songs'}
              </Badge>
            )}
          </Group>
          <Button component={Link} to="/music" size="xs" variant="outline" leftSection={<ArrowLeft size={14} />}>
            Back to Music Manager
          </Button>
        </Group>

        <Card withBorder className="ptb-surface" padding="md">
          {query.isLoading ? (
            <Skeleton height={220} />
          ) : query.isError ? (
            <Alert color="ptbError" icon={<AlertCircle size={16} />}>
              {query.error instanceof Error ? query.error.message : 'Unable to load playlist.'}
            </Alert>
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

      <Modal
        opened={Boolean(confirmRemoveSong)}
        onClose={() => setConfirmRemoveSong(null)}
        title="Remove Song"
        centered
      >
        {confirmRemoveSong && (
          <Stack gap="md">
            <Text size="sm">
              Remove <strong>{confirmRemoveSong.title}</strong> from this playlist? Deleting cannot be undone.
            </Text>
            <Group justify="flex-end">
              <Button variant="default" onClick={() => setConfirmRemoveSong(null)}>
                Cancel
              </Button>
              <Button
                color="ptbError"
                loading={removeMutation.isPending}
                onClick={() => removeMutation.mutate(confirmRemoveSong.songId)}
              >
                Remove
              </Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </Container>
  );
}
