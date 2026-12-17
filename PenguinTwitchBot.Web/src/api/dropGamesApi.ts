import { apiFetch } from './client';
import type { DropGameSoundConfigDto } from './gamesAdminApi';
import type { ApiSchema } from './generated';

export type DropThemeSummaryDto = ApiSchema<'DropThemeSummaryDto'>;

export interface DropGameStateDto<TSettings> {
  dropGamesEnabled: boolean;
  overlayKey: string;
  themes: DropThemeSummaryDto[];
  settings: TSettings;
}

export interface DropGameTestActionRequest {
  action: string;
  username?: string;
  emoteOrImage?: string;
  size?: string;
  speed?: string;
  pattern?: string;
  count?: number;
  power?: number;
  racerCount?: number;
  autoLaunch?: boolean;
}

export type DropGameTestActionResponse = ApiSchema<'DropGameTestActionResponse'>;

export interface DropGameCommonSessionHeader {
  gameEnabled: boolean;
  activeThemeId: string;
  sessionModeEnabled: boolean;
  controlCommandMinimumRank: number;
  autoStartOnCommand: boolean;
  defaultSessionDurationSeconds: number;
  maxDropsPerUserPerSession: number;
  showHeaderBanner: boolean;
  headerPosition: string;
  headerCustomYOffset: number;
  showTimer: boolean;
  showFreePlayCounter: boolean;
  maxConcurrentSounds: number;
  announceSessionStatusInChat: boolean;
  sessionStartChatMessageTemplate: string;
  sessionEndChatMessageTemplate: string;
}

