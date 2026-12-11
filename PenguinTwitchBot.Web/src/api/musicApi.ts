import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type SongItemDto = ApiSchema<'SongItemDto'>;

export type SongRequestsStateDto = ApiSchema<'SongRequestsStateDto'>;

export type TopRequestedSongDto = ApiSchema<'TopRequestedSongDto'>;

export type TopRequestedSongsResponseDto = ApiSchema<'TopRequestedSongsResponseDto'>;

export type AddSongCooldownResponseDto = ApiSchema<'AddSongCooldownResponseDto'>;

export type MusicPlaylistSummaryDto = ApiSchema<'MusicPlaylistSummaryDto'>;

export type MusicPlaylistDetailDto = ApiSchema<'MusicPlaylistDetailDto'>;

export type RecentlyPlayedSongDto = ApiSchema<'RecentlyPlayedSongDto'>;

export type MusicPlaylistRefDto = ApiSchema<'MusicPlaylistRefDto'>;

export type MusicManagerStateDto = ApiSchema<'MusicManagerStateDto'>;

export type BannedSongDto = ApiSchema<'BannedSongDto'>;

export interface SongCooldownSettingsDto {
  enabled: boolean;
  cooldownMinutes: number;
  messageEnabled: boolean;
  message: string;
  exemptSkippedVetoed: boolean;
}

export type SongCooldownItemDto = ApiSchema<'SongCooldownItemDto'>;

export type SongCooldownsStateDto = ApiSchema<'SongCooldownsStateDto'>;

export type MusicActionMessageDto = ApiSchema<'MusicActionMessageDto'>;

export type NextSongIdDto = ApiSchema<'NextSongIdDto'>;

export function fetchSongRequestsState(signal?: AbortSignal): Promise<SongRequestsStateDto> {
  return apiFetch<SongRequestsStateDto>('/api/v1/song-requests', { signal });
}

export function fetchTopRequestedSongs(
  months: number,
  page: number,
  pageSize: number,
  signal?: AbortSignal
): Promise<TopRequestedSongsResponseDto> {
  const params = new URLSearchParams({
    months: String(months),
    page: String(page),
    pageSize: String(pageSize),
  });
  return apiFetch<TopRequestedSongsResponseDto>(`/api/v1/song-requests/top?${params.toString()}`, { signal });
}

export function addSongToCooldown(songId: string, title: string, source: string): Promise<AddSongCooldownResponseDto> {
  return apiFetch<AddSongCooldownResponseDto>('/api/v1/song-requests/cooldowns', {
    method: 'POST',
    body: JSON.stringify({ songId, title, source }),
  });
}

export function fetchMusicManagerState(signal?: AbortSignal): Promise<MusicManagerStateDto> {
  return apiFetch<MusicManagerStateDto>('/api/v1/music/state', { signal });
}

export function requestNextSongForPlayer(): Promise<NextSongIdDto> {
  return apiFetch<NextSongIdDto>('/api/v1/music/player/next', { method: 'POST' });
}

export function addAdminSongRequest(url: string): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/requests', {
    method: 'POST',
    body: JSON.stringify({ url }),
  });
}

export function moveSongRequestToNext(songId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/music/requests/${encodeURIComponent(songId)}/priority`, { method: 'POST' });
}

export function removeAdminSongRequest(songId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/music/requests/${encodeURIComponent(songId)}`, { method: 'DELETE' });
}

export function stealCurrentSong(): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/current/steal', { method: 'POST' });
}

export function cooldownCurrentSong(): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/current/cooldown', { method: 'POST' });
}

export function createMusicPlaylist(name: string): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/playlists', {
    method: 'POST',
    body: JSON.stringify({ name }),
  });
}

export function importYouTubePlaylist(name: string, url: string): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/playlists/import', {
    method: 'POST',
    body: JSON.stringify({ name, url }),
  });
}

export function fetchMusicPlaylist(playlistId: string, signal?: AbortSignal): Promise<MusicPlaylistDetailDto> {
  return apiFetch<MusicPlaylistDetailDto>(`/api/v1/music/playlists/${encodeURIComponent(playlistId)}`, { signal });
}

export function deleteMusicPlaylist(playlistId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/music/playlists/${encodeURIComponent(playlistId)}`, { method: 'DELETE' });
}

export function setMusicPlaylistSelection(
  defaultPlaylistId: string | null,
  additionalPlaylistIds: string[]
): Promise<void> {
  return apiFetch<void>('/api/v1/music/playlists/selection', {
    method: 'PUT',
    body: JSON.stringify({ defaultPlaylistId, additionalPlaylistIds }),
  });
}

export function refreshUnplayedSongs(): Promise<void> {
  return apiFetch<void>('/api/v1/music/playlists/refresh-unplayed', { method: 'POST' });
}

export function queuePlaylistSong(songId: string): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>(`/api/v1/music/songs/${encodeURIComponent(songId)}/queue`, {
    method: 'POST',
  });
}

export function removePlaylistSong(songId: string, playlistId?: string): Promise<void> {
  if (playlistId) {
    return apiFetch<void>(
      `/api/v1/music/playlists/${encodeURIComponent(playlistId)}/songs/${encodeURIComponent(songId)}`,
      { method: 'DELETE' }
    );
  }
  return apiFetch<void>(`/api/v1/music/songs/${encodeURIComponent(songId)}`, { method: 'DELETE' });
}

export function fetchPlaylistsForSong(songId: string, signal?: AbortSignal): Promise<MusicPlaylistRefDto[]> {
  return apiFetch<MusicPlaylistRefDto[]>(`/api/v1/music/songs/${encodeURIComponent(songId)}/playlists`, { signal });
}

export function stealSongById(songId: string): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/songs/steal', {
    method: 'POST',
    body: JSON.stringify({ songId }),
  });
}

export function cooldownSongById(songId: string, title?: string): Promise<MusicActionMessageDto> {
  return apiFetch<MusicActionMessageDto>('/api/v1/music/songs/cooldown', {
    method: 'POST',
    body: JSON.stringify({ songId, title }),
  });
}

export function fetchBannedSongs(signal?: AbortSignal): Promise<BannedSongDto[]> {
  return apiFetch<BannedSongDto[]>('/api/v1/music/banned', { signal });
}

export function banSong(
  songIdOrUrl: string,
  title?: string,
  reason?: string,
  removeFromRequests = false
): Promise<BannedSongDto> {
  return apiFetch<BannedSongDto>('/api/v1/music/banned', {
    method: 'POST',
    body: JSON.stringify({ songIdOrUrl, title, reason, removeFromRequests }),
  });
}

export function unbanSong(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/music/banned/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function fetchSongCooldowns(signal?: AbortSignal): Promise<SongCooldownsStateDto> {
  return apiFetch<SongCooldownsStateDto>('/api/v1/music/cooldowns', { signal });
}

export function saveSongCooldownSettings(settings: SongCooldownSettingsDto): Promise<void> {
  return apiFetch<void>('/api/v1/music/cooldowns/settings', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });
}

export function addManualSongCooldown(
  songIdOrUrl: string,
  title: string | undefined,
  durationMinutes: number
): Promise<SongCooldownItemDto> {
  return apiFetch<SongCooldownItemDto>('/api/v1/music/cooldowns', {
    method: 'POST',
    body: JSON.stringify({ songIdOrUrl, title, durationMinutes }),
  });
}

export function clearSongCooldown(songId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/music/cooldowns/${encodeURIComponent(songId)}`, { method: 'DELETE' });
}

export function clearAllSongCooldowns(): Promise<void> {
  return apiFetch<void>('/api/v1/music/cooldowns', { method: 'DELETE' });
}
