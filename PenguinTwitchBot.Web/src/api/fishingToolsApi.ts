import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type FishingCheckupDto = ApiSchema<'FishingCheckup'>;

export type FishingCheckupAnswerDto = ApiSchema<'FishingCheckupAnswer'>;

export type FishingOddsDto = ApiSchema<'FishingOdds'>;

export type FishingWhatIfDto = ApiSchema<'FishingWhatIf'>;

export type PricingPreviewItemDto = ApiSchema<'PricingPreviewItemDto'>;

export type PricingPreviewResponseDto = ApiSchema<'PricingPreviewResponseDto'>;

export type FishingPricingSettingsDto = ApiSchema<'FishingPricingSettings'>;

export type FishingPricingSettingsResponseDto = ApiSchema<'FishingPricingSettingsDto'>;

export type FishingHabitsDto = ApiSchema<'FishingHabits'>;

export type FishingImageStatsDto = ApiSchema<'FishingImageStatsDto'>;

export type ProcessedImageSummaryDto = ApiSchema<'ProcessedImageSummaryDto'>;

export type FailedImageDto = ApiSchema<'FailedImageDto'>;

export type BatchImageProcessResponseDto = ApiSchema<'BatchImageProcessResponseDto'>;

export const fetchFishingCheckup = (signal?: AbortSignal) =>
  apiFetch<FishingCheckupDto>('/api/v1/admin/fishing/tools/checkup', { signal });

export const tryFishingOdds = (odds: FishingOddsDto | null, signal?: AbortSignal) =>
  apiFetch<FishingWhatIfDto>('/api/v1/admin/fishing/tools/what-if', {
    method: 'POST',
    body: JSON.stringify({ odds }),
    signal,
  });

export const fetchFishingPricingSettings = (signal?: AbortSignal) =>
  apiFetch<FishingPricingSettingsResponseDto>('/api/v1/admin/fishing/tools/pricing/settings', { signal });

export const saveFishingHabits = () =>
  apiFetch<FishingHabitsDto>('/api/v1/admin/fishing/tools/pricing/save-habits', { method: 'POST' });

export const previewFishingPricing = (settings: FishingPricingSettingsDto) =>
  apiFetch<PricingPreviewResponseDto>('/api/v1/admin/fishing/tools/pricing/preview', {
    method: 'POST',
    body: JSON.stringify(settings),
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
