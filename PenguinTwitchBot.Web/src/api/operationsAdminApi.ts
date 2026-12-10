import { apiFetch } from './client';

export interface ObsConnectionDto {
  id: string;
  name: string;
  url: string;
  hasPassword: boolean;
  enabled: boolean;
  isConnected: boolean;
  lastConnectedUtc: string | null;
  lastError: string | null;
}

/** A null password on update keeps the stored one; an empty string clears it. */
export interface SaveObsConnectionRequest {
  name: string;
  url: string;
  password: string | null;
  enabled: boolean;
}

export const OBS_NAME_MAX = 100;
export const OBS_URL_MAX = 500;
export const OBS_PASSWORD_MAX = 500;

const OBS = '/api/v1/admin/obs-connections';

export function fetchObsConnections(signal?: AbortSignal): Promise<ObsConnectionDto[]> {
  return apiFetch<ObsConnectionDto[]>(OBS, { signal });
}

export function createObsConnection(request: SaveObsConnectionRequest): Promise<ObsConnectionDto> {
  return apiFetch<ObsConnectionDto>(OBS, { method: 'POST', body: JSON.stringify(request) });
}

export function updateObsConnection(id: string, request: SaveObsConnectionRequest): Promise<ObsConnectionDto> {
  return apiFetch<ObsConnectionDto>(`${OBS}/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(request) });
}

export function setObsConnectionEnabled(id: string, enabled: boolean): Promise<ObsConnectionDto> {
  return apiFetch<ObsConnectionDto>(`${OBS}/${encodeURIComponent(id)}/enabled`, {
    method: 'PUT',
    body: JSON.stringify({ enabled }),
  });
}

export function deleteObsConnection(id: string): Promise<void> {
  return apiFetch<void>(`${OBS}/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function testObsConnection(id: string): Promise<{ success: boolean }> {
  return apiFetch<{ success: boolean }>(`${OBS}/${encodeURIComponent(id)}/test`, { method: 'POST' });
}

export interface PersistedFollowerDto {
  id: string;
  username: string;
  displayName: string;
  followDateUtc: string | null;
  viewerId: string | null;
  lastSeenUtc: string | null;
  isSub: boolean;
  isVip: boolean;
  isMod: boolean;
  isBroadcaster: boolean;
}

export interface PersistedFollowersPageDto {
  items: PersistedFollowerDto[];
  totalCount: number;
  persistedCount: number;
  page: number;
  pageSize: number;
}

export interface FollowerSyncResultDto {
  totalTwitchFollowers: number;
  addedCount: number;
  updatedCount: number;
  existingCount: number;
  totalPersistedFollowers: number;
  removedCount: number;
  removedUnfollowed: boolean;
  completedAtUtc: string;
}

export interface FollowerSyncStatusDto {
  isRunning: boolean;
  canCancel: boolean;
  startedHere: boolean;
  removesUnfollowed: boolean | null;
  progress: { fetchedCount: number; totalExpected: number } | null;
  lastResult: FollowerSyncResultDto | null;
  lastError: string | null;
}

export interface FollowerScheduleDto {
  enabled: boolean;
  intervalDays: number;
  removeUnfollowed: boolean;
  lastScheduledRunUtc: string | null;
  nextScheduledRunUtc: string | null;
}

export type FollowerSortKey = 'username' | 'followdate';

const FOLLOWERS = '/api/v1/admin/followers';

export function fetchPersistedFollowers(
  params: { page: number; pageSize: number; search: string; sortBy: FollowerSortKey; descending: boolean },
  signal?: AbortSignal
): Promise<PersistedFollowersPageDto> {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
    sortBy: params.sortBy,
    descending: String(params.descending),
  });
  if (params.search.trim()) query.set('search', params.search.trim());
  return apiFetch<PersistedFollowersPageDto>(`${FOLLOWERS}?${query.toString()}`, { signal });
}

export function fetchFollowerSyncStatus(signal?: AbortSignal): Promise<FollowerSyncStatusDto> {
  return apiFetch<FollowerSyncStatusDto>(`${FOLLOWERS}/sync`, { signal });
}

