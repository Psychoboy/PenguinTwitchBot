import { apiFetch } from './client';
import type { ChatGameSettingSectionDto } from './gamesAdminApi';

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

export type AnnouncementSeverity = 'Info' | 'Success' | 'Warning' | 'Error';
export type AnnouncementStatus = 'Active' | 'Scheduled' | 'Expired';

export interface AnnouncementAdminDto {
  id: string;
  revision: string;
  message: string;
  messageHtml: string;
  severity: AnnouncementSeverity;
  startDate: string | null;
  endDate: string | null;
  status: AnnouncementStatus;
}

export interface SaveAnnouncementRequest {
  message: string;
  severity: AnnouncementSeverity;
  startDate: string | null;
  endDate: string | null;
  expectedRevision: string | null;
}

export const ANNOUNCEMENT_MESSAGE_MAX = 4000;

export function fetchAnnouncements(signal?: AbortSignal): Promise<AnnouncementAdminDto[]> {
  return apiFetch<AnnouncementAdminDto[]>('/api/v1/admin/announcements', { signal });
}

export function createAnnouncement(request: SaveAnnouncementRequest): Promise<AnnouncementAdminDto> {
  return apiFetch<AnnouncementAdminDto>('/api/v1/admin/announcements', { method: 'POST', body: JSON.stringify(request) });
}

export function updateAnnouncement(id: string, request: SaveAnnouncementRequest): Promise<AnnouncementAdminDto> {
  return apiFetch<AnnouncementAdminDto>(`/api/v1/admin/announcements/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(request),
  });
}

export function deleteAnnouncement(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/admin/announcements/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export interface PointTypeOptionDto {
  id: string;
  name: string;
}

export interface RaidRewardSettingsDto {
  enabled: boolean;
  pointTypeId: string | null;
  pointsToAward: number;
  timeWindowMinutes: number;
  message: string;
  subscriberMessage: string;
  announcementTemplate: string;
  subscriberExtendedTemplate: string;
  postAnnouncement: boolean;
  postReminders: boolean;
}

export interface RaidRewardsStateDto {
  settings: RaidRewardSettingsDto;
  pointTypes: PointTypeOptionDto[];
}

export interface PreviewSegmentDto {
  text: string;
  emoteUrl: string | null;
}

export const RAID_REWARD_WINDOW_MIN = 1;
export const RAID_REWARD_WINDOW_MAX = 120;
export const RAID_REWARD_MESSAGE_MAX = 500;
export const RAID_REWARD_TEMPLATE_MAX = 500;
export const RAID_REWARD_PREVIEW_MAX = 2000;

export function fetchRaidRewards(signal?: AbortSignal): Promise<RaidRewardsStateDto> {
  return apiFetch<RaidRewardsStateDto>('/api/v1/admin/raid-rewards', { signal });
}

export function saveRaidRewards(settings: RaidRewardSettingsDto): Promise<void> {
  return apiFetch<void>('/api/v1/admin/raid-rewards', { method: 'PUT', body: JSON.stringify(settings) });
}

export function previewRaidReward(text: string, signal?: AbortSignal): Promise<PreviewSegmentDto[]> {
  return apiFetch<PreviewSegmentDto[]>('/api/v1/admin/raid-rewards/preview', {
    method: 'POST',
    body: JSON.stringify({ text }),
    signal,
  });
}

export type SettingsProviderGroup = 'loyalty' | 'activities';

export interface SettingsProviderSummaryDto {
  id: string;
  group: SettingsProviderGroup;
  title: string;
  description: string | null;
  featureKey: string;
  featureEnabled: boolean;
}

export interface SettingsProviderDto extends SettingsProviderSummaryDto {
  pointsGameName: string | null;
  pointTypes: PointTypeOptionDto[];
  selectedPointTypeId: string | null;
  sections: ChatGameSettingSectionDto[];
  values: Record<string, unknown>;
}

export function fetchSettingsProviders(group: SettingsProviderGroup, signal?: AbortSignal): Promise<SettingsProviderSummaryDto[]> {
  return apiFetch<SettingsProviderSummaryDto[]>(`/api/v1/admin/settings-providers?group=${encodeURIComponent(group)}`, { signal });
}

export function fetchSettingsProvider(id: string, signal?: AbortSignal): Promise<SettingsProviderDto> {
  return apiFetch<SettingsProviderDto>(`/api/v1/admin/settings-providers/${encodeURIComponent(id)}`, { signal });
}

export function saveSettingsProvider(id: string, values: Record<string, unknown>, pointTypeId: string | null): Promise<void> {
  return apiFetch<void>(`/api/v1/admin/settings-providers/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify({ values, pointTypeId }),
  });
}

