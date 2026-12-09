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

export interface FishingActiveFrenzyDto {
  name: string;
  bonusSummary: string;
}

export interface FishingStatusDto {
  featureEnabled: boolean;
  fishingEnabled: boolean;
  fishingCanCast: boolean;
  castCooldownRemaining: number;
  userGold: number;
  repairCost: number;
  hasBrokenGear: boolean;
  activeTournamentCount: number;
  activeFrenzy?: FishingActiveFrenzyDto | null;
}

export interface FishingFishTypeDto {
  id: string;
  name: string;
  rarity: string;
  rarityValue: number;
  baseWeight: number;
  thumbnailUrl?: string | null;
  mediumImageUrl?: string | null;
  categories: string[];
}

export interface FishingCatchRowDto {
  userId: string;
  username: string;
  fishTypeId: string;
  fishName: string;
  fishRarity: string;
  thumbnailUrl?: string | null;
  stars: number;
  weight: number;
  goldEarned: number;
  caughtAtUtc: string;
}

export interface FishingGoldLeaderDto {
  rank: number;
  name: string;
  amount: number;
}

export interface FishingSnapLossLeaderDto {
  rank: number;
  name: string;
  totalGoldLost: number;
  totalItemsLost: number;
  snapCount: number;
}

export interface FishingDexSummaryDto {
  caughtSpeciesCount: number;
  totalSpeciesCount: number;
  completionPercent: number;
  totalCatches: number;
  totalGold: number;
  bestCatchFishName?: string | null;
  bestCatchStars: number;
  bestCatchGold: number;
}

export interface FishingDexEntryDto {
  fish: FishingFishTypeDto;
  hasCaught: boolean;
  catchCount: number;
  userBest?: FishingCatchRowDto | null;
}

export interface FishingDexDto {
  caughtCount: number;
  totalCount: number;
  completionPercent: number;
  entries: FishingDexEntryDto[];
}

export interface FishingLeaderboardOverviewDto {
  featureEnabled: boolean;
  myDexSummary?: FishingDexSummaryDto | null;
  fishTypesWithCatches: FishingFishTypeDto[];
  selectedFishTypeId?: string | null;
  selectedFishTopCatches: FishingCatchRowDto[];
  valuableCatches: FishingCatchRowDto[];
  goldLeaderboard: FishingGoldLeaderDto[];
  snapLossLeaderboard: FishingSnapLossLeaderDto[];
  recentCatches: FishingCatchRowDto[];
  dex?: FishingDexDto | null;
}

export interface FishingFishTopCatchesDto {
  fishType?: FishingFishTypeDto | null;
  catches: FishingCatchRowDto[];
}

export interface FishingTournamentStandingDto {
  rank: number;
  username: string;
  score: number;
  catchCount: number;
}

export interface FishingTournamentRewardRuleDto {
  id: string;
  placement: number;
  label: string;
  enabled: boolean;
  holderUsername?: string | null;
  holderScore?: number | null;
}

export interface FishingTournamentDto {
  id: string;
  name: string;
  description?: string | null;
  status: string;
  primaryScoreCategory: string;
  eligibleFishNames: string[];
  standings: FishingTournamentStandingDto[];
  rewardRules: FishingTournamentRewardRuleDto[];
  entryFeeAmount?: number | null;
  entryFeePointTypeName?: string | null;
  startsAtUtc?: string | null;
  endsAtUtc?: string | null;
}

export interface FishingTournamentsResponseDto {
  featureEnabled: boolean;
  currentTournaments: FishingTournamentDto[];
  pastTournaments: FishingTournamentDto[];
}

export interface FishingHelpItemExampleDto {
  name: string;
  description: string;
  cost: number;
  boosts: string;
  maxUses: number;
}

export interface FishingHelpBuildDto {
  name: string;
  playStyle: string;
  expectedOutcome: string;
  approximateCostToSetUp: number;
}

export interface FishingHelpDataDto {
  rarityGuide: {
    baselinePercentages: Record<string, number>;
    boostModeEnabled: boolean;
    boostModeMultiplier?: number | null;
    rarityBoostExamples: FishingHelpItemExampleDto[];
    effectsNoteHtml: string;
  };
  starWeight: {
    starDistribution: Record<string, number>;
    weightMultiplierPerStar: Record<string, number>;
    goldMultiplierPerStar: Record<string, number>;
    starBoostExamples: FishingHelpItemExampleDto[];
  };
  gold: {
    goldRangePerStar: Record<string, string>;
    weightMultiplierNote: string;
    valueExamples: string[];
  };
  equipmentMeta: {
    slotDescriptions: Record<string, string>;
  };
  consumableRoster: {
    consumableNote: string;
    consumableItems: FishingHelpItemExampleDto[];
  };
  metaBuilds: {
    builds: FishingHelpBuildDto[];
  };
}

