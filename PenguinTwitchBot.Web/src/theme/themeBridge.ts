import { generateColors } from '@mantine/colors-generator';
import {
  Badge,
  createTheme,
  Input,
  type CSSVariablesResolver,
  type MantineColorsTuple,
  type MantineThemeOverride,
} from '@mantine/core';
import type { ThemePaletteDto, ThemeSummaryDto } from '../api/themeApi';

const HEX_COLOR_RE = /^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$/;

function expandHex(hex: string): string {
  const clean = hex.trim().replace('#', '');
  if (clean.length === 3) {
    return `#${clean[0]}${clean[0]}${clean[1]}${clean[1]}${clean[2]}${clean[2]}`;
  }
  if (clean.length === 8) {
    return `#${clean.slice(0, 6)}`;
  }
  return `#${clean}`;
}

function mixHex(baseHex: string, targetHex: string, weight: number): string {
  const b = expandHex(baseHex).slice(1);
  const t = expandHex(targetHex).slice(1);
  const br = parseInt(b.slice(0, 2), 16);
  const bg = parseInt(b.slice(2, 4), 16);
  const bb = parseInt(b.slice(4, 6), 16);
  const tr = parseInt(t.slice(0, 2), 16);
  const tg = parseInt(t.slice(2, 4), 16);
  const tb = parseInt(t.slice(4, 6), 16);
  const r = Math.round(br + (tr - br) * weight);
  const g = Math.round(bg + (tg - bg) * weight);
  const bl = Math.round(bb + (tb - bb) * weight);
  return `#${r.toString(16).padStart(2, '0')}${g.toString(16).padStart(2, '0')}${bl.toString(16).padStart(2, '0')}`;
}

function buildDarkSurfaceScale(palette: ThemePaletteDto | null): MantineColorsTuple {
  const rawBg = palette?.background?.trim() ?? '';
  const rawSurface = palette?.surface?.trim() ?? '';
  const bg = HEX_COLOR_RE.test(rawBg) ? expandHex(rawBg) : '#1A1A27';
  const surface = HEX_COLOR_RE.test(rawSurface) ? expandHex(rawSurface) : mixHex(bg, '#FFFFFF', 0.05);

  return [
    mixHex(surface, '#FFFFFF', 0.86), // 0: primary text
    mixHex(surface, '#FFFFFF', 0.72), // 1: secondary text
    mixHex(surface, '#FFFFFF', 0.56), // 2: dimmed text
    mixHex(surface, '#FFFFFF', 0.36), // 3: muted icons / placeholders
    mixHex(surface, '#FFFFFF', 0.22), // 4: input borders / dividers
    mixHex(surface, '#FFFFFF', 0.14), // 5: hover states (CloseButton, Menu items)
    mixHex(surface, '#FFFFFF', 0.06), // 6: elevated inputs / controls
    surface,                          // 7: cards / body surfaces
    bg,                               // 8: page background
    mixHex(bg, '#000000', 0.28),      // 9: deepest background
  ];
}

export const ptbCssVariablesResolver: CSSVariablesResolver = () => ({
  variables: {
    '--mantine-color-body': 'var(--ptb-background)',
    '--mantine-color-text': 'var(--ptb-text-primary)',
    '--mantine-color-dimmed': 'var(--ptb-text-secondary)',
    '--mantine-color-placeholder': 'var(--ptb-text-secondary)',
    '--mantine-color-default': 'var(--ptb-surface)',
    '--mantine-color-default-hover': 'var(--ptb-table-hover)',
    '--mantine-color-default-color': 'var(--ptb-text-primary)',
    '--mantine-color-default-border': 'var(--ptb-lines-inputs)',
    '--mantine-color-disabled': 'var(--ptb-action-disabled-bg)',
    '--mantine-color-disabled-color': 'var(--ptb-action-disabled)',
    '--mantine-color-ptbPrimary-filled': 'var(--ptb-primary)',
    '--mantine-color-ptbPrimary-contrast': 'var(--ptb-primary-contrast)',
    '--mantine-color-ptbSecondary-filled': 'var(--ptb-secondary)',
    '--mantine-color-ptbSecondary-contrast': 'var(--ptb-secondary-contrast)',
    '--mantine-color-ptbTertiary-filled': 'var(--ptb-tertiary)',
    '--mantine-color-ptbTertiary-contrast': 'var(--ptb-tertiary-contrast)',
    '--mantine-color-ptbInfo-filled': 'var(--ptb-info)',
    '--mantine-color-ptbInfo-contrast': 'var(--ptb-info-contrast)',
    '--mantine-color-ptbSuccess-filled': 'var(--ptb-success)',
    '--mantine-color-ptbSuccess-contrast': 'var(--ptb-success-contrast)',
    '--mantine-color-ptbWarning-filled': 'var(--ptb-warning)',
    '--mantine-color-ptbWarning-contrast': 'var(--ptb-warning-contrast)',
    '--mantine-color-ptbError-filled': 'var(--ptb-error)',
    '--mantine-color-ptbError-contrast': 'var(--ptb-error-contrast)',
  },
  light: {},
  dark: {},
});

function toColorScale(color: string | null | undefined, fallbackHex: string): MantineColorsTuple {
  const candidate = color?.trim() ?? '';
  const validHex = HEX_COLOR_RE.test(candidate) ? expandHex(candidate) : fallbackHex;
  try {
    return generateColors(validHex) as unknown as MantineColorsTuple;
  } catch {
    return generateColors(fallbackHex) as unknown as MantineColorsTuple;
  }
}