export interface PointTypeCommandsDto {
  add: string;
  remove: string;
  get: string;
  set: string;
  addActive: string;
}

export interface PassivePointsDto {
  enabled: boolean;
  intervalMinutes: number;
  allViewers: number;
  activeViewers: number;
  subscribers: number;
}

export interface PointTypeAdminDto {
  id: string;
  name: string;
  description: string;
  commands: PointTypeCommandsDto;
  passive: PassivePointsDto;
}

export interface SavePointTypeRequest {
  name: string;
  description: string;
  commands: PointTypeCommandsDto;
}

export interface MiscPointAssignmentDto {
  gameName: string;
  pointTypeId: string;
  pointTypeName: string;
}

export interface MaxBetEntryDto {
  pointTypeId: string;
  pointTypeName: string;
  maxBet: number;
}

export interface MaxBetsDto {
  maximumAllowed: number;
  entries: MaxBetEntryDto[];
}

export interface TaxPolicyDto {
  pointTypeId: string;
  pointTypeName: string;
  enabled: boolean;
  inactiveDays: number;
  minimumBalance: number;
  percentage: number;
  maximumDeduction: number;
}

export type SaveTaxPolicyRequest = Omit<TaxPolicyDto, 'pointTypeId' | 'pointTypeName'>;

export const POINT_TYPE_NAME_MAX = 50;
export const POINT_TYPE_DESCRIPTION_MAX = 250;
export const POINT_COMMAND_MAX = 50;
export const PASSIVE_INTERVAL_MIN = 1;
export const PASSIVE_INTERVAL_MAX = 1440;
export const TAX_INACTIVE_DAYS_MAX = 3650;

const POINT_SETTINGS = '/api/v1/admin/point-settings';

export function fetchPointTypes(signal?: AbortSignal): Promise<PointTypeAdminDto[]> {
  return apiFetch<PointTypeAdminDto[]>(`${POINT_SETTINGS}/point-types`, { signal });
}

export function createPointType(request: SavePointTypeRequest): Promise<PointTypeAdminDto> {
  return apiFetch<PointTypeAdminDto>(`${POINT_SETTINGS}/point-types`, { method: 'POST', body: JSON.stringify(request) });
}

export function updatePointType(id: string, request: SavePointTypeRequest): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/point-types/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(request),
  });
}

export function deletePointType(id: string): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/point-types/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function savePassivePoints(id: string, passive: PassivePointsDto): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/point-types/${encodeURIComponent(id)}/passive`, {
    method: 'PUT',
    body: JSON.stringify(passive),
  });
}

export function fetchMiscAssignments(signal?: AbortSignal): Promise<MiscPointAssignmentDto[]> {
  return apiFetch<MiscPointAssignmentDto[]>(`${POINT_SETTINGS}/misc-assignments`, { signal });
}

export function saveMiscAssignment(gameName: string, pointTypeId: string): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/misc-assignments/${encodeURIComponent(gameName)}`, {
    method: 'PUT',
    body: JSON.stringify({ pointTypeId }),
  });
}

export function fetchMaxBets(signal?: AbortSignal): Promise<MaxBetsDto> {
  return apiFetch<MaxBetsDto>(`${POINT_SETTINGS}/max-bets`, { signal });
}

export function saveMaxBet(pointTypeId: string, maxBet: number): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/max-bets/${encodeURIComponent(pointTypeId)}`, {
    method: 'PUT',
    body: JSON.stringify({ maxBet }),
  });
}

export function fetchTaxPolicies(signal?: AbortSignal): Promise<TaxPolicyDto[]> {
  return apiFetch<TaxPolicyDto[]>(`${POINT_SETTINGS}/tax`, { signal });
}

export function saveTaxPolicy(pointTypeId: string, policy: SaveTaxPolicyRequest): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/tax/${encodeURIComponent(pointTypeId)}`, {
    method: 'PUT',
    body: JSON.stringify(policy),
  });
}

export function fetchTopPointType(signal?: AbortSignal): Promise<{ pointTypeId: string }> {
  return apiFetch<{ pointTypeId: string }>(`${POINT_SETTINGS}/top`, { signal });
}

export function saveTopPointType(pointTypeId: string): Promise<void> {
  return apiFetch<void>(`${POINT_SETTINGS}/top`, { method: 'PUT', body: JSON.stringify({ pointTypeId }) });
}
