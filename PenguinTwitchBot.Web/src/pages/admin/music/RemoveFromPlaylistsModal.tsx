import { Alert, Button, Checkbox, Group, Loader, Modal, Stack, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery } from '@tanstack/react-query';
import { AlertTriangle } from 'lucide-react';
import { useState } from 'react';
import { fetchPlaylistsForSong, removePlaylistSong } from '../../../api/musicApi';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';

interface RemoveFromPlaylistsModalProps {
  song: { songId: string; title: string } | null;
  allowActiveFallback?: boolean;
  onClose: () => void;
  onRemoved: () => void;
}

export function RemoveFromPlaylistsModal({
  song,
  allowActiveFallback = false,
  onClose,
  onRemoved,
}: RemoveFromPlaylistsModalProps) {
  const [selectionState, setSelectionState] = useState<{ songId: string; ids: string[] } | null>(null);

  const playlistsQuery = useQuery({
    queryKey: ['music-song-playlists', song?.songId ?? ''],
    queryFn: ({ signal }) => fetchPlaylistsForSong(song!.songId, signal),
    enabled: Boolean(song),
    staleTime: 0,
  });

  const playlists = playlistsQuery.data ?? [];
  const selectedIds =
    song && selectionState?.songId === song.songId
      ? selectionState.ids
      : playlists.length === 1
        ? [playlists[0].id]
        : [];

  const updateSelectedIds = (nextIds: string[]) => {
    if (!song) return;
    setSelectionState({ songId: song.songId, ids: nextIds });
  };

  const removeMutation = useMutation({
    mutationFn: async () => {
      if (!song) return;
      if (playlists.length > 0) {
        for (const playlistId of selectedIds) {
          await removePlaylistSong(song.songId, playlistId);
        }
      } else if (allowActiveFallback) {
        await removePlaylistSong(song.songId);
      }
    },
    onSuccess: () => {
      const count = playlists.length > 0 ? selectedIds.length : 1;
      notifications.show({
        title: 'Song Removed',
        message:
          playlists.length > 0
            ? `Removed '${song?.title ?? ''}' from ${count} ${count === 1 ? 'playlist' : 'playlists'}.`
            : `Removed '${song?.title ?? ''}' from active playlist.`,
        color: 'ptbSuccess',
      });
      setSelectionState(null);
      onRemoved();
      onClose();
    },
    onError: (err) => {
      notifications.show({
        title: 'Remove Failed',
        message: err instanceof Error ? err.message : 'Unable to remove song from playlist.',
        color: 'ptbError',
      });
    },
  });

  const allSelected = playlists.length > 0 && selectedIds.length === playlists.length;

  const togglePlaylist = (id: string) => {
    const next = selectedIds.includes(id)
      ? selectedIds.filter((x) => x !== id)
      : [...selectedIds, id];
    updateSelectedIds(next);
  };

  const handleClose = () => {
    setSelectionState(null);
    onClose();
  };

  return (
    <Modal
      closeOnClickOutside={!removeMutation.isPending}
      closeOnEscape={!removeMutation.isPending}
      withCloseButton={!removeMutation.isPending} opened={Boolean(song)} onClose={handleClose} title="Remove Song from Playlist(s)" centered>
      {song && (
        <Stack gap="md">
          <Text size="sm">
            Song: <strong>{song.title}</strong>
          </Text>

          {playlistsQuery.isLoading ? (
            <Group justify="center" py="md">
              <Loader size="sm" />
              <Text size="sm" c="dimmed">
                Checking saved playlists...
              </Text>
            </Group>
          ) : playlistsQuery.isError && !playlistsQuery.data ? (
            <QueryErrorAlert title="Could not load playlists" error={playlistsQuery.error} onRetry={() => void playlistsQuery.refetch()} />
          ) : playlists.length > 0 ? (
            <>
              <Group justify="space-between" align="center">
                <Text size="xs" c="dimmed">
                  Select which playlists to remove this song from:
                </Text>
                {playlists.length > 1 && (
                  <Button
                    size="compact-xs"
                    variant="subtle"
                    onClick={() => updateSelectedIds(allSelected ? [] : playlists.map((p) => p.id))}
                  >
                    {allSelected ? 'Clear all' : 'Select all'}
                  </Button>
                )}
              </Group>

              <Stack gap="xs">
                {playlists.map((pl) => (
                  <Checkbox
                    key={pl.id}
                    label={pl.name}
                    checked={selectedIds.includes(pl.id)}
                    onChange={() => togglePlaylist(pl.id)}
                  />
                ))}
              </Stack>

              <Alert color="ptbWarning" variant="light" icon={<AlertTriangle size={16} />}>
                Deleting a song from a playlist cannot be undone.
              </Alert>

              <Group justify="flex-end">
                <Button disabled={removeMutation.isPending} variant="default" onClick={handleClose}>
                  Cancel
                </Button>
                <Button
                  color="ptbError"
                  loading={removeMutation.isPending}
                  disabled={selectedIds.length === 0}
                  onClick={() => removeMutation.mutate()}
                >
                  Remove Selected
                </Button>
              </Group>
            </>
          ) : allowActiveFallback ? (
            <>
              <Text size="sm" c="dimmed">
                This song is not in any saved playlists, but you can remove it from the current active list.
              </Text>
              <Group justify="flex-end">
                <Button disabled={removeMutation.isPending} variant="default" onClick={handleClose}>
                  Cancel
                </Button>
                <Button
                  color="ptbError"
                  loading={removeMutation.isPending}
                  onClick={() => removeMutation.mutate()}
                >
                  Remove
                </Button>
              </Group>
            </>
          ) : (
            <>
              <Text size="sm" c="dimmed">
                This song is not in any saved playlists.
              </Text>
              <Group justify="flex-end">
                <Button variant="default" onClick={handleClose}>
                  Close
                </Button>
              </Group>
            </>
          )}
        </Stack>
      )}
    </Modal>
  );
}
