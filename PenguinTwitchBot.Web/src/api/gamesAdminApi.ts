import { apiFetch } from './client';
import type { ApiSchema, ApiSchemaWith } from './generated';

export type GamePacingDto = ApiSchema<'GamePacingDto'>;

export type GameHubItemDto = ApiSchema<'GameHubItemDto'>;

export type GamesHubResponseDto = ApiSchema<'GamesHubResponseDto'>;

export type RafflePointTypeOptionDto = ApiSchema<'RafflePointTypeOptionDto'>;

export type RaffleDefaultItemDto = ApiSchema<'RaffleDefaultItemDto'>;

export type RaffleDefaultsResponseDto = ApiSchema<'RaffleDefaultsResponseDto'>;

export type ChatGameCommandDto = ApiSchema<'ChatGameCommandDto'>;

export type ChatGameSettingFieldDto = ApiSchema<'ChatGameSettingFieldDto'>;

export type ChatGameSettingSectionDto = ApiSchema<'ChatGameSettingSectionDto'>;

export type ChatGameExtraActionDto = ApiSchema<'ChatGameExtraActionDto'>;

export type ChatGameSettingsResponseDto = ApiSchema<'ChatGameSettingsResponseDto'>;

export type LinkedAutomationActionDto = ApiSchema<'LinkedAutomationActionDto'>;

export type OutcomeVariableDto = ApiSchema<'OutcomeVariableDto'>;

export type GameOutcomeItemDto = ApiSchema<'GameOutcomeItemDto'>;

export type AutomationActionOptionDto = ApiSchema<'AutomationActionOptionDto'>;

export type GameAutomationsResponseDto = ApiSchema<'GameAutomationsResponseDto'>;

export interface CreateGameAutomationRequest {
  defaultCommandName: string;
  gameTitle: string;
  eventType: string;
  prizeLabel?: string | null;
  createNewAction: boolean;
  newActionName?: string;
  addPointsSubAction: boolean;
  pointTypeName?: string;
  operation?: string;
  targetUser?: string;
  amountExpression?: string;
  addMessageSubAction: boolean;
  messageTemplate?: string;
  existingActionId?: string | null;
}

export interface DropGameSoundConfigDto {
  enabled: boolean;
  audioFile: string;
  volume: number;
  volumeDb?: number | null;
}

export interface DropGameSoundOverrideDto {
  override: boolean;
  enabled: boolean;
  audioFile: string;
  volume: number;
  volumeDb?: number | null;
}

export interface DropGameThemeDto {
  id: string;
  name: string;
  isStock: boolean;
  seasonPreset: string;
  enableBackgroundParticles: boolean;
  particleType: string;
  particleDensity: number;
  enableLandingParticles: boolean;
  landingParticleType: string;
  landingParticleDensity: number;
  primaryColor: string;
  secondaryColor: string;
  accentColor: string;
  targetColor: string;
  textColor: string;
  defaultCharacterImageUrl: string;
  defaultDropletImageUrl: string;
  parachuteCanopyImageUrl: string;
  targetPlatformImageUrl: string;
  plinkoBoardBackgroundImageUrl: string;
  plinkoPegImageUrl: string;
  plinkoWinningSlotImageUrl: string;
  plinkoDividerImageUrl: string;
  balloonCanopyImageUrl: string;
  balloonCloudPlatformImageUrl: string;
  balloonDebrisImageUrl: string;
  balloonDartImageUrl: string;
  balloonAnvilImageUrl: string;
  balloonNudgeImageUrl: string;
  balloonWindGustImageUrl: string;
  curlingStoneImageUrl: string;
  curlingHouseImageUrl: string;
  golfBallImageUrl: string;
  golfFlagPinImageUrl: string;
  golfGreenImageUrl: string;
  racingVehicleImageUrl: string;
  racingTrackImageUrl: string;
  racingHazardImageUrl: string;
  racingBoostImageUrl: string;
  [soundKey: string]: unknown;
}

export type GameThemesResponseDto = ApiSchemaWith<'GameThemesResponseDto', { themes: DropGameThemeDto[] }>;

export function fetchGamesHub(signal?: AbortSignal) {
  return apiFetch<GamesHubResponseDto>('/api/v1/admin/games/hub', { signal });
}

export function updateGamePacing(payload: Omit<GamePacingDto, 'remainingGapSeconds'>) {
  return apiFetch<GamePacingDto>('/api/v1/admin/games/pacing', {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function resetGamePacingGap() {
  return apiFetch<GamePacingDto>('/api/v1/admin/games/pacing/reset-gap', { method: 'POST' });
}

export function setGameFeatureEnabled(featureKey: string, enabled: boolean) {
  return apiFetch<void>(`/api/v1/admin/games/feature/${encodeURIComponent(featureKey)}`, {
    method: 'PUT',
    body: JSON.stringify({ enabled }),
  });
}

export function fetchRaffleDefaults(signal?: AbortSignal) {
  return apiFetch<RaffleDefaultsResponseDto>('/api/v1/admin/games/raffles', { signal });
}

export function saveRaffleDefault(pointGameName: string, pointTypeId: string) {
  return apiFetch<void>(`/api/v1/admin/games/raffles/${encodeURIComponent(pointGameName)}`, {
    method: 'PUT',
    body: JSON.stringify({ pointTypeId }),
  });
}

export function fetchChatGameSettings(gameId: string, signal?: AbortSignal) {
  return apiFetch<ChatGameSettingsResponseDto>(`/api/v1/admin/games/chat/${encodeURIComponent(gameId)}`, { signal });
}

export function saveChatGameSettings(gameId: string, values: Record<string, unknown>, pointTypeId?: string | null) {
  return apiFetch<void>(`/api/v1/admin/games/chat/${encodeURIComponent(gameId)}`, {
    method: 'PUT',
    body: JSON.stringify({ values, pointTypeId: pointTypeId ?? null }),
  });
}

export function runChatGameExtraAction(gameId: string, index: number) {
  return apiFetch<void>(`/api/v1/admin/games/chat/${encodeURIComponent(gameId)}/actions/${index}`, {
    method: 'POST',
  });
}

export function fetchGameAutomations(defaultCommandName: string, gameTitle?: string, signal?: AbortSignal) {
  const qs = new URLSearchParams({ defaultCommandName });
  if (gameTitle) qs.set('gameTitle', gameTitle);
  return apiFetch<GameAutomationsResponseDto>(`/api/v1/admin/games/automations?${qs.toString()}`, { signal });
}

export function previewAutomationAmount(payload: {
  defaultCommandName: string;
  eventType: string;
  operation: string;
  pointTypeName: string;
  amountExpression: string;
}) {
  return apiFetch<{ valid: boolean; message: string }>('/api/v1/admin/games/automations/preview-amount', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function createGameAutomation(payload: CreateGameAutomationRequest) {
  return apiFetch<{ actionId: string; actionName: string }>('/api/v1/admin/games/automations', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function fetchGameThemes(signal?: AbortSignal) {
  return apiFetch<GameThemesResponseDto>('/api/v1/admin/games/themes', { signal });
}

export function saveGameThemes(themes: DropGameThemeDto[]) {
  return apiFetch<GameThemesResponseDto>('/api/v1/admin/games/themes', {
    method: 'PUT',
    body: JSON.stringify({ themes }),
  });
}

export function restoreStockGameThemes() {
  return apiFetch<GameThemesResponseDto>('/api/v1/admin/games/themes/restore-stock', {
    method: 'POST',
  });
}
