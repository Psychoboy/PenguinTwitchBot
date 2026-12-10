import { apiFetch } from './client';

export interface BalanceSettingsSnapshotDto {
  lineSnapChance: number;
  rodSnapChance: number;
  reelJamChance: number;
  tackleBoxLostChance: number;
  netBreakChance: number;
  repairCostMultiplier: number;
  boostMode: boolean;
  boostModeRarityMultiplier: number;
  combinedAccidentRatePercent: number;
  theoreticalSuccessRatePercent: number;
}

export interface TierProjectedEconomicsDto {
  tierName: string;
  totalLoadoutCost: number;
  successRatePercent: number;
  grossGoldPerCatch: number;
  grossGoldPerAttempt: number;
  durabilityUpkeepPerAttempt: number;
  accidentSinkPerAttempt: number;
  consumableSinkPerAttempt: number;
  netGoldPerAttempt: number;
  profitMarginPercent: number;
  equippedItems: string[];
  rarityBoostPercent: number;
  starBoostPercent: number;
  weightBoostPercent: number;
  expectedRarePlusPercent: number;
  expectedThreeStarPercent: number;
  expectedTwoStarPercent: number;
  expectedOneStarPercent: number;
  expectedAverageWeight: number;
  expectedRarityPercentages: Record<string, number>;
}

export interface ProjectedEconomyModelDto {
  baselineGrossGoldPerCatch: number;
  baselineGrossGoldPerAttempt: number;
  baselineSuccessRatePercent: number;
  tierEconomics: TierProjectedEconomicsDto[];
}

export interface RealEconomyTelemetryDto {
  totalCatches: number;
  totalAttemptsRecorded: number;
  uniqueFishers: number;
  attemptDataSource: string;
  durabilityDataSource: string;
  averageGoldPerCatch: number;
  medianGoldPerCatch: number;
  averageAccidentLossPerAttempt: number;
  averageDurabilityUpkeepPerAttempt: number;
  netGoldPerAttempt: number;
  observedSuccessRatePercent: number;
  totalAccidentsRecorded: number;
  rodSnapsRecorded: number;
  lineSnapsRecorded: number;
  reelJamsRecorded: number;
  tackleBoxLossesRecorded: number;
  netBreaksRecorded: number;
  totalGoldLostToAccidents: number;
  totalRepairsRecorded: number;
  totalGoldSpentOnRepairs: number;
  averageRepairCostPerRepair: number;
  repairsBySlot: Record<string, number>;
  repairGoldBySlot: Record<string, number>;
  casualAttemptsPerSession: number;
  activeAttemptsPerSession: number;
  hardcoreAttemptsPerSession: number;
  streamsPerWeek: number;
  heaviestFishName?: string | null;
  heaviestFishWeight: number;
  heaviestFishStars: number;
  heaviestFishCatcher?: string | null;
  heaviestFishRarity?: string | null;
  observedThreeStarPercent: number;
  observedTwoStarPercent: number;
  observedOneStarPercent: number;
  observedStarCounts: Record<string, number>;
  observedRarePlusPercent: number;
  observedAverageWeight: number;
  observedRarityPercentages: Record<string, number>;
  observedRarityCounts: Record<string, number>;
}

export interface EconomyVarianceSummaryDto {
  successRateVariancePercent: number;
  grossGoldCatchVariancePercent: number;
  accidentRateVariancePercent: number;
  netGoldAttemptVariancePercent: number;
}

export interface ItemEconomyAnalysisDto {
  itemName: string;
  equipmentSlot: string;
  cost: number;
  trophyRole?: string | null;
  boostSummary?: string | null;
  maxDurability?: number | null;
  durabilityLossPerUse?: number | null;
  disableBreaking: boolean;
  isConsumable: boolean;
  maxUses?: number | null;
  isUnbreakable: boolean;
  totalOperatingCostPerAttempt: number;
  durabilityUpkeepPerAttempt: number;
  accidentRiskPerAttempt: number;
  expectedGrossGoldBoostPerAttempt: number;
  hasEffectPreview: boolean;
  effectMetric?: string | null;
  effectRelativeChangePercent: number;
  netValuePerAttempt: number;
  paybackAttempts?: number | null;
  economicRating: string;
  percentageWhoCanAfford: number;
  sessionsToAffordActive: number;
}

export interface LoadoutProgressionTierDto {
  tierName: string;
  projectedAttempts: number;
  projectedNetGold: number;
  maxGearProgressPercent: number;
}

export interface LoadoutProgressionMilestoneDto {
  label: string;
  tiers: LoadoutProgressionTierDto[];
}

export interface BalanceHealthDiagnosticDto {
  severity: number; // 0=Info, 1=Warning, 2=Error, 3=Success
  title: string;
  message: string;
  remediationAdvice?: string | null;
}

export interface FishingBalanceReportDto {
  startDate?: string | null;
  endDate?: string | null;
  generatedAt: string;
  topGearTotalCost: number;
  settingsSnapshot: BalanceSettingsSnapshotDto;
  projectedEconomy: ProjectedEconomyModelDto;
  realEconomy: RealEconomyTelemetryDto;
  variance: EconomyVarianceSummaryDto;
  itemAnalysis: ItemEconomyAnalysisDto[];
  progressionMilestones: LoadoutProgressionMilestoneDto[];
  diagnostics: BalanceHealthDiagnosticDto[];
}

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

export interface BalanceSimulationResultDto {
  successRatePercent: number;
  combinedAccidentRatePercent: number;
  grossGoldPerCatch: number;
  grossGoldPerAttempt: number;
  durabilityUpkeepPerAttempt: number;
  accidentSinkPerAttempt: number;
  consumableSinkPerAttempt: number;
  netGoldPerAttempt: number;
  netGoldPerSession: number;
  netGoldPerWeek: number;
  profitMarginPercent: number;
  totalLoadoutCost: number;
  sessionsToAffordTopGear: number;
  weeksToAffordTopGear: number;
  financialStatus: string;
  equippedItemNames: string[];
  rarityBoostPercent: number;
  starBoostPercent: number;
  weightBoostPercent: number;
  expectedRarePlusPercent: number;
  expectedThreeStarPercent: number;
  expectedAverageWeight: number;
}

export interface PricingPreviewItemDto {
  itemName: string;
  slot: string;
  currentPrice: number;
  recommendedPrice: number;
  delta: number;
}

export interface PricingPreviewResponseDto {
  targetWeeksForEndgame: number;
  recommendedPrices: Record<string, number>;
  items: PricingPreviewItemDto[];
}

export interface FishingImageStatsDto {
  directoryPath: string;
  totalFiles: number;
  originalImageCount: number;
}

export interface ProcessedImageSummaryDto {
  fileName: string;
  originalWidth: number;
  originalHeight: number;
  createdVariants: string[];
}

export interface FailedImageDto {
  fileName: string;
  error: string;
}

export interface BatchImageProcessResponseDto {
  processedCount: number;
  failedCount: number;
  processedImages: ProcessedImageSummaryDto[];
  failedImages: FailedImageDto[];
  stats: FishingImageStatsDto;
}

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
