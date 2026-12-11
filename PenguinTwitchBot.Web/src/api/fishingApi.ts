import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type FishingActiveFrenzyDto = ApiSchema<'FishingActiveFrenzyDto'>;

export type FishingStatusDto = ApiSchema<'FishingStatusDto'>;

export type FishingFishTypeDto = ApiSchema<'FishingFishTypeDto'>;

export type FishingCatchRowDto = ApiSchema<'FishingCatchRowDto'>;

export type FishingGoldLeaderDto = ApiSchema<'FishingGoldLeaderDto'>;

export type FishingSnapLossLeaderDto = ApiSchema<'FishingSnapLossLeaderDto'>;

export type FishingDexSummaryDto = ApiSchema<'FishingDexSummaryDto'>;

export type FishingDexEntryDto = ApiSchema<'FishingDexEntryDto'>;

export type FishingDexDto = ApiSchema<'FishingDexDto'>;

export type FishingLeaderboardOverviewDto = ApiSchema<'FishingLeaderboardOverviewDto'>;

export type FishingFishTopCatchesDto = ApiSchema<'FishingFishTopCatchesDto'>;

export type FishingTournamentStandingDto = ApiSchema<'FishingTournamentStandingDto'>;

export type FishingTournamentRewardRuleDto = ApiSchema<'FishingTournamentRewardRuleDto'>;

export type FishingTournamentDto = ApiSchema<'FishingTournamentDto'>;

export type FishingTournamentsResponseDto = ApiSchema<'FishingTournamentsResponseDto'>;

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

export type FishingHelpDataDto = ApiSchema<'FishingHelpData'>;

export type FishingHelpResponseDto = ApiSchema<'FishingHelpResponseDto'>;

export type FishingBoostEffectDto = ApiSchema<'FishingBoostEffectDto'>;

export type FishingShopItemDto = ApiSchema<'FishingShopItemDto'>;

export type FishingOwnedItemDto = ApiSchema<'FishingOwnedItemDto'>;

export type FishingLoadoutDto = ApiSchema<'FishingLoadoutDto'>;

export type FishingShopStateDto = ApiSchema<'FishingShopStateDto'>;

export type FishingInventoryStateDto = ApiSchema<'FishingInventoryStateDto'>;

export type FishingComparisonRowDto = ApiSchema<'FishingComparisonRowDto'>;

export type FishingItemPreviewDto = ApiSchema<'FishingItemPreviewDto'>;

export type FishingRarityChanceDto = ApiSchema<'FishingRarityChanceDto'>;

export type FishingTopFishChanceDto = ApiSchema<'FishingTopFishChanceDto'>;

export type FishingCatchRatesDto = ApiSchema<'FishingCatchRatesDto'>;

export type FishingActionResultDto = ApiSchema<'FishingActionResultDto'>;

export function fetchFishingStatus(signal?: AbortSignal): Promise<FishingStatusDto> {
  return apiFetch<FishingStatusDto>('/api/v1/fishing/status', { signal });
}

export function fetchFishingLeaderboard(
  personalRecent = false,
  fishTypeId?: string,
  signal?: AbortSignal
): Promise<FishingLeaderboardOverviewDto> {
  const params = new URLSearchParams({ personalRecent: String(personalRecent) });
  if (fishTypeId) params.set('fishTypeId', fishTypeId);
  return apiFetch<FishingLeaderboardOverviewDto>(`/api/v1/fishing/leaderboard?${params.toString()}`, { signal });
}

export function fetchFishingFishTopCatches(
  fishTypeId: string,
  signal?: AbortSignal
): Promise<FishingFishTopCatchesDto> {
  return apiFetch<FishingFishTopCatchesDto>(
    `/api/v1/fishing/leaderboard/fish/${encodeURIComponent(fishTypeId)}`,
    { signal }
  );
}

export function fetchFishingTournaments(signal?: AbortSignal): Promise<FishingTournamentsResponseDto> {
  return apiFetch<FishingTournamentsResponseDto>('/api/v1/fishing/tournaments', { signal });
}

export function fetchFishingHelp(signal?: AbortSignal): Promise<FishingHelpResponseDto> {
  return apiFetch<FishingHelpResponseDto>('/api/v1/fishing/help', { signal });
}

export function fetchFishingShop(signal?: AbortSignal): Promise<FishingShopStateDto> {
  return apiFetch<FishingShopStateDto>('/api/v1/fishing/shop', { signal });
}

export function purchaseFishingItem(
  shopItemId: string,
  quantity = 1,
  equipImmediately = false
): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/shop/${encodeURIComponent(shopItemId)}/purchase`,
    {
      method: 'POST',
      body: JSON.stringify({ quantity, equipImmediately }),
    }
  );
}

export function fetchFishingItemPreview(
  shopItemId: string,
  signal?: AbortSignal
): Promise<FishingItemPreviewDto> {
  return apiFetch<FishingItemPreviewDto>(
    `/api/v1/fishing/shop/${encodeURIComponent(shopItemId)}/preview`,
    { signal }
  );
}

export function fetchFishingInventory(signal?: AbortSignal): Promise<FishingInventoryStateDto> {
  return apiFetch<FishingInventoryStateDto>('/api/v1/fishing/inventory', { signal });
}

export function fetchFishingCatchRates(signal?: AbortSignal): Promise<FishingCatchRatesDto> {
  return apiFetch<FishingCatchRatesDto>('/api/v1/fishing/inventory/catch-rates', { signal });
}

export function equipFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/equip`,
    { method: 'POST' }
  );
}

export function unequipFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/unequip`,
    { method: 'POST' }
  );
}

export function sellFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/sell`,
    { method: 'POST' }
  );
}

export function repairFishingItem(userBoostId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/inventory/${encodeURIComponent(userBoostId)}/repair`,
    { method: 'POST' }
  );
}

export function repairAllFishingEquipped(): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>('/api/v1/fishing/inventory/repair-all', { method: 'POST' });
}

export function saveFishingLoadout(name: string): Promise<FishingLoadoutDto> {
  return apiFetch<FishingLoadoutDto>('/api/v1/fishing/loadouts', {
    method: 'POST',
    body: JSON.stringify({ name }),
  });
}

export function applyFishingLoadout(loadoutId: string): Promise<FishingActionResultDto> {
  return apiFetch<FishingActionResultDto>(
    `/api/v1/fishing/loadouts/${encodeURIComponent(loadoutId)}/apply`,
    { method: 'POST' }
  );
}

export function deleteFishingLoadout(loadoutId: string): Promise<void> {
  return apiFetch<void>(`/api/v1/fishing/loadouts/${encodeURIComponent(loadoutId)}`, {
    method: 'DELETE',
  });
}
