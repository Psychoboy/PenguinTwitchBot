import { apiFetch } from './client';
import type { DropGameSoundConfigDto } from './gamesAdminApi';
import type { ApiSchema } from './generated';

export type FishingOptionDto = ApiSchema<'FishingOptionDto'>;

export type FishTypeAdminDto = ApiSchema<'FishTypeAdminDto'>;

export type FishingShopItemAdminDto = ApiSchema<'FishingShopItemAdminDto'>;

export type FishingPlayerGoldDto = ApiSchema<'FishingPlayerGoldDto'>;

export type FishingFrenzyStateDto = ApiSchema<'FishingFrenzyStateDto'>;

export type FishingTournamentRewardRuleDto = ApiSchema<'FishingTournamentRewardRuleDto'>;

export type FishingTournamentAdminDto = ApiSchema<'FishingTournamentAdminDto'>;

export interface FishingCatchRewardRuleDto {
  id?: string;
  pointTypeId: string;
  mode: number;
  minRarity?: number | null;
  maxRarity?: number | null;
  categoryFilter?: string | null;
  flatAmount: number;
  baseMultiplier: number;
  star1Multiplier: number;
  star2Multiplier: number;
  star3Multiplier: number;
  newDexBonusPercent: number;
  personalBestBonusPercent: number;
  enabled: boolean;
}

export interface QuickTournamentRewardEntryDto {
  placement: number;
  pointTypeId: string;
  points: number;
  goldAmount?: number | null;
}

export type QuickTournamentLaunchResultDto = ApiSchema<'QuickTournamentLaunchResultDto'>;

export type FishingSettingsDto = ApiSchema<'FishingSettings'>;

export interface FishingOverlayDisplaySettingsDto {
  frenzyBannerMode: string;
  frenzyReminderIntervalMinutes: number;
  frenzyReminderDurationSeconds: number;
  tournamentOverlayMode: string;
  tournamentReminderIntervalMinutes: number;
  tournamentReminderDurationSeconds: number;
  autoAlwaysThresholdMinutes: number;
  castSound?: DropGameSoundConfigDto | null;
  biteSound?: DropGameSoundConfigDto | null;
  catchCommonSound?: DropGameSoundConfigDto | null;
  catchRareSound?: DropGameSoundConfigDto | null;
  catchLegendarySound?: DropGameSoundConfigDto | null;
  accidentSound?: DropGameSoundConfigDto | null;
  frenzySound?: DropGameSoundConfigDto | null;
  customFishSoundVolumesDb?: Record<string, number>;
}

export interface FishingMessageSettingsDto {
  frenzyStart: string;
  frenzyEnd: string;
  frenzyStatusActive: string;
  frenzyStatusNone: string;
  quickTournamentStart: string;
  tournamentFirstLeader: string;
  tournamentLeadChange: string;
  tournamentTwoMinuteWarning: string;
  tournamentThirtySecondWarning: string;
  tournamentEnd: string;
  tournamentEndNoWinners: string;
  tournamentEndTts: string;
  tournamentEndTtsNoWinners: string;
  statsResponse: string;
  gearResponse: string;
  gearEmptyResponse: string;
  repairSuccessResponse: string;
  repairNoneNeededResponse: string;
  dexSummaryResponse: string;
  dexFishCaughtResponse: string;
  dexFishUncaughtResponse: string;
}

export type FishingAdminStateDto = ApiSchema<'FishingAdminStateDto'>;

export type FishingSimulationCountItemDto = ApiSchema<'FishingSimulationCountItemDto'>;

export type FishingSimulationResultDto = ApiSchema<'FishingSimulationResultDto'>;

export const FISH_RARITY_OPTIONS = [
  { value: '0', label: 'Common', color: 'gray' },
  { value: '1', label: 'Uncommon', color: 'green' },
  { value: '2', label: 'Rare', color: 'blue' },
  { value: '3', label: 'Epic', color: 'grape' },
  { value: '4', label: 'Legendary', color: 'yellow' },
  { value: '5', label: 'Mythical', color: 'red' },
] as const;

