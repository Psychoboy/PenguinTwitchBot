import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type BootstrapUserDto = ApiSchema<'BootstrapUserDto'>;

export type SupportLinksDto = ApiSchema<'SupportLinksDto'>;

export type AppBootstrapDto = ApiSchema<'AppBootstrapDto'>;

export type AnnouncementDto = ApiSchema<'AnnouncementDto'>;

export type AnnouncementsResponseDto = ApiSchema<'AnnouncementsResponseDto'>;

export type QuickSearchItemDto = ApiSchema<'QuickSearchItemDto'>;

export type QuickSearchResponseDto = ApiSchema<'QuickSearchResponseDto'>;

export function fetchAppBootstrap(signal?: AbortSignal): Promise<AppBootstrapDto> {
  return apiFetch<AppBootstrapDto>('/api/v1/app/bootstrap', { signal });
}

export function fetchAnnouncements(signal?: AbortSignal): Promise<AnnouncementsResponseDto> {
  return apiFetch<AnnouncementsResponseDto>('/api/v1/announcements', { signal });
}

export function dismissAnnouncement(revision: string): Promise<void> {
  return apiFetch<void>(`/api/v1/announcements/${encodeURIComponent(revision)}/dismiss`, {
    method: 'POST',
  });
}

export function fetchQuickSearch(query: string, signal?: AbortSignal): Promise<QuickSearchResponseDto> {
  const params = new URLSearchParams({ q: query });
  return apiFetch<QuickSearchResponseDto>(`/api/v1/quick-search?${params.toString()}`, { signal });
}
