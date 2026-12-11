import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type AppGeneralSettingsDto = ApiSchema<'AppGeneralSettingsDto'>;

export type AppRetentionDto = ApiSchema<'AppRetentionDto'>;

export type FeatureServiceDto = ApiSchema<'FeatureServiceDto'>;

export type ScheduledJobDto = ApiSchema<'ScheduledJobDto'>;

export interface SaveScheduledJobRequest {
  name: string;
  enabled: boolean;
  cron: string;
  runOnStartup: boolean;
}

export const APP_TEXT_LIMITS = { title: 100, location: 100, url: 2048 } as const;

export const APP_RETENTION_LIMITS = {
  chatHistoryMonths: { min: 0, max: 120, defaultValue: 12 },
  ipLogMonths: { min: 0, max: 120, defaultValue: 6 },
  ttsMaxAgeHours: { min: 0, max: 720, defaultValue: 1 },
  clipsMaxAgeDays: { min: 0, max: 3650, defaultValue: 30 },
  usageAnalyticsDays: { min: 1, max: 3650, defaultValue: 365 },
} as const;

const BASE = '/api/v1/admin/app-settings';

export function fetchAppGeneral(signal?: AbortSignal): Promise<AppGeneralSettingsDto> {
  return apiFetch<AppGeneralSettingsDto>(`${BASE}/general`, { signal });
}

export function saveApplicationTitle(applicationTitle: string): Promise<AppGeneralSettingsDto> {
  return apiFetch<AppGeneralSettingsDto>(`${BASE}/general/title`, { method: 'PUT', body: JSON.stringify({ applicationTitle }) });
}

export function saveWeatherLocation(location: string): Promise<AppGeneralSettingsDto> {
  return apiFetch<AppGeneralSettingsDto>(`${BASE}/general/weather-location`, { method: 'PUT', body: JSON.stringify({ location }) });
}

export function saveSupportLinks(starCitizenReferralUrl: string): Promise<AppGeneralSettingsDto> {
  return apiFetch<AppGeneralSettingsDto>(`${BASE}/general/support-links`, {
    method: 'PUT',
    body: JSON.stringify({ starCitizenReferralUrl }),
  });
}

export function fetchAppRetention(signal?: AbortSignal): Promise<AppRetentionDto> {
  return apiFetch<AppRetentionDto>(`${BASE}/retention`, { signal });
}

export function saveAppRetention(body: AppRetentionDto): Promise<AppRetentionDto> {
  return apiFetch<AppRetentionDto>(`${BASE}/retention`, { method: 'PUT', body: JSON.stringify(body) });
}

export function fetchFeatureServices(signal?: AbortSignal): Promise<FeatureServiceDto[]> {
  return apiFetch<FeatureServiceDto[]>(`${BASE}/features`, { signal });
}

export function setFeatureEnabled(key: string, enabled: boolean): Promise<FeatureServiceDto[]> {
  return apiFetch<FeatureServiceDto[]>(`${BASE}/features/${encodeURIComponent(key)}/enabled`, {
    method: 'PUT',
    body: JSON.stringify({ enabled }),
  });
}

export function restartFeature(key: string): Promise<FeatureServiceDto[]> {
  return apiFetch<FeatureServiceDto[]>(`${BASE}/features/${encodeURIComponent(key)}/restart`, { method: 'POST' });
}

export function fetchScheduledJobs(signal?: AbortSignal): Promise<ScheduledJobDto[]> {
  return apiFetch<ScheduledJobDto[]>(`${BASE}/jobs`, { signal });
}

export function saveScheduledJobs(jobs: SaveScheduledJobRequest[]): Promise<ScheduledJobDto[]> {
  return apiFetch<ScheduledJobDto[]>(`${BASE}/jobs`, { method: 'PUT', body: JSON.stringify({ jobs }) });
}

export function refreshEmoteCache(): Promise<{ count: number }> {
  return apiFetch<{ count: number }>(`${BASE}/emotes/refresh`, { method: 'POST' });
}
