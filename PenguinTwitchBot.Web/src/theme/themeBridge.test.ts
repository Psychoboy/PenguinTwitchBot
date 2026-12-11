import { describe, expect, it } from 'vitest';
import type { ThemePaletteDto, ThemeSummaryDto } from '../api/themeApi';
import { PALETTE_KEYS, type PaletteKey } from '../api/themesAdminApi';
import { applyThemeCssVariables, buildMantineTheme } from './themeBridge';

const palette = (values: Partial<ThemePaletteDto>): ThemePaletteDto =>
  ({ ...(Object.fromEntries(PALETTE_KEYS.map((key) => [key, null])) as Record<PaletteKey, null>), ...values }) as ThemePaletteDto;

const sampleTheme: ThemeSummaryDto = {
  id: 'ocean',
  name: 'Ocean',
  description: 'Ocean theme',
  isDefault: false,
  isBuiltIn: true,
  isEnabled: true,
  lightPalette: palette({
    primary: '#1976D2',
    secondary: '#FF4081',
    background: '#FFFFFF',
    surface: '#F5F5F5',
    primaryContrastText: '#FFFFFF',
    secondaryContrastText: '#FFFFFF',
    tertiaryContrastText: '#FFFFFF',
    infoContrastText: '#FFFFFF',
    successContrastText: '#FFFFFF',
    warningContrastText: '#000000',
    errorContrastText: '#FFFFFF',
    darkContrastText: '#FFFFFF',
  }),
  darkPalette: palette({
    primary: '#44AAFF',
    secondary: '#FF4081',
    background: '#0A1929',
    surface: '#132F4C',
    primaryContrastText: '#000000',
    secondaryContrastText: '#FFFFFF',
    tertiaryContrastText: '#FFFFFF',
    infoContrastText: '#000000',
    successContrastText: '#000000',
    warningContrastText: '#000000',
    errorContrastText: '#FFFFFF',
    darkContrastText: '#FFFFFF',
  }),
};

describe('themeBridge', () => {
  it('applies dark palette CSS variables and color-scheme attribute', () => {
    applyThemeCssVariables(sampleTheme, true);

    expect(document.documentElement.getAttribute('data-mantine-color-scheme')).toBe('dark');
    expect(document.documentElement.style.getPropertyValue('--ptb-primary')).toBe('#44AAFF');
    expect(document.documentElement.style.getPropertyValue('--ptb-background')).toBe('#0A1929');
  });

  it('builds a Mantine theme with generated 10-shade color tuples and dark surface scale', () => {
    const mantineTheme = buildMantineTheme(sampleTheme, false);

    expect(mantineTheme.primaryColor).toBe('ptbPrimary');
    expect(mantineTheme.colors?.ptbPrimary).toHaveLength(10);
    expect(mantineTheme.colors?.dark).toHaveLength(10);
    expect(mantineTheme.colors?.dark?.[7]).toBe('#132F4C');
    expect(mantineTheme.colors?.dark?.[8]).toBe('#0A1929');
  });
});