export interface FishingHelpResponseDto {
  featureEnabled: boolean;
  fishCommandName: string;
  data: FishingHelpDataDto;
}

export interface FishingBoostEffectDto {
  boostType: string;
  boostTypeDisplay: string;
  amount: number;
  formattedPercent: string;
}

export interface FishingShopItemDto {
  id: string;
  name: string;
  description?: string | null;
  cost: number;
  equipmentSlot?: string | null;
  tier: string;
  tierValue: number;
  isConsumable: boolean;
  maxUses?: number | null;
  maxDurability?: number | null;
  durabilityLossPerUse?: number | null;
  disableBreaking: boolean;
  targetFishTypeId?: string | null;
  targetFishName?: string | null;
  targetCategory?: string | null;
  boosts: FishingBoostEffectDto[];
}

export interface FishingOwnedItemDto {
  id: string;
  shopItemId: string;
  name: string;
  description?: string | null;
  equipmentSlot?: string | null;
  tier: string;
  tierValue: number;
  isEquipped: boolean;
  isBroken: boolean;
  remainingUses: number;
  maxUses?: number | null;
  currentDurability?: number | null;
  maxDurability?: number | null;
  disableBreaking: boolean;
  targetFishName?: string | null;
  targetCategory?: string | null;
  purchasedAtUtc: string;
  canSell: boolean;
  sellPrice: number;
  repairCost: number;
  boosts: FishingBoostEffectDto[];
}

export interface FishingLoadoutDto {
  id: string;
  name: string;
}

export interface FishingShopStateDto {
  featureEnabled: boolean;
  userGold: number;
  repairCostMultiplier: number;
  items: FishingShopItemDto[];
  ownedItems: FishingOwnedItemDto[];
  equippedItemIds: string[];
}

export interface FishingInventoryStateDto {
  featureEnabled: boolean;
  userGold: number;
  repairCostMultiplier: number;
  allSlots: string[];
  equippedBySlot: Record<string, FishingOwnedItemDto>;
  allItems: FishingOwnedItemDto[];
  loadouts: FishingLoadoutDto[];
  equippedItemIds: string[];
}

export interface FishingComparisonRowDto {
  metric: string;
  currentDisplay: string;
  newDisplay: string;
  diffDisplay: string;
  diffValue: number;
}

export interface FishingItemPreviewDto {
  shopItem: FishingShopItemDto;
  comparisonRows: FishingComparisonRowDto[];
}

export interface FishingRarityChanceDto {
  rarity: string;
  chance: number;
}

export interface FishingTopFishChanceDto {
  fishTypeId: string;
  fishName: string;
  rarity: string;
  overallChance: number;
  expectedAttemptsForOneCatch: number;
}

export interface FishingCatchRatesDto {
  boostModeActive: boolean;
  boostModeMultiplier: number;
  rarityProbabilities: FishingRarityChanceDto[];
  itemsEquipped: string[];
  topFish: FishingTopFishChanceDto[];
}

export interface FishingActionResultDto {
  success: boolean;
  message: string;
  goldCharged?: number | null;
}

export interface QuickSearchItemDto {
  title: string;
  href: string;
  category: string;
  resultType: string;
  subtitle?: string | null;
}

export interface QuickSearchResponseDto {
  results: QuickSearchItemDto[];
}

export interface MusicPlaylistSummaryDto {
  id: string;
  name: string;
  songCount: number;
}

export interface MusicPlaylistDetailDto {
  id: string;
  name: string;
  songs: SongItemDto[];
}

export interface RecentlyPlayedSongDto extends SongItemDto {
  isInBackupPlaylist: boolean;
}

export interface MusicPlaylistRefDto {
  id: string;
  name: string;
}

export interface MusicManagerStateDto {
  currentSong?: SongItemDto | null;
  isCurrentSongInBackupPlaylist: boolean;
  songRequests: SongItemDto[];
  recentlyPlayed: RecentlyPlayedSongDto[];
  playlists: MusicPlaylistSummaryDto[];
  defaultPlaylistId?: string | null;
  additionalPlaylistIds: string[];
  currentPlaylist?: MusicPlaylistDetailDto | null;
}

export interface BannedSongDto {
  id: string;
  songId: string;
  title: string;
  reason: string;
  bannedBy: string;
  bannedAtUtc: string;
}

export interface SongCooldownSettingsDto {
  enabled: boolean;
  cooldownMinutes: number;
  messageEnabled: boolean;
  message: string;
  exemptSkippedVetoed: boolean;
}

export interface SongCooldownItemDto {
  id: string;
  songId: string;
  title: string;
  cooldownExpiresAtUtc: string;
  addedBy: string;
}

export interface SongCooldownsStateDto {
  settings: SongCooldownSettingsDto;
  activeCooldowns: SongCooldownItemDto[];
}

export interface MusicActionMessageDto {
  message: string;
  count?: number | null;
}

export interface NextSongIdDto {
  songId: string;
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
