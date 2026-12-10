import { apiFetch } from './client';
import type { DropGameSoundConfigDto, DropGameSoundOverrideDto } from './gamesAdminApi';

export type StarshipEventStepType = 'Vote' | 'Automatic' | 'End';

export interface StarshipOptionDto {
  id: string;
  name: string;
}

export interface StarshipShipEffectDto {
  hullDelta: number;
  suppliesDelta: number;
  suppliesCost: number;
}

export interface StarshipShipUpgradeDto {
  id: string;
  name: string;
  successChanceBonusPercent: number;
  travelSuppliesDiscount: number;
  hullDamageReductionPercent: number;
  pointLossReductionPercent: number;
  rewardBonusPercent: number;
}

export interface StarshipShipSystemsSettingsDto {
  enabled: boolean;
  maximumHull: number;
  startingHull: number;
  startingSupplies: number;
  travelSuppliesCost: number;
  emptySuppliesSuccessPenaltyPercent: number;
  stationResupplyAmount: number;
  stationRepairAmount: number;
  stationRepairSuppliesCost: number;
  continueSuccessBonusPercent: number;
  defaultEventSuccessChancePercent: number;
  enableGraduatedOutcomes: boolean;
  criticalSuccessSharePercent: number;
  criticalSuccessRewardMultiplierPercent: number;
  criticalSuccessBoostsRarity: boolean;
  partialSuccessBandPercent: number;
  partialSuccessRewardPercent: number;
  partialSuccessPenaltyPercent: number;
  criticalFailureSharePercent: number;
  criticalFailurePenaltyMultiplierPercent: number;
}

export interface StarshipRewardEntryDto {
  pointTypeId: string;
  pointTypeName?: string;
  minimum: number;
  maximum: number;
  chancePercent: number;
}

export interface StarshipRewardActionDto {
  actionId: string;
  timing: string;
}

export interface StarshipRewardTierDto {
  id: string;
  name: string;
  weight: number;
  color: string;
  enabled: boolean;
  rewards: StarshipRewardEntryDto[];
  actions: StarshipRewardActionDto[];
}

export interface StarshipRewardCapDto {
  pointTypeId: string;
  maximumPerEvent?: number | null;
  maximumUnbankedPerVoyage?: number | null;
}

export interface StarshipRewardLossRuleDto {
  pointTypeId: string;
  percent: number;
  maximumPerEvent?: number | null;
}

export interface StarshipRewardProfileDto {
  id: string;
  name: string;
  eventType: string;
  enabled: boolean;
  successChancePercent: number;
  tiers: StarshipRewardTierDto[];
  failureActions: StarshipRewardActionDto[];
  caps: StarshipRewardCapDto[];
  lossRules: StarshipRewardLossRuleDto[];
}

export interface StarshipEventChoiceDto {
  choiceId: string;
  label: string;
  story: string;
  hint: string;
  successChanceModifierPercent: number;
  rewardMultiplierPercent: number;
  riskMultiplierPercent: number;
  revealsRarity: boolean;
  endsWithoutReward: boolean;
  continuesEvent: boolean;
  grantsFlag: string;
  nextStepId?: string | null;
  targetRoute?: string | null;
  shipEffect?: StarshipShipEffectDto | null;
  grantedUpgrade?: StarshipShipUpgradeDto | null;
}

export interface StarshipEventStepDefinitionDto {
  stepId: string;
  prompt: string;
  type: StarshipEventStepType;
  suppliesCostOverride?: number | null;
  narrative?: string | null;
  choices: StarshipEventChoiceDto[];
  defaultChoiceId: string;
  nextStepId?: string | null;
  fixedOutcome?: string | null;
  rewardMultiplierOverridePercent?: number | null;
  riskMultiplierOverridePercent?: number | null;
  targetRoute?: string | null;
  completesVoyageEarly: boolean;
  shipEffectOverride?: StarshipShipEffectDto | null;
  grantedUpgrade?: StarshipShipUpgradeDto | null;
}

