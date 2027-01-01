import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type FishingSeasonsDto = ApiSchema<'FishingSeasonsDto'>;
export type FishingSeasonDto = ApiSchema<'FishingSeasonDto'>;
export type FishingSeasonDetailDto = ApiSchema<'FishingSeasonDetailDto'>;
export type MyFishingGoalsDto = ApiSchema<'MyFishingGoalsDto'>;
export type FishingGoalDto = ApiSchema<'FishingGoalDto'>;
export type FishingGoalType = ApiSchema<'FishingGoalType'>;
export type FishingGoalPeriod = ApiSchema<'FishingGoalPeriod'>;
export type FishingGoalsAdminDto = ApiSchema<'FishingGoalsAdminDto'>;
export type FishingChannelGoalSettings = ApiSchema<'FishingChannelGoalSettings'>;

const ADMIN = '/api/v1/admin/fishing';
const GOALS = `${ADMIN}/goals`;

export const fetchFishingSeasons = (signal?: AbortSignal) => apiFetch<FishingSeasonsDto>('/api/v1/fishing/seasons', { signal });

export const fetchFishingSeason = (id: string, signal?: AbortSignal) =>
  apiFetch<FishingSeasonDetailDto>(`/api/v1/fishing/seasons/${id}`, { signal });

export const fetchMyFishingGoals = (signal?: AbortSignal) => apiFetch<MyFishingGoalsDto>('/api/v1/fishing/goals', { signal });

export const fetchSeasonPreview = (signal?: AbortSignal) =>
  apiFetch<FishingSeasonDetailDto>(`${ADMIN}/season-preview`, { signal });

export const endFishingSeason = (name: string) =>
  apiFetch<FishingSeasonDto>(`${ADMIN}/end-season`, { method: 'POST', body: JSON.stringify({ name }) });

export const fetchFishingGoalsAdmin = (signal?: AbortSignal) => apiFetch<FishingGoalsAdminDto>(GOALS, { signal });

export const saveFishingGoal = (goal: FishingGoalDto) =>
  apiFetch<void>(GOALS, { method: 'PUT', body: JSON.stringify(goal) });

export const deleteFishingGoal = (id: string) => apiFetch<void>(`${GOALS}/${id}`, { method: 'DELETE' });

export const addStarterFishingGoals = () => apiFetch<void>(`${GOALS}/starter`, { method: 'POST' });

export const saveFishingChannelGoal = (settings: FishingChannelGoalSettings) =>
  apiFetch<void>(`${GOALS}/channel`, { method: 'PUT', body: JSON.stringify(settings) });

export const resetFishingChannelGoal = () => apiFetch<void>(`${GOALS}/channel/reset`, { method: 'POST' });

export const saveNewStreamGap = (hours: number) =>
  apiFetch<void>(`${GOALS}/stream-gap`, { method: 'PUT', body: JSON.stringify({ hours }) });
