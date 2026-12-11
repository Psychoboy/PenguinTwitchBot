import {
  Autocomplete,
  Grid,
  Skeleton,
  Stack,
  TextInput,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type ReactNode } from 'react';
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

import { useYtHub } from '../../../realtime/useYtHub';
import { RemoveFromPlaylistsModal } from './RemoveFromPlaylistsModal';
import { ConfirmDialog } from '../../../components/ConfirmDialog';
import { EditorModal } from '../../../components/EditorModal';
import { QueryErrorAlert } from '../../../components/QueryErrorAlert';
import {
  ActivePlaylistCard,
  AddSongCard,
  NowPlayingCard,
  PlaylistsPanel,
  RecentlyPlayedCard,
  SongRequestsCard,
  type SongRef,
} from './MusicQueuePanels';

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
      <QueryErrorAlert
        title="Could not load music state"
        error={stateQuery.error}
        onRetry={() => void stateQuery.refetch()}
      />
    );
  }

  const data = stateQuery.data;
  const banSongRef = (song: SongRef, removeFromQueue: boolean) => banMutation.mutate({ song, removeFromQueue });

  const nowPlayingCard = (
    <NowPlayingCard
      song={data.currentSong}
      inBackupPlaylist={data.isCurrentSongInBackupPlaylist}
      stealPending={stealCurrentMutation.isPending}
      cooldownPending={cooldownCurrentMutation.isPending}
      banPending={banMutation.isPending}
      onSteal={() => stealCurrentMutation.mutate()}
      onCooldown={() => cooldownCurrentMutation.mutate()}
      onBan={(song) => banSongRef(song, false)}
    />
  );

  const addSongCard = (
    <AddSongCard
      value={addUrl}
      pending={addRequestMutation.isPending}
      onChange={setAddUrl}
      onSubmit={(url) => addRequestMutation.mutate(url)}
    />
  );

  const songRequestsCard = (
    <SongRequestsCard
      songs={data.songRequests}
      onMoveNext={(songId) => priorityMutation.mutate(songId)}
      onBan={(song) => banSongRef(song, true)}
      onRemove={(songId) => removeRequestMutation.mutate(songId)}
    />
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

      <RecentlyPlayedCard
        songs={data.recentlyPlayed}
        pendingQueueSongIds={pendingQueueSongIds}
        onQueue={requestQueueSong}
        onSteal={(songId) => stealSongMutation.mutate(songId)}
        onCooldown={(song) => cooldownSongMutation.mutate({ songId: song.songId, title: song.title })}
        onBan={(song) => banSongRef(song, false)}
        onRemoveFromPlaylists={(song) => setRemoveTarget({ song, allowActiveFallback: false })}
      />

      <Grid gap="md">
        <Grid.Col span={{ base: 12, md: 4 }}>
          <PlaylistsPanel
            data={data}
            allowManagement={allowPlaylistManagement}
            selectionPending={selectionMutation.isPending}
            refreshPending={refreshUnplayedMutation.isPending}
            onImport={() => setImportOpen(true)}
            onCreate={() => setNewPlaylistOpen(true)}
            onRefreshUnplayed={() => refreshUnplayedMutation.mutate()}
            onSelectionChange={(selection) => selectionMutation.mutate(selection)}
            onDelete={setConfirmDeletePl}
          />
        </Grid.Col>

        <Grid.Col span={{ base: 12, md: 8 }}>
          <ActivePlaylistCard
            playlistName={data.currentPlaylist?.name}
            songs={data.currentPlaylist?.songs ?? []}
            pendingQueueSongIds={pendingQueueSongIds}
            onQueue={requestQueueSong}
            onRemoveFromPlaylists={(song) => setRemoveTarget({ song, allowActiveFallback: true })}
          />
        </Grid.Col>
      </Grid>

      <RemoveFromPlaylistsModal
        song={removeTarget?.song ?? null}
        allowActiveFallback={removeTarget?.allowActiveFallback ?? false}
        onClose={() => setRemoveTarget(null)}
        onRemoved={invalidateState}
      />

      <EditorModal
        opened={newPlaylistOpen}
        title="Create New Playlist"
        size="md"
        pending={createPlaylistMutation.isPending}
        submitLabel="Create"
        validationError={!newPlaylistName.trim() ? 'A playlist name is required.' : null}
        onClose={() => setNewPlaylistOpen(false)}
        onSubmit={() => createPlaylistMutation.mutate(newPlaylistName.trim())}
      >
        <Stack gap="md">
          <TextInput
            label="Playlist Name"
            value={newPlaylistName}
            onChange={(e) => setNewPlaylistName(e.currentTarget.value)}
          />
        </Stack>
      </EditorModal>

      <EditorModal
        opened={importOpen}
        title="Import YouTube Playlist"
        size="md"
        pending={importPlaylistMutation.isPending}
        submitLabel="Import"
        validationError={!importName.trim() || !importUrl.trim() ? 'A playlist name and URL are required.' : null}
        onClose={() => setImportOpen(false)}
        onSubmit={() => importPlaylistMutation.mutate({ name: importName.trim(), url: importUrl.trim() })}
      >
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
        </Stack>
      </EditorModal>

      <ConfirmDialog
        opened={Boolean(confirmDeletePl)}
        title="Delete Playlist"
        message={<>Are you sure you want to delete <strong>{confirmDeletePl?.name}</strong>? This cannot be undone!</>}
        confirmLabel="Delete"
        pending={deletePlaylistMutation.isPending}
        onConfirm={() => confirmDeletePl && deletePlaylistMutation.mutate(confirmDeletePl.id)}
        onClose={() => setConfirmDeletePl(null)}
      />
    </Stack>
  );
}
