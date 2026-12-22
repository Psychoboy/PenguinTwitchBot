import type { ApiSchema } from './generated';
export type ProblemDetails = ApiSchema<'ProblemDetails'>;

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
      ...(init?.body && !(init.body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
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
    const fallback =
      response.status === 413
        ? 'The upload was refused as too large (HTTP 413). If you reach the bot through a reverse proxy such as nginx, raise its upload limit (client_max_body_size).'
        : `Request failed with status ${response.status}`;
    throw new ApiError(response.status, problem?.detail || problem?.title || fallback, problem);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}
