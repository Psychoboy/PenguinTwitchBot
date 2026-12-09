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

export interface SongItemDto {
  songId: string;
  title: string;
  duration: string;
  requestedBy: string;
}

export interface SongRequestsStateDto {
  currentSong?: SongItemDto | null;
  queue: SongItemDto[];
  recentlyPlayed: SongItemDto[];
  songRequestCommandName?: string | null;
}

export interface TopRequestedSongDto {
  ranking: number;
  songId: string;
  title: string;
  duration: string;
  requestedCount: number;
}

export interface TopRequestedSongsResponseDto {
  items: TopRequestedSongDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  months: number;
}

export interface AddSongCooldownResponseDto {
  message: string;
  cooldownMinutes: number;
}

export interface GiveawayBonusDto {
  enabled: boolean;
  pointTypeName: string;
  streamOnline: boolean;
  alreadyClaimed: boolean;
}

export interface GiveawayViewerEntryDto {
  availablePoints: number;
  userEntries: number;
  pointsPerEntry: number;
  maxAffordableEntries: number;
  staleSession: boolean;
}

export interface GiveawayStateDto {
  featureEnabled: boolean;
  isClosed: boolean;
  pointTypeName: string;
  broadcasterName: string;
  prize: string;
  imageUrl?: string | null;
  prizeAdditionalDetailsHtml: string;
  entrantsCount: number;
  entriesCount: number;
  twitchEventsBonusEnabled: boolean;
  ticketsPerSub: number;
  bitsPer100: number;
  passiveEarningsHtml: string;
  rulesHtml: string;
  cooldownsHtml: string;
  termsHtml: string;
  bonus: GiveawayBonusDto;
  viewerEntry?: GiveawayViewerEntryDto | null;
}

export interface EnterGiveawayResponseDto {
  message: string;
  viewerEntry: GiveawayViewerEntryDto;
  entrantsCount: number;
  entriesCount: number;
}

export interface FishingCooldownStatusDto {
  isOnCooldown: boolean;
  remainingSeconds: number;
  isTournamentActive?: boolean;
}

export interface LiveDropGameItemDto {
  gameType: string;
  displayName: string;
  commandHint: string;
  remainingSeconds: number;
  totalEntries: number;
  supportsEmoteInput: boolean;
  supportsPowerInput: boolean;
  userEntries: number;
  maxEntriesPerUser: number;
  canEnter: boolean;
  contextSummary?: string | null;
  isClosed: boolean;
  closeRemainingSeconds: number;
}

export interface ActiveRaffleSummaryDto {
  raffleKey: string;
  raffleName: string;
  totalAward: number;
  pointTypeName: string;
  winnerCount: number;
  entryCount: number;
  hasUserEntered: boolean;
  isCompleted: boolean;
  closeRemainingSeconds: number;
  winners?: string[] | null;
  userWon: boolean;
  eachAward: number;
}

export interface LiveStarshipChoiceItemDto {
  choiceId: string;
  label: string;
  isRisky: boolean;
  hint: string;
  voteCount: number;
  shipEffectSummary?: string | null;
}

export interface LiveStarshipSnapshotDto {
  isActive: boolean;
  status: string;
  currentLeg: number;
  legCount: number;
  crewCount: number;
  canBoard: boolean;
  boardingRemainingSeconds: number;
  hasJoined: boolean;
  hasActiveVote: boolean;
  eventTitle?: string | null;
  eventDescription?: string | null;
  voteRemainingSeconds: number;
  hasVoted: boolean;
  votedChoiceId?: string | null;
  hasPendingRisk: boolean;
  pendingRiskChoiceId?: string | null;
  maximumRiskLoss?: number | null;
  riskPointTypeName?: string | null;
  choices: LiveStarshipChoiceItemDto[];
  nextEventRemainingSeconds: number;
  shipName?: string | null;
  currentSector?: string | null;
  currentRoute?: string | null;
  hull?: number | null;
  maxHull?: number | null;
  supplies?: number | null;
  lastEventSummary?: string | null;
  isCompleted: boolean;
  voyageOutcome?: string | null;
}

export interface LiveGamesSnapshotDto {
  anyInteractiveFeatureEnabled: boolean;
  fishingEnabled: boolean;
  dropGamesEnabled: boolean;
  fishingCooldown?: FishingCooldownStatusDto | null;
  activeDropGames: LiveDropGameItemDto[];
  activeRaffles: ActiveRaffleSummaryDto[];
  starship?: LiveStarshipSnapshotDto | null;
  fishingCanCast: boolean;
  fishingUnavailableReason?: string | null;
}

export interface ViewerFishingCastResultDto {
  success: boolean;
  onCooldown: boolean;
  remainingCooldownSeconds: number;
  nextCooldownSeconds: number;
  message: string;
  fishName?: string | null;
  weightKg?: number | null;
  stars?: number | null;
  goldEarned?: number | null;
  isAccident: boolean;
}

export interface ViewerGameActionResultDto {
  success: boolean;
  message: string;
  requiresRiskConfirmation: boolean;
  maximumRiskLoss?: number | null;
  riskPointTypeName?: string | null;
}

export interface LiveGameEmoteDto {
  name: string;
  url: string;
}

export interface LiveGameEmotesResponseDto {
  items: LiveGameEmoteDto[];
  totalCount: number;
}

export interface SyncEmotesResponseDto {
  success: boolean;
  message: string;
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
