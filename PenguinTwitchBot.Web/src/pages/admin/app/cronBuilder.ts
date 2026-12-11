export type CronPattern = 'every-n-minutes' | 'hourly' | 'daily' | 'weekly' | 'monthly';

export const CRON_PATTERNS: { value: CronPattern; label: string }[] = [
  { value: 'every-n-minutes', label: 'Every N Minutes' },
  { value: 'hourly', label: 'Hourly (at minute)' },
  { value: 'daily', label: 'Daily' },
  { value: 'weekly', label: 'Weekly' },
  { value: 'monthly', label: 'Monthly' },
];

export const DAYS_OF_WEEK = [
  { value: 'MON', label: 'Monday' },
  { value: 'TUE', label: 'Tuesday' },
  { value: 'WED', label: 'Wednesday' },
  { value: 'THU', label: 'Thursday' },
  { value: 'FRI', label: 'Friday' },
  { value: 'SAT', label: 'Saturday' },
  { value: 'SUN', label: 'Sunday' },
];

export interface CronBuilderState {
  pattern: CronPattern;
  intervalMinutes: number;
  minute: number;
  hour: number;
  dayOfMonth: number;
  dayOfWeek: string;
}

export const CRON_BUILDER_LIMITS = {
  intervalMinutes: { min: 1, max: 59 },
  minute: { min: 0, max: 59 },
  hour: { min: 0, max: 23 },
  dayOfMonth: { min: 1, max: 31 },
} as const;

export const DEFAULT_CRON_BUILDER: CronBuilderState = {
  pattern: 'daily',
  intervalMinutes: 5,
  minute: 0,
  hour: 12,
  dayOfMonth: 1,
  dayOfWeek: 'MON',
};

export function clampCronField(field: keyof typeof CRON_BUILDER_LIMITS, value: number): number {
  const { min, max } = CRON_BUILDER_LIMITS[field];
  const n = Number.isFinite(value) ? Math.round(value) : min;
  return Math.min(max, Math.max(min, n));
}

const isInt = (value: string) => /^\d+$/.test(value);

/** Reads a Quartz cron into builder state; shapes the builder cannot represent keep the previous state. */
export function parseCron(cron: string, previous: CronBuilderState): CronBuilderState {
  const parts = cron.trim().split(/\s+/);
  if (parts.length !== 6 || parts[0] !== '0') return previous;
  const [, min, hr, dom, mon, dow] = parts;
  const minute = () => clampCronField('minute', Number(min));
  const hour = () => clampCronField('hour', Number(hr));

  if (min.startsWith('0/') && hr === '*' && dom === '*' && mon === '*' && dow === '?') {
    const every = min.slice(2);
    return isInt(every) ? { ...previous, pattern: 'every-n-minutes', intervalMinutes: clampCronField('intervalMinutes', Number(every)) } : previous;
  }
  if (!isInt(min)) return previous;
  if (hr === '*' && dom === '*' && mon === '*' && dow === '?') {
    return { ...previous, pattern: 'hourly', minute: minute() };
  }
  if (!isInt(hr) || mon !== '*') return previous;
  if (dom === '*' && dow === '?') {
    return { ...previous, pattern: 'daily', minute: minute(), hour: hour() };
  }
  if (dom === '?') {
    const day = dow.toUpperCase();
    return DAYS_OF_WEEK.some((d) => d.value === day) ? { ...previous, pattern: 'weekly', minute: minute(), hour: hour(), dayOfWeek: day } : previous;
  }
  if (isInt(dom) && dow === '?') {
    return { ...previous, pattern: 'monthly', minute: minute(), hour: hour(), dayOfMonth: clampCronField('dayOfMonth', Number(dom)) };
  }
  return previous;
}

export function buildCron(state: CronBuilderState): string {
  const minute = clampCronField('minute', state.minute);
  const hour = clampCronField('hour', state.hour);
  switch (state.pattern) {
    case 'every-n-minutes':
      return `0 0/${clampCronField('intervalMinutes', state.intervalMinutes)} * * * ?`;
    case 'hourly':
      return `0 ${minute} * * * ?`;
    case 'daily':
      return `0 ${minute} ${hour} * * ?`;
    case 'weekly':
      return `0 ${minute} ${hour} ? * ${state.dayOfWeek}`;
    case 'monthly':
      return `0 ${minute} ${hour} ${clampCronField('dayOfMonth', state.dayOfMonth)} * ?`;
  }
}

export function cronShapeError(cron: string): string | null {
  if (!cron.trim()) return 'Cron is required.';
  const count = cron.trim().split(/\s+/).length;
  return count === 6 || count === 7 ? null : 'Quartz cron needs 6 or 7 fields.';
}
