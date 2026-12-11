import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type BalanceSettingsSnapshotDto = ApiSchema<'BalanceSettingsSnapshot'>;

export type TierProjectedEconomicsDto = ApiSchema<'TierProjectedEconomics'>;

export type ProjectedEconomyModelDto = ApiSchema<'ProjectedEconomyModel'>;

export type RealEconomyTelemetryDto = ApiSchema<'RealEconomyTelemetry'>;

export type EconomyVarianceSummaryDto = ApiSchema<'EconomyVarianceSummary'>;

export type ItemEconomyAnalysisDto = ApiSchema<'ItemEconomyAnalysis'>;

export type LoadoutProgressionTierDto = ApiSchema<'LoadoutProgressionTier'>;

export type LoadoutProgressionMilestoneDto = ApiSchema<'LoadoutProgressionMilestone'>;

export type BalanceHealthDiagnosticDto = ApiSchema<'BalanceHealthDiagnostic'>;

export type FishingBalanceReportDto = ApiSchema<'FishingBalanceReport'>;

export interface BalanceSimulationScenarioDto {
  lineSnapChance: number;
  rodSnapChance: number;
  reelJamChance: number;
  tackleBoxLostChance: number;
  netBreakChance: number;
  repairCostMultiplier: number;
  attemptsPerSession: number;
  streamsPerWeek: number;
  selectedLoadoutTier: string;
}

export type BalanceSimulationResultDto = ApiSchema<'BalanceSimulationResult'>;

export type PricingPreviewItemDto = ApiSchema<'PricingPreviewItemDto'>;

export type PricingPreviewResponseDto = ApiSchema<'PricingPreviewResponseDto'>;

export type FishingImageStatsDto = ApiSchema<'FishingImageStatsDto'>;

export type ProcessedImageSummaryDto = ApiSchema<'ProcessedImageSummaryDto'>;

export type FailedImageDto = ApiSchema<'FailedImageDto'>;

export type BatchImageProcessResponseDto = ApiSchema<'BatchImageProcessResponseDto'>;

export const fetchFishingBalanceReport = (payload: {
  startDate?: string | null;
  endDate?: string | null;
}) =>
  apiFetch<FishingBalanceReportDto>('/api/v1/admin/fishing/tools/balance-report', {
    method: 'POST',
    body: JSON.stringify(payload),
  });

export const simulateFishingBalance = (scenario: BalanceSimulationScenarioDto) =>
  apiFetch<BalanceSimulationResultDto>('/api/v1/admin/fishing/tools/balance-simulate', {
    method: 'POST',
    body: JSON.stringify(scenario),
  });

export const previewFishingPricing = (targetWeeksForEndgame: number) =>
  apiFetch<PricingPreviewResponseDto>('/api/v1/admin/fishing/tools/pricing/preview', {
    method: 'POST',
    body: JSON.stringify({ targetWeeksForEndgame }),
  });

export const applyFishingPricing = (priceUpdates: Record<string, number>) =>
  apiFetch<{ updatedCount: number }>('/api/v1/admin/fishing/tools/pricing/apply', {
    method: 'POST',
    body: JSON.stringify({ priceUpdates }),
  });

export const fetchFishingImageStats = (signal?: AbortSignal) =>
  apiFetch<FishingImageStatsDto>('/api/v1/admin/fishing/tools/images/stats', { signal });

export const processAllFishingImages = () =>
  apiFetch<BatchImageProcessResponseDto>('/api/v1/admin/fishing/tools/images/process-all', {
    method: 'POST',
  });
