import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type GettingStartedDto = ApiSchema<'GettingStartedDto'>;

export const GETTING_STARTED_KEY = ['getting-started'];

const ROOT = '/api/v1/admin/getting-started';

export const fetchGettingStarted = (signal?: AbortSignal) => apiFetch<GettingStartedDto>(ROOT, { signal });

export const setGettingStartedDismissed = (dismissed: boolean) =>
  apiFetch<GettingStartedDto>(`${ROOT}/dismissed`, { method: 'PUT', body: JSON.stringify({ dismissed }) });

export const createStarterOverlay = () => apiFetch<GettingStartedDto>(`${ROOT}/overlay`, { method: 'POST' });