export const FISHING_BOOST_TYPE_OPTIONS = [
  { value: '0', label: 'General Rarity Boost' },
  { value: '1', label: 'Specific Fish Boost' },
  { value: '2', label: 'Weight Boost' },
  { value: '3', label: 'Star Boost' },
  { value: '4', label: 'Specific Category Boost' },
] as const;

export const EQUIPMENT_SLOT_OPTIONS = [
  { value: '0', label: 'Rod' },
  { value: '1', label: 'Reel' },
  { value: '2', label: 'Line' },
  { value: '3', label: 'Hook' },
  { value: '4', label: 'Bait' },
  { value: '5', label: 'Lure' },
  { value: '6', label: 'Tackle Box' },
  { value: '7', label: 'Net' },
  { value: '8', label: 'Special' },
] as const;

export const TOURNAMENT_STATUS_OPTIONS = [
  { value: '0', label: 'Draft' },
  { value: '1', label: 'Scheduled' },
  { value: '2', label: 'Active' },
  { value: '3', label: 'Completed' },
  { value: '4', label: 'Cancelled' },
] as const;

export const TOURNAMENT_SCORE_CATEGORY_OPTIONS = [
  { value: '0', label: 'Specific Fish' },
  { value: '1', label: 'Largest Catch' },
  { value: '2', label: 'Most Valuable' },
  { value: '3', label: 'Smallest Catch' },
  { value: '4', label: 'Average Weight' },
  { value: '5', label: 'Most Catches' },
  { value: '6', label: 'Total Weight' },
] as const;

export const CATCH_REWARD_MODE_OPTIONS = [
  { value: '0', label: 'Flat Amount' },
  { value: '1', label: 'Gold-Scaled' },
  { value: '2', label: 'Weight-Scaled' },
] as const;

export function calculateRarityFromGold(gold: number, settings: FishingSettingsDto): number {
  if (gold >= settings.rarityMythicalThreshold) return 5;
  if (gold >= settings.rarityLegendaryThreshold) return 4;
  if (gold >= settings.rarityEpicThreshold) return 3;
  if (gold >= settings.rarityRareThreshold) return 2;
  if (gold >= settings.rarityUncommonThreshold) return 1;
  return 0;
}

export function formatBoostAmount(amount: number): string {
  const pct = Math.round(amount * 1000) / 10;
  return `${pct >= 0 ? '+' : ''}${pct}%`;
}

export function getRarityMeta(rarity: number) {
  return FISH_RARITY_OPTIONS[rarity] ?? FISH_RARITY_OPTIONS[0];
}

export function getBoostTypeLabel(boostType: number): string {
  return FISHING_BOOST_TYPE_OPTIONS.find((o) => Number(o.value) === boostType)?.label ?? 'Boost';
}

export function getEquipmentSlotLabel(slot?: number | null): string {
  if (slot == null) return 'Permanent';
  return EQUIPMENT_SLOT_OPTIONS.find((o) => Number(o.value) === slot)?.label ?? 'Slot';
}

export function getTournamentStatusLabel(status: number): string {
  return TOURNAMENT_STATUS_OPTIONS.find((o) => Number(o.value) === status)?.label ?? String(status);
}

export function getScoreCategoryLabel(category: number): string {
  return (
    TOURNAMENT_SCORE_CATEGORY_OPTIONS.find((o) => Number(o.value) === category)?.label ??
    String(category)
  );
}

// =========================================================================
// API CALLS
// =========================================================================

export const fetchFishingAdminState = (signal?: AbortSignal) =>
  apiFetch<FishingAdminStateDto>('/api/v1/admin/fishing', { signal });

