import { describe, expect, it } from 'vitest';
import { compareTierToEquipped } from './fishingHelpers';

describe('compareTierToEquipped', () => {
  const rod = (tierValue: number, maxUses: number | null = null) => ({ equipmentSlot: 'Rod', maxUses, tierValue });

  it('returns null for consumables and items without a slot', () => {
    expect(compareTierToEquipped(rod(2, 5), undefined, false)).toBeNull();
    expect(compareTierToEquipped({ equipmentSlot: null, maxUses: null, tierValue: 2 }, undefined, false)).toBeNull();
  });

  it('classifies equipment against what is equipped in the slot', () => {
    expect(compareTierToEquipped(rod(1), undefined, false)).toBe('New');
    expect(compareTierToEquipped(rod(1), { tierValue: 1 }, true)).toBe('Equipped');
    expect(compareTierToEquipped(rod(2), { tierValue: 1 }, false)).toBe('Upgrade');
    expect(compareTierToEquipped(rod(0), { tierValue: 1 }, false)).toBe('Downgrade');
    expect(compareTierToEquipped(rod(1), { tierValue: 1 }, false)).toBe('Sidegrade');
  });
});
