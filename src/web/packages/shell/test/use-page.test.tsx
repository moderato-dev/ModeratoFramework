import { act, renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { usePage } from '../src/index.js';

describe('The page of a list in a card', () => {
  it('goes to the last page when the shown one no longer exists', () => {
    const { result } = renderHook(() => usePage());
    act(() => {
      result.current.setPage(3);
    });

    act(() => {
      expect(result.current.existing({ page: 3, totalPages: 2 })).toBeUndefined();
    });

    expect(result.current.page).toBe(2);
  });

  it('keeps the page of an empty list', () => {
    const { result } = renderHook(() => usePage());
    const empty = { page: 1, totalPages: 0 };

    expect(result.current.existing(empty)).toBe(empty);
  });
});