export const createFishType = (payload: {
  name: string;
  rarity: number;
  baseWeight: number;
  baseGold: number;
  enabled: boolean;
  categories: string[];
  customSoundVolumeDb?: number | null;
}) =>
  apiFetch<FishTypeAdminDto>('/api/v1/admin/fishing/fish', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const updateFishType = (
  id: string,
  payload: {
    name: string;
    rarity: number;
    baseWeight: number;
    baseGold: number;
    enabled: boolean;
    categories: string[];
    customSoundVolumeDb?: number | null;
  },
) =>
  apiFetch<FishTypeAdminDto>(`/api/v1/admin/fishing/fish/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });

export const deleteFishType = (id: string) =>
  apiFetch<void>(`/api/v1/admin/fishing/fish/${encodeURIComponent(id)}`, { method: 'DELETE' });

export function uploadFishImage(id: string, file: File): Promise<FishTypeAdminDto> {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<FishTypeAdminDto>(`/api/v1/admin/fishing/fish/${encodeURIComponent(id)}/image`, {
    method: 'POST',
    body: form,
  });
}

export function uploadFishSound(
  id: string,
  file: File,
  volumeDb?: number | null,
): Promise<FishTypeAdminDto> {
  const form = new FormData();
  form.append('file', file);
  if (volumeDb != null) form.append('volumeDb', String(volumeDb));
  return apiFetch<FishTypeAdminDto>(`/api/v1/admin/fishing/fish/${encodeURIComponent(id)}/sound`, {
    method: 'POST',
    body: form,
  });
}

export const deleteFishSound = (id: string) =>
  apiFetch<FishTypeAdminDto>(`/api/v1/admin/fishing/fish/${encodeURIComponent(id)}/sound`, {
    method: 'DELETE',
  });

export const syncFishRarities = () =>
  apiFetch<{ updatedCount: number }>('/api/v1/admin/fishing/fish/sync-rarities', {
    method: 'POST',
  });

export const testCatchOnOverlay = (payload: {
  name: string;
  rarity: number;
  baseWeight: number;
  baseGold: number;
  imageFileName?: string | null;
  overrideCustomVolumeDb?: number | null;
  suppressCustomSound?: boolean;
}) =>
  apiFetch<void>('/api/v1/admin/fishing/overlay/test-catch', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const testOverlayPreset = (preset: 'common' | 'legendary' | 'multicast' | 'rodsnap') =>
  apiFetch<void>(`/api/v1/admin/fishing/overlay/test-preset/${preset}`, { method: 'POST' });

export const createShopItem = (payload: Omit<FishingShopItemAdminDto, 'id'>) =>
  apiFetch<FishingShopItemAdminDto>('/api/v1/admin/fishing/shop-items', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const updateShopItem = (id: string, payload: Omit<FishingShopItemAdminDto, 'id'>) =>
  apiFetch<FishingShopItemAdminDto>(`/api/v1/admin/fishing/shop-items/${encodeURIComponent(id)}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });

export const deleteShopItem = (id: string) =>
  apiFetch<void>(`/api/v1/admin/fishing/shop-items/${encodeURIComponent(id)}`, {
    method: 'DELETE',
  });

export const generateDefaultShopItems = (updateExisting: boolean) =>
  apiFetch<{ count: number }>('/api/v1/admin/fishing/shop-items/generate-defaults', {
    method: 'POST',
    body: JSON.stringify({ updateExisting }),
  });

export const calculateRecommendedPrices = (targetWeeksForEndgame: number) =>
  apiFetch<Record<string, number>>('/api/v1/admin/fishing/shop-items/prices/calculate', {
    method: 'POST',
    body: JSON.stringify({ targetWeeksForEndgame }),
  });

export const applyRecommendedPrices = (priceUpdates: Record<string, number>) =>
  apiFetch<{ updatedCount: number }>('/api/v1/admin/fishing/shop-items/prices/apply', {
    method: 'POST',
    body: JSON.stringify({ priceUpdates }),
  });

