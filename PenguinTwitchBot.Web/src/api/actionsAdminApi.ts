import { apiFetch } from './client';

export interface ActionTriggerDto {
  id: string;
  name: string;
  type: string;
  configuration: string;
  enabled: boolean;
  timerGroupId?: string | null;
  commandId?: string | null;
  defaultCommandId?: string | null;
  keywordId?: string | null;
}

export interface ActionSubActionDto {
  id: string;
  index: number;
  subActionType: string;
  text: string;
  enabled: boolean;
  properties?: Record<string, unknown> | null;
}

export interface ActionDetailDto {
  id: string;
  name: string;
  group: string;
  enabled: boolean;
  randomAction: boolean;
  concurrentAction: boolean;
  onlineOnly: boolean;
  queueName: string;
  triggers: ActionTriggerDto[];
  subActions: ActionSubActionDto[];
  catchSubActions: ActionSubActionDto[];
}

export interface ActionRefOptionDto {
  id: string;
  name: string;
}

export interface ActionsWorkspaceBootstrapDto {
  actions: ActionDetailDto[];
  queueNames: string[];
  triggerTypes: string[];
  subActionTypes: string[];
  actionCommands: ActionRefOptionDto[];
  defaultCommands: ActionRefOptionDto[];
  keywords: ActionRefOptionDto[];
  timerGroups: ActionRefOptionDto[];
  pointTypes: ActionRefOptionDto[];
  audioFiles: string[];
  counterNames: string[];
}

export interface SaveSubActionPayload {
  id?: string | null;
  index: number;
  subActionType: string;
  text: string;
  enabled: boolean;
  properties?: Record<string, unknown> | null;
}

export interface SaveActionPayload {
  name: string;
  group: string;
  enabled: boolean;
  randomAction: boolean;
  concurrentAction: boolean;
  onlineOnly: boolean;
  queueName: string;
  subActions?: SaveSubActionPayload[];
  catchSubActions?: SaveSubActionPayload[];
}

export interface SaveTriggerPayload {
  name: string;
  type: string;
  configuration: string;
  enabled: boolean;
  timerGroupId?: string | null;
  commandId?: string | null;
  defaultCommandId?: string | null;
  keywordId?: string | null;
}

export const fetchActionsBootstrap = (signal?: AbortSignal) =>
  apiFetch<ActionsWorkspaceBootstrapDto>('/api/v1/admin/actions/bootstrap', { signal });

export const createAction = (payload: SaveActionPayload) =>
  apiFetch<ActionDetailDto>('/api/v1/admin/actions', { method: 'POST', body: JSON.stringify(payload) });

export const updateAction = (id: string, payload: SaveActionPayload) =>
  apiFetch<ActionDetailDto>(`/api/v1/admin/actions/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });

export const deleteAction = (id: string) =>
  apiFetch<void>(`/api/v1/admin/actions/${encodeURIComponent(id)}`, { method: 'DELETE' });

export const runActionNow = (id: string) =>
  apiFetch<void>(`/api/v1/admin/actions/${encodeURIComponent(id)}/run`, { method: 'POST' });

export const duplicateAction = (id: string) =>
  apiFetch<ActionDetailDto>(`/api/v1/admin/actions/${encodeURIComponent(id)}/duplicate`, { method: 'POST' });

export const createActionTrigger = (actionId: string, payload: SaveTriggerPayload) =>
  apiFetch<ActionTriggerDto>(`/api/v1/admin/actions/${encodeURIComponent(actionId)}/triggers`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const updateActionTrigger = (triggerId: string, payload: SaveTriggerPayload) =>
  apiFetch<ActionTriggerDto>(`/api/v1/admin/actions/triggers/${encodeURIComponent(triggerId)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });

export const deleteActionTrigger = (triggerId: string) =>
  apiFetch<void>(`/api/v1/admin/actions/triggers/${encodeURIComponent(triggerId)}`, { method: 'DELETE' });

export const exportActionsJson = (actionIds: string[]) =>
  apiFetch<{ json: string }>('/api/v1/admin/actions/export', {
    method: 'POST',
    body: JSON.stringify({ actionIds }),
  });

export const importActionsJson = (json: string) =>
  apiFetch<{ importedCount: number }>('/api/v1/admin/actions/import', {
    method: 'POST',
    body: JSON.stringify({ json }),
  });
