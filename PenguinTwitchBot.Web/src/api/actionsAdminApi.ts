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
  trueSubActions?: ActionSubActionDto[] | null;
  falseSubActions?: ActionSubActionDto[] | null;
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
  canonicalName?: string | null;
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
  trueSubActions?: SaveSubActionPayload[] | null;
  falseSubActions?: SaveSubActionPayload[] | null;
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
  triggers?: SaveTriggerPayload[];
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
  validationError?: string | null;
  displayName?: string | null;
  description?: string | null;
}

export interface SubActionCategoryDto {
  id: string;
  name: string;
  description: string;
  order: number;
}

export interface SubActionCatalogItemDto {
  type: string;
  displayName: string;
  description: string;
  category: string;
  minigameGroup?: string | null;
  icon: string;
  isHiddenFromPicker: boolean;
  isAvailable: boolean;
}

export interface MinigameGroupDto {
  groupKey: string;
  title: string;
  description: string;
}

export interface UfoClawPresetDto {
  operation: string;
  title: string;
  description: string;
}

export interface SubActionCatalogResponse {
  categories: SubActionCategoryDto[];
  items: SubActionCatalogItemDto[];
  minigameGroups: MinigameGroupDto[];
  ufoClawPresets: UfoClawPresetDto[];
}

export interface ActionMediaAssetsResponse {
  audioFiles: string[];
  audioFilePreviewUrls: Record<string, string>;
  alertMediaFiles: string[];
  companionAudioMap: Record<string, string>;
  companionAudioPreviewUrls: Record<string, string>;
}

