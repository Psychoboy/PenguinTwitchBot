export interface CreditsTimeWindowConfig {
  mode: string;
  preStreamGraceMinutes: number;
  lookbackValue: number;
  lookbackUnit: string;
  customStartUtc?: string | null;
  customEndUtc?: string | null;
  specificSessionId?: string | null;
  manualCheckpointUtc?: string | null;
}

export interface CreditsHeaderConfig {
  enabled: boolean;
  title: string;
  subtitle: string;
  imageUrl?: string | null;
  imageMaxHeightPx: number;
  showBroadcasterAvatar: boolean;
  introDelaySeconds: number;
}

export interface CreditsFooterConfig {
  enabled: boolean;
  title: string;
  lines: string[];
  imageUrl?: string | null;
  imageMaxHeightPx: number;
  holdSeconds: number;
}

export interface CreditsPlaybackConfig {
  animationMode: string;
  speedMode: string;
  scrollSpeedPxPerSec: number;
  targetDurationSeconds: number;
  pageDurationSeconds: number;
  startBehavior: string;
  endBehavior: string;
  testModeDefault: string;
}

export interface CreditsExclusionConfig {
  excludeKnownBots: boolean;
  excludeBroadcaster: boolean;
  excludeBotAccount: boolean;
  excludedUsernames: string[];
  includeAnonymous: boolean;
  anonymousLabel: string;
}

export interface CreditsMediaOverrideConfig {
  backgroundTypeOverride: string;
  backgroundColorOverride?: string | null;
  backgroundGradientOverride?: string | null;
  backgroundImageUrlOverride?: string | null;
  backgroundAudioUrl?: string | null;
  audioVolume: number;
  audioLoop: boolean;
  audioFadeInSeconds: number;
  audioFadeOutSeconds: number;
}

export interface CreditsStaticEntry {
  name: string;
  role: string;
  twitchUsername?: string | null;
  imageUrl?: string | null;
}

export interface CreditsSectionConfig {
  id: string;
  enabled: boolean;
  title: string;
  subtitle?: string | null;
  headerImageUrl?: string | null;
  sourceTypes: string[];
  hideWhenEmpty: boolean;
  emptyFallbackText?: string | null;
  layoutOverride: string;
  avatarMode: string;
  avatarSizePxOverride?: number | null;
  showAmount: boolean;
  entryFormatTemplate: string;
  aggregationMode: string;
  sortMode: string;
  minAmount?: number | null;
  maxEntries: number;
  detailFilter?: string | null;
  includeAllChannelRoleMembers: boolean;
  fishingRankBy: string;
  games: string[];
  showTopPlayers: boolean;
  seasonBoard: string;
  customCssClass?: string | null;
  staticEntries: CreditsStaticEntry[];
}

export interface CreditsProfileConfig {
  timeWindow: CreditsTimeWindowConfig;
  header: CreditsHeaderConfig;
  footer: CreditsFooterConfig;
  playback: CreditsPlaybackConfig;
  exclusions: CreditsExclusionConfig;
  media: CreditsMediaOverrideConfig;
  sections: CreditsSectionConfig[];
  customCssOverride: string;
}

export interface CreditsThemeConfig {
  animationMode: string;
  defaultLayout: string;
  backgroundType: string;
  backgroundColor: string;
  backgroundGradient: string;
  backgroundImageUrl?: string | null;
  backgroundImageFit: string;
  backgroundBlurPx: number;
  backgroundScrimColor: string;
  backgroundScrimOpacity: number;
  fontFamilyHeading: string;
  fontFamilyBody: string;
  headerFontSizePx: number;
  subtitleFontSizePx: number;
  sectionTitleFontSizePx: number;
  entryFontSizePx: number;
  detailFontSizePx: number;
  footerFontSizePx: number;
  textColor: string;
  secondaryTextColor: string;
  accentColor: string;
  headerColor: string;
  sectionTitleColor: string;
  textShadow: string;
  headingItalic: boolean;
  textAlign: string;
  containerMaxWidthPx: number;
  sectionGapPx: number;
  entryGapPx: number;
  edgeFadeHeightPct: number;
  showAvatars: boolean;
  avatarSizePx: number;
  avatarShape: string;
  avatarBorderWidthPx: number;
  avatarBorderColor: string;
  avatarFallbackMode: string;
  avatarFallbackImageUrl?: string | null;
  crawlPerspectivePx: number;
  crawlTiltDegrees: number;
  crawlFadeTopPct: number;
  customCss: string;
}

