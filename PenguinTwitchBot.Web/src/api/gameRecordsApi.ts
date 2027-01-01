import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type ScoredGameDto = ApiSchema<'ScoredGameDto'>;
export type GameLeadersDto = ApiSchema<'GameLeadersDto'>;
export type GameNightDto = ApiSchema<'GameNightDto'>;
export type GameNightStateDto = ApiSchema<'GameNightStateDto'>;
export type StartGameNightRequest = ApiSchema<'StartGameNightRequest'>;
export type PrizeWinnersDto = ApiSchema<'PrizeWinnersDto'>;
export type PrizeGame = 'wheel' | 'ufoclaw';

const BASE = '/api/v1/game-records';

export const fetchScoredGames = (signal?: AbortSignal) => apiFetch<ScoredGameDto[]>(`${BASE}/games`, { signal });

export const fetchGameLeaders = (game: string, period: string, sort: string, signal?: AbortSignal) =>
  apiFetch<GameLeadersDto>(`${BASE}/leaders?${new URLSearchParams({ game, period, sort })}`, { signal });

export const clearGameRecords = (game: string) =>
  apiFetch<void>(`${BASE}/games/${encodeURIComponent(game)}`, { method: 'DELETE' });

export const fetchGameNights = (signal?: AbortSignal) => apiFetch<GameNightStateDto>(`${BASE}/game-night`, { signal });

export const startGameNight = (request: StartGameNightRequest) =>
  apiFetch<void>(`${BASE}/game-night/start`, { method: 'POST', body: JSON.stringify(request) });

export const endGameNight = () => apiFetch<void>(`${BASE}/game-night/end`, { method: 'POST' });

export const deleteGameNight = (id: string) => apiFetch<void>(`${BASE}/game-night/${id}`, { method: 'DELETE' });

export const fetchPrizeWinners = (game: PrizeGame, search: string, page: number, pageSize: number, signal?: AbortSignal) =>
  apiFetch<PrizeWinnersDto>(
    `${BASE}/winners/${game}?${new URLSearchParams({ search, page: String(page), pageSize: String(pageSize) })}`,
    { signal }
  );

export const clearPrizeWinners = (game: PrizeGame) => apiFetch<void>(`${BASE}/winners/${game}`, { method: 'DELETE' });