export const applyPriceMultiplier = (payload: {
  multiplier: number;
  permanentOnly: boolean;
  equipmentSlot?: number | null;
}) =>
  apiFetch<{ updatedCount: number }>('/api/v1/admin/fishing/shop-items/prices/multiplier', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const saveFishingCoreSettings = (payload: {
  enabled: boolean;
  onlineOnly: boolean;
  boostMode: boolean;
  boostModeRarityMultiplier: number;
  normalCooldownSeconds: number;
  tournamentCooldownSeconds: number;
  announceCooldownInChat: boolean;
  announceTournamentLeadChanges: boolean;
  announceTournamentCountdown: boolean;
  lineSnapChance: number;
  rodSnapChance: number;
  reelJamChance: number;
  tackleBoxLostChance: number;
  netBreakChance: number;
  repairCostMultiplier: number;
  rarityUncommonThreshold: number;
  rarityRareThreshold: number;
  rarityEpicThreshold: number;
  rarityLegendaryThreshold: number;
  rarityMythicalThreshold: number;
}) =>
  apiFetch<FishingSettingsDto>('/api/v1/admin/fishing/settings', {
    method: 'PUT',
    body: JSON.stringify(payload),
  });

export const saveFishingOverlaySettings = (payload: {
  displayDurationMs: number;
  enableCastAnimation: boolean;
  castAnimationMs: number;
  soundEnabled: boolean;
  soundVolume: number;
  overlayDisplay: FishingOverlayDisplaySettingsDto;
}) =>
  apiFetch<{ settings: FishingSettingsDto; overlayDisplay: FishingOverlayDisplaySettingsDto }>(
    '/api/v1/admin/fishing/overlay',
    {
      method: 'PUT',
      body: JSON.stringify(payload),
    },
  );

export const startFishingFrenzy = (payload: {
  name: string;
  durationMinutes: number;
  rarityMultiplier: number;
  targetCategory?: string | null;
}) =>
  apiFetch<FishingFrenzyStateDto>('/api/v1/admin/fishing/frenzy/start', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const stopFishingFrenzy = () =>
  apiFetch<void>('/api/v1/admin/fishing/frenzy/stop', { method: 'POST' });

export const saveFishingCatchRewards = (rules: FishingCatchRewardRuleDto[]) =>
  apiFetch<FishingCatchRewardRuleDto[]>('/api/v1/admin/fishing/catch-rewards', {
    method: 'PUT',
    body: JSON.stringify({ rules }),
  });

export const saveFishingMessages = (messages: FishingMessageSettingsDto) =>
  apiFetch<FishingMessageSettingsDto>('/api/v1/admin/fishing/messages', {
    method: 'PUT',
    body: JSON.stringify(messages),
  });

export const resetAllFishingUserData = () =>
  apiFetch<void>('/api/v1/admin/fishing/reset-user-data', { method: 'POST' });

export const saveQuickTournamentTemplate = (entries: QuickTournamentRewardEntryDto[]) =>
  apiFetch<QuickTournamentRewardEntryDto[]>('/api/v1/admin/fishing/tournaments/quick-template', {
    method: 'PUT',
    body: JSON.stringify({ entries }),
  });

export const launchQuickTournament = (payload: {
  theme: string;
  durationMinutes: number;
  customName?: string | null;
  scoreCategoryOverride?: number | null;
  pairWithFrenzy: boolean;
  frenzyMultiplier: number;
  rewardOverrides?: QuickTournamentRewardEntryDto[] | null;
  themeIsCategory?: boolean;
}) =>
  apiFetch<QuickTournamentLaunchResultDto>('/api/v1/admin/fishing/tournaments/quick', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const cloneAndStartTournament = (id: string, durationOverrideMinutes = 10) =>
  apiFetch<FishingTournamentAdminDto>(
    `/api/v1/admin/fishing/tournaments/${encodeURIComponent(id)}/clone-start`,
    { method: 'POST', body: JSON.stringify({ durationOverrideMinutes }) },
  );

export const duplicateFishingTournament = (id: string) =>
  apiFetch<FishingTournamentAdminDto>(
    `/api/v1/admin/fishing/tournaments/${encodeURIComponent(id)}/duplicate`,
    { method: 'POST' },
  );

export const startFishingTournament = (id: string) =>
  apiFetch<FishingTournamentAdminDto>(
    `/api/v1/admin/fishing/tournaments/${encodeURIComponent(id)}/start`,
    { method: 'POST' },
  );

export const endFishingTournament = (id: string) =>
  apiFetch<FishingTournamentAdminDto>(
    `/api/v1/admin/fishing/tournaments/${encodeURIComponent(id)}/end`,
    { method: 'POST' },
  );

export const reopenFishingTournament = (id: string) =>
  apiFetch<FishingTournamentAdminDto>(
    `/api/v1/admin/fishing/tournaments/${encodeURIComponent(id)}/reopen`,
    { method: 'POST' },
  );

export const deleteFishingTournament = (id: string) =>
  apiFetch<void>(`/api/v1/admin/fishing/tournaments/${encodeURIComponent(id)}`, {
    method: 'DELETE',
  });

export const cleanOrphanedTournamentCategories = () =>
  apiFetch<{ removedCount: number }>('/api/v1/admin/fishing/tournaments/clean-orphaned', {
    method: 'POST',
  });

export const runFishingSimulation = (iterations: number, shopItemIds: string[]) =>
  apiFetch<FishingSimulationResultDto>('/api/v1/admin/fishing/simulate', {
    method: 'POST',
    body: JSON.stringify({ iterations, shopItemIds }),
  });

export const managePlayerGold = (payload: {
  userId: string;
  username: string;
  action: 'add' | 'remove' | 'set';
  amount: number;
}) =>
  apiFetch<FishingPlayerGoldDto>('/api/v1/admin/fishing/players/gold', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const givePlayerItem = (userId: string, shopItemId: string) =>
  apiFetch<void>('/api/v1/admin/fishing/players/give-item', {
    method: 'POST',
    body: JSON.stringify({ userId, shopItemId }),
  });

export type PeopleFishSettings = ApiSchema<'PeopleFishSettings'>;
export type PeopleFishRoleSettings = ApiSchema<'PeopleFishRoleSettings'>;
export type PeopleFishStateDto = ApiSchema<'PeopleFishStateDto'>;
export type PeopleFishPersonDto = ApiSchema<'PeopleFishPersonDto'>;
export type PeopleFishSyncResponse = ApiSchema<'PeopleFishSyncResponse'>;

export const PEOPLE_FISH_ROLE_LABELS: Record<string, string> = {
  moderator: 'Moderator',
  vip: 'VIP',
  subscriber: 'Subscriber',
};

export const PERSON_FISH_OVERRIDES = {
  name: 1,
  image: 2,
  rarity: 4,
  gold: 8,
  weight: 16,
  category: 32,
} as const;

const peopleFishBase = '/api/v1/admin/fishing/people';

export const fetchPeopleFishState = (signal?: AbortSignal) =>
  apiFetch<PeopleFishStateDto>(peopleFishBase, { signal });

export const savePeopleFishSettings = (settings: PeopleFishSettings) =>
  apiFetch<PeopleFishStateDto>(peopleFishBase, { method: 'PUT', body: JSON.stringify(settings) });

export const syncPeopleFish = (refreshAvatars: boolean) =>
  apiFetch<PeopleFishSyncResponse>(`${peopleFishBase}/sync`, {
    method: 'POST',
    body: JSON.stringify({ refreshAvatars }),
  });

export const setPeopleFishOptOut = (userId: string, optedOut: boolean) =>
  apiFetch<PeopleFishStateDto>(`${peopleFishBase}/opt-out`, {
    method: 'POST',
    body: JSON.stringify({ userId, optedOut }),
  });

export const resetPeopleFish = (fishId: string, fields?: number) =>
  apiFetch<PeopleFishStateDto>(`${peopleFishBase}/fish/${encodeURIComponent(fishId)}/reset`, {
    method: 'POST',
    body: JSON.stringify({ fields: fields ?? null }),
  });

export const refreshPeopleFishAvatar = (fishId: string) =>
  apiFetch<PeopleFishStateDto>(`${peopleFishBase}/fish/${encodeURIComponent(fishId)}/refresh-avatar`, {
    method: 'POST',
  });

export const linkFishToPerson = (fishId: string, userId: string) =>
  apiFetch<PeopleFishStateDto>(`${peopleFishBase}/fish/${encodeURIComponent(fishId)}/link`, {
    method: 'POST',
    body: JSON.stringify({ userId }),
  });

export const unlinkFishFromPerson = (fishId: string) =>
  apiFetch<PeopleFishStateDto>(`${peopleFishBase}/fish/${encodeURIComponent(fishId)}/link`, {
    method: 'DELETE',
  });
