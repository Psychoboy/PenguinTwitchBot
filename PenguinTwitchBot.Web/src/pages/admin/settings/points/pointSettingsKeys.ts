export const POINT_SETTINGS_ROOT = ['admin-point-settings'] as const;

export const pointSettingsKeys = {
  pointTypes: [...POINT_SETTINGS_ROOT, 'point-types'] as const,
  misc: [...POINT_SETTINGS_ROOT, 'misc'] as const,
  maxBets: [...POINT_SETTINGS_ROOT, 'max-bets'] as const,
  tax: [...POINT_SETTINGS_ROOT, 'tax'] as const,
  top: [...POINT_SETTINGS_ROOT, 'top'] as const,
};

export function apiErrorMessage(err: unknown): string {
  return err instanceof Error ? err.message : 'Error';
}
