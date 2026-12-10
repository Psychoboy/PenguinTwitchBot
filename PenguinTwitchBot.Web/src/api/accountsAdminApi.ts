import { apiFetch } from './client';

export interface BotAuthStatusDto {
  broadcasterName: string | null;
  broadcasterUserId: string | null;
  streamerConnected: boolean;
  streamerStatus: string;
  botUsername: string | null;
  botTokenValid: boolean;
  clientId: string | null;
  hasClientSecret: boolean;
  hasExtensionSecret: boolean;
}

/** A null secret keeps the stored value; an empty extension secret clears it. */
export interface SaveTwitchAppConfigRequest {
  broadcasterName: string;
  botUsername: string;
  clientId: string;
  clientSecret: string | null;
  extensionSecret: string | null;
}

export interface BotAuthActionResultDto {
  success: boolean;
  message: string;
  status: BotAuthStatusDto;
}

export const STREAMER_SIGN_IN_URL = '/streamersignin';
export const BOT_SIGN_IN_URL = '/botsignin';
export const SECRET_MAX = 500;
export const CLIENT_ID_MAX = 100;
export const TWITCH_LOGIN_PATTERN = /^[A-Za-z0-9_]{1,25}$/;

const BOT_AUTH = '/api/v1/admin/bot-auth';

export function fetchBotAuthStatus(signal?: AbortSignal): Promise<BotAuthStatusDto> {
  return apiFetch<BotAuthStatusDto>(BOT_AUTH, { signal });
}

export function saveTwitchAppConfig(request: SaveTwitchAppConfigRequest): Promise<BotAuthStatusDto> {
  return apiFetch<BotAuthStatusDto>(`${BOT_AUTH}/app-config`, { method: 'PUT', body: JSON.stringify(request) });
}

export function validateStreamerToken(): Promise<BotAuthActionResultDto> {
  return apiFetch<BotAuthActionResultDto>(`${BOT_AUTH}/streamer/validate`, { method: 'POST' });
}

export function refreshBotToken(): Promise<BotAuthActionResultDto> {
  return apiFetch<BotAuthActionResultDto>(`${BOT_AUTH}/bot/refresh`, { method: 'POST' });
}

export function sendBotTestPing(): Promise<BotAuthActionResultDto> {
  return apiFetch<BotAuthActionResultDto>(`${BOT_AUTH}/bot/ping`, { method: 'POST' });
}

/** Returns a validation message, or null when the Base64 secret decodes to at least 16 bytes. */
export function extensionSecretError(value: string): string | null {
  const trimmed = value.trim();
  if (!trimmed) return null;
  if (trimmed.length > SECRET_MAX) return `Extension secret must be at most ${SECRET_MAX} characters.`;
  try {
    return atob(trimmed).length < 16 ? 'Extension secret must decode to at least 16 bytes (128 bits).' : null;
  } catch {
    return 'Extension secret must be a valid Base64 string.';
  }
}

export interface YoutubeIntegrationDto {
  hasApiKey: boolean;
  songLookupUrl: string;
  songLookupJsonPath: string;
  songLookupApiFallback: boolean;
  defaultSongLookupUrl: string;
}

export interface DiscordIntegrationDto {
  hasToken: boolean;
  serverId: string;
  broadcastChannelId: string;
  pingRoleId: string;
  memberRoleId: string;
  connected: boolean;
}

export interface IntegrationSettingsDto {
  youtube: YoutubeIntegrationDto;
  discord: DiscordIntegrationDto;
  weather: { hasApiKey: boolean; defaultLocation: string };
  openAi: { hasApiKey: boolean };
}

export interface IntegrationTestResultDto {
  success: boolean;
  statusCode: number;
  summary: string;
  details: string | null;
  errorMessage: string | null;
  latencyMs: number;
}

export interface DiscordOptionDto {
  id: string;
  name: string;
}

export interface DiscordLookupDto {
  guilds: DiscordOptionDto[];
  channels: DiscordOptionDto[];
  roles: DiscordOptionDto[];
}

export type IntegrationProvider = 'youtube' | 'discord' | 'weather' | 'openai';

export const INTEGRATION_URL_MAX = 1000;
export const INTEGRATION_JSON_PATH_MAX = 200;
export const INTEGRATION_LOCATION_MAX = 100;

const INTEGRATIONS = '/api/v1/admin/integrations';

export function fetchIntegrationSettings(signal?: AbortSignal): Promise<IntegrationSettingsDto> {
  return apiFetch<IntegrationSettingsDto>(INTEGRATIONS, { signal });
}

/** For every secret, null keeps the stored value and an empty string clears it. */
export function saveYoutubeIntegration(request: {
  apiKey: string | null;
  songLookupUrl: string;
  songLookupJsonPath: string;
  songLookupApiFallback: boolean;
}): Promise<IntegrationSettingsDto> {
  return apiFetch<IntegrationSettingsDto>(`${INTEGRATIONS}/youtube`, { method: 'PUT', body: JSON.stringify(request) });
}

export function saveDiscordIntegration(request: {
  token: string | null;
  serverId: string;
  broadcastChannelId: string;
  pingRoleId: string;
  memberRoleId: string;
  restartService: boolean;
}): Promise<{ restarted: boolean; settings: IntegrationSettingsDto }> {
  return apiFetch<{ restarted: boolean; settings: IntegrationSettingsDto }>(`${INTEGRATIONS}/discord`, {
    method: 'PUT',
    body: JSON.stringify(request),
  });
}

export function restartDiscordService(): Promise<IntegrationSettingsDto> {
  return apiFetch<IntegrationSettingsDto>(`${INTEGRATIONS}/discord/restart`, { method: 'POST' });
}

/** A null token uses the stored token (and the running bot's cache when connected). */
export function lookupDiscord(token: string | null, serverId: string | null): Promise<DiscordLookupDto> {
  return apiFetch<DiscordLookupDto>(`${INTEGRATIONS}/discord/lookup`, {
    method: 'POST',
    body: JSON.stringify({ token, serverId }),
  });
}

export function saveWeatherIntegration(request: { apiKey: string | null; defaultLocation: string }): Promise<IntegrationSettingsDto> {
  return apiFetch<IntegrationSettingsDto>(`${INTEGRATIONS}/weather`, { method: 'PUT', body: JSON.stringify(request) });
}

export function saveOpenAiIntegration(request: { apiKey: string | null }): Promise<IntegrationSettingsDto> {
  return apiFetch<IntegrationSettingsDto>(`${INTEGRATIONS}/openai`, { method: 'PUT', body: JSON.stringify(request) });
}

/** A null key tests the stored value. */
export function testIntegration(provider: IntegrationProvider, apiKey: string | null, location?: string | null): Promise<IntegrationTestResultDto> {
  return apiFetch<IntegrationTestResultDto>(`${INTEGRATIONS}/test/${provider}`, {
    method: 'POST',
    body: JSON.stringify({ apiKey, location: location ?? null }),
  });
}

/** Maps a secret field to the request value: "" clears, a typed value replaces, and null keeps the stored one. */
export function secretRequestValue(typed: string, clear: boolean): string | null {
  if (clear) return '';
  const trimmed = typed.trim();
  return trimmed ? trimmed : null;
}
