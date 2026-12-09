import type {
  AppBootstrapDto,
  ProblemDetails,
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

  return (await response.json()) as T;
}

export function fetchThemes(signal?: AbortSignal): Promise<ThemesResponseDto> {
  return apiFetch<ThemesResponseDto>('/api/v1/themes', { signal });
}

export function fetchThemePreference(signal?: AbortSignal): Promise<ThemePreferenceDto> {
  return apiFetch<ThemePreferenceDto>('/api/v1/users/me/theme-preference', { signal });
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
