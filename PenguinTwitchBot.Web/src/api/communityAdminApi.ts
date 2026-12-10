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

export interface ViewerSummaryDto {
  id: string;
  username: string;
  displayName: string;
  title: string;
  isSubscriber: boolean;
  isModerator: boolean;
  isVip: boolean;
  lastSeenUtc: string | null;
}

export interface ViewerSearchResponse {
  items: ViewerSummaryDto[];
  truncated: boolean;
}

export interface ViewerRankDto {
  value: number;
  rank: number;
}

export interface ViewerPointRankDto {
  pointTypeId: string;
  pointTypeName: string;
  points: number;
  rank: number;
}

export interface ViewerSubscriptionDto {
  isActive: boolean;
  tier: string;
  isGift: boolean;
  gifterName: string | null;
  totalMonths: number;
  consecutiveMonths: number;
  lastSubUtc: string | null;
  endedAtUtc: string | null;
}

export interface ViewerProfileDto {
  id: string;
  userId: string;
  username: string;
  displayName: string;
  title: string;
  isBroadcaster: boolean;
  isModerator: boolean;
  isVip: boolean;
  isSubscriber: boolean;
  lastSeenUtc: string | null;
  followedUtc: string | null;
  accountCreatedUtc: string | null;
  messages: ViewerRankDto | null;
  watchTimeSeconds: ViewerRankDto | null;
  watchTime: string;
  points: ViewerPointRankDto[];
  subscription: ViewerSubscriptionDto | null;
}

export interface ViewerChatMessageDto {
  id: string;
  message: string;
  createdUtc: string | null;
}

