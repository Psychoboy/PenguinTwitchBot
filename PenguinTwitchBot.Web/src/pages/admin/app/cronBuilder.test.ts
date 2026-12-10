import { describe, expect, it } from 'vitest';
import { buildCron, cronShapeError, DEFAULT_CRON_BUILDER, parseCron } from './cronBuilder';

describe('cronBuilder', () => {
  it.each([
    ['0 0/15 * * * ?', { pattern: 'every-n-minutes', intervalMinutes: 15 }],
    ['0 30 * * * ?', { pattern: 'hourly', minute: 30 }],
    ['0 30 13 * * ?', { pattern: 'daily', minute: 30, hour: 13 }],
    ['0 0 9 ? * MON', { pattern: 'weekly', minute: 0, hour: 9, dayOfWeek: 'MON' }],
    ['0 5 4 15 * ?', { pattern: 'monthly', minute: 5, hour: 4, dayOfMonth: 15 }],
  ])('parses %s and rebuilds the same expression', (cron, expected) => {
    const state = parseCron(cron, DEFAULT_CRON_BUILDER);
    expect(state).toMatchObject(expected);
    expect(buildCron(state)).toBe(cron);
  });

  it('keeps previous state for unsupported expressions', () => {
    expect(parseCron('0 0 12 1W * ?', DEFAULT_CRON_BUILDER)).toEqual(DEFAULT_CRON_BUILDER);
    expect(parseCron('bad', DEFAULT_CRON_BUILDER)).toEqual(DEFAULT_CRON_BUILDER);
    expect(parseCron('30 15 3 * * ?', DEFAULT_CRON_BUILDER)).toEqual(DEFAULT_CRON_BUILDER);
  });

  it('clamps out-of-range values when building', () => {
    expect(buildCron({ ...DEFAULT_CRON_BUILDER, pattern: 'daily', hour: 40, minute: -3 })).toBe('0 0 23 * * ?');
    expect(buildCron({ ...DEFAULT_CRON_BUILDER, pattern: 'every-n-minutes', intervalMinutes: 0 })).toBe('0 0/1 * * * ?');
  });

  it('flags blank and wrongly sized expressions', () => {
    expect(cronShapeError('')).toBe('Cron is required.');
    expect(cronShapeError('0 0 12 * *')).toMatch(/6 or 7 fields/);
    expect(cronShapeError('0 0 12 * * ?')).toBeNull();
    expect(cronShapeError('0 0 12 * * ? 2030')).toBeNull();
  });
});
