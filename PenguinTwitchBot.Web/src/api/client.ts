import type {
  AddSongCooldownResponseDto,
  AnnouncementsResponseDto,
  AppBootstrapDto,
  AudioCommandsResponseDto,
  BannedSongDto,
  EnterGiveawayResponseDto,
  FishingActionResultDto,
  FishingCatchRatesDto,
  FishingFishTopCatchesDto,
  FishingHelpResponseDto,
  FishingInventoryStateDto,
  FishingItemPreviewDto,
  FishingLeaderboardOverviewDto,
  FishingLoadoutDto,
  FishingShopStateDto,
  FishingStatusDto,
  FishingTournamentsResponseDto,
  GiveawayStateDto,
  LeaderboardEntriesResponseDto,
  LeaderboardsLayoutResponseDto,
  LeaderboardWidgetDto,
  LiveGameEmotesResponseDto,
  LiveGamesSnapshotDto,
  MusicActionMessageDto,
  MusicManagerStateDto,
  MusicPlaylistDetailDto,
  MusicPlaylistRefDto,
  NextSongIdDto,
  ProblemDetails,
  QuickSearchResponseDto,
  QuotesResponseDto,
  SongCooldownItemDto,
  SongCooldownSettingsDto,
  SongCooldownsStateDto,
  SongRequestsStateDto,
  SubscriberLeaderboardResponseDto,
  SyncEmotesResponseDto,
  ThemePreferenceDto,
  ThemesResponseDto,
  TopRequestedSongsResponseDto,
  ViewerCommandsResponseDto,
  ViewerFishingCastResultDto,
  ViewerGameActionResultDto,
} from './types';

export class ApiError extends Error {
  public readonly status: number;
  public readonly problem?: ProblemDetails;

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }
}