export interface StarshipEventDefinitionDto {
  eventType: string;
  title: string;
  description: string;
  choices: StarshipEventChoiceDto[];
  defaultChoiceId: string;
  successStory: string;
  failureStory: string;
  criticalSuccessStory?: string | null;
  partialSuccessStory?: string | null;
  neutralStory?: string | null;
  criticalFailureStory?: string | null;
  enabled: boolean;
  weight: number;
  sortOrder: number;
  allowedRoutes: string[];
  allowedSectors: string[];
  subjectStyle: string;
  subjectNames: string[];
  objectKind: string;
  images: string[];
  lootByTier: Record<string, string>;
  rewardProfileId?: string | null;
  startStepId?: string | null;
  defaultStepSuppliesCost: number;
  steps: StarshipEventStepDefinitionDto[];
  successChancePercent?: number | null;
  criticalSuccessSharePercent?: number | null;
  partialSuccessBandPercent?: number | null;
  criticalFailureSharePercent?: number | null;
  shipSuccessEffect?: StarshipShipEffectDto | null;
  shipFailureEffect?: StarshipShipEffectDto | null;
  shipCriticalSuccessEffect?: StarshipShipEffectDto | null;
  shipPartialSuccessEffect?: StarshipShipEffectDto | null;
  shipCriticalFailureEffect?: StarshipShipEffectDto | null;
  criticalSuccessUpgrade?: StarshipShipUpgradeDto | null;
  openSound: DropGameSoundOverrideDto;
}

export interface StarshipAppearanceSettingsDto {
  panelColor: string;
  textColor: string;
  mutedColor: string;
  accentColor: string;
  highlightColor: string;
  warningColor: string;
  panelOpacityPercent: number;
  cornerRadiusPx: number;
  fontFamily: string;
  useShipAccent: boolean;
  animationsEnabled: boolean;
  showToasts: boolean;
  showRouteMap: boolean;
  overlayDisplayMode: string;
  showEffectChips: boolean;
  showVoteBars: boolean;
  showOddsPanel: boolean;
  showPath: boolean;
  useBuiltInShipArt: boolean;
  shipImages: string[];
  useBuiltInObjectArt: boolean;
  objectImages: Record<string, string[]>;
}

export interface StarshipMessageSettingsDto {
  joinSuccess: string;
  joinSuccessEventOpen: string;
  alreadyAboard: string;
  alreadyAboardEventOpen: string;
  alreadyVotedEventOpen: string;
  voteRecorded: string;
  votePrompt: string;
  startSuccess: string;
  startNotAuthorized: string;
  stopAborted: string;
  stopNoneActive: string;
  stopNotAuthorized: string;
  advanceNotAuthorized: string;
  help: string;
  eventOpened: string;
  eventStepAdvanced: string;
  [key: string]: string;
}

export interface StarshipExpeditionSettingsDto {
  gameEnabled: boolean;
  legCount: number;
  stationIntervalLegs: number;
  minimumEventIntervalMinutes: number;
  maximumEventIntervalMinutes: number;
  eventVoteDurationSeconds: number;
  boardingDurationSeconds: number;
  activeCrewRewardsOnly: boolean;
  controlCommandMinimumRank: number;
  shipSystems: StarshipShipSystemsSettingsDto;
  customRoutes: string[];
  disabledBuiltInRoutes: string[];
  eventOnlyRoutes: string[];
  customSectors: string[];
  disabledBuiltInSectors: string[];
  eventCatalog: StarshipEventDefinitionDto[];
  rewardProfiles: StarshipRewardProfileDto[];
  eventRewardProfileIds: Record<string, string>;
  appearance: StarshipAppearanceSettingsDto;
  announceSessionStatusInChat: boolean;
  sessionStartChatMessageTemplate: string;
  sessionEndChatMessageTemplate: string;
  messages: StarshipMessageSettingsDto;
  boardingOpenSound: DropGameSoundConfigDto;
  emergencyReturnSound: DropGameSoundConfigDto;
  eventTypeOpenSounds: Record<string, DropGameSoundConfigDto>;
  [key: string]: unknown;
}

export interface StarshipLiveShipSystemsDto {
  integrationEnabled: boolean;
  hull: number;
  supplies: number;
  pendingSuccessBonusPercent: number;
  activeSuccessBonusPercent: number;
  rules: { maximumHull: number };
  activeUpgrades: StarshipShipUpgradeDto[];
}

export interface StarshipEventPathStepDto {
  stepId: string;
  stepType: string;
  choiceId?: string | null;
  label: string;
}

export interface StarshipEventShipContextDto {
  hullBefore: number;
  hullAfter: number;
  hullMaximum: number;
  suppliesBefore: number;
  suppliesAfter: number;
  resourceSuccessModifierPercent: number;
}

