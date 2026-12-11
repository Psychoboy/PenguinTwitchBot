import type { PaletteKey } from '../../../api/themesAdminApi';

export const ADMIN_THEMES_KEY = ['admin-themes'];
export const PUBLIC_THEMES_KEY = ['themes'];

export interface ColorFieldDef {
  key: PaletteKey;
  label: string;
}

export interface ContrastFieldDef extends ColorFieldDef {
  background: PaletteKey;
}

export const BRAND_FIELDS: ColorFieldDef[] = [
  { key: 'primary', label: 'Primary' },
  { key: 'secondary', label: 'Secondary' },
  { key: 'tertiary', label: 'Tertiary' },
  { key: 'info', label: 'Info' },
  { key: 'success', label: 'Success' },
  { key: 'warning', label: 'Warning' },
  { key: 'error', label: 'Error' },
];

export const SURFACE_FIELDS: ColorFieldDef[] = [
  { key: 'background', label: 'Background' },
  { key: 'surface', label: 'Surface' },
  { key: 'appbarBackground', label: 'Appbar Background' },
  { key: 'appbarText', label: 'Appbar Text' },
  { key: 'drawerBackground', label: 'Drawer Background' },
  { key: 'drawerText', label: 'Drawer Text' },
  { key: 'textPrimary', label: 'Text Primary' },
  { key: 'textSecondary', label: 'Text Secondary' },
];

export const CONTRAST_FIELDS: ContrastFieldDef[] = [
  { key: 'primaryContrastText', label: 'Text on Primary', background: 'primary' },
  { key: 'secondaryContrastText', label: 'Text on Secondary', background: 'secondary' },
  { key: 'tertiaryContrastText', label: 'Text on Tertiary', background: 'tertiary' },
  { key: 'infoContrastText', label: 'Text on Info', background: 'info' },
  { key: 'successContrastText', label: 'Text on Success', background: 'success' },
  { key: 'warningContrastText', label: 'Text on Warning', background: 'warning' },
  { key: 'errorContrastText', label: 'Text on Error', background: 'error' },
  { key: 'darkContrastText', label: 'Text on Dark', background: 'dark' },
];

export function errorMessage(err: unknown) {
  return err instanceof Error ? err.message : 'Error';
}
