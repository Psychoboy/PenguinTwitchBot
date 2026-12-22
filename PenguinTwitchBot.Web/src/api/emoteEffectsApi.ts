import { apiFetch } from './client';
import type { ApiSchema } from './generated';

export type EmoteEffectsStateDto = ApiSchema<'EmoteEffectsStateDto'>;
export type EmoteEffectsSettingsDto = ApiSchema<'EmoteEffectsSettings'>;
export type EmoteSeasonDateDto = ApiSchema<'EmoteSeasonDate'>;
export type EmoteEffectStyleDto = ApiSchema<'EmoteEffectStyle'>;
export type EmoteComboLevelDto = ApiSchema<'EmoteComboLevel'>;

const BASE = '/api/v1/admin/overlay/emote-effects';

export const fetchEmoteEffects = (signal?: AbortSignal) => apiFetch<EmoteEffectsStateDto>(BASE, { signal });

export const saveEmoteEffects = (settings: EmoteEffectsSettingsDto) =>
  apiFetch<EmoteEffectsStateDto>(BASE, { method: 'PUT', body: JSON.stringify(settings) });

export const testEmoteEffect = (effect: string, emotes: string, text: string) =>
  apiFetch<void>(`${BASE}/test`, { method: 'POST', body: JSON.stringify({ effect, emotes, text }) });

export const clearEmoteEffects = () => apiFetch<void>(`${BASE}/clear`, { method: 'POST' });

export const SPIN_OPTIONS = [
  { value: 'off', label: 'Off' },
  { value: 'slow', label: 'Slow' },
  { value: 'fast', label: 'Fast' },
  { value: 'random', label: 'Random' },
];

export const RANK_OPTIONS = [
  { value: 'viewer', label: 'Everyone' },
  { value: 'subscriber', label: 'Subscribers and up' },
  { value: 'vip', label: 'VIPs and up' },
  { value: 'moderator', label: 'Moderators and up' },
];

export const PROVIDER_OPTIONS = [
  { value: 'twitch', label: 'Twitch' },
  { value: 'bttv', label: 'BTTV' },
  { value: 'ffz', label: 'FFZ' },
  { value: '7tv', label: '7TV' },
];

export const COUNTER_POSITIONS = [
  { value: 'top-left', label: 'Top Left' },
  { value: 'top-center', label: 'Top Center' },
  { value: 'top-right', label: 'Top Right' },
  { value: 'bottom-left', label: 'Bottom Left' },
  { value: 'bottom-center', label: 'Bottom Center' },
  { value: 'bottom-right', label: 'Bottom Right' },
];

export const SEASON_OPTIONS = [
  { value: 'off', label: 'Off' },
  { value: 'auto', label: 'Auto (by date)' },
  { value: 'christmas', label: 'Christmas (Santa hat)' },
  { value: 'newyear', label: 'New Year (party hat)' },
  { value: 'valentines', label: "Valentine's (heart)" },
  { value: 'stpatricks', label: "St. Patrick's (clover hat)" },
  { value: 'halloween', label: 'Halloween (witch hat)' },
  { value: 'birthday', label: 'Birthday (party hat)' },
  { value: 'custom', label: 'Custom image' },
];

export const seasonLabel = (season: string) =>
  season === 'off' ? 'None today' : SEASON_OPTIONS.find((o) => o.value === season)?.label ?? season;
