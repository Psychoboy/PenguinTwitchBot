import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type AnalyticsSummaryDto = ApiSchema<'AnalyticsSummaryDto'>;
export type AnalyticsViewerDto = ApiSchema<'AnalyticsViewerDto'>;
export type AnalyticsCategoryDto = ApiSchema<'AnalyticsCategoryDto'>;
export type AnalyticsSettingsDto = ApiSchema<'AnalyticsSettingsDto'>;

export type AnalyticsArea = 'Commands' | 'Emotes' | 'Games' | 'Actions' | 'Fishing' | 'PageViews';

export const ANALYTICS_RETENTION_LIMITS = { min: 1, max: 3650 } as const;

const BASE = '/api/v1/admin/analytics';

export function fetchAnalyticsSummary(area: AnalyticsArea, days: number, signal?: AbortSignal): Promise<AnalyticsSummaryDto> {
  return apiFetch<AnalyticsSummaryDto>(`${BASE}/summary/${area}?days=${days}`, { signal });
}

export function fetchAnalyticsViewer(userId: string, days: number, signal?: AbortSignal): Promise<AnalyticsViewerDto> {
  return apiFetch<AnalyticsViewerDto>(`${BASE}/viewer/${encodeURIComponent(userId)}?days=${days}`, { signal });
}

export function fetchAnalyticsSettings(signal?: AbortSignal): Promise<AnalyticsSettingsDto> {
  return apiFetch<AnalyticsSettingsDto>(`${BASE}/settings`, { signal });
}

export function saveAnalyticsSettings(body: AnalyticsSettingsDto): Promise<AnalyticsSettingsDto> {
  return apiFetch<AnalyticsSettingsDto>(`${BASE}/settings`, { method: 'PUT', body: JSON.stringify(body) });
}

const ID_SEGMENT = /^(\d+|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;
const SAFE_SEGMENT = /^[A-Za-z0-9_-]{1,40}$/;

export function normalizePageRoute(pathname: string): string {
  const segments = pathname
    .split('/')
    .filter(Boolean)
    .map((segment) => (ID_SEGMENT.test(segment) ? ':id' : SAFE_SEGMENT.test(segment) ? segment : ':param'));
  return `/${segments.join('/')}`.slice(0, 120);
}

export function recordPageView(route: string): Promise<void> {
  return apiFetch<void>('/api/v1/analytics/page-view', { method: 'POST', body: JSON.stringify({ route }) });
}