export const CREDIT_SECTION_SOURCES = [
  { key: 'NewSubscribers', label: 'New Subscribers', group: 'Twitch Subscriptions' },
  { key: 'Resubscribers', label: 'Resubscribers', group: 'Twitch Subscriptions' },
  { key: 'SubGifters', label: 'Sub Gifters', group: 'Twitch Subscriptions' },
  { key: 'GiftedSubRecipients', label: 'Gifted Sub Recipients', group: 'Twitch Subscriptions' },
  { key: 'SubUpgrades', label: 'Sub Upgrades & Pay-It-Forward', group: 'Twitch Subscriptions' },
  { key: 'NewFollowers', label: 'New Followers', group: 'Twitch Support & Growth' },
  { key: 'CheersAndBits', label: 'Cheers / Bits', group: 'Twitch Support & Growth' },
  { key: 'BitsPowerUps', label: 'Bits Power-Ups & Combos', group: 'Twitch Support & Growth' },
  { key: 'IncomingRaids', label: 'Incoming Raids', group: 'Twitch Support & Growth' },
  { key: 'CharityDonations', label: 'Charity Donations', group: 'Twitch Support & Growth' },
  { key: 'BitsBadgeMilestones', label: 'Bits Badge Milestones', group: 'Twitch Support & Growth' },
  { key: 'ChannelPointRedemptions', label: 'Channel Point Redemptions', group: 'Twitch Engagement' },
  { key: 'WatchStreaks', label: 'Watch Streaks', group: 'Twitch Engagement' },
  { key: 'TopSupporters', label: 'Top Supporters', group: 'Community & Staff' },
  { key: 'ActiveChatters', label: 'Active Chatters', group: 'Community & Staff' },
  { key: 'Moderators', label: 'Moderators', group: 'Community & Staff' },
  { key: 'Vips', label: 'VIPs', group: 'Community & Staff' },
  { key: 'GiveawayWinners', label: 'Giveaway Winners', group: 'Bot Features' },
  { key: 'FishingTopAnglers', label: 'Fishing Top Anglers', group: 'Bot Features' },
  { key: 'DropGameWinners', label: 'Drop Game Winners', group: 'Bot Features' },
  { key: 'OverlayGameLeaders', label: 'Overlay Game Leaders', group: 'Bot Features' },
  { key: 'NewGameRecords', label: 'New Game Records', group: 'Bot Features' },
  { key: 'WheelUfoWinners', label: 'Wheel & UFO Claw Winners', group: 'Bot Features' },
  { key: 'GameNightStandings', label: 'Game Night Standings', group: 'Bot Features' },
  { key: 'FishingSeasonLeaders', label: 'Fishing Season Leaders', group: 'Bot Features' },
  { key: 'FishingGoalsCompleted', label: 'Fishing Goals Completed', group: 'Bot Features' },
  { key: 'FishingStreaks', label: 'Fishing Streaks', group: 'Bot Features' },
  { key: 'ChannelGoalContributors', label: 'Channel Goal Contributors', group: 'Bot Features' },
  { key: 'SongRequesters', label: 'Song Requesters', group: 'Bot Features' },
  { key: 'CustomStatic', label: 'Custom / Static Cast', group: 'Custom & Dynamic' },
  { key: 'ManualActionEntries', label: 'Action-Added Entries', group: 'Custom & Dynamic' },
] as const;

export const DEFAULT_PROFILE_CONFIG: CreditsProfileConfig = {
  timeWindow: { mode: 'SinceStreamStart', preStreamGraceMinutes: 15, lookbackValue: 6, lookbackUnit: 'Hours' },
  header: { enabled: true, title: 'Credits', subtitle: 'Thank you for the Support!', imageMaxHeightPx: 160, showBroadcasterAvatar: false, introDelaySeconds: 0.5 },
  footer: { enabled: true, title: 'Thank you for watching!', lines: ['See you next stream!'], imageMaxHeightPx: 140, holdSeconds: 4 },
  playback: { animationMode: 'InheritTheme', speedMode: 'FixedSpeed', scrollSpeedPxPerSec: 75, targetDurationSeconds: 60, pageDurationSeconds: 6, startBehavior: 'WaitForTrigger', endBehavior: 'FadeOutAndHide', testModeDefault: 'off' },
  exclusions: { excludeKnownBots: true, excludeBroadcaster: true, excludeBotAccount: true, excludedUsernames: [], includeAnonymous: true, anonymousLabel: 'Anonymous' },
  media: { backgroundTypeOverride: 'InheritTheme', audioVolume: 0.5, audioLoop: true, audioFadeInSeconds: 1.5, audioFadeOutSeconds: 2.5 },
  sections: [],
  customCssOverride: '',
};

