import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type OverlayLayoutListItemDto = ApiSchema<'OverlayLayoutListItemDto'>;

export type OverlayWidgetEditorDto = ApiSchema<'OverlayWidgetEditorDto'>;

export type OverlayLayoutDetailDto = ApiSchema<'OverlayLayoutDetailDto'>;

export type OverlayWidgetTypeDto = ApiSchema<'OverlayWidgetTypeDto'>;

export type OverlayEditorBootstrapDto = ApiSchema<'OverlayEditorBootstrapDto'>;

export type CreditProfileDto = ApiSchema<'CreditProfileDto'>;

export type CreditThemeDto = ApiSchema<'CreditThemeDto'>;

export type CreditSessionDto = ApiSchema<'CreditSessionDto'>;

export type CreditEventDto = ApiSchema<'CreditEventDto'>;

export type CreditsAdminStateDto = ApiSchema<'CreditsAdminStateDto'>;

// Overlay Editor
export function fetchOverlayEditorBootstrap(signal?: AbortSignal): Promise<OverlayEditorBootstrapDto> {
  return apiFetch<OverlayEditorBootstrapDto>('/api/v1/overlay/editor/bootstrap', { signal });
}

export function fetchOverlayLayout(id: string, signal?: AbortSignal): Promise<OverlayLayoutDetailDto> {
  return apiFetch<OverlayLayoutDetailDto>(`/api/v1/overlay/editor/layouts/${encodeURIComponent(id)}`, { signal });
}

export function createOverlayLayout(name: string, canvasWidth = 1920, canvasHeight = 1080): Promise<OverlayLayoutDetailDto> {
  return apiFetch<OverlayLayoutDetailDto>('/api/v1/overlay/editor/layouts', {
    method: 'POST',
    body: JSON.stringify({ name, canvasWidth, canvasHeight }),
  });
}

export function saveOverlayLayout(
  id: string,
  payload: {
    name: string;
    canvasWidth: number;
    canvasHeight: number;
    widgets: Array<{
      id?: string | null;
      widgetType: string;
      isEnabled: boolean;
      isLocked?: boolean;
      x: number;
      y: number;
      width: number;
      height: number;
      zIndex: number;
      customSettings?: string | null;
    }>;
  }
): Promise<OverlayLayoutDetailDto> {
  return apiFetch<OverlayLayoutDetailDto>(`/api/v1/overlay/editor/layouts/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function duplicateOverlayLayout(id: string): Promise<OverlayLayoutDetailDto> {
  return apiFetch<OverlayLayoutDetailDto>(`/api/v1/overlay/editor/layouts/${encodeURIComponent(id)}/duplicate`, {
    method: 'POST',
  });
}

export function setDefaultOverlayLayout(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/editor/layouts/${encodeURIComponent(id)}/set-default`, { method: 'POST' });
}

export function deleteOverlayLayout(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/editor/layouts/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function regenerateOverlayKey(): Promise<{ overlayKey: string }> {
  return apiFetch<{ overlayKey: string }>('/api/v1/overlay/editor/key/regenerate', { method: 'POST' });
}

export function testOverlayFireworks(widgetId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/editor/fireworks/${encodeURIComponent(widgetId)}/test`, { method: 'POST' });
}

export function testOverlayVote(kind: 'poll' | 'prediction', options: number): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/editor/test-vote/${kind}?options=${options}`, { method: 'POST' });
}

// Credits Admin
export function fetchCreditsAdminState(signal?: AbortSignal): Promise<CreditsAdminStateDto> {
  return apiFetch<CreditsAdminStateDto>('/api/v1/overlay/credits/state', { signal });
}

