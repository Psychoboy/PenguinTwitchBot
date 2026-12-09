import { describe, expect, it } from 'vitest';
import { reorderList } from './useDragReorder';

describe('reorderList', () => {
  it('moves an item from one index to another without mutating the input', () => {
    const input = ['a', 'b', 'c', 'd'];
    const result = reorderList(input, 1, 3);

    expect(result).toEqual(['a', 'c', 'd', 'b']);
    expect(input).toEqual(['a', 'b', 'c', 'd']);
  });

  it('returns a shallow copy unchanged for out-of-bounds indices', () => {
    const input = ['a', 'b'];
    expect(reorderList(input, -1, 1)).toEqual(['a', 'b']);
    expect(reorderList(input, 0, 5)).toEqual(['a', 'b']);
  });
});
