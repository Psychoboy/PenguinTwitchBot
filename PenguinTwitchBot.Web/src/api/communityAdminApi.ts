import { apiFetch } from './client';

export interface RaidHistoryRowDto {
  id: string | null;
  userId: string;
  name: string;
  displayName: string;
  totalIncomingRaids: number;
  totalIncomingRaidViewers: number;
  totalOutgoingRaids: number;
  totalOutgoingRaidViewers: number;
  isOnline: boolean;
  lastIncomingRaidUtc: string | null;
  lastOutgoingRaidUtc: string | null;
  lastGame: string;
  isStreamTeamMember: boolean;
  streamTeamNames: string[];
  isHistoryEntry: boolean;
}

export interface RaidHistoryStateDto {
  showLiveTeamMembers: boolean;
  items: RaidHistoryRowDto[];
}

export function fetchRaidHistory(signal?: AbortSignal): Promise<RaidHistoryStateDto> {
  return apiFetch<RaidHistoryStateDto>('/api/v1/raid-history', { signal });
}

export function updateRaidHistorySettings(showLiveTeamMembers: boolean): Promise<void> {
  return apiFetch<void>('/api/v1/raid-history/settings', {
    method: 'PUT',
    body: JSON.stringify({ showLiveTeamMembers }),
  });
}

export function removeRaidHistoryEntry(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/raid-history/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function pruneRaidHistory(days: number): Promise<{ removed: number }> {
  return apiFetch<{ removed: number }>('/api/v1/raid-history/prune', {
    method: 'POST',
    body: JSON.stringify({ days }),
  });
}

export function startRaid(name: string): Promise<void> {
  return apiFetch<void>('/api/v1/raid-history/raid', {
    method: 'POST',
    body: JSON.stringify({ name }),
  });
}

export interface AutoShoutoutDto {
  id: string;
  name: string;
  customMessage: string | null;
  autoPlayClip: boolean;
  useAi: boolean;
  additionalPrompt: string;
  lastShoutoutUtc: string | null;
}

export interface SaveAutoShoutoutRequest {
  name: string;
  customMessage: string | null;
  autoPlayClip: boolean;
  useAi: boolean;
  additionalPrompt: string;
}

export function fetchAutoShoutouts(signal?: AbortSignal): Promise<AutoShoutoutDto[]> {
  return apiFetch<AutoShoutoutDto[]>('/api/v1/auto-shoutouts', { signal });
}

export function createAutoShoutout(request: SaveAutoShoutoutRequest): Promise<AutoShoutoutDto> {
  return apiFetch<AutoShoutoutDto>('/api/v1/auto-shoutouts', { method: 'POST', body: JSON.stringify(request) });
}

export function updateAutoShoutout(id: string, request: SaveAutoShoutoutRequest): Promise<AutoShoutoutDto> {
  return apiFetch<AutoShoutoutDto>(`/api/v1/auto-shoutouts/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(request),
  });
}

export function deleteAutoShoutout(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/auto-shoutouts/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export interface StreamTeamMemberDto {
  userId: string;
  login: string;
  displayName: string;
  teamNames: string[];
  isConfigured: boolean;
}

export interface BulkAddAutoShoutoutsResponse {
  added: string[];
  skipped: string[];
}

export function fetchStreamTeamMembers(signal?: AbortSignal): Promise<StreamTeamMemberDto[]> {
  return apiFetch<StreamTeamMemberDto[]>('/api/v1/auto-shoutouts/team', { signal });
}

export function bulkAddAutoShoutouts(names: string[], autoPlayClip: boolean, useAi: boolean): Promise<BulkAddAutoShoutoutsResponse> {
  return apiFetch<BulkAddAutoShoutoutsResponse>('/api/v1/auto-shoutouts/bulk', {
    method: 'POST',
    body: JSON.stringify({ names, autoPlayClip, useAi }),
  });
}

export interface WordFilterDto {
  id: string;
  phrase: string;
  isRegex: boolean;
  permaBan: boolean;
  timeOutLength: number;
  banReason: string;
  isSilent: boolean;
  message: string;
  excludeRegulars: boolean;
  excludeSubscribers: boolean;
  excludeVips: boolean;
}

export type SaveWordFilterRequest = Omit<WordFilterDto, 'id'>;

export interface TestWordFilterResponse {
  matched: boolean;
  matches: WordFilterDto[];
  error: string | null;
}

export const WORD_FILTER_MAX_TIMEOUT_SECONDS = 1209600;

export function fetchWordFilters(signal?: AbortSignal): Promise<WordFilterDto[]> {
  return apiFetch<WordFilterDto[]>('/api/v1/blacklist', { signal });
}

export function fetchWordFilter(id: string, signal?: AbortSignal): Promise<WordFilterDto> {
  return apiFetch<WordFilterDto>(`/api/v1/blacklist/${encodeURIComponent(id)}`, { signal });
}

export function createWordFilter(request: SaveWordFilterRequest): Promise<WordFilterDto> {
  return apiFetch<WordFilterDto>('/api/v1/blacklist', { method: 'POST', body: JSON.stringify(request) });
}

export function updateWordFilter(id: string, request: SaveWordFilterRequest): Promise<WordFilterDto> {
  return apiFetch<WordFilterDto>(`/api/v1/blacklist/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(request),
  });
}

export function deleteWordFilter(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/blacklist/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function testWordFilters(
  message: string,
  pattern: { phrase: string; isRegex: boolean } | null,
  signal?: AbortSignal
): Promise<TestWordFilterResponse> {
  return apiFetch<TestWordFilterResponse>('/api/v1/blacklist/test', {
    method: 'POST',
    body: JSON.stringify({ message, pattern }),
    signal,
  });
}
