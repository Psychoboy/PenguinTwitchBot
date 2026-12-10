import { describe, expect, it } from 'vitest';
import { roundHalfEven } from './FishingRewardsMessagesTab';
import { findDuplicatePayoutRows } from './FishingTournamentsTab';

describe('findDuplicatePayoutRows', () => {
  it('flags repeated placement + point type pairs but allows multiple point types per placement', () => {
    const dupes = findDuplicatePayoutRows([
      { placement: 1, pointTypeId: 'a', points: 100 },
      { placement: 1, pointTypeId: 'b', points: 100 },
      { placement: 1, pointTypeId: 'a', points: 200 },
      { placement: 2, pointTypeId: 'a', points: 50 },
    ]);
    expect([...dupes]).toEqual([2]);
  });
});

describe('roundHalfEven', () => {
  it('matches C# Math.Round midpoint-to-even behavior', () => {
    expect(roundHalfEven(12.5)).toBe(12);
    expect(roundHalfEven(13.5)).toBe(14);
    expect(roundHalfEven(12.4)).toBe(12);
    expect(roundHalfEven(12.6)).toBe(13);
  });
});
