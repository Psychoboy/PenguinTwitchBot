export type VoteKind = 'poll' | 'prediction';
export type VoteMoment = 'active' | 'locked' | 'ended' | 'cancelled';

/** What the editor's example shows. */
export interface VoteSample {
  moment: VoteMoment;
  options: number | null;
}

export const DEFAULT_VOTE_SAMPLE: VoteSample = { moment: 'active', options: null };

export const MAX_VOTE_OPTIONS = { poll: 5, prediction: 10 } as const;

/** The example is shared between widgets, and a poll can't be locked. */
export function sampleMoment(kind: VoteKind, sample: VoteSample): VoteMoment {
  return kind === 'poll' && sample.moment === 'locked' ? 'active' : sample.moment;
}

export function sampleOptionCount(kind: VoteKind, sample: VoteSample): number {
  return Math.min(MAX_VOTE_OPTIONS[kind], sample.options ?? (kind === 'poll' ? 3 : 2));
}

export interface VoteWidgetSettings {
  duel: boolean;
  align: string;
  fontFamily: string;
  titleSize: number;
  textSize: number;
  fontWeight: number;
  textColor: string;
  mutedColor: string;
  accentColor: string;
  winnerColor: string;
  cardColor: string;
  trackColor: string;
  barColors: string[];
  useTwitchColors: boolean;
  borderColor: string;
  borderWidth: number;
  borderRadius: number;
  padding: number;
  gap: number;
  barHeight: number;
  textShadow: string;
  cardShadow: string;
  showTitle: boolean;
  showCounts: boolean;
  showPercent: boolean;
  showCountdown: boolean;
  showTimeBar: boolean;
  showTotal: boolean;
  showUsers: boolean;
  showRatio: boolean;
  barAnimationMs: number;
  barAnimation: string;
  entrance: string;
  celebrate: boolean;
  resultSeconds: number;
  lockedHideSeconds: number;
  votingText: string;
  lockedText: string;
  resultText: string;
  tieText: string;
  endedEarlyText: string;
  cancelledText: string;
}

/** Keep in step with vote-overlay.js; a test compares them. */
export const DEFAULT_VOTE_SETTINGS: VoteWidgetSettings = {
  duel: true,
  align: 'top',
  fontFamily: 'Inter, system-ui, sans-serif',
  titleSize: 24,
  textSize: 18,
  fontWeight: 700,
  textColor: '#ffffff',
  mutedColor: '#c9c3d6',
  accentColor: '#bf94ff',
  winnerColor: '#ffd740',
  cardColor: 'rgba(24, 24, 27, 0.9)',
  trackColor: 'rgba(255, 255, 255, 0.14)',
  barColors: ['#9147ff', '#00b5ad', '#f5009b', '#ff9f1c', '#387aff'],
  useTwitchColors: true,
  borderColor: 'rgba(145, 71, 255, 0.6)',
  borderWidth: 1,
  borderRadius: 14,
  padding: 18,
  gap: 12,
  barHeight: 16,
  textShadow: 'none',
  cardShadow: 'none',
  showTitle: true,
  showCounts: true,
  showPercent: true,
  showCountdown: true,
  showTimeBar: true,
  showTotal: true,
  showUsers: true,
  showRatio: true,
  barAnimationMs: 800,
  barAnimation: 'smooth',
  entrance: 'slide',
  celebrate: true,
  resultSeconds: 15,
  lockedHideSeconds: 15,
  votingText: '',
  lockedText: '',
  resultText: '',
  tieText: '',
  endedEarlyText: '',
  cancelledText: '',
};

type VoteLook = Pick<
  VoteWidgetSettings,
  | 'textColor'
  | 'mutedColor'
  | 'accentColor'
  | 'winnerColor'
  | 'cardColor'
  | 'trackColor'
  | 'barColors'
  | 'useTwitchColors'
  | 'borderColor'
  | 'borderWidth'
  | 'borderRadius'
  | 'padding'
  | 'barHeight'
  | 'textShadow'
  | 'cardShadow'
>;