export interface ParachuteGameSettingsDto extends DropGameCommonSessionHeader {
  targetWidthPercent: number;
  targetCenterX: number;
  gravity: number;
  bounciness: number;
  mass: number;
  defaultDropletCount: number;
  defaultKnockbackMultiplier: number;
  defaultDropletSize: string;
  defaultDropletRandomSizes: string[];
  defaultDropletSpeed: string;
  defaultDropletPattern: string;
  enableRockets: boolean;
  rocketLaunchPattern: string;
  crashLandingScoreMode: number;
  rocketKnockbackMultiplier: number;
  directHitKillsParachute: boolean;
  canopyKillChance: number;
  showDropCount: boolean;
  startSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  dropSound: DropGameSoundConfigDto;
  parachuteFlapSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  rocketLaunchSound: DropGameSoundConfigDto;
  rocketExplodeSound: DropGameSoundConfigDto;
  parachutePopSound: DropGameSoundConfigDto;
  cannonballSound: DropGameSoundConfigDto;
  crashLandSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

export interface PlinkoBucketDto {
  label: string;
  score: number;
  isWin: boolean;
  color: string;
  weight: number;
}

export interface PlinkoGameSettingsDto extends DropGameCommonSessionHeader {
  rowCount: number;
  pegRadius: number;
  pegTransparency: number;
  puckRadius: number;
  bucketHeight: number;
  gravity: number;
  bounciness: number;
  mass: number;
  buckets: PlinkoBucketDto[];
  autoAvoidOverlap: boolean;
  nameFontSize: number;
  showTokenCount: boolean;
  startSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  dropSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  pegCollisionSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

export interface BalloonAscentGameSettingsDto extends DropGameCommonSessionHeader {
  targetWidthPercent: number;
  targetCenterX: number;
  targetSpeed: number;
  targetAlpha: number;
  buoyancy: number;
  swayAmount: number;
  bounciness: number;
  mass: number;
  enableHazards: boolean;
  defaultHazardEmote: string;
  enableDarts: boolean;
  dartPopChance: number;
  defaultDartEmote: string;
  enableAnvils: boolean;
  anvilKnockbackMultiplier: number;
  defaultAnvilEmote: string;
  enableNudges: boolean;
  defaultNudgeEmote: string;
  enableWindGusts: boolean;
  defaultWindGustEmote: string;
  poppedScoreMode: number;
  showDropCount: boolean;
  startSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  launchSound: DropGameSoundConfigDto;
  popSound: DropGameSoundConfigDto;
  bonkSound: DropGameSoundConfigDto;
  nudgeSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

export const RANK_ENUM_OPTIONS = [
  { value: '0', label: 'Viewer' },
  { value: '1', label: 'Regular' },
  { value: '2', label: 'Follower' },
  { value: '3', label: 'Subscriber' },
  { value: '4', label: 'Vip' },
  { value: '5', label: 'Moderator' },
  { value: '6', label: 'Streamer' },
];

export const CRASH_LANDING_SCORE_OPTIONS = [
  { value: '0', label: 'Preserve Score (Retains points at impact site)' },
  { value: '2', label: 'Half Score (50% points on impact)' },
  { value: '1', label: 'Zero Score (0 points on crash/pop)' },
];

// Parachute
export const fetchParachuteState = (signal?: AbortSignal) =>
  apiFetch<DropGameStateDto<ParachuteGameSettingsDto>>('/api/v1/admin/games/drop/parachute', { signal });

export const saveParachuteSettings = (settings: ParachuteGameSettingsDto) =>
  apiFetch<DropGameStateDto<ParachuteGameSettingsDto>>('/api/v1/admin/games/drop/parachute', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetParachuteSettings = () =>
  apiFetch<DropGameStateDto<ParachuteGameSettingsDto>>('/api/v1/admin/games/drop/parachute/reset', {
    method: 'POST',
  });

export const runParachuteTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/parachute/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

// Plinko
export const fetchPlinkoState = (signal?: AbortSignal) =>
  apiFetch<DropGameStateDto<PlinkoGameSettingsDto>>('/api/v1/admin/games/drop/plinko', { signal });

export const savePlinkoSettings = (settings: PlinkoGameSettingsDto) =>
  apiFetch<DropGameStateDto<PlinkoGameSettingsDto>>('/api/v1/admin/games/drop/plinko', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetPlinkoSettings = () =>
  apiFetch<DropGameStateDto<PlinkoGameSettingsDto>>('/api/v1/admin/games/drop/plinko/reset', {
    method: 'POST',
  });

export const fetchDefaultPlinkoBuckets = () =>
  apiFetch<PlinkoBucketDto[]>('/api/v1/admin/games/drop/plinko/default-buckets');

export const runPlinkoTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/plinko/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

// Balloon
export const fetchBalloonState = (signal?: AbortSignal) =>
  apiFetch<DropGameStateDto<BalloonAscentGameSettingsDto>>('/api/v1/admin/games/drop/balloon', { signal });

export const saveBalloonSettings = (settings: BalloonAscentGameSettingsDto) =>
  apiFetch<DropGameStateDto<BalloonAscentGameSettingsDto>>('/api/v1/admin/games/drop/balloon', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetBalloonSettings = () =>
  apiFetch<DropGameStateDto<BalloonAscentGameSettingsDto>>('/api/v1/admin/games/drop/balloon/reset', {
    method: 'POST',
  });

export const runBalloonTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/balloon/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

// ===================== CURLING, GOLF, RACING =====================

export interface CurlingGameSettingsDto extends DropGameCommonSessionHeader {
  stripPosition: number;
  slideDirection: number;
  trackThicknessPercent: number;
  boardAlpha: number;
  targetAlpha: number;
  showBoardBorders: boolean;
  scoringType: number;
  collisionMode: number;
  enableShuffleboardKitchenPenalty: boolean;
  enableDynamicIceConditions: boolean;
  iceCondition: number;
  targetDistanceMode: number;
  targetDistancePercent: number;
  enableViewerPowerControl: boolean;
  powerVariancePercent: number;
  defaultPowerMin: number;
  defaultPowerMax: number;
  lastCallCutoffSeconds: number;
  showDropCount: boolean;
  startSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  slideSound: DropGameSoundConfigDto;
  sweepSound: DropGameSoundConfigDto;
  hitSound: DropGameSoundConfigDto;
  scoreSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  foulSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

export interface GolfGameSettingsDto extends DropGameCommonSessionHeader {
  stripPosition: number;
  slideDirection: number;
  trackThicknessPercent: number;
  boardAlpha: number;
  targetAlpha: number;
  showBoardBorders: boolean;
  maxStrokesPerPlayer: number;
  strokePenaltyPoints: number;
  maxScore: number;
  collisionMode: number;
  enableDynamicGreenConditions: boolean;
  greenCondition: number;
  targetDistanceMode: number;
  targetDistancePercent: number;
  pinDistanceMinPercent: number;
  pinDistanceMaxPercent: number;
  driverPowerMultiplier: number;
  wedgePowerMultiplier: number;
  putterPowerMultiplier: number;
  enableViewerPowerControl: boolean;
  powerVariancePercent: number;
  defaultPowerMin: number;
  defaultPowerMax: number;
  lastCallCutoffSeconds: number;
  showDropCount: boolean;
  startSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  strikeSound: DropGameSoundConfigDto;
  bounceSound: DropGameSoundConfigDto;
  cupSound: DropGameSoundConfigDto;
  lipOutSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

export interface RacingMessageSettingsDto {
  sessionStart: string;
  sessionEnd: string;
  raceStart: string;
  heatComplete: string;
  championshipFinalStart: string;
  championshipFinalComplete: string;
  derbyFinalComplete: string;
  raceComplete: string;
  raceWin: string;
  derbyChampion: string;
  derbyKnockout: string;
  timeTrialComplete: string;
  raceInProgress: string;
  noLobbyOpen: string;
  gridFull: string;
  userJoined: string;
  alreadyJoined: string;
  overlayLobbyTitle: string;
  overlayLobbySubtitle: string;
  overlayPodiumTitle: string;
  overlayDerbyPodiumTitle: string;
  overlayTimeTrialTitle: string;
  overlayNewRecord: string;
  [key: string]: string;
}

export interface RacingGameSettingsDto {
  gameEnabled: boolean;
  activeThemeId: string;
  trackType: number;
  stripPosition: number;
  trackAlpha: number;
  trackThicknessPercent: number;
  showTrackBorders: boolean;
  defaultGameMode: number;
  lobbyDurationSeconds: number;
  totalLaps: number;
  maxRacersPerHeat: number;
  maxLobbyRacers: number;
  baseSpeed: number;
  autoStartOnCommand: boolean;
  controlCommandMinimumRank: number;
  enableVehicleCollisions: boolean;
  enableDrafting: boolean;
  enableDebrisHazards: boolean;
  debrisDensity: number;
  enableRubberBanding: boolean;
  rubberBandStrength: number;
  enableVehicleDamage: boolean;
  enableItemPickups: boolean;
  startingHealth: number;
  ramDamageMultiplier: number;
  derbyKnockoutPoints: number;
  winPointsFirst: number;
  winPointsSecond: number;
  winPointsThird: number;
  participationPoints: number;
  maxConcurrentSounds: number;
  announceSessionStatusInChat: boolean;
  messages: RacingMessageSettingsDto;
  startSound: DropGameSoundConfigDto;
  countdownSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  engineSound: DropGameSoundConfigDto;
  screechSound: DropGameSoundConfigDto;
  crashSound: DropGameSoundConfigDto;
  boostSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

export interface RacingGameStateDto extends DropGameStateDto<RacingGameSettingsDto> {
  defaultMessages: RacingMessageSettingsDto;
}

export const STRIP_POSITION_OPTIONS = [
  { value: '0', label: 'Bottom Strip (Default)' },
  { value: '1', label: 'Top Strip' },
  { value: '2', label: 'Left Strip' },
  { value: '3', label: 'Right Strip' },
];

export const SLIDE_DIRECTION_OPTIONS = [
  { value: '0', label: 'Left to Right' },
  { value: '1', label: 'Right to Left' },
  { value: '2', label: 'Top to Bottom' },
  { value: '3', label: 'Bottom to Top' },
  { value: '4', label: 'Alternating Ends' },
  { value: '5', label: 'Center Target' },
];

export const COLLISION_MODE_OPTIONS = [
  { value: '0', label: 'Lock On Rest (Anti-Griefing Protection)' },
  { value: '1', label: 'No Collision (Ghosting)' },
  { value: '2', label: 'Full Elastic Collision' },
];

export interface PlatformRouletteGameSettingsDto extends DropGameCommonSessionHeader {
  stripPosition: number;
  trackThicknessPercent: number;
  padAlpha: number;
  padCount: number;
  secondsBetweenFalls: number;
  enableSuspense: boolean;
  allowPadChoice: boolean;
  winScore: number;
  scorePerPadOutlasted: number;
  maxPlayers: number;
  autoAvoidOverlap: boolean;
  showDropCount: boolean;
  nameFontSize: number;
  startSound: DropGameSoundConfigDto;
  endSound: DropGameSoundConfigDto;
  landSound: DropGameSoundConfigDto;
  wobbleSound: DropGameSoundConfigDto;
  fakeOutSound: DropGameSoundConfigDto;
  drumrollSound: DropGameSoundConfigDto;
  fallSound: DropGameSoundConfigDto;
  winSound: DropGameSoundConfigDto;
  [key: string]: unknown;
}

// Platforms Roulette
export const fetchPlatformState = (signal?: AbortSignal) =>
  apiFetch<DropGameStateDto<PlatformRouletteGameSettingsDto>>('/api/v1/admin/games/drop/platform', { signal });

export const savePlatformSettings = (settings: PlatformRouletteGameSettingsDto) =>
  apiFetch<DropGameStateDto<PlatformRouletteGameSettingsDto>>('/api/v1/admin/games/drop/platform', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetPlatformSettings = () =>
  apiFetch<DropGameStateDto<PlatformRouletteGameSettingsDto>>('/api/v1/admin/games/drop/platform/reset', {
    method: 'POST',
  });

export const runPlatformTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/platform/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

// Curling
export const fetchCurlingState = (signal?: AbortSignal) =>
  apiFetch<DropGameStateDto<CurlingGameSettingsDto>>('/api/v1/admin/games/drop/curling', { signal });

export const saveCurlingSettings = (settings: CurlingGameSettingsDto) =>
  apiFetch<DropGameStateDto<CurlingGameSettingsDto>>('/api/v1/admin/games/drop/curling', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetCurlingSettings = () =>
  apiFetch<DropGameStateDto<CurlingGameSettingsDto>>('/api/v1/admin/games/drop/curling/reset', {
    method: 'POST',
  });

export const runCurlingTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/curling/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

// Golf
export const fetchGolfState = (signal?: AbortSignal) =>
  apiFetch<DropGameStateDto<GolfGameSettingsDto>>('/api/v1/admin/games/drop/golf', { signal });

export const saveGolfSettings = (settings: GolfGameSettingsDto) =>
  apiFetch<DropGameStateDto<GolfGameSettingsDto>>('/api/v1/admin/games/drop/golf', {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetGolfSettings = () =>
  apiFetch<DropGameStateDto<GolfGameSettingsDto>>('/api/v1/admin/games/drop/golf/reset', {
    method: 'POST',
  });

export const runGolfTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/golf/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

// Racing
export const fetchRacingState = (signal?: AbortSignal) =>
  apiFetch<RacingGameStateDto>('/api/v1/admin/games/drop/racing', { signal });

export const saveRacingSettings = (settings: RacingGameSettingsDto) =>
  apiFetch<RacingGameStateDto>('/api/v1/admin/games/drop/racing', {
    method: 'PUT',
    body: JSON.stringify({
      ...settings,
      defaultSessionDurationSeconds: settings.lobbyDurationSeconds,
    }),
  });

export const resetRacingSettings = () =>
  apiFetch<RacingGameStateDto>('/api/v1/admin/games/drop/racing/reset', {
    method: 'POST',
  });

export const runRacingTest = (payload: DropGameTestActionRequest) =>
  apiFetch<DropGameTestActionResponse>('/api/v1/admin/games/drop/racing/test', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