export interface UploadedMediaFileResponse {
  fileName: string;
  previewUrl?: string | null;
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

// --- CP-3.4B Deep Actions Sub-Dialogs & Trigger Metadata APIs ---

export interface TriggerCategoryDto {
  id: string;
  name: string;
  description: string;
  order: number;
}

export interface TriggerCatalogItemDto {
  id: string;
  type: string;
  categoryId: string;
  categoryName: string;
  displayName: string;
  description: string;
  defaultCommandName?: string | null;
  defaultCommandEventType?: string | null;
  twitchEventName?: string | null;
}

export interface TwitchEventMetaDto {
  name: string;
  displayName: string;
  description: string;
  supportsFiltering: boolean;
  filterOptions: string[];
  availableVariables: string[];
}

export interface FishTypeTriggerOptionDto {
  id: string;
  name: string;
  rarity: string;
  categories: string[];
}

export interface TriggerMetadataResponse {
  categories: TriggerCategoryDto[];
  items: TriggerCatalogItemDto[];
  twitchEvents: TwitchEventMetaDto[];
  channelPointRewards: string[];
  streamTimerNames: string[];
  streamTimerZeroPrefix: string;
  creditProfileNames: string[];
  creditsCompletedPrefix: string;
  fishTypes: FishTypeTriggerOptionDto[];
  fishRarities: string[];
  equipmentSlots: string[];
  accidentTypes: string[];
}

export interface AvailableVariableDto {
  name: string;
  category: string;
  description: string;
  source: string;
  exampleValue?: string | null;
}

export interface ValidationIssueDto {
  severity: string;
  entityName: string;
  message: string;
  relatedActionName?: string | null;
}

export interface ValidationSummaryResponse {
  hasIssues: boolean;
  errorCount: number;
  warningCount: number;
  validationDateUtc: string;
  issues: ValidationIssueDto[];
}

export interface ActionApiInfoResponse {
  actionId: string;
  actionName: string;
  isStreamer: boolean;
  hasWebAuth: boolean;
  webAuth?: string | null;
}

export interface ExportPackageRequest {
  scope: 'SelectedAction' | 'SelectedGroup' | 'AllActions';
  selectedActionId?: string | null;
  selectedGroup?: string | null;
  includeTriggers: boolean;
  includeQueueName: boolean;
  includeGroup: boolean;
}

export interface ExportPackageResponse {
  fileName: string;
  json: string;
  actionCount: number;
}

export interface ImportResourcePlanDto {
  key: string;
  resourceType: 'Command' | 'Keyword' | 'TimerGroup' | 'DefaultCommand' | string;
  sourceName: string;
  displayTypeLabel: string;
  usageCount: number;
  hasExisting: boolean;
  canCreate: boolean;
  defaultResolution: 'UseExisting' | 'CreateNew' | string;
  suggestedTargetName: string;
  missingMessage: string;
}

export interface ImportPreviewResponse {
  actionCount: number;
  exportedAtUtc: string;
  fileHasTriggers: boolean;
  fileHasQueueNames: boolean;
  fileHasGroups: boolean;
  resourcePlans: ImportResourcePlanDto[];
}

export interface ImportResourceDecisionDto {
  resourceType: string;
  sourceName: string;
  resolution: 'UseExisting' | 'CreateNew';
  targetName?: string;
}

export interface ImportExecuteRequest {
  json: string;
  importTriggers: boolean;
  useFileQueueName: boolean;
  overrideQueueName: string;
  useFileGroup: boolean;
  overrideGroup: string;
  decisions: ImportResourceDecisionDto[];
}

export interface ImportExecuteResponse {
  importedCount: number;
  relinkCount: number;
  errors: string[];
}

export const fetchTriggerMetadata = (signal?: AbortSignal) =>
  apiFetch<TriggerMetadataResponse>('/api/v1/admin/actions/trigger-metadata', { signal });

export const fetchAvailableVariables = (
  actionId?: string | null,
  isCatchSubAction = false,
  triggers?: SaveTriggerPayload[] | null,
  previousSubActions?: SaveSubActionPayload[] | null,
  signal?: AbortSignal,
) =>
  apiFetch<AvailableVariableDto[]>('/api/v1/admin/actions/available-variables', {
    method: 'POST',
    body: JSON.stringify({
      actionId: actionId ?? null,
      isCatchSubAction,
      triggers: triggers ?? null,
      previousSubActions: previousSubActions ?? null,
    }),
    signal,
  });

export const validateAllActions = () =>
  apiFetch<ValidationSummaryResponse>('/api/v1/admin/actions/validate', { method: 'POST' });

export const fetchActionApiInfo = (actionId: string, signal?: AbortSignal) =>
  apiFetch<ActionApiInfoResponse>(`/api/v1/admin/actions/${encodeURIComponent(actionId)}/api-info`, { signal });

export const exportActionsPackage = (payload: ExportPackageRequest) =>
  apiFetch<ExportPackageResponse>('/api/v1/admin/actions/export-package', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const previewActionsImport = (json: string) =>
  apiFetch<ImportPreviewResponse>('/api/v1/admin/actions/import-preview', {
    method: 'POST',
    body: JSON.stringify({ json }),
  });

export const executeActionsImport = (payload: ImportExecuteRequest) =>
  apiFetch<ImportExecuteResponse>('/api/v1/admin/actions/import-execute', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const fetchSubActionCatalog = (signal?: AbortSignal) =>
  apiFetch<SubActionCatalogResponse>('/api/v1/admin/actions/subaction-catalog', { signal });

export const fetchActionMediaAssets = (signal?: AbortSignal) =>
  apiFetch<ActionMediaAssetsResponse>('/api/v1/admin/actions/media-assets', { signal });

export const uploadAlertMediaFile = (file: File) => {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<UploadedMediaFileResponse>('/api/v1/admin/actions/alert-media/upload', {
    method: 'POST',
    body: form,
  });
};

export const uploadAlertCompanionAudioFile = (mediaFileName: string, file: File) => {
  const form = new FormData();
  form.append('mediaFileName', mediaFileName);
  form.append('file', file);
  return apiFetch<UploadedMediaFileResponse>('/api/v1/admin/actions/alert-media/upload-companion', {
    method: 'POST',
    body: form,
  });
};
