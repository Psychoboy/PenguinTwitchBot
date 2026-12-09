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

export interface SubActionSelectOptionDto {
  name: string;
  value: string;
}

export interface SubActionUIFieldDto {
  propertyName: string;
  label: string;
  helperText?: string | null;
  fieldType: 'Text' | 'TextArea' | 'Number' | 'Switch' | 'Select' | 'Float' | 'Info' | string;
  required: boolean;
  defaultValue?: unknown;
  lines?: number | null;
  min?: number | null;
  max?: number | null;
  step?: number | null;
  clearable: boolean;
  options?: string[] | null;
  selectOptions?: SubActionSelectOptionDto[] | null;
  allowCustomValue: boolean;
  severity?: string | null;
  dependsOn?: string[] | null;
}

export interface SubActionSchemaResponse {
  subActionType: string;
  fields: SubActionUIFieldDto[];
  values: Record<string, unknown>;
}

export interface ActionRecipeParameterDto {
  key: string;
  label: string;
  helperText: string;
  type: 'Text' | 'Multiline' | string;
  defaultValue: string;
  required: boolean;
}

export interface ActionRecipeDto {
  id: string;
  title: string;
  category: string;
  description: string;
  requiresCommand: boolean;
  supportsVariables: boolean;
  recommendedQueueName?: string | null;
  suggestedGroupName?: string | null;
  parameters: ActionRecipeParameterDto[];
}

export interface ActionExecutionSummaryDto {
  id: string;
  queueName: string;
  state: string;
  errorMessage?: string | null;
  enqueuedAtUtc: string;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  totalTimeMs?: number | null;
}

export const fetchActionsBootstrap = (signal?: AbortSignal) =>
  apiFetch<ActionsWorkspaceBootstrapDto>('/api/v1/admin/actions/bootstrap', { signal });

export const fetchActionsWorkspace = fetchActionsBootstrap;

export const fetchActionExecutions = (actionId: string, take = 20, signal?: AbortSignal) =>
  apiFetch<ActionExecutionSummaryDto[]>(
    `/api/v1/admin/actions/${encodeURIComponent(actionId)}/executions?take=${take}`,
    { signal },
  );

export const fetchSubActionSchema = (
  subActionType: string,
  values?: Record<string, unknown> | null,
  signal?: AbortSignal,
) =>
  apiFetch<SubActionSchemaResponse>('/api/v1/admin/actions/subaction-schema', {
    method: 'POST',
    body: JSON.stringify({ subActionType, values: values ?? null }),
    signal,
  });

export const fetchActionRecipes = (signal?: AbortSignal) =>
  apiFetch<ActionRecipeDto[]>('/api/v1/admin/actions/recipes', { signal });

export const createActionFromRecipe = (
  recipeId: string,
  payload: {
    actionName: string;
    groupName?: string;
    queueName?: string;
    commandName?: string;
    parameters: Record<string, string>;
  },
) =>
  apiFetch<ActionDetailDto>(`/api/v1/admin/actions/recipes/${encodeURIComponent(recipeId)}/create`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });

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
