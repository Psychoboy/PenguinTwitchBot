import { apiFetch } from './client';

export interface UfoClawEntryDto {
  id: string;
  label: string;
  value: string;
  weight: number;
  enabled: boolean;
  color: string;
  imageUrl?: string | null;
  userId?: string | null;
  login?: string | null;
}

export interface UfoClawPrizeSetDto {
  id: string;
  name: string;
  entries: UfoClawEntryDto[];
}

export interface UfoClawSettingsDto {
  enabled: boolean;
  prizeSets: UfoClawPrizeSetDto[];
  removeWinners: boolean;
  tease: boolean;
  slipChancePercent: number;
  maxSuspenseDrops: number;
  durationSeconds: number;
  revealSeconds: number;
  movementSpeed: number;
  volume: number;
  soundEnabled: boolean;
  autoHide: boolean;
  pitBackgroundEnabled: boolean;
  leftSafeGapPixels: number;
  rightSafeGapPixels: number;
  vesselImageUrl?: string | null;
  grabSoundUrl?: string | null;
  revealSoundUrl?: string | null;
}

export interface UfoClawCompletedGrabDto {
  winnerLabel: string;
  prizeSetName: string;
  mode: string;
}

export interface UfoClawViewerRowDto {
  id: string;
  label: string;
  alreadySelected: boolean;
}

export interface UfoClawStateDto {
  dropGamesEnabled: boolean;
  overlayKey: string;
  busy: boolean;
  eligibleCount: number;
  mode: string;
  prizeSetId: string;
  visible: boolean;
  entriesOpen: boolean;
  settings: UfoClawSettingsDto;
  viewers: UfoClawViewerRowDto[];
  completedGrab?: UfoClawCompletedGrabDto | null;
}

export interface UfoClawControlRequest {
  operation: 'show' | 'hide' | 'grab' | 'open' | 'close' | 'reset';
  mode?: string;
  prizeSetId?: string;
}

export interface UfoClawWidgetSettingsPatchRequest {
  soundEnabled: boolean;
  volume: number;
  tease: boolean;
  slipChancePercent: number;
  maxSuspenseDrops: number;
  autoHide: boolean;
  pitBackgroundEnabled: boolean;
  leftSafeGapPixels: number;
  rightSafeGapPixels: number;
}

export const fetchUfoClawState = (signal?: AbortSignal) =>
  apiFetch<UfoClawStateDto>('/api/v1/admin/games/ufoclaw', { signal });

export const saveUfoClawSettings = (settings: UfoClawSettingsDto) =>
  apiFetch<UfoClawStateDto>('/api/v1/admin/games/ufoclaw/settings', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const patchUfoClawWidgetSettings = (patch: UfoClawWidgetSettingsPatchRequest) =>
  apiFetch<UfoClawStateDto>('/api/v1/admin/games/ufoclaw/widget-settings', {
    method: 'PATCH',
    body: JSON.stringify(patch),
  });

export const controlUfoClaw = (payload: UfoClawControlRequest) =>
  apiFetch<UfoClawStateDto>('/api/v1/admin/games/ufoclaw/control', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