export function createCreditProfile(payload: {
  name: string;
  themeId?: string | null;
  isDefault: boolean;
  config: Record<string, unknown>;
}): Promise<CreditProfileDto> {
  return apiFetch<CreditProfileDto>('/api/v1/overlay/credits/profiles', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function saveCreditProfile(
  id: string,
  payload: { name: string; themeId?: string | null; isDefault: boolean; config: Record<string, unknown> }
): Promise<CreditProfileDto> {
  return apiFetch<CreditProfileDto>(`/api/v1/overlay/credits/profiles/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function cloneCreditProfile(id: string, newName: string): Promise<CreditProfileDto> {
  return apiFetch<CreditProfileDto>(`/api/v1/overlay/credits/profiles/${encodeURIComponent(id)}/clone`, {
    method: 'POST',
    body: JSON.stringify({ newName }),
  });
}

export function deleteCreditProfile(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/credits/profiles/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function importCreditProfile(json: string): Promise<CreditProfileDto> {
  return apiFetch<CreditProfileDto>('/api/v1/overlay/credits/profiles/import', {
    method: 'POST',
    body: JSON.stringify({ json }),
  });
}

export function saveCreditTheme(
  id: string,
  payload: { name: string; description?: string | null; config: Record<string, unknown> }
): Promise<CreditThemeDto> {
  return apiFetch<CreditThemeDto>(`/api/v1/overlay/credits/themes/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function createCreditTheme(payload: {
  name: string;
  description?: string | null;
  config: Record<string, unknown>;
}): Promise<CreditThemeDto> {
  return apiFetch<CreditThemeDto>('/api/v1/overlay/credits/themes', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function importCreditTheme(json: string): Promise<CreditThemeDto> {
  return apiFetch<CreditThemeDto>('/api/v1/overlay/credits/themes/import', {
    method: 'POST',
    body: JSON.stringify({ json }),
  });
}

export async function exportCreditsJson(kind: 'profile' | 'theme', id: string): Promise<string> {
  const doc = await apiFetch<unknown>(`/api/credits/export/${kind}/${encodeURIComponent(id)}`);
  return JSON.stringify(doc, null, 2);
}

export function cloneCreditTheme(id: string, newName: string): Promise<CreditThemeDto> {
  return apiFetch<CreditThemeDto>(`/api/v1/overlay/credits/themes/${encodeURIComponent(id)}/clone`, {
    method: 'POST',
    body: JSON.stringify({ newName }),
  });
}

export function resetCreditTheme(id: string): Promise<CreditThemeDto> {
  return apiFetch<CreditThemeDto>(`/api/v1/overlay/credits/themes/${encodeURIComponent(id)}/reset`, { method: 'POST' });
}

export function deleteCreditTheme(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/credits/themes/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function fetchCreditEvents(hours = 24, signal?: AbortSignal): Promise<CreditEventDto[]> {
  return apiFetch<CreditEventDto[]>(`/api/v1/overlay/credits/events?hours=${hours}`, { signal });
}

export function addManualCreditEvent(payload: {
  username: string;
  displayName?: string | null;
  amount: number;
  detail?: string | null;
  eventType?: string | null;
}): Promise<CreditEventDto> {
  return apiFetch<CreditEventDto>('/api/v1/overlay/credits/events/manual', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function setCreditEventHidden(id: string, hidden: boolean): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/credits/events/${encodeURIComponent(id)}/hidden?hidden=${hidden}`, {
    method: 'PUT',
  });
}

export function deleteCreditEvent(id: string): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/credits/events/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function controlCreditsRoll(
  action: 'play' | 'stop' | 'toggle-pause' | 'restart',
  payload: { profileName?: string; sampleMode?: string }
): Promise<void> {
  return apiFetch<void>(`/api/v1/overlay/credits/${action}`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function createCreditsCheckpoint(label?: string, profileName?: string): Promise<void> {
  return apiFetch<void>('/api/v1/overlay/credits/checkpoint', {
    method: 'POST',
    body: JSON.stringify({ label: label || null, profileName: profileName || null }),
  });
}

export function saveCreditsRetention(retentionDays: number): Promise<void> {
  return apiFetch<void>('/api/v1/overlay/credits/retention', {
    method: 'PUT',
    body: JSON.stringify({ retentionDays }),
  });
}