export function applyThemeCssVariables(theme: ThemeSummaryDto, isDarkMode: boolean): void {
  if (typeof document === 'undefined') return;

  const palette: ThemePaletteDto = isDarkMode ? theme.darkPalette : theme.lightPalette;
  const root = document.documentElement;
  root.setAttribute('data-mantine-color-scheme', isDarkMode ? 'dark' : 'light');
  root.style.colorScheme = isDarkMode ? 'dark' : 'light';

  const entries: Array<[string, string | null | undefined]> = [
    ['--ptb-primary', palette.primary],
    ['--ptb-secondary', palette.secondary],
    ['--ptb-tertiary', palette.tertiary],
    ['--ptb-info', palette.info],
    ['--ptb-success', palette.success],
    ['--ptb-warning', palette.warning],
    ['--ptb-error', palette.error],
    ['--ptb-dark', palette.dark],
    ['--ptb-primary-contrast', palette.primaryContrastText],
    ['--ptb-secondary-contrast', palette.secondaryContrastText],
    ['--ptb-tertiary-contrast', palette.tertiaryContrastText],
    ['--ptb-info-contrast', palette.infoContrastText],
    ['--ptb-success-contrast', palette.successContrastText],
    ['--ptb-warning-contrast', palette.warningContrastText],
    ['--ptb-error-contrast', palette.errorContrastText],
    ['--ptb-dark-contrast', palette.darkContrastText],
    ['--ptb-background', palette.background],
    ['--ptb-background-gray', palette.backgroundGray],
    ['--ptb-surface', palette.surface],
    ['--ptb-appbar-bg', palette.appbarBackground],
    ['--ptb-appbar-text', palette.appbarText],
    ['--ptb-drawer-bg', palette.drawerBackground],
    ['--ptb-drawer-text', palette.drawerText],
    ['--ptb-drawer-icon', palette.drawerIcon],
    ['--ptb-text-primary', palette.textPrimary],
    ['--ptb-text-secondary', palette.textSecondary],
    ['--ptb-text-disabled', palette.textDisabled],
    ['--ptb-action-default', palette.actionDefault],
    ['--ptb-action-disabled', palette.actionDisabled],
    ['--ptb-action-disabled-bg', palette.actionDisabledBackground],
    ['--ptb-lines-default', palette.linesDefault],
    ['--ptb-lines-inputs', palette.linesInputs],
    ['--ptb-table-lines', palette.tableLines],
    ['--ptb-table-striped', palette.tableStriped],
    ['--ptb-table-hover', palette.tableHover],
    ['--ptb-divider', palette.divider],
    ['--ptb-divider-light', palette.dividerLight],
  ];

  for (const [key, value] of entries) {
    if (value && value.trim()) {
      root.style.setProperty(key, value.trim());
    }
  }
}

export function syncLocalThemePreference(themeId: string, isDarkMode: boolean): void {
  try {
    const json = JSON.stringify({ themeId, isDarkMode });
    window.localStorage.setItem('penguin_theme_pref', json);
    document.cookie = `penguin_theme_pref=${encodeURIComponent(json)}; path=/; max-age=31536000; SameSite=Lax`;
  } catch {
    // Ignore storage failures in restricted contexts
  }
}

export function buildMantineTheme(theme: ThemeSummaryDto | null, isDarkMode: boolean): MantineThemeOverride {
  const palette = theme ? (isDarkMode ? theme.darkPalette : theme.lightPalette) : null;

  return createTheme({
    cursorType: 'pointer',
    autoContrast: true,
    luminanceThreshold: 0.179,
    fontFamily: 'Roboto, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif',
    fontSizes: {
      xs: '0.84rem',
      sm: '0.92rem',
      md: '1rem',
      lg: '1.125rem',
      xl: '1.25rem',
    },
    headings: {
      fontFamily: 'Roboto, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif',
    },
    primaryColor: 'ptbPrimary',
    defaultRadius: 'sm',
    components: {
      Badge: Badge.extend({
        defaultProps: {
          tt: 'none',
        },
      }),
      InputWrapper: Input.Wrapper.extend({
        defaultProps: {
          inputWrapperOrder: ['label', 'input', 'description', 'error'],
        },
        styles: {
          description: {
            marginTop: 4,
          },
        },
      }),
    },
    colors: {
      dark: buildDarkSurfaceScale(theme?.darkPalette ?? null),
      ptbPrimary: toColorScale(palette?.primary, isDarkMode ? '#776BE7' : '#594AE2'),
      ptbSecondary: toColorScale(palette?.secondary, '#FF4081'),
      ptbTertiary: toColorScale(palette?.tertiary, '#1EC8A5'),
      ptbInfo: toColorScale(palette?.info, isDarkMode ? '#3299FF' : '#2196F3'),
      ptbSuccess: toColorScale(palette?.success, isDarkMode ? '#0BBA83' : '#00C853'),
      ptbWarning: toColorScale(palette?.warning, isDarkMode ? '#FFA800' : '#FF9800'),
      ptbError: toColorScale(palette?.error, isDarkMode ? '#F64E62' : '#F44336'),
    },
  });
}
