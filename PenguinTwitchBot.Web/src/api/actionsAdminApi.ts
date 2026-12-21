import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type ActionTriggerDto = ApiSchema<'ActionTriggerDto'>;

export type ActionSubActionDto = ApiSchema<'ActionSubActionDto'>;

export type ActionDetailDto = ApiSchema<'ActionDetailDto'>;

export type ActionRefOptionDto = ApiSchema<'ActionRefOptionDto'>;

export type ActionsWorkspaceBootstrapDto = ApiSchema<'ActionsWorkspaceBootstrapDto'>;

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

export type SubActionSelectOptionDto = ApiSchema<'SubActionSelectOptionDto'>;

export type SubActionUIFieldDto = ApiSchema<'SubActionUIFieldDto'>;

export type SubActionSchemaResponse = ApiSchema<'SubActionSchemaResponse'>;

export type SubActionCategoryDto = ApiSchema<'SubActionCategoryDto'>;

export type SubActionCatalogItemDto = ApiSchema<'SubActionCatalogItemDto'>;

export type MinigameGroupDto = ApiSchema<'MinigameGroupDto'>;

export type UfoClawPresetDto = ApiSchema<'UfoClawPresetDto'>;

export type SubActionCatalogResponse = ApiSchema<'SubActionCatalogResponse'>;

export type ActionMediaAssetsResponse = ApiSchema<'ActionMediaAssetsResponse'>;

export type UploadedMediaFileResponse = ApiSchema<'UploadedMediaFileResponse'>;

export type ActionRecipeParameterDto = ApiSchema<'ActionRecipeParameterDto'>;

export type ActionRecipeDto = ApiSchema<'ActionRecipeDto'>;

export type ActionExecutionSummaryDto = ApiSchema<'ActionExecutionSummaryDto'>;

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

export type SubActionPreviewRequest = ApiSchema<'SubActionPreviewRequest'>;
export type SubActionPreviewResponse = ApiSchema<'SubActionPreviewResponse'>;
export type SubActionConditionPreviewDto = ApiSchema<'SubActionConditionPreviewDto'>;

export const previewSubAction = (payload: SubActionPreviewRequest) =>
  apiFetch<SubActionPreviewResponse>('/api/v1/admin/actions/subaction-preview', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const fetchActionRecipes = (signal?: AbortSignal) =>
  apiFetch<ActionRecipeDto[]>('/api/v1/admin/actions/recipes', { signal });

export type StarterPackDto = ApiSchema<'StarterPackDto'>;

export type StarterPackItemDto = ApiSchema<'StarterPackItemDto'>;

export type StarterPackItemResultDto = ApiSchema<'StarterPackItemResultDto'>;

export const STARTER_PACKS_KEY = ['admin-starter-packs'];

export const fetchStarterPacks = (signal?: AbortSignal) => apiFetch<StarterPackDto[]>('/api/v1/admin/actions/starter-packs', { signal });

export const createStarterPack = (packId: string, items: { itemId: string; values: Record<string, string> }[]) =>
  apiFetch<ApiSchema<'CreateStarterPackResponse'>>(`/api/v1/admin/actions/starter-packs/${encodeURIComponent(packId)}/create`, {
    method: 'POST',
    body: JSON.stringify({ items }),
  });

export type RecipeWizardContextDto = ApiSchema<'RecipeWizardContextDto'>;

export type RecipeChannelPointRewardDto = ApiSchema<'RecipeChannelPointRewardDto'>;

export type CreateFromRecipeRequest = ApiSchema<'CreateFromRecipeRequest'>;

export type CreateFromRecipeResponse = ApiSchema<'CreateFromRecipeResponse'>;

export const fetchRecipeWizardContext = (signal?: AbortSignal) =>
  apiFetch<RecipeWizardContextDto>('/api/v1/admin/actions/recipes/context', { signal });

export const fetchRecipeChannelPointRewards = (signal?: AbortSignal) =>
  apiFetch<RecipeChannelPointRewardDto[]>('/api/v1/admin/actions/recipes/channel-point-rewards', { signal });

export const testRecipeFireworks = (payload: ApiSchema<'RecipeFireworksTestRequest'>) =>
  apiFetch<void>('/api/v1/admin/actions/recipes/fireworks-test', { method: 'POST', body: JSON.stringify(payload) });

export const createActionFromRecipe = (
  recipeId: string,
  payload: Omit<CreateFromRecipeRequest, 'commandUserCooldown' | 'commandGlobalCooldown'> &
    Partial<Pick<CreateFromRecipeRequest, 'commandUserCooldown' | 'commandGlobalCooldown'>>,
) =>
  apiFetch<CreateFromRecipeResponse>(`/api/v1/admin/actions/recipes/${encodeURIComponent(recipeId)}/create`, {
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

// --- CP-3.4B Deep Actions Sub-Dialogs & Trigger Metadata APIs ---

export type TriggerCategoryDto = ApiSchema<'TriggerCategoryDto'>;

export type TriggerCatalogItemDto = ApiSchema<'TriggerCatalogItemDto'>;

export type TwitchEventMetaDto = ApiSchema<'TwitchEventMetaDto'>;

export type FishTypeTriggerOptionDto = ApiSchema<'FishTypeTriggerOptionDto'>;

export type CustomPowerUpOptionDto = ApiSchema<'CustomPowerUpOptionDto'>;
export type TriggerMetadataResponse = ApiSchema<'TriggerMetadataResponse'>;

export type AvailableVariableDto = ApiSchema<'AvailableVariableDto'>;

export type ValidationIssueDto = ApiSchema<'ValidationIssueDto'>;

export type ValidationSummaryResponse = ApiSchema<'ValidationSummaryResponse'>;

export type ActionApiInfoResponse = ApiSchema<'ActionApiInfoResponse'>;

export interface ExportPackageRequest {
  scope: 'SelectedAction' | 'SelectedGroup' | 'AllActions';
  selectedActionId?: string | null;
  selectedGroup?: string | null;
  includeTriggers: boolean;
  includeQueueName: boolean;
  includeGroup: boolean;
}

export type ExportPackageResponse = ApiSchema<'ExportPackageResponse'>;

export type ImportResourcePlanDto = ApiSchema<'ImportResourcePlanDto'>;

export type ImportPreviewResponse = ApiSchema<'ImportPreviewResponse'>;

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

export type ImportExecuteResponse = ApiSchema<'ImportExecuteResponse'>;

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