export async function apiFetch<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, {
    credentials: 'same-origin',
    cache: 'no-cache',
    ...init,
    headers: {
      Accept: 'application/json',
      ...(init?.body && !(init.body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
      ...init?.headers,
    },
  });

  if (!response.ok) {
    let problem: ProblemDetails | undefined;
    try {
      problem = (await response.json()) as ProblemDetails;
    } catch {
      // Non-JSON error body
    }
    throw new ApiError(
      response.status,
      problem?.detail || problem?.title || `Request failed with status ${response.status}`,
      problem
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function fetchThemes(signal?: AbortSignal): Promise<ThemesResponseDto> {
  return apiFetch<ThemesResponseDto>('/api/v1/themes', { signal });
}

export function updateThemePreference(pref: ThemePreferenceDto): Promise<ThemePreferenceDto> {
  return apiFetch<ThemePreferenceDto>('/api/v1/users/me/theme-preference', {
    method: 'PUT',
    body: JSON.stringify(pref),
  });
}

export function fetchAppBootstrap(signal?: AbortSignal): Promise<AppBootstrapDto> {
  return apiFetch<AppBootstrapDto>('/api/v1/app/bootstrap', { signal });
}

export function fetchAnnouncements(signal?: AbortSignal): Promise<AnnouncementsResponseDto> {
  return apiFetch<AnnouncementsResponseDto>('/api/v1/announcements', { signal });
}

export function dismissAnnouncement(revision: string): Promise<void> {
  return apiFetch<void>(`/api/v1/announcements/${encodeURIComponent(revision)}/dismiss`, {
    method: 'POST',
  });
}

export interface ViewerCommandsQuery {
  search?: string;
  category?: string;
  includeAliases?: boolean;
  page?: number;
  pageSize?: number;
}

export function fetchViewerCommands(
  query: ViewerCommandsQuery,
  signal?: AbortSignal
): Promise<ViewerCommandsResponseDto> {
  const params = new URLSearchParams();
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.category?.trim()) params.set('category', query.category.trim());
  if (query.includeAliases) params.set('includeAliases', 'true');
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  const qs = params.toString();
  return apiFetch<ViewerCommandsResponseDto>(`/api/v1/commands${qs ? `?${qs}` : ''}`, { signal });
}

export interface AudioCommandsQuery {
  search?: string;
  category?: string;
  page?: number;
  pageSize?: number;
}

export function fetchAudioCommands(
  query: AudioCommandsQuery,
  signal?: AbortSignal
): Promise<AudioCommandsResponseDto> {
  const params = new URLSearchParams();
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.category?.trim()) params.set('category', query.category.trim());
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  const qs = params.toString();
  return apiFetch<AudioCommandsResponseDto>(`/api/v1/audio-commands${qs ? `?${qs}` : ''}`, { signal });
}

export interface QuotesQuery {
  search?: string;
  page?: number;
  pageSize?: number;
}

export function fetchQuotes(query: QuotesQuery, signal?: AbortSignal): Promise<QuotesResponseDto> {
  const params = new URLSearchParams();
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  const qs = params.toString();
  return apiFetch<QuotesResponseDto>(`/api/v1/quotes${qs ? `?${qs}` : ''}`, { signal });
}

export function fetchLeaderboardsLayout(signal?: AbortSignal): Promise<LeaderboardsLayoutResponseDto> {
  return apiFetch<LeaderboardsLayoutResponseDto>('/api/v1/leaderboards/layout', { signal });
}

export function saveLeaderboardsLayout(
  widgets: LeaderboardWidgetDto[]
): Promise<LeaderboardsLayoutResponseDto> {
  return apiFetch<LeaderboardsLayoutResponseDto>('/api/v1/leaderboards/layout', {
    method: 'PUT',
    body: JSON.stringify({ widgets }),
  });
}

export function resetLeaderboardsLayout(): Promise<LeaderboardsLayoutResponseDto> {
  return apiFetch<LeaderboardsLayoutResponseDto>('/api/v1/leaderboards/layout/reset', {
    method: 'POST',
  });
}

export interface LeaderboardEntriesQuery {
  type: string;
  pointTypeId?: string | null;
  search?: string;
  page?: number;
  pageSize?: number;
}

export function fetchLeaderboardEntries(
  query: LeaderboardEntriesQuery,
  signal?: AbortSignal
): Promise<LeaderboardEntriesResponseDto> {
  const params = new URLSearchParams();
  params.set('type', query.type);
  if (query.pointTypeId) params.set('pointTypeId', query.pointTypeId);
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  return apiFetch<LeaderboardEntriesResponseDto>(`/api/v1/leaderboards/entries?${params.toString()}`, { signal });
}

export function fetchSubscriberLeaderboard(
  metric: 'total' | 'consecutive',
  limit = 10,
  signal?: AbortSignal
): Promise<SubscriberLeaderboardResponseDto> {
  const params = new URLSearchParams({ metric, limit: String(limit) });
  return apiFetch<SubscriberLeaderboardResponseDto>(`/api/v1/leaderboards/subscribers?${params.toString()}`, {
    signal,
  });
}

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

export function fetchGiveawayState(signal?: AbortSignal): Promise<GiveawayStateDto> {
  return apiFetch<GiveawayStateDto>('/api/v1/giveaway', { signal });
}

export function enterGiveaway(amount: number): Promise<EnterGiveawayResponseDto> {
  return apiFetch<EnterGiveawayResponseDto>('/api/v1/giveaway/entries', {
    method: 'POST',
    body: JSON.stringify({ amount }),
  });
}

export function claimGiveawayBonus(): Promise<void> {
  return apiFetch<void>('/api/v1/giveaway/bonus-claim', { method: 'POST' });
}

export function fetchLiveGamesSnapshot(signal?: AbortSignal): Promise<LiveGamesSnapshotDto> {
  return apiFetch<LiveGamesSnapshotDto>('/api/v1/live-games', { signal });
}

export function castFishingLine(): Promise<ViewerFishingCastResultDto> {
  return apiFetch<ViewerFishingCastResultDto>('/api/v1/live-games/fishing/cast', { method: 'POST' });
}

export function joinDropGame(gameType: string, inputParam?: string): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>(
    `/api/v1/live-games/drop-games/${encodeURIComponent(gameType)}/join`,
    {
      method: 'POST',
      body: JSON.stringify({ inputParam: inputParam?.trim() || null }),
    }
  );
}

export function enterRaffle(raffleKey: string): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>(
    `/api/v1/live-games/raffles/${encodeURIComponent(raffleKey)}/enter`,
    { method: 'POST' }
  );
}

export function joinStarship(): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>('/api/v1/live-games/starship/join', { method: 'POST' });
}

export function voteStarship(choiceId: string, confirmRisk = false): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>('/api/v1/live-games/starship/vote', {
    method: 'POST',
    body: JSON.stringify({ choiceId, confirmRisk }),
  });
}