export interface StarshipExpeditionEventSnapshotDto {
  sequence: number;
  eventType: string;
  title: string;
  description: string;
  sector: string;
  subject: string;
  currentStepId?: string | null;
  defaultChoiceId: string;
  resolvedChoiceId?: string | null;
  outcomeResult: string;
  outcomeRarity?: string | null;
  outcomeStory?: string | null;
  successStory?: string | null;
  failureStory?: string | null;
  votes: Array<{ userId: string; choiceId: string }>;
  choices: StarshipEventChoiceDto[];
  choicePool?: StarshipEventChoiceDto[];
  stepDefinitions?: StarshipEventStepDefinitionDto[];
  path?: StarshipEventPathStepDto[];
  shipContext?: StarshipEventShipContextDto | null;
}

export interface StarshipCrewMemberDto {
  userId: string;
  userName: string;
  displayName: string;
  enrollmentMethod: number;
  joinedAtUtc: string;
}

export interface StarshipBankedPayoutDto {
  userId: string;
  pointTypeName: string;
  amount: number;
  isPaid?: boolean;
}

export interface StarshipShipIdentityDto {
  name: string;
  hullStyle?: string;
  accentColor?: string;
  variant?: string;
}

export interface StarshipExpeditionSnapshotDto {
  expeditionId: string;
  seed: number;
  startedBy: string;
  status: number;
  ship?: StarshipShipIdentityDto | null;
  currentLeg: number;
  legCount: number;
  voyageOutcome?: string | null;
  returnReason?: string | null;
  crew: StarshipCrewMemberDto[];
  currentEvent?: StarshipExpeditionEventSnapshotDto | null;
  completedEvents: StarshipExpeditionEventSnapshotDto[];
  bankedPayouts: StarshipBankedPayoutDto[];
  shipSystems?: StarshipLiveShipSystemsDto | null;
}

export interface StarshipMetadataDto {
  builtInRoutes: string[];
  builtInSectors: string[];
  rewardEventTypes: string[];
  subjectStyles: string[];
  objectKinds: string[];
  fontFamilies: string[];
  overlayDisplayModes: Record<string, string>;
  builtInEventTypes: string[];
  structuralEventTypes: string[];
  allOutcomes: string[];
  defaultShipFailureEffects: Record<string, StarshipShipEffectDto | null>;
  maximumLegCount: number;
  maximumEventIntervalLimitMinutes: number;
  maximumCustomRoutes: number;
  maximumCustomSectors: number;
  maximumChoices: number;
  maximumTotalSteps: number;
  maximumPathSteps: number;
}

export interface StarshipAdminStateDto {
  dropGamesEnabled: boolean;
  overlayKey: string;
  settings: StarshipExpeditionSettingsDto;
  defaultMessages: StarshipMessageSettingsDto;
  liveSnapshot?: StarshipExpeditionSnapshotDto | null;
  pointTypes: StarshipOptionDto[];
  actions: StarshipOptionDto[];
  metadata: StarshipMetadataDto;
  warning?: string | null;
}

export interface StarshipEventPreviewChoiceDto {
  stepId: string;
  stepType: string;
  label: string;
  effect: string;
  story: string;
  nextStepId: string;
  isDefault: boolean;
}

export interface StarshipEventPreviewResponse {
  valid: boolean;
  validationError?: string | null;
  renderedTitle?: string | null;
  renderedDescription?: string | null;
  sampleSuccessStory?: string | null;
  sampleFailureStory?: string | null;
  reachablePaths: string[];
  shipSummary?: string | null;
  choices: StarshipEventPreviewChoiceDto[];
}

export interface StarshipBalanceTestSummaryDto {
  runs: number;
  stationVisits: number;
  repairWindows: number;
  failures: number;
  randomEvents: number;
  earlyReturns: number;
  failureRatePercent: number;
  averageHullLost: number;
  averageEndingHull: number;
  averageEndingSupplies: number;
}

export interface StarshipExpeditionHistoryRowDto {
  expeditionId: string;
  shipName: string;
  seed: number;
  status: string;
  returnReason?: string | null;
  startedBy: string;
  startedAtUtc: string;
  endedAtUtc?: string | null;
  completedLegs: number;
  totalLegs: number;
  crewCount: number;
  eventsSucceeded: number;
  eventsFailed: number;
  hullRemaining?: number | null;
  hullMaximum?: number | null;
  suppliesRemaining?: number | null;
  totalRewardsPaid: number;
}

export interface StarshipHistoryDetailDto {
  row: StarshipExpeditionHistoryRowDto;
  snapshot: StarshipExpeditionSnapshotDto;
}

export type StarshipSectionKey =
  | 'expedition'
  | 'ship-systems'
  | 'routes'
  | 'sectors'
  | 'reward-profiles'
  | 'appearance'
  | 'messages'
  | 'audio';