export function startFollowerSync(removeUnfollowed: boolean): Promise<FollowerSyncStatusDto> {
  return apiFetch<FollowerSyncStatusDto>(`${FOLLOWERS}/sync`, { method: 'POST', body: JSON.stringify({ removeUnfollowed }) });
}

export function cancelFollowerSync(): Promise<void> {
  return apiFetch<void>(`${FOLLOWERS}/sync/cancel`, { method: 'POST' });
}

export function fetchFollowerLookupSetting(signal?: AbortSignal): Promise<{ checkLocalTableFirst: boolean }> {
  return apiFetch<{ checkLocalTableFirst: boolean }>(`${FOLLOWERS}/lookup-setting`, { signal });
}

export function saveFollowerLookupSetting(checkLocalTableFirst: boolean): Promise<void> {
  return apiFetch<void>(`${FOLLOWERS}/lookup-setting`, { method: 'PUT', body: JSON.stringify({ checkLocalTableFirst }) });
}

export function fetchFollowerSchedule(signal?: AbortSignal): Promise<FollowerScheduleDto> {
  return apiFetch<FollowerScheduleDto>(`${FOLLOWERS}/schedule`, { signal });
}

export function saveFollowerSchedule(request: { enabled: boolean; intervalDays: number; removeUnfollowed: boolean }): Promise<FollowerScheduleDto> {
  return apiFetch<FollowerScheduleDto>(`${FOLLOWERS}/schedule`, { method: 'PUT', body: JSON.stringify(request) });
}

export interface WebSocketClientDto {
  id: string;
  displayName: string;
  state: string;
  sentMessages: number;
  droppedMessages: number;
  peakPendingMessages: number;
  topics: string[];
}

export interface WebSocketStatusDto {
  globalQueueDepth: number;
  globalQueueCapacity: number;
  perSocketQueueCapacity: number;
  maxGlobalQueueCapacity: number;
  maxPerSocketQueueCapacity: number;
  connections: WebSocketClientDto[];
}

const WEBSOCKETS = '/api/v1/admin/websockets';

export function fetchWebSocketStatus(signal?: AbortSignal): Promise<WebSocketStatusDto> {
  return apiFetch<WebSocketStatusDto>(WEBSOCKETS, { signal });
}

export function saveWebSocketSettings(globalQueueCapacity: number, perSocketQueueCapacity: number): Promise<WebSocketStatusDto> {
  return apiFetch<WebSocketStatusDto>(`${WEBSOCKETS}/settings`, {
    method: 'PUT',
    body: JSON.stringify({ globalQueueCapacity, perSocketQueueCapacity }),
  });
}

export function clearWebSocketQueue(): Promise<void> {
  return apiFetch<void>(`${WEBSOCKETS}/queue/clear`, { method: 'POST' });
}

export function reconnectWebSocketClient(id: string): Promise<void> {
  return apiFetch<void>(`${WEBSOCKETS}/connections/${encodeURIComponent(id)}/reconnect`, { method: 'POST' });
}

export type ValidationSeverity = 'Error' | 'Warning' | 'Info';

export interface ValidationStatusIssueDto {
  key: string;
  severity: ValidationSeverity;
  entityType: string;
  entityName: string;
  message: string;
  suggestion: string | null;
  link: string | null;
  relatedActionName: string | null;
  ignored: boolean;
}

export interface ValidationStatusResultDto {
  validationDateUtc: string;
  errorCount: number;
  warningCount: number;
  infoCount: number;
  ignoredCount: number;
  stats: Record<string, number>;
  issues: ValidationStatusIssueDto[];
}

const VALIDATION = '/api/v1/admin/validation';

export function fetchValidationState(signal?: AbortSignal): Promise<{ isRunning: boolean; result: ValidationStatusResultDto | null }> {
  return apiFetch<{ isRunning: boolean; result: ValidationStatusResultDto | null }>(VALIDATION, { signal });
}

export function runValidation(): Promise<ValidationStatusResultDto> {
  return apiFetch<ValidationStatusResultDto>(`${VALIDATION}/run`, { method: 'POST' });
}

export function setValidationIssueIgnored(key: string, ignored: boolean): Promise<void> {
  return apiFetch<void>(`${VALIDATION}/ignored`, { method: 'PUT', body: JSON.stringify({ key, ignored }) });
}
