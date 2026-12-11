import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export const RANK_OPTIONS = ['Viewer', 'Regular', 'Follower', 'Subscriber', 'Vip', 'Moderator', 'Streamer'] as const;

export type CommandPointTypeDto = ApiSchema<'CommandPointTypeDto'>;

export interface BaseCommandAdminFields {
  category: string;
  description: string;
  minimumRank: string;
  specificRanks: string[];
  specificUserOnly?: string | null;
  specificUsersOnly: string[];
  cost: number;
  pointTypeId?: string | null;
  userCooldown: number;
  userCooldownMax: number;
  globalCooldown: number;
  globalCooldownMax: number;
  disabled: boolean;
  sayCooldown: boolean;
  sayRankRequirement: boolean;
  excludeFromUi: boolean;
  sourceOnly: boolean;
}

export interface DefaultCommandAdminDto extends BaseCommandAdminFields {
  id: string;
  commandName: string;
  customCommandName: string;
  moduleName: string;
  disabledByFeature: boolean;
}

export type AliasAdminDto = ApiSchema<'AliasAdminDto'>;

export interface ExternalCommandAdminDto extends BaseCommandAdminFields {
  id: string;
  commandName: string;
}

export interface ActionCommandAdminDto extends BaseCommandAdminFields {
  id: string;
  commandName: string;
}

export interface KeywordAdminDto extends BaseCommandAdminFields {
  id: string;
  commandName: string;
  response: string;
  isRegex: boolean;
  isCaseSensitive: boolean;
}

export interface AudioCommandAdminDto extends BaseCommandAdminFields {
  id: string;
  commandName: string;
  audioFile: string;
  previewUrl?: string | null;
}

export type AudioCommandsAdminStateDto = ApiSchema<'AudioCommandsAdminStateDto'>;

export type AudioUploadResultDto = ApiSchema<'AudioUploadResultDto'>;

export type ActiveCooldownDto = ApiSchema<'ActiveCooldownDto'>;

export type TimerGroupAdminDto = ApiSchema<'TimerGroupAdminDto'>;

export type TimerGroupActionDto = ApiSchema<'TimerGroupActionDto'>;

export type CounterAdminDto = ApiSchema<'CounterAdminDto'>;

export type CounterCommandOptionsDto = ApiSchema<'CounterCommandOptionsDto'>;

export type LinkedCounterCommandDto = ApiSchema<'LinkedCounterCommandDto'>;

export type GlobalVariableDto = ApiSchema<'GlobalVariableDto'>;

export type QueueAdminDto = ApiSchema<'QueueAdminDto'>;

export type ActionHistoryLogDto = ApiSchema<'ActionHistoryLogDto'>;

export type SubActionExecutionLogDto = ApiSchema<'SubActionExecutionLogDto'>;

export type ActionHistoryDetailDto = ApiSchema<'ActionHistoryDetailDto'>;

export type ActionHistoryResponseDto = ApiSchema<'ActionHistoryResponseDto'>;

// Commands Admin
export const fetchCommandPointTypes = (signal?: AbortSignal) =>
  apiFetch<CommandPointTypeDto[]>('/api/v1/admin/commands/point-types', { signal });

export const fetchDefaultCommandsAdmin = (signal?: AbortSignal) =>
  apiFetch<DefaultCommandAdminDto[]>('/api/v1/admin/commands/default', { signal });

