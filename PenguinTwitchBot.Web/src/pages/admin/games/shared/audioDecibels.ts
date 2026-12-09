export const MIN_DB = -100.0;
export const MAX_DB = 0.0;
export const SLIDER_MIN_DB = -60.0;

export function clampDb(db: number): number {
  if (!Number.isFinite(db) || db <= MIN_DB) return MIN_DB;
  if (db >= MAX_DB) return MAX_DB;
  return Math.round(db * 10) / 10;
}

export function isMutedDb(db: number): boolean {
  return !Number.isFinite(db) || db <= MIN_DB;
}

export function dbToGain(db: number): number {
  if (isMutedDb(db)) return 0.0;
  if (db >= MAX_DB) return 1.0;
  return Math.pow(10.0, db / 20.0);
}

export function gainToDb(gain: number): number {
  if (!Number.isFinite(gain) || gain <= 0.0) return MIN_DB;
  if (gain >= 1.0) return MAX_DB;
  return clampDb(20.0 * Math.log10(gain));
}

export function legacyPercentToDb(percent: number): number {
  if (percent <= 0) return MIN_DB;
  if (percent >= 100) return MAX_DB;
  const linear = percent / 100.0;
  return gainToDb(linear * linear);
}

export function dbToLegacyPercent(db: number): number {
  if (isMutedDb(db)) return 0;
  if (db >= MAX_DB) return 100;
  return Math.max(0, Math.min(100, Math.round(Math.sqrt(dbToGain(db)) * 100.0)));
}

export function formatDb(db: number): string {
  if (isMutedDb(db)) return 'Muted';
  const clamped = clampDb(db);
  if (clamped === 0) return '0 dB';
  return `${Number.isInteger(clamped) ? clamped : clamped.toFixed(1)} dB`;
}
