import { apiFetch } from './client';

export interface OverlayLayoutListItemDto {
  id: string;
  name: string;
  isDefault: boolean;
  canvasWidth: number;
  canvasHeight: number;
  widgetCount: number;
}

export interface OverlayWidgetEditorDto {
  id: string;
  widgetType: string;
  isEnabled: boolean;
  isLocked?: boolean;
  x: number;
  y: number;
  width: number;
  height: number;
  zIndex: number;
  customSettings?: string | null;
}

export interface OverlayLayoutDetailDto {
  id: string;
  name: string;
  isDefault: boolean;
  canvasWidth: number;
  canvasHeight: number;
  widgets: OverlayWidgetEditorDto[];
}

export interface OverlayWidgetTypeDto {
  type: string;
  displayName: string;
  sourcePath: string;
  defaultWidth: number;
  defaultHeight: number;
}

export interface OverlayEditorBootstrapDto {
  overlayKey: string;
  globalFireworksCap: number;
  layouts: OverlayLayoutListItemDto[];
  widgetTypes: OverlayWidgetTypeDto[];
  timerNames: string[];
  counterNames: string[];
  creditsProfileNames: string[];
}

export interface CreditProfileDto {
  id: string;
  name: string;
  themeId?: string | null;
  isDefault: boolean;
  config: Record<string, unknown>;
}

export interface CreditThemeDto {
  id: string;
  name: string;
  description?: string | null;
  isBuiltIn: boolean;
  config: Record<string, unknown>;
}

export interface CreditSessionDto {
  id: string;
  startedAtUtc: string;
  endedAtUtc?: string | null;
  label?: string | null;
}

export interface CreditEventDto {
  id: string;
  eventType: string;
  username: string;
  displayName?: string | null;
  amount: number;
  detail?: string | null;
  isHidden: boolean;
  occurredAtUtc: string;
}

export interface CreditsAdminStateDto {
  overlayKey: string;
  retentionDays: number;
  profiles: CreditProfileDto[];
  themes: CreditThemeDto[];
  sessions: CreditSessionDto[];
}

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
