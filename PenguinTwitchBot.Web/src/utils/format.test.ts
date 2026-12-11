import { describe, expect, it } from 'vitest';
import { formatBytes, formatDuration, formatMilliseconds } from './format';

describe('format helpers', () => {
  it('formats millisecond durations', () => {
    expect(formatMilliseconds(null)).toBe('-');
    expect(formatMilliseconds(250.4)).toBe('250ms');
    expect(formatMilliseconds(1500)).toBe('1.50s');
    expect(formatMilliseconds(90_000)).toBe('1.50m');
  });

  it('formats second durations with the two largest units', () => {
    expect(formatDuration(0)).toBe('0s');
    expect(formatDuration(3725)).toBe('1h 2m');
  });

  it('formats byte sizes', () => {
    expect(formatBytes(512)).toBe('512 B');
    expect(formatBytes(1536)).toBe('1.5 KB');
    expect(formatBytes(20 * 1024 * 1024)).toBe('20 MB');
  });
});