export const VOTER_POLICY_OPTIONS = [
  { value: '0', label: 'Default choices' },
  { value: '1', label: 'Seeded random' },
  { value: '2', label: 'Risk-averse' },
  { value: '3', label: 'Risk-seeking' },
];

export const CONTROL_RANK_OPTIONS = [
  { value: '0', label: 'Viewer' },
  { value: '1', label: 'Regular' },
  { value: '2', label: 'Follower' },
  { value: '3', label: 'Subscriber' },
  { value: '4', label: 'Vip' },
  { value: '5', label: 'Moderator' },
  { value: '6', label: 'Streamer' },
];

export const fetchStarshipAdminState = (signal?: AbortSignal) =>
  apiFetch<StarshipAdminStateDto>('/api/v1/admin/games/starship', { signal });

export const saveStarshipSection = (
  section: StarshipSectionKey,
  settings: StarshipExpeditionSettingsDto,
) =>
  apiFetch<StarshipAdminStateDto>(`/api/v1/admin/games/starship/sections/${section}`, {
    method: 'PUT',
    body: JSON.stringify(settings),
  });

export const resetStarshipAll = () =>
  apiFetch<StarshipAdminStateDto>('/api/v1/admin/games/starship/reset', {
    method: 'POST',
  });

export const saveStarshipEvent = (
  draft: StarshipEventDefinitionDto,
  originalId?: string | null,
  ownedProfile?: StarshipRewardProfileDto | null,
) =>
  apiFetch<StarshipAdminStateDto>('/api/v1/admin/games/starship/events', {
    method: 'POST',
    body: JSON.stringify({ draft, originalId: originalId ?? null, ownedProfile: ownedProfile ?? null }),
  });

export const deleteStarshipEvent = (eventType: string) =>
  apiFetch<StarshipAdminStateDto>(
    `/api/v1/admin/games/starship/events/${encodeURIComponent(eventType)}`,
    { method: 'DELETE' },
  );

export const validatePreviewStarshipEvent = (
  draft: StarshipEventDefinitionDto,
  originalId?: string | null,
  ownedProfile?: StarshipRewardProfileDto | null,
  sampleSeed = 12345,
) =>
  apiFetch<StarshipEventPreviewResponse>('/api/v1/admin/games/starship/events/validate-preview', {
    method: 'POST',
    body: JSON.stringify({
      draft,
      originalId: originalId ?? null,
      ownedProfile: ownedProfile ?? null,
      sampleSeed,
    }),
  });

export const exportStarshipCatalog = () =>
  apiFetch<{ json: string }>('/api/v1/admin/games/starship/events/export');

export const exportStarshipEvent = (eventType: string) =>
  apiFetch<{ json: string }>(
    `/api/v1/admin/games/starship/events/${encodeURIComponent(eventType)}/export`,
  );

export const importStarshipEvents = (json: string) =>
  apiFetch<{ importedCount: number; importedEventTypes: string[]; state: StarshipAdminStateDto }>(
    '/api/v1/admin/games/starship/events/import',
    { method: 'POST', body: JSON.stringify({ json }) },
  );

export const triggerStarshipLiveControl = (action: 'start' | 'advance' | 'stop') =>
  apiFetch<StarshipExpeditionSnapshotDto | null>(`/api/v1/admin/games/starship/live/${action}`, {
    method: 'POST',
  });

export const buildStarshipRoutePreview = (
  settings: StarshipExpeditionSettingsDto,
  seed: number,
  voterPolicy: number,
) =>
  apiFetch<StarshipExpeditionEventSnapshotDto[]>('/api/v1/admin/games/starship/preview', {
    method: 'POST',
    body: JSON.stringify({ settings, seed, voterPolicy }),
  });

export const runStarshipBalanceTest = (
  settings: StarshipExpeditionSettingsDto,
  runCount: number,
  firstSeed: number,
  voterPolicy: number,
) =>
  apiFetch<StarshipBalanceTestSummaryDto>('/api/v1/admin/games/starship/balance-test', {
    method: 'POST',
    body: JSON.stringify({ settings, runCount, firstSeed, voterPolicy }),
  });

export const fetchStarshipHistory = (limit = 200, signal?: AbortSignal) =>
  apiFetch<StarshipExpeditionHistoryRowDto[]>(
    `/api/v1/admin/games/starship/history?limit=${limit}`,
    { signal },
  );

export const fetchStarshipHistoryDetail = (expeditionId: string, signal?: AbortSignal) =>
  apiFetch<StarshipHistoryDetailDto>(
    `/api/v1/admin/games/starship/history/${encodeURIComponent(expeditionId)}`,
    { signal },
  );
