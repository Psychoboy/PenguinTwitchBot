import type {
  AnnouncementsResponseDto,
  AppBootstrapDto,
  AudioCommandsResponseDto,
  LeaderboardEntriesResponseDto,
  LeaderboardsLayoutResponseDto,
  LeaderboardWidgetDto,
  ProblemDetails,
  QuotesResponseDto,
  SubscriberLeaderboardResponseDto,
  ThemePreferenceDto,
  ThemesResponseDto,
  ViewerCommandsResponseDto,
} from './types';

export class ApiError extends Error {
  public readonly status: number;
  public readonly problem?: ProblemDetails;

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }
}

export async function apiFetch<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, {
    credentials: 'same-origin',
    cache: 'no-cache',
    ...init,
    headers: {
      Accept: 'application/json',
      ...(init?.body ? { 'Content-Type': 'application/json' } : {}),
      ...init?.headers,
    },
  });

  if (!response.ok) {
    let problem: ProblemDetails | undefined;
    try {
      problem = (await response.json()) as ProblemDetails;
    } catch {
      // Non-JSON error body
    }
    throw new ApiError(
      response.status,
      problem?.detail || problem?.title || `Request failed with status ${response.status}`,
      problem
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function fetchThemes(signal?: AbortSignal): Promise<ThemesResponseDto> {
  return apiFetch<ThemesResponseDto>('/api/v1/themes', { signal });
}

export function updateThemePreference(pref: ThemePreferenceDto): Promise<ThemePreferenceDto> {
  return apiFetch<ThemePreferenceDto>('/api/v1/users/me/theme-preference', {
    method: 'PUT',
    body: JSON.stringify(pref),
  });
}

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

export interface ViewerCommandsQuery {
  search?: string;
  category?: string;
  includeAliases?: boolean;
  page?: number;
  pageSize?: number;
}

export function fetchViewerCommands(
  query: ViewerCommandsQuery,
  signal?: AbortSignal
): Promise<ViewerCommandsResponseDto> {
  const params = new URLSearchParams();
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.category?.trim()) params.set('category', query.category.trim());
  if (query.includeAliases) params.set('includeAliases', 'true');
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  const qs = params.toString();
  return apiFetch<ViewerCommandsResponseDto>(`/api/v1/commands${qs ? `?${qs}` : ''}`, { signal });
}

export interface AudioCommandsQuery {
  search?: string;
  category?: string;
  page?: number;
  pageSize?: number;
}

export function fetchAudioCommands(
  query: AudioCommandsQuery,
  signal?: AbortSignal
): Promise<AudioCommandsResponseDto> {
  const params = new URLSearchParams();
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.category?.trim()) params.set('category', query.category.trim());
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  const qs = params.toString();
  return apiFetch<AudioCommandsResponseDto>(`/api/v1/audio-commands${qs ? `?${qs}` : ''}`, { signal });
}

export interface QuotesQuery {
  search?: string;
  page?: number;
  pageSize?: number;
}

export function fetchQuotes(query: QuotesQuery, signal?: AbortSignal): Promise<QuotesResponseDto> {
  const params = new URLSearchParams();
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  const qs = params.toString();
  return apiFetch<QuotesResponseDto>(`/api/v1/quotes${qs ? `?${qs}` : ''}`, { signal });
}

export function fetchLeaderboardsLayout(signal?: AbortSignal): Promise<LeaderboardsLayoutResponseDto> {
  return apiFetch<LeaderboardsLayoutResponseDto>('/api/v1/leaderboards/layout', { signal });
}

export function saveLeaderboardsLayout(
  widgets: LeaderboardWidgetDto[]
): Promise<LeaderboardsLayoutResponseDto> {
  return apiFetch<LeaderboardsLayoutResponseDto>('/api/v1/leaderboards/layout', {
    method: 'PUT',
    body: JSON.stringify({ widgets }),
  });
}

export function resetLeaderboardsLayout(): Promise<LeaderboardsLayoutResponseDto> {
  return apiFetch<LeaderboardsLayoutResponseDto>('/api/v1/leaderboards/layout/reset', {
    method: 'POST',
  });
}

export interface LeaderboardEntriesQuery {
  type: string;
  pointTypeId?: string | null;
  search?: string;
  page?: number;
  pageSize?: number;
}

export function fetchLeaderboardEntries(
  query: LeaderboardEntriesQuery,
  signal?: AbortSignal
): Promise<LeaderboardEntriesResponseDto> {
  const params = new URLSearchParams();
  params.set('type', query.type);
  if (query.pointTypeId) params.set('pointTypeId', query.pointTypeId);
  if (query.search?.trim()) params.set('search', query.search.trim());
  if (query.page) params.set('page', String(query.page));
  if (query.pageSize) params.set('pageSize', String(query.pageSize));
  return apiFetch<LeaderboardEntriesResponseDto>(`/api/v1/leaderboards/entries?${params.toString()}`, { signal });
}

export function fetchSubscriberLeaderboard(
  metric: 'total' | 'consecutive',
  limit = 10,
  signal?: AbortSignal
): Promise<SubscriberLeaderboardResponseDto> {
  const params = new URLSearchParams({ metric, limit: String(limit) });
  return apiFetch<SubscriberLeaderboardResponseDto>(`/api/v1/leaderboards/subscribers?${params.toString()}`, {
    signal,
  });
}
