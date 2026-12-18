import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type FishingCooldownStatusDto = ApiSchema<'FishingCooldownStatus'>;

export type LiveDropGameItemDto = ApiSchema<'LiveDropGameItem'>;

export type ActiveRaffleSummaryDto = ApiSchema<'ActiveRaffleSummary'>;

export type LiveStarshipChoiceItemDto = ApiSchema<'LiveStarshipChoiceItem'>;

export type LiveStarshipSnapshotDto = ApiSchema<'LiveStarshipSnapshot'>;

export type LiveGamesSnapshotDto = ApiSchema<'LiveGamesSnapshot'>;

export type ViewerFishingCastResultDto = ApiSchema<'ViewerFishingCastResult'>;

export type ViewerGameActionResultDto = ApiSchema<'ViewerGameActionResult'>;

export type LiveGameEmoteDto = ApiSchema<'LiveGameEmoteDto'>;

export type LiveGameEmotesResponseDto = ApiSchema<'LiveGameEmotesResponseDto'>;

export type SyncEmotesResponseDto = ApiSchema<'SyncEmotesResponseDto'>;

export function fetchLiveGamesSnapshot(signal?: AbortSignal): Promise<LiveGamesSnapshotDto> {
  return apiFetch<LiveGamesSnapshotDto>('/api/v1/live-games', { signal });
}

export function castFishingLine(): Promise<ViewerFishingCastResultDto> {
  return apiFetch<ViewerFishingCastResultDto>('/api/v1/live-games/fishing/cast', { method: 'POST' });
}

export function joinDropGame(
  gameType: string,
  inputParam?: string,
  choice?: number | null
): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>(
    `/api/v1/live-games/drop-games/${encodeURIComponent(gameType)}/join`,
    {
      method: 'POST',
      body: JSON.stringify({ inputParam: inputParam?.trim() ? inputParam.trim() : null, choice: choice ?? null }),
    }
  );
}

export function enterRaffle(raffleKey: string): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>(
    `/api/v1/live-games/raffles/${encodeURIComponent(raffleKey)}/enter`,
    { method: 'POST' }
  );
}

export function joinStarship(): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>('/api/v1/live-games/starship/join', { method: 'POST' });
}

export function voteStarship(choiceId: string, confirmRisk = false): Promise<ViewerGameActionResultDto> {
  return apiFetch<ViewerGameActionResultDto>('/api/v1/live-games/starship/vote', {
    method: 'POST',
    body: JSON.stringify({ choiceId, confirmRisk }),
  });
}

export function fetchLiveGameEmotes(
  search?: string,
  limit = 100,
  signal?: AbortSignal
): Promise<LiveGameEmotesResponseDto> {
  const params = new URLSearchParams({ limit: String(limit) });
  if (search?.trim()) params.set('search', search.trim());
  return apiFetch<LiveGameEmotesResponseDto>(`/api/v1/live-games/emotes?${params.toString()}`, { signal });
}

export function syncLiveGameEmotes(): Promise<SyncEmotesResponseDto> {
  return apiFetch<SyncEmotesResponseDto>('/api/v1/live-games/emotes/sync', { method: 'POST' });
}