export function fetchLiveGameEmotes(
  search?: string,
  limit = 100,
  signal?: AbortSignal
): Promise<LiveGameEmotesResponseDto> {
  const params = new URLSearchParams({ limit: String(limit) });
  if (search?.trim()) params.set('search', search.trim());
  return apiFetch<LiveGameEmotesResponseDto>(`/api/v1/live-games/emotes?${params.toString()}`, { signal });
}

export function syncLiveGameEmotes(): Promise<SyncEmotesResponseDto> {
  return apiFetch<SyncEmotesResponseDto>('/api/v1/live-games/emotes/sync', { method: 'POST' });
}

export function fetchFishingStatus(signal?: AbortSignal): Promise<FishingStatusDto> {
  return apiFetch<FishingStatusDto>('/api/v1/fishing/status', { signal });
}

export function fetchFishingLeaderboard(
  personalRecent = false,
  fishTypeId?: string,
  signal?: AbortSignal
): Promise<FishingLeaderboardOverviewDto> {
  const params = new URLSearchParams({ personalRecent: String(personalRecent) });
  if (fishTypeId) params.set('fishTypeId', fishTypeId);
  return apiFetch<FishingLeaderboardOverviewDto>(`/api/v1/fishing/leaderboard?${params.toString()}`, { signal });
}

export function fetchFishingFishTopCatches(
  fishTypeId: string,
  signal?: AbortSignal
): Promise<FishingFishTopCatchesDto> {
  return apiFetch<FishingFishTopCatchesDto>(
    `/api/v1/fishing/leaderboard/fish/${encodeURIComponent(fishTypeId)}`,
    { signal }
  );
}

export function fetchFishingTournaments(signal?: AbortSignal): Promise<FishingTournamentsResponseDto> {
  return apiFetch<FishingTournamentsResponseDto>('/api/v1/fishing/tournaments', { signal });
}

export function fetchFishingHelp(signal?: AbortSignal): Promise<FishingHelpResponseDto> {
  return apiFetch<FishingHelpResponseDto>('/api/v1/fishing/help', { signal });
}

export function fetchFishingShop(signal?: AbortSignal): Promise<FishingShopStateDto> {
  return apiFetch<FishingShopStateDto>('/api/v1/fishing/shop', { signal });
}

export function purchaseFishingItem(
  shopItemId: string,
  quantity = 1,
  equipImmediately = false
): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/shop/${encodeURIComponent(shopItemId)}/purchase`,
    {
      method: 'POST',
      body: JSON.stringify({ quantity, equipImmediately }),
    }
  );
}

export function fetchFishingItemPreview(
  shopItemId: string,
  signal?: AbortSignal
): Promise<FishingItemPreviewDto> {
  return apiFetch<FishingItemPreviewDto>(
    `/api/v1/fishing/shop/${encodeURIComponent(shopItemId)}/preview`,
    { signal }
  );
}

export function fetchFishingInventory(signal?: AbortSignal): Promise<FishingInventoryStateDto> {
  return apiFetch<FishingInventoryStateDto>('/api/v1/fishing/inventory', { signal });
}

export function fetchFishingCatchRates(signal?: AbortSignal): Promise<FishingCatchRatesDto> {
  return apiFetch<FishingCatchRatesDto>('/api/v1/fishing/inventory/catch-rates', { signal });
}

export function equipFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/equip`,
    { method: 'POST' }
  );
}

export function unequipFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/unequip`,
    { method: 'POST' }
  );
}

export function sellFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/sell`,
    { method: 'POST' }
  );
}

export function repairFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/repair`,
    { method: 'POST' }
  );
}

export function repairAllFishingEquipped(): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>('/api/v1/fishing/inventory/repair-all', { method: 'POST' });
}

export function saveFishingLoadout(name: string): Promise<FishingLoadoutDto> {
  return apiFetch<FishingLoadoutDto>('/api/v1/fishing/loadouts', {
    method: 'POST',
    body: JSON.stringify({ name }),
  });
}

export function applyFishingLoadout(loadoutId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/loadouts/${encodeURIComponent(loadoutId)}/apply`,
    { method: 'POST' }
  );
}

export function deleteFishingLoadout(loadoutId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/fishing/loadouts/${encodeURIComponent(loadoutId)}`, {
    method: 'DELETE',
  });
}

export function fetchQuickSearch(query: string, signal?: AbortSignal): Promise<QuickSearchResponseDto> {
  const params = new URLSearchParams({ q: query });
  return apiFetch<QuickSearchResponseDto>(`/api/v1/quick-search?${params.toString()}`, { signal });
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
