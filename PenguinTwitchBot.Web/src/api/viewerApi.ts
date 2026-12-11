import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type ViewerCommandDto = ApiSchema<'ViewerCommandDto'>;

export type ViewerCommandsResponseDto = ApiSchema<'ViewerCommandsResponseDto'>;

export type AudioCommandDto = ApiSchema<'AudioCommandDto'>;

export type AudioCommandsResponseDto = ApiSchema<'AudioCommandsResponseDto'>;

export type QuoteDto = ApiSchema<'QuoteDto'>;

export type QuotesResponseDto = ApiSchema<'QuotesResponseDto'>;

export type LeaderboardPointTypeDto = ApiSchema<'LeaderboardPointTypeDto'>;

export type LeaderboardWidgetDto = ApiSchema<'LeaderboardWidgetDto'>;

export type LeaderboardWidgetDefinitionDto = ApiSchema<'LeaderboardWidgetDefinitionDto'>;

export type LeaderboardsLayoutResponseDto = ApiSchema<'LeaderboardsLayoutResponseDto'>;

export type LeaderboardEntryDto = ApiSchema<'LeaderboardEntryDto'>;

export type LeaderboardEntriesResponseDto = ApiSchema<'LeaderboardEntriesResponseDto'>;

export type SubscriberLeaderboardEntryDto = ApiSchema<'SubscriberLeaderboardEntryDto'>;

export type SubscriberLeaderboardResponseDto = ApiSchema<'SubscriberLeaderboardResponseDto'>;

export type GiveawayBonusDto = ApiSchema<'GiveawayBonusDto'>;

export type GiveawayViewerEntryDto = ApiSchema<'GiveawayViewerEntryDto'>;

export type GiveawayStateDto = ApiSchema<'GiveawayStateDto'>;

export type EnterGiveawayResponseDto = ApiSchema<'EnterGiveawayResponseDto'>;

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
