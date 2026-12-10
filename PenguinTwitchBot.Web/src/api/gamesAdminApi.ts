import { apiFetch } from './client';

export interface GamePacingDto {
  pacingMode: 'Quiet' | 'Normal' | 'Blitz' | string;
  globalMinigameGapSeconds: number;
  suppressCooldownChatMessages: boolean;
  suppressAutomatedPointAddChatMessages: boolean;
  remainingGapSeconds: number;
}

export interface GameHubItemDto {
  id: string;
  title: string;
  kind: 'Overlay' | 'Chat' | string;
  route: string;
  defaultCommandName: string;
  commandLabel: string;
  featureKey: string;
  enabled: boolean;
  hasFeature: boolean;
  description: string;
  helpTopic: string | null;
  hasOutcomeAutomations: boolean;
}

export interface GamesHubResponseDto {
  pacing: GamePacingDto;
  dropGamesEnabled: boolean;
  games: GameHubItemDto[];
}

export interface RafflePointTypeOptionDto {
  id: string;
  name: string;
}

export interface RaffleDefaultItemDto {
  raffleNames: string[];
  pointGameName: string;
  hasExplicitPointTypeOverride: boolean;
  isDynamic: boolean;
  isOwnedByOtherSettingsSurface: boolean;
  pointTypeId: string | null;
}

export interface RaffleDefaultsResponseDto {
  pointTypes: RafflePointTypeOptionDto[];
  entries: RaffleDefaultItemDto[];
}

export interface ChatGameCommandDto {
  id: string;
  commandName: string;
  customCommandName: string;
  cooldowns: string;
  disabled: boolean;
  disabledByFeature: boolean;
}

export interface ChatGameSettingFieldDto {
  key: string;
  label: string;
  fieldType: 'Int' | 'Double' | 'String' | 'Bool' | string;
  helperText: string | null;
  min: number | null;
  max: number | null;
  required: boolean;
}

export interface ChatGameSettingSectionDto {
  title: string;
  description: string | null;
  columns: number;
  fields: ChatGameSettingFieldDto[];
}

export interface ChatGameExtraActionDto {
  index: number;
  label: string;
  color: string;
}

export interface ChatGameSettingsResponseDto {
  id: string;
  title: string;
  description: string;
  defaultCommandName: string;
  featureKey: string;
  enabled: boolean;
  hasFeature: boolean;
  helpTopic: string | null;
  hasOutcomeAutomations: boolean;
  commands: ChatGameCommandDto[];
  pointsGameName: string | null;
  pointTypes: RafflePointTypeOptionDto[];
  selectedPointTypeId: string | null;
  sections: ChatGameSettingSectionDto[];
  values: Record<string, unknown>;
  extraActions: ChatGameExtraActionDto[];
}

export interface LinkedAutomationActionDto {
  id: string;
  name: string;
  enabled: boolean;
  triggerEnabled: boolean;
}

export interface OutcomeVariableDto {
  name: string;
  description: string;
  exampleValue: string;
}

export interface GameOutcomeItemDto {
  eventType: string;
  displayName: string;
  suggestedMessage: string;
  defaultAddPoints: boolean;
  defaultAddMessage: boolean;
  defaultAmountExpression: string;
  supportsPrizeFilter: boolean;
  variables: OutcomeVariableDto[];
  linkedActions: LinkedAutomationActionDto[];
}

export interface AutomationActionOptionDto {
  id: string;
  name: string;
  enabled: boolean;
}

export interface GameAutomationsResponseDto {
  defaultCommandName: string;
  hasWinAndBullseyeWarning: boolean;
  outcomes: GameOutcomeItemDto[];
  allActions: AutomationActionOptionDto[];
  pointTypes: string[];
  operations: string[];
  prizeLabels: string[];
}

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

export interface GameThemesResponseDto {
  dropGamesEnabled: boolean;
  themes: DropGameThemeDto[];
  soundFallbacks: Record<string, string>;
}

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