const TWITCH_LOOK: VoteLook = {
  textColor: DEFAULT_VOTE_SETTINGS.textColor,
  mutedColor: DEFAULT_VOTE_SETTINGS.mutedColor,
  accentColor: DEFAULT_VOTE_SETTINGS.accentColor,
  winnerColor: DEFAULT_VOTE_SETTINGS.winnerColor,
  cardColor: DEFAULT_VOTE_SETTINGS.cardColor,
  trackColor: DEFAULT_VOTE_SETTINGS.trackColor,
  barColors: DEFAULT_VOTE_SETTINGS.barColors,
  useTwitchColors: DEFAULT_VOTE_SETTINGS.useTwitchColors,
  borderColor: DEFAULT_VOTE_SETTINGS.borderColor,
  borderWidth: DEFAULT_VOTE_SETTINGS.borderWidth,
  borderRadius: DEFAULT_VOTE_SETTINGS.borderRadius,
  padding: DEFAULT_VOTE_SETTINGS.padding,
  barHeight: DEFAULT_VOTE_SETTINGS.barHeight,
  textShadow: DEFAULT_VOTE_SETTINGS.textShadow,
  cardShadow: DEFAULT_VOTE_SETTINGS.cardShadow,
};

/** Starting looks. They never change texts, timing or what is shown. */
export const VOTE_PRESETS: Array<{ name: string; look: VoteLook }> = [
  { name: 'Twitch', look: TWITCH_LOOK },
  {
    name: 'Minimal',
    look: {
      textColor: '#ffffff',
      mutedColor: '#e0e0e0',
      accentColor: '#ffffff',
      winnerColor: '#ffe082',
      cardColor: 'transparent',
      trackColor: 'rgba(0, 0, 0, 0.45)',
      barColors: ['#ffffff', '#90a4ae'],
      useTwitchColors: false,
      borderColor: 'transparent',
      borderWidth: 0,
      borderRadius: 0,
      padding: 8,
      barHeight: 8,
      textShadow: '0 2px 6px rgba(0, 0, 0, 0.9)',
      cardShadow: 'none',
    },
  },
  {
    name: 'Neon',
    look: {
      textColor: '#f4fbff',
      mutedColor: '#8be9fd',
      accentColor: '#ff2bd6',
      winnerColor: '#f9f871',
      cardColor: 'rgba(8, 4, 24, 0.88)',
      trackColor: 'rgba(0, 229, 255, 0.14)',
      barColors: ['#00e5ff', '#ff2bd6', '#39ff14', '#f9f871', '#a66bff'],
      useTwitchColors: false,
      borderColor: '#00e5ff',
      borderWidth: 2,
      borderRadius: 10,
      padding: 18,
      barHeight: 14,
      textShadow: '0 0 8px rgba(0, 229, 255, 0.7)',
      cardShadow: 'inset 0 0 24px rgba(255, 43, 214, 0.35)',
    },
  },
  {
    name: 'Glass',
    look: {
      textColor: '#ffffff',
      mutedColor: '#e3edf7',
      accentColor: '#b3e5fc',
      winnerColor: '#ffecb3',
      cardColor: 'rgba(120, 150, 180, 0.38)',
      trackColor: 'rgba(255, 255, 255, 0.22)',
      barColors: ['#ffffff', '#b3e5fc', '#c5cae9', '#f8bbd0', '#dcedc8'],
      useTwitchColors: false,
      borderColor: 'rgba(255, 255, 255, 0.45)',
      borderWidth: 1,
      borderRadius: 22,
      padding: 20,
      barHeight: 18,
      textShadow: '0 1px 4px rgba(0, 0, 0, 0.55)',
      cardShadow: 'inset 0 1px 0 rgba(255, 255, 255, 0.5)',
    },
  },
];

/** What the widget says when the text is left empty. */
export const DEFAULT_VOTE_TEXTS = {
  poll: {
    votingText: 'Vote now',
    resultText: 'Poll results',
    tieText: "It's a tie",
    endedEarlyText: 'Poll ended early',
  },
  prediction: {
    votingText: 'Predict now',
    lockedText: 'Predictions locked',
    resultText: 'Prediction result',
    cancelledText: 'Cancelled, points refunded',
  },
} as const;

export function isVoteWidget(widgetType: string): widgetType is VoteKind {
  return widgetType === 'poll' || widgetType === 'prediction';
}
