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
  avatarUrl?: string | null;
  roles: string[];
}

export interface SupportLinksDto {
  gitHubUrl: string;
  starCitizenReferralUrl: string;
}

export interface AppBootstrapDto {
  applicationTitle: string;
  streamOnline: boolean;
  twitchServiceStatus: string;
  sessionRevoked: boolean;
  currentVersion: string;
  upgradeAvailable: boolean;
  supportLinks: SupportLinksDto;
  user: BootstrapUserDto;
  features: Record<string, boolean>;
  themePreference: ThemePreferenceDto;
}

export interface AnnouncementDto {
  id: string;
  revision: string;
  message: string;
  messageHtml: string;
  severity: string;
  startDate?: string | null;
  endDate?: string | null;
}

export interface AnnouncementsResponseDto {
  items: AnnouncementDto[];
  browserScope: string;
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

export interface AudioCommandDto {
  command: string;
  category: string;
  description: string;
  audioUrl?: string | null;
  rank: string;
  cost: number;
  userCooldown: number;
  globalCooldown: number;
}

export interface AudioCommandsResponseDto {
  items: AudioCommandDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  categories: string[];
}

export interface QuoteDto {
  id: string;
  number: number;
  quote: string;
  game: string;
  createdBy: string;
  createdOn: string;
}

export interface QuotesResponseDto {
  items: QuoteDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  featureEnabled: boolean;
}

export interface LeaderboardPointTypeDto {
  id: string;
  name: string;
}

export interface LeaderboardWidgetDto {
  id: string;
  type: string;
  title?: string | null;
  pointTypeId?: string | null;
}

export interface LeaderboardWidgetDefinitionDto {
  type: string;
  displayName: string;
  description: string;
  supportsTitle: boolean;
  supportsPointType: boolean;
}

export interface LeaderboardsLayoutResponseDto {
  widgets: LeaderboardWidgetDto[];
  pointTypes: LeaderboardPointTypeDto[];
  catalog: LeaderboardWidgetDefinitionDto[];
}

export interface LeaderboardEntryDto {
  rank: number;
  name: string;
  amount: number;
  displayAmount: string;
}

export interface LeaderboardEntriesResponseDto {
  items: LeaderboardEntryDto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface SubscriberLeaderboardEntryDto {
  rank: number;
  displayName: string;
  tier?: string | null;
  totalMonths: number;
  consecutiveMonths: number;
}

export interface SubscriberLeaderboardResponseDto {
  items: SubscriberLeaderboardEntryDto[];
  metric: string;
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
