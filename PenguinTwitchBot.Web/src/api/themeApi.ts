import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type ThemePaletteDto = ApiSchema<'ThemePaletteDto'>;

export type ThemeSummaryDto = ApiSchema<'ThemeSummaryDto'>;

export type ThemesResponseDto = ApiSchema<'ThemesResponseDto'>;

export type ThemePreferenceDto = ApiSchema<'ThemePreferenceDto'>;

export interface InitialThemeBootstrap {
  themeId: string;
  isDarkMode: boolean;
  theme: ThemeSummaryDto;
}

declare global {
  interface Window {
    __PTB_INITIAL_THEME__?: InitialThemeBootstrap;
  }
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