export interface ViewerChatPageDto {
  items: ViewerChatMessageDto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface IpLogDto {
  username: string;
  ip: string;
  count: number;
  lastUsedUtc: string;
}

export interface ViewerIpLogsDto {
  connections: IpLogDto[];
  sharedAccounts: IpLogDto[];
}

export interface SharedIpPairDto {
  user1: string;
  user2: string;
  user1Excluded: boolean;
  user2Excluded: boolean;
}

export const VIEWER_SEARCH_MIN = 3;
export const VIEWER_SEARCH_MAX = 25;
export const VIEWER_TITLE_MAX = 100;

export function searchViewers(query: string, signal?: AbortSignal): Promise<ViewerSearchResponse> {
  return apiFetch<ViewerSearchResponse>(`/api/v1/viewers/search?q=${encodeURIComponent(query)}`, { signal });
}

export function fetchViewerById(id: string, signal?: AbortSignal): Promise<ViewerProfileDto> {
  return apiFetch<ViewerProfileDto>(`/api/v1/viewers/${encodeURIComponent(id)}`, { signal });
}

export function fetchViewerByName(name: string, signal?: AbortSignal): Promise<ViewerProfileDto> {
  return apiFetch<ViewerProfileDto>(`/api/v1/viewers/by-name/${encodeURIComponent(name)}`, { signal });
}

export function updateViewerTitle(id: string, title: string): Promise<void> {
  return apiFetch<void>(`/api/v1/viewers/${encodeURIComponent(id)}/title`, { method: 'PUT', body: JSON.stringify({ title }) });
}

export function fetchViewerChat(
  id: string,
  page: number,
  pageSize: number,
  includeCommands: boolean,
  signal?: AbortSignal
): Promise<ViewerChatPageDto> {
  const qs = new URLSearchParams({ page: String(page), pageSize: String(pageSize), includeCommands: String(includeCommands) });
  return apiFetch<ViewerChatPageDto>(`/api/v1/viewers/${encodeURIComponent(id)}/chat?${qs}`, { signal });
}

export function fetchViewerIpLogs(id: string, signal?: AbortSignal): Promise<ViewerIpLogsDto> {
  return apiFetch<ViewerIpLogsDto>(`/api/v1/viewers/${encodeURIComponent(id)}/ip-logs`, { signal });
}

export function fetchSharedIps(signal?: AbortSignal): Promise<SharedIpPairDto[]> {
  return apiFetch<SharedIpPairDto[]>('/api/v1/viewers/shared-ips', { signal });
}

export interface KnownBotDto {
  id: string;
  username: string;
}

export function fetchKnownBots(signal?: AbortSignal): Promise<KnownBotDto[]> {
  return apiFetch<KnownBotDto[]>('/api/v1/known-bots', { signal });
}

export function addKnownBot(username: string): Promise<KnownBotDto> {
  return apiFetch<KnownBotDto>('/api/v1/known-bots', { method: 'POST', body: JSON.stringify({ username }) });
}

export function removeKnownBot(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/known-bots/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export interface WebSessionDto {
  sessionId: string;
  username: string;
  userId: string;
  lastPage: string;
  lastSeenUtc: string;
  ip: string | null;
}

export interface ExtensionSessionDto {
  sessionKey: string;
  username: string | null;
  hasProfile: boolean;
  isIdentityShared: boolean;
  shortOpaqueId: string;
  role: string;
  lastFeature: string;
  firstSeenUtc: string;
  lastSeenUtc: string;
  ip: string | null;
  requestCount: number;
}

export interface ConnectedViewersDto {
  webSessions: WebSessionDto[];
  extensionSessions: ExtensionSessionDto[];
}

export function fetchConnectedViewers(signal?: AbortSignal): Promise<ConnectedViewersDto> {
  return apiFetch<ConnectedViewersDto>('/api/v1/connected-viewers', { signal });
}

export function revokeSession(userId: string): Promise<void> {
  return apiFetch<void>('/api/v1/connected-viewers/revoke', { method: 'POST', body: JSON.stringify({ userId }) });
}

export type SubscriberFilter = 'current' | 'past' | 'all';
export type SubscriberSortKey = 'username' | 'tier' | 'totalmonths' | 'consecutivemonths' | 'lastsub';

export interface SubscriberDto {
  id: string;
  userId: string;
  username: string;
  displayName: string;
  isActive: boolean;
  tier: string;
  isGift: boolean;
  gifterName: string | null;
  totalMonths: number;
  consecutiveMonths: number;
  lastSubUtc: string | null;
  endedAtUtc: string | null;
  viewerId: string | null;
}

export interface SubscriberSyncResultDto {
  totalTwitchSubscribers: number;
  subPoints: number;
  addedCount: number;
  updatedCount: number;
  markedPastCount: number;
  completedAtUtc: string;
}

export interface SubscriberSyncStatusDto {
  isRunning: boolean;
  canCancel: boolean;
  lastResult: SubscriberSyncResultDto | null;
  lastError: string | null;
}

export interface SubscribersPageDto {
  items: SubscriberDto[];
  totalCount: number;
  currentCount: number;
  pastCount: number;
  page: number;
  pageSize: number;
  sync: SubscriberSyncStatusDto;
}

export interface SubscribersQuery {
  page: number;
  pageSize: number;
  filter: SubscriberFilter;
  search: string;
  sortBy: SubscriberSortKey;
  descending: boolean;
}

export const SUBSCRIBER_MONTHS_MAX = 1000;

export function fetchSubscribers(query: SubscribersQuery, signal?: AbortSignal): Promise<SubscribersPageDto> {
  const qs = new URLSearchParams({
    page: String(query.page),
    pageSize: String(query.pageSize),
    filter: query.filter,
    sortBy: query.sortBy,
    descending: String(query.descending),
  });
  if (query.search.trim()) qs.set('search', query.search.trim());
  return apiFetch<SubscribersPageDto>(`/api/v1/subscribers?${qs}`, { signal });
}

export function fetchSubscriberSyncStatus(signal?: AbortSignal): Promise<SubscriberSyncStatusDto> {
  return apiFetch<SubscriberSyncStatusDto>('/api/v1/subscribers/sync', { signal });
}

export function startSubscriberSync(): Promise<SubscriberSyncStatusDto> {
  return apiFetch<SubscriberSyncStatusDto>('/api/v1/subscribers/sync', { method: 'POST' });
}

export function cancelSubscriberSync(): Promise<void> {
  return apiFetch<void>('/api/v1/subscribers/sync/cancel', { method: 'POST' });
}

export function updateSubscriberMonths(id: string, totalMonths: number, consecutiveMonths: number): Promise<void> {
  return apiFetch<void>(`/api/v1/subscribers/${encodeURIComponent(id)}/months`, {
    method: 'PUT',
    body: JSON.stringify({ totalMonths, consecutiveMonths }),
  });
}

export interface ManagedQuoteDto {
  id: string;
  number: number;
  quote: string;
  game: string;
  createdBy: string;
  createdOn: string;
}

export interface QuoteManagementStateDto {
  featureEnabled: boolean;
  items: ManagedQuoteDto[];
}

export const QUOTE_TEXT_MAX = 1000;
export const QUOTE_GAME_MAX = 200;
export const QUOTE_CREATED_BY_MAX = 100;

export function fetchManagedQuotes(signal?: AbortSignal): Promise<QuoteManagementStateDto> {
  return apiFetch<QuoteManagementStateDto>('/api/v1/quotes/manage', { signal });
}

export function createQuote(quote: string, game: string, createdBy: string): Promise<ManagedQuoteDto> {
  return apiFetch<ManagedQuoteDto>('/api/v1/quotes/manage', { method: 'POST', body: JSON.stringify({ quote, game, createdBy }) });
}

export function updateQuote(id: string, quote: string, game: string): Promise<ManagedQuoteDto> {
  return apiFetch<ManagedQuoteDto>(`/api/v1/quotes/manage/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify({ quote, game }),
  });
}

export function deleteQuote(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/quotes/manage/${encodeURIComponent(id)}`, { method: 'DELETE' });
}
