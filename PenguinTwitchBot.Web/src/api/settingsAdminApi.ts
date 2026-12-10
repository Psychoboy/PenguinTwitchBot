import { apiFetch } from './client';

export interface ChannelPointRewardDto {
  id: string;
  title: string;
  cost: number;
  prompt: string | null;
  isEnabled: boolean;
  isPaused: boolean;
  isUserInputRequired: boolean;
  backgroundColor: string | null;
  shouldRedemptionsSkipQueue: boolean;
  isMaxPerStreamEnabled: boolean;
  maxPerStream: number | null;
  isMaxPerUserPerStreamEnabled: boolean;
  maxPerUserPerStream: number | null;
  isGlobalCooldownEnabled: boolean;
  globalCooldownSeconds: number | null;
  isOwned: boolean;
}

export type SaveChannelPointRewardRequest = Omit<ChannelPointRewardDto, 'id' | 'isOwned'>;

export const CHANNEL_POINT_TITLE_MAX = 45;
export const CHANNEL_POINT_PROMPT_MAX = 200;
export const CHANNEL_POINT_COOLDOWN_MAX = 604800;

export function fetchChannelPointRewards(signal?: AbortSignal): Promise<ChannelPointRewardDto[]> {
  return apiFetch<ChannelPointRewardDto[]>('/api/v1/channel-points', { signal });
}

export function createChannelPointReward(request: SaveChannelPointRewardRequest): Promise<void> {
  return apiFetch<void>('/api/v1/channel-points', { method: 'POST', body: JSON.stringify(request) });
}

export function updateChannelPointReward(id: string, request: SaveChannelPointRewardRequest): Promise<void> {
  return apiFetch<void>(`/api/v1/channel-points/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(request),
  });
}

export function deleteChannelPointReward(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/channel-points/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export type VoiceEngine = 'Kokoro' | 'Piper' | 'Google' | string;

export interface VoiceDto {
  type: VoiceEngine;
  name: string;
  languageCode: string | null;
  sex: string;
}

export interface RegisteredVoiceDto extends VoiceDto {
  id: string;
}

export interface UserVoiceDto extends RegisteredVoiceDto {
  username: string;
}

export interface PiperVoiceDto extends VoiceDto {
  isCompatible: boolean;
  isDownloaded: boolean;
}

export interface PiperCachedModelDto {
  key: string;
  sizeBytes: number;
}

export interface GoogleEngineStatusDto {
  configured: boolean;
  voiceCount: number;
  refreshedUtc: string | null;
}

export interface VoicesStateDto {
  ttsEnabled: boolean;
  kokoroThreads: number;
  maxKokoroThreads: number;
  registeredVoices: RegisteredVoiceDto[];
  userVoices: UserVoiceDto[];
  google: GoogleEngineStatusDto;
  piperCachedModels: PiperCachedModelDto[];
}

export interface GoogleVoiceCatalogDto {
  configured: boolean;
  refreshedUtc: string | null;
  voices: VoiceDto[];
}

export const VOICE_PREVIEW_TEXT_MAX = 200;

export function fetchVoicesState(signal?: AbortSignal): Promise<VoicesStateDto> {
  return apiFetch<VoicesStateDto>('/api/v1/voices', { signal });
}

export function fetchKokoroVoices(signal?: AbortSignal): Promise<VoiceDto[]> {
  return apiFetch<VoiceDto[]>('/api/v1/voices/library/kokoro', { signal });
}

export function fetchPiperVoices(signal?: AbortSignal): Promise<PiperVoiceDto[]> {
  return apiFetch<PiperVoiceDto[]>('/api/v1/voices/library/piper', { signal });
}

export function fetchGoogleVoices(signal?: AbortSignal): Promise<GoogleVoiceCatalogDto> {
  return apiFetch<GoogleVoiceCatalogDto>('/api/v1/voices/library/google', { signal });
}

export function refreshGoogleVoices(): Promise<GoogleVoiceCatalogDto> {
  return apiFetch<GoogleVoiceCatalogDto>('/api/v1/voices/library/google/refresh', { method: 'POST' });
}

export function deletePiperModel(key: string): Promise<void> {
  return apiFetch<void>(`/api/v1/voices/piper/models/${encodeURIComponent(key)}`, { method: 'DELETE' });
}

function toVoicePayload(voice: VoiceDto): VoiceDto {
  return { type: voice.type, name: voice.name, languageCode: voice.languageCode, sex: voice.sex };
}

export function registerVoice(voice: VoiceDto): Promise<void> {
  return apiFetch<void>('/api/v1/voices/registered', { method: 'POST', body: JSON.stringify(toVoicePayload(voice)) });
}

export function deleteRegisteredVoice(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/voices/registered/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function assignUserVoice(username: string, voice: VoiceDto): Promise<void> {
  return apiFetch<void>('/api/v1/voices/users', {
    method: 'POST',
    body: JSON.stringify({ username, voice: toVoicePayload(voice) }),
  });
}

export function deleteUserVoice(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/voices/users/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function updateKokoroThreads(threads: number): Promise<void> {
  return apiFetch<void>('/api/v1/voices/settings/kokoro-threads', {
    method: 'PUT',
    body: JSON.stringify({ threads }),
  });
}

export function previewVoice(voice: VoiceDto, text?: string): Promise<{ url: string }> {
  return apiFetch<{ url: string }>('/api/v1/voices/preview', {
    method: 'POST',
    body: JSON.stringify({ ...toVoicePayload(voice), text: text?.trim() ? text.trim() : null }),
  });
}

export function deleteVoicePreview(url: string): Promise<void> {
  return apiFetch<void>(`/api/v1/voices/preview?url=${encodeURIComponent(url)}`, { method: 'DELETE' });
}
