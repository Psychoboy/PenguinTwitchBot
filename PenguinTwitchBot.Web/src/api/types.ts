export interface ThemePaletteDto {
  primary?: string | null;
  secondary?: string | null;
  tertiary?: string | null;
  info?: string | null;
  success?: string | null;
  warning?: string | null;
  error?: string | null;
  dark?: string | null;
  primaryContrastText: string;
  secondaryContrastText: string;
  tertiaryContrastText: string;
  infoContrastText: string;
  successContrastText: string;
  warningContrastText: string;
  errorContrastText: string;
  darkContrastText: string;
  background?: string | null;
  backgroundGray?: string | null;
  surface?: string | null;
  appbarBackground?: string | null;
  appbarText?: string | null;
  drawerBackground?: string | null;
  drawerText?: string | null;
  drawerIcon?: string | null;
  textPrimary?: string | null;
  textSecondary?: string | null;
  textDisabled?: string | null;
  actionDefault?: string | null;
  actionDisabled?: string | null;
  actionDisabledBackground?: string | null;
  linesDefault?: string | null;
  linesInputs?: string | null;
  tableLines?: string | null;
  tableStriped?: string | null;
  tableHover?: string | null;
  divider?: string | null;
  dividerLight?: string | null;
}

export interface ThemeSummaryDto {
  id: string;
  name: string;
  description: string;
  isDefault: boolean;
  isBuiltIn: boolean;
  isEnabled: boolean;
  lightPalette: ThemePaletteDto;
  darkPalette: ThemePaletteDto;
}

export interface ThemesResponseDto {
  items: ThemeSummaryDto[];
  totalCount: number;
  defaultThemeId: string;
}

export interface ThemePreferenceDto {
  themeId: string;
  isDarkMode: boolean;
}

export interface BootstrapUserDto {
  isAuthenticated: boolean;
  userId?: string | null;
  username?: string | null;
  roles: string[];
}

export interface AppBootstrapDto {
  applicationTitle: string;
  streamOnline: boolean;
  twitchServiceStatus: string;
  user: BootstrapUserDto;
  features: Record<string, boolean>;
  themePreference: ThemePreferenceDto;
}

export interface ViewerCommandDto {
  command: string;
  category: string;
  description: string;
  rank: string;
  cost: number;
  userCooldown: number;
  globalCooldown: number;
  isAlias: boolean;
}

export interface ViewerCommandsResponseDto {
  items: ViewerCommandDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  categories: string[];
  aliasesEnabled: boolean;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
}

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
