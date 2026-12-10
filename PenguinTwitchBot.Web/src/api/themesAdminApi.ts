import { ApiError, apiFetch } from './client';
import type { ThemeSummaryDto } from './types';

export const PALETTE_KEYS = [
  'primary',
  'secondary',
  'tertiary',
  'info',
  'success',
  'warning',
  'error',
  'dark',
  'primaryContrastText',
  'secondaryContrastText',
  'tertiaryContrastText',
  'infoContrastText',
  'successContrastText',
  'warningContrastText',
  'errorContrastText',
  'darkContrastText',
  'background',
  'backgroundGray',
  'surface',
  'appbarBackground',
  'appbarText',
  'drawerBackground',
  'drawerText',
  'drawerIcon',
  'textPrimary',
  'textSecondary',
  'textDisabled',
  'actionDefault',
  'actionDisabled',
  'actionDisabledBackground',
  'linesDefault',
  'linesInputs',
  'tableLines',
  'tableStriped',
  'tableHover',
  'divider',
  'dividerLight',
] as const;

export type PaletteKey = (typeof PALETTE_KEYS)[number];

export type RawThemePalette = Partial<Record<PaletteKey, string | null>>;

export interface AdminThemeDto {
  id: string;
  name: string;
  description: string;
  isDefault: boolean;
  isBuiltIn: boolean;
  isEnabled: boolean;
  canDelete: boolean;
  lightPalette: RawThemePalette;
  darkPalette: RawThemePalette;
}

export interface SaveThemeRequest {
  name: string;
  description: string;
  isDefault: boolean;
  isEnabled: boolean;
  lightPalette: RawThemePalette;
  darkPalette: RawThemePalette;
}

export interface ThemePreviewDto {
  theme: ThemeSummaryDto;
  darkLowContrast: boolean;
  lightLowContrast: boolean;
}

export const THEME_TEXT_LIMITS = { name: 100, description: 500 } as const;
export const THEME_IMPORT_MAX_BYTES = 5 * 1024 * 1024;

const BASE = '/api/v1/admin/themes';

export const EXPORT_ALL_THEMES_URL = `${BASE}/export`;

export function themeExportUrl(id: string): string {
  return `${BASE}/${encodeURIComponent(id)}/export`;
}

export function fetchAdminThemes(signal?: AbortSignal): Promise<AdminThemeDto[]> {
  return apiFetch<AdminThemeDto[]>(BASE, { signal });
}

export function fetchThemeTemplate(signal?: AbortSignal): Promise<AdminThemeDto> {
  return apiFetch<AdminThemeDto>(`${BASE}/template`, { signal });
}

export function createTheme(body: SaveThemeRequest): Promise<AdminThemeDto> {
  return apiFetch<AdminThemeDto>(BASE, { method: 'POST', body: JSON.stringify(body) });
}

export function updateTheme(id: string, body: SaveThemeRequest): Promise<AdminThemeDto> {
  return apiFetch<AdminThemeDto>(`${BASE}/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteTheme(id: string): Promise<void> {
  return apiFetch<void>(`${BASE}/${encodeURIComponent(id)}`, { method: 'DELETE' });
}

export function setThemeEnabled(id: string, enabled: boolean): Promise<AdminThemeDto> {
  return apiFetch<AdminThemeDto>(`${BASE}/${encodeURIComponent(id)}/enabled`, { method: 'PUT', body: JSON.stringify({ enabled }) });
}

export function setDefaultTheme(id: string): Promise<AdminThemeDto> {
  return apiFetch<AdminThemeDto>(`${BASE}/${encodeURIComponent(id)}/default`, { method: 'PUT' });
}

export function duplicateTheme(id: string): Promise<AdminThemeDto> {
  return apiFetch<AdminThemeDto>(`${BASE}/${encodeURIComponent(id)}/duplicate`, { method: 'POST' });
}

export function resetThemes(): Promise<void> {
  return apiFetch<void>(`${BASE}/reset`, { method: 'POST' });
}

export function previewTheme(body: SaveThemeRequest, signal?: AbortSignal): Promise<ThemePreviewDto> {
  return apiFetch<ThemePreviewDto>(`${BASE}/preview`, { method: 'POST', body: JSON.stringify(body), signal });
}

export function parseThemeImport(json: string): Promise<AdminThemeDto[]> {
  return apiFetch<AdminThemeDto[]>(`${BASE}/import/parse`, { method: 'POST', body: JSON.stringify({ json }) });
}

export function importThemes(themes: SaveThemeRequest[]): Promise<AdminThemeDto[]> {
  return apiFetch<AdminThemeDto[]>(`${BASE}/import`, { method: 'POST', body: JSON.stringify({ themes }) });
}

export async function downloadThemeDraft(body: SaveThemeRequest): Promise<void> {
  const response = await fetch(`${BASE}/export`, {
    method: 'POST',
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    let detail = `Request failed with status ${response.status}`;
    try {
      const problem = (await response.json()) as { detail?: string; title?: string };
      detail = problem.detail || problem.title || detail;
    } catch {
      // Non-JSON error body
    }
    throw new ApiError(response.status, detail);
  }
  const fileName = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(response.headers.get('Content-Disposition') ?? '')?.[1];
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName ? decodeURIComponent(fileName) : 'theme.json';
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 0);
}

export function toSaveRequest(theme: AdminThemeDto): SaveThemeRequest {
  return {
    name: theme.name,
    description: theme.description,
    isDefault: theme.isDefault,
    isEnabled: theme.isEnabled,
    lightPalette: theme.lightPalette,
    darkPalette: theme.darkPalette,
  };
}
