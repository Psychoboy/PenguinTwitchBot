import { apiFetch } from './client';

export type HomepageCounterType = 'generic' | 'death';
export type SubscriberMetricMode = 'toggle' | 'total' | 'consecutive';

export interface HomepageCounterItemDto {
  counterType: HomepageCounterType;
  counterName: string;
  customLabel: string | null;
}

export interface HomepageWidgetDto {
  id: string;
  type: string;
  title: string | null;
  songLimit: number | null;
  months: number | null;
  subscriberMetricMode: string | null;
  counters: HomepageCounterItemDto[];
}

export interface HomepageWidgetDefinitionDto {
  type: string;
  displayName: string;
  description: string;
  supportsTitle: boolean;
  supportsSongLimit: boolean;
  supportsMonths: boolean;
  streamerOnly: boolean;
}

export interface HomepageLayoutDto {
  widgets: HomepageWidgetDto[];
  revision: string;
  catalog: HomepageWidgetDefinitionDto[];
}

export interface HomepageCounterValueDto {
  counterType: HomepageCounterType;
  counterName: string;
  label: string;
  value: number;
}

export interface HomepageCountersDto {
  items: HomepageCounterValueDto[];
  currentGame: string;
}

export interface HomepageScheduledStreamDto {
  title: string;
  start: string;
  end: string;
}

export type CounterOperation = 'increment' | 'decrement' | 'reset';

export type StreamerQuickTool =
  | 'pause-alerts'
  | 'resume-alerts'
  | 'reconnect'
  | 'force-online'
  | 'force-offline'
  | 'update-events'
  | 'update-schedule'
  | 'update-editors'
  | 'cleanup-logs';

export const WIDGET_TYPES = {
  giveaway: 'giveaway',
  streamerTools: 'streamer-tools',
  streamSchedule: 'stream-schedule',
  songRequests: 'song-requests',
  topRequestedSongs: 'top-requested-songs',
  counters: 'counters',
  topSubscribers: 'top-subscribers',
  liveGames: 'live-games',
} as const;

export const HOMEPAGE_LAYOUT_KEY = ['homepage-layout'];
export const HOMEPAGE_SCHEDULE_KEY = ['homepage-schedule'];
export const homepageCountersKey = (widgetId: string) => ['homepage-counters', widgetId];

export function fetchHomepageLayout(signal?: AbortSignal): Promise<HomepageLayoutDto> {
  return apiFetch<HomepageLayoutDto>('/api/v1/homepage/layout', { signal });
}

export function saveHomepageLayout(widgets: HomepageWidgetDto[], expectedRevision: string): Promise<HomepageLayoutDto> {
  return apiFetch<HomepageLayoutDto>('/api/v1/homepage/layout', {
    method: 'PUT',
    body: JSON.stringify({ widgets, expectedRevision }),
  });
}

export function resetHomepageLayout(expectedRevision: string): Promise<HomepageLayoutDto> {
  return apiFetch<HomepageLayoutDto>('/api/v1/homepage/layout/reset', {
    method: 'POST',
    body: JSON.stringify({ expectedRevision }),
  });
}

export function fetchHomepageCounters(widgetId: string, signal?: AbortSignal): Promise<HomepageCountersDto> {
  return apiFetch<HomepageCountersDto>(`/api/v1/homepage/widgets/${encodeURIComponent(widgetId)}/counters`, { signal });
}

export function adjustHomepageCounter(
  counterType: HomepageCounterType,
  counterName: string,
  operation: CounterOperation
): Promise<{ value: number; currentGame: string }> {
  return apiFetch('/api/v1/homepage/counters/adjust', {
    method: 'POST',
    body: JSON.stringify({ counterType, counterName, operation }),
  });
}

export function fetchHomepageSchedule(signal?: AbortSignal): Promise<HomepageScheduledStreamDto[]> {
  return apiFetch<HomepageScheduledStreamDto[]>('/api/v1/homepage/schedule', { signal });
}

export function runStreamerTool(tool: StreamerQuickTool): Promise<void> {
  return apiFetch<void>(`/api/v1/homepage/tools/${tool}`, { method: 'POST' });
}

export function sendHomepageMessage(message: string, sendAs: 'streamer' | 'bot', sourceOnly: boolean): Promise<void> {
  return apiFetch<void>('/api/v1/homepage/send-message', {
    method: 'POST',
    body: JSON.stringify({ message, sendAs, sourceOnly }),
  });
}