export const DEFAULT_THEME_CONFIG: CreditsThemeConfig = {
  animationMode: 'SmoothScroll',
  defaultLayout: 'SingleColumn',
  backgroundType: 'Gradient',
  backgroundColor: '#090b10',
  backgroundGradient: 'radial-gradient(ellipse at center, rgba(16, 20, 32, 0.94) 0%, rgba(5, 7, 11, 0.98) 100%)',
  backgroundImageFit: 'cover',
  backgroundBlurPx: 0,
  backgroundScrimColor: '#000000',
  backgroundScrimOpacity: 0.35,
  fontFamilyHeading: 'Cinzel',
  fontFamilyBody: 'Montserrat',
  headerFontSizePx: 64,
  subtitleFontSizePx: 28,
  sectionTitleFontSizePx: 36,
  entryFontSizePx: 26,
  detailFontSizePx: 18,
  footerFontSizePx: 42,
  textColor: '#F4F6FA',
  secondaryTextColor: '#B8C2D4',
  accentColor: '#F5C451',
  headerColor: '#FFFFFF',
  sectionTitleColor: '#F5C451',
  textShadow: '0 2px 10px rgba(0, 0, 0, 0.75)',
  headingItalic: false,
  textAlign: 'center',
  containerMaxWidthPx: 960,
  sectionGapPx: 56,
  entryGapPx: 14,
  edgeFadeHeightPct: 12,
  showAvatars: true,
  avatarSizePx: 40,
  avatarShape: 'circle',
  avatarBorderWidthPx: 2,
  avatarBorderColor: 'rgba(245, 196, 81, 0.65)',
  avatarFallbackMode: 'ColoredSilhouette',
  crawlPerspectivePx: 360,
  crawlTiltDegrees: 25,
  crawlFadeTopPct: 30,
  customCss: '',
};

function pickCaseInsensitive<T extends object>(raw: Record<string, unknown> | undefined | null, defaults: T): T {
  const out: Record<string, unknown> = { ...(defaults as Record<string, unknown>) };
  if (!raw || typeof raw !== 'object') return out as T;
  for (const key of Object.keys(defaults)) {
    const pascal = key.charAt(0).toUpperCase() + key.slice(1);
    if (raw[key] !== undefined) out[key] = raw[key];
    else if (raw[pascal] !== undefined) out[key] = raw[pascal];
  }
  return out as T;
}

export function normalizeProfileConfig(raw: Record<string, unknown> | null | undefined): CreditsProfileConfig {
  const src = (raw ?? {}) as Record<string, unknown>;
  const getSub = (k: string) => (src[k] ?? src[k.charAt(0).toUpperCase() + k.slice(1)]) as Record<string, unknown> | undefined;
  const rawSections = (src.sections ?? src.Sections) as Array<Record<string, unknown>> | undefined;
  const sections: CreditsSectionConfig[] = Array.isArray(rawSections)
    ? rawSections.map((s, idx) =>
        pickCaseInsensitive<CreditsSectionConfig>(s, {
          id: `sec-${idx}`,
          enabled: true,
          title: '',
          subtitle: null,
          headerImageUrl: null,
          sourceTypes: [],
          hideWhenEmpty: true,
          emptyFallbackText: null,
          layoutOverride: 'InheritTheme',
          avatarMode: 'InheritTheme',
          avatarSizePxOverride: null,
          showAmount: true,
          entryFormatTemplate: '{name}',
          aggregationMode: 'CombineByUserSum',
          sortMode: 'HighestAmount',
          minAmount: null,
          maxEntries: 0,
          detailFilter: null,
          includeAllChannelRoleMembers: false,
          fishingRankBy: 'Gold',
          games: [],
          showTopPlayers: false,
          seasonBoard: 'Gold',
          customCssClass: null,
          staticEntries: [],
        }),
      )
    : [];

  return {
    timeWindow: pickCaseInsensitive(getSub('timeWindow'), DEFAULT_PROFILE_CONFIG.timeWindow),
    header: pickCaseInsensitive(getSub('header'), DEFAULT_PROFILE_CONFIG.header),
    footer: pickCaseInsensitive(getSub('footer'), DEFAULT_PROFILE_CONFIG.footer),
    playback: pickCaseInsensitive(getSub('playback'), DEFAULT_PROFILE_CONFIG.playback),
    exclusions: pickCaseInsensitive(getSub('exclusions'), DEFAULT_PROFILE_CONFIG.exclusions),
    media: pickCaseInsensitive(getSub('media'), DEFAULT_PROFILE_CONFIG.media),
    sections,
    customCssOverride: String(src.customCssOverride ?? src.CustomCssOverride ?? ''),
  };
}

export function normalizeThemeConfig(raw: Record<string, unknown> | null | undefined): CreditsThemeConfig {
  return pickCaseInsensitive(raw, DEFAULT_THEME_CONFIG);
}