export const updateDefaultCommand = (id: string, payload: Omit<DefaultCommandAdminDto, 'id' | 'commandName' | 'moduleName' | 'disabledByFeature'>) =>
  apiFetch<void>(`/api/v1/admin/commands/default/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const fetchAliasesAdmin = (signal?: AbortSignal) =>
  apiFetch<AliasAdminDto[]>('/api/v1/admin/commands/aliases', { signal });

export const createAlias = (payload: { aliasName: string; commandName: string }) =>
  apiFetch<AliasAdminDto>('/api/v1/admin/commands/aliases', { method: 'POST', body: JSON.stringify(payload) });

export const updateAlias = (id: string, payload: { aliasName: string; commandName: string }) =>
  apiFetch<AliasAdminDto>(`/api/v1/admin/commands/aliases/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const deleteAlias = (id: string) =>
  apiFetch<void>(`/api/v1/admin/commands/aliases/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchExternalCommandsAdmin = (signal?: AbortSignal) =>
  apiFetch<ExternalCommandAdminDto[]>('/api/v1/admin/commands/external', { signal });

export const createExternalCommand = (payload: Omit<ExternalCommandAdminDto, 'id'>) =>
  apiFetch<ExternalCommandAdminDto>('/api/v1/admin/commands/external', { method: 'POST', body: JSON.stringify(payload) });

export const updateExternalCommand = (id: string, payload: Omit<ExternalCommandAdminDto, 'id'>) =>
  apiFetch<void>(`/api/v1/admin/commands/external/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const deleteExternalCommand = (id: string) =>
  apiFetch<void>(`/api/v1/admin/commands/external/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchActionCommandsAdmin = (signal?: AbortSignal) =>
  apiFetch<ActionCommandAdminDto[]>('/api/v1/admin/commands/action-commands', { signal });

export const createActionCommand = (payload: Omit<ActionCommandAdminDto, 'id'>) =>
  apiFetch<ActionCommandAdminDto>('/api/v1/admin/commands/action-commands', { method: 'POST', body: JSON.stringify(payload) });

export const updateActionCommand = (id: string, payload: Omit<ActionCommandAdminDto, 'id'>) =>
  apiFetch<void>(`/api/v1/admin/commands/action-commands/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export type LinkedCommandActionDto = ApiSchema<'LinkedCommandActionDto'>;

export const fetchActionCommandLinkedActions = (id: string, signal?: AbortSignal) =>
  apiFetch<LinkedCommandActionDto[]>(`/api/v1/admin/commands/action-commands/${encodeURIComponent(id)}/actions`, { signal });

export const deleteActionCommand = (id: string) =>
  apiFetch<void>(`/api/v1/admin/commands/action-commands/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchKeywordsAdmin = (signal?: AbortSignal) =>
  apiFetch<KeywordAdminDto[]>('/api/v1/admin/commands/keywords', { signal });

export const createKeyword = (payload: Omit<KeywordAdminDto, 'id'>) =>
  apiFetch<KeywordAdminDto>('/api/v1/admin/commands/keywords', { method: 'POST', body: JSON.stringify(payload) });

export const updateKeyword = (id: string, payload: Omit<KeywordAdminDto, 'id'>) =>
  apiFetch<void>(`/api/v1/admin/commands/keywords/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const deleteKeyword = (id: string) =>
  apiFetch<void>(`/api/v1/admin/commands/keywords/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchKeywordLinkedActions = (id: string, signal?: AbortSignal) =>
  apiFetch<LinkedCommandActionDto[]>(`/api/v1/admin/commands/keywords/${encodeURIComponent(id)}/actions`, { signal });

export const fetchAudioCommandsAdmin = (signal?: AbortSignal) =>
  apiFetch<AudioCommandsAdminStateDto>('/api/v1/admin/commands/audio-commands', { signal });

export const createAudioCommand = (payload: Omit<AudioCommandAdminDto, 'id' | 'previewUrl'>) =>
  apiFetch<AudioCommandAdminDto>('/api/v1/admin/commands/audio-commands', { method: 'POST', body: JSON.stringify(payload) });

export const updateAudioCommand = (id: string, payload: Omit<AudioCommandAdminDto, 'id' | 'previewUrl'>) =>
  apiFetch<void>(`/api/v1/admin/commands/audio-commands/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const deleteAudioCommand = (id: string) =>
  apiFetch<void>(`/api/v1/admin/commands/audio-commands/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const uploadAudioCommandFile = (file: File) => {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<AudioUploadResultDto>('/api/v1/admin/commands/audio-commands/upload', {
    method: 'POST',
    body: form,
  });
};

export const fetchActiveCooldowns = (signal?: AbortSignal) =>
  apiFetch<ActiveCooldownDto[]>('/api/v1/admin/commands/cooldowns', { signal });

export const resetActiveCooldown = (id: string) =>
  apiFetch<void>(`/api/v1/admin/commands/cooldowns/${encodeURIComponent(id)}`, { method: 'DELETE' });

// Action Supporting Resources
export const fetchTimersAdmin = (signal?: AbortSignal) =>
  apiFetch<TimerGroupAdminDto[]>('/api/v1/admin/action-resources/timers', { signal });

export const createTimerGroup = (payload: Omit<TimerGroupAdminDto, 'id' | 'lastRunUtc' | 'nextRunUtc'>) =>
  apiFetch<TimerGroupAdminDto>('/api/v1/admin/action-resources/timers', { method: 'POST', body: JSON.stringify(payload) });

export const updateTimerGroup = (id: string, payload: Omit<TimerGroupAdminDto, 'id' | 'lastRunUtc' | 'nextRunUtc'>) =>
  apiFetch<void>(`/api/v1/admin/action-resources/timers/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const fetchTimerGroupActions = (id: string, signal?: AbortSignal) =>
  apiFetch<TimerGroupActionDto[]>(`/api/v1/admin/action-resources/timers/${encodeURIComponent(id)}/actions`, { signal });

export const addActionToTimerGroup = (id: string, actionId: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/timers/${encodeURIComponent(id)}/actions/${encodeURIComponent(actionId)}`, { method: 'POST' });

export const removeActionFromTimerGroup = (id: string, actionId: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/timers/${encodeURIComponent(id)}/actions/${encodeURIComponent(actionId)}`, { method: 'DELETE' });

export const runTimerGroup = (id: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/timers/${encodeURIComponent(id)}/run`, { method: 'POST' });

export const deleteTimerGroup = (id: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/timers/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchCountersAdmin = (signal?: AbortSignal) =>
  apiFetch<CounterAdminDto[]>('/api/v1/admin/action-resources/counters', { signal });

export const createCounter = (payload: Omit<CounterAdminDto, 'id'> & { command?: CounterCommandOptionsDto | null }) =>
  apiFetch<CounterAdminDto>('/api/v1/admin/action-resources/counters', { method: 'POST', body: JSON.stringify(payload) });

export const updateCounter = (id: string, payload: Omit<CounterAdminDto, 'id'>) =>
  apiFetch<void>(`/api/v1/admin/action-resources/counters/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const fetchCounterCommand = async (id: string, signal?: AbortSignal) =>
  (await apiFetch<LinkedCounterCommandDto | undefined>(`/api/v1/admin/action-resources/counters/${encodeURIComponent(id)}/command`, { signal })) ?? null;

export const createCounterCommand = (id: string, payload: CounterCommandOptionsDto) =>
  apiFetch<void>(`/api/v1/admin/action-resources/counters/${encodeURIComponent(id)}/command`, { method: 'POST', body: JSON.stringify(payload) });

export const adjustCounter = (id: string, delta: number) =>
  apiFetch<CounterAdminDto>(`/api/v1/admin/action-resources/counters/${encodeURIComponent(id)}/adjust`, {
    method: 'POST',
    body: JSON.stringify({ delta }),
  });

export const deleteCounter = (id: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/counters/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchGlobalVariables = (signal?: AbortSignal) =>
  apiFetch<GlobalVariableDto[]>('/api/v1/admin/action-resources/variables', { signal });

export const createGlobalVariable = (payload: { name: string; value: string }) =>
  apiFetch<GlobalVariableDto>('/api/v1/admin/action-resources/variables', { method: 'POST', body: JSON.stringify(payload) });

export const updateGlobalVariable = (id: string, payload: { name: string; value: string }) =>
  apiFetch<void>(`/api/v1/admin/action-resources/variables/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const deleteGlobalVariable = (id: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/variables/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const fetchQueuesAdmin = (signal?: AbortSignal) =>
  apiFetch<QueueAdminDto[]>('/api/v1/admin/action-resources/queues', { signal });

export const createQueue = (payload: { name: string; isBlocking: boolean; enabled: boolean; maxConcurrentActions: number }) =>
  apiFetch<QueueAdminDto>('/api/v1/admin/action-resources/queues', { method: 'POST', body: JSON.stringify(payload) });

export const updateQueue = (name: string, payload: { name: string; isBlocking: boolean; enabled: boolean; maxConcurrentActions: number }) =>
  apiFetch<void>(`/api/v1/admin/action-resources/queues/${encodeURIComponent(name)}`, { method: 'PUT', body: JSON.stringify(payload) });

export const clearQueue = (name: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/queues/${encodeURIComponent(name)}/clear`, { method: 'POST' });

export const deleteQueue = (name: string) =>
  apiFetch<void>(`/api/v1/admin/action-resources/queues/${encodeURIComponent(name)}`, { method: 'DELETE' });

export const fetchActionHistory = (limit = 200, signal?: AbortSignal) =>
  apiFetch<ActionHistoryResponseDto>(`/api/v1/admin/action-resources/history?limit=${limit}`, { signal });

export const fetchActionHistoryDetail = (id: string, signal?: AbortSignal) =>
  apiFetch<ActionHistoryDetailDto>(`/api/v1/admin/action-resources/history/${encodeURIComponent(id)}`, { signal });

export const clearActionHistory = () =>
  apiFetch<void>('/api/v1/admin/action-resources/history', { method: 'DELETE' });
