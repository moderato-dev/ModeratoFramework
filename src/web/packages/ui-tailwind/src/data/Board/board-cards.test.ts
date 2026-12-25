import type { BoardCard } from '@moderato-dev/ui-contracts';
import { describe, expect, it } from 'vitest';
import { isSamePlace, moveBeside, moveTo, withMove } from './board-cards.js';

const card = (id: string, columnId: string, rowId?: string): BoardCard => ({
  id,
  label: id,
  columnId,
  ...(rowId ? { rowId } : {}),
});
const cards = [card('a', 'x'), card('b', 'x'), card('c', 'x'), card('d', 'y')];
const x = { columnId: 'x', rowId: null };
const ids = (all: readonly BoardCard[], columnId: string) =>
  all.filter((c) => c.columnId === columnId).map((c) => c.id);

describe('A move', () => {
  it('names the new neighbours, without the card itself', () => {
    expect(moveTo(cards, 'a', x, 1)).toEqual({
      cardId: 'a',
      columnId: 'x',
      rowId: null,
      previousCardId: 'b',
      nextCardId: 'c',
    });
    expect(moveTo(cards, 'd', x, 99)).toMatchObject({ previousCardId: 'c', nextCardId: null });
  });

  it.each([
    ['a', 'c', false, 'b', 'c'],
    ['a', 'c', true, 'c', null],
    ['c', 'a', false, null, 'a'],
    ['d', 'a', true, 'a', 'b'],
  ])('of %s beside %s (after: %s) lands between %s and %s', (id, beside, isAfter, above, below) => {
    expect(moveBeside(cards, id, x, { cardId: beside, isAfter })).toMatchObject({
      previousCardId: above,
      nextCardId: below,
    });
  });

  it.each([
    ['b', false],
    ['b', true],
    ['a', true],
    ['c', false],
  ])('of b beside %s (after: %s) is its own place', (beside, isAfter) => {
    const move = moveBeside(cards, 'b', x, { cardId: beside, isAfter });
    expect(isSamePlace(cards, move)).toBe(true);
  });

  it('puts the card in its new column, row and place', () => {
    const inRows = [card('a', 'x', 'r1'), card('b', 'x', 'r2'), card('c', 'x', 'r2')];
    const moved = withMove(inRows, moveTo(inRows, 'a', { columnId: 'x', rowId: 'r2' }, 1));
    expect(moved.map((c) => [c.id, c.rowId])).toEqual([
      ['b', 'r2'],
      ['a', 'r2'],
      ['c', 'r2'],
    ]);
  });

  it('still lands well when a neighbour left in the meantime', () => {
    const move = moveTo(cards, 'd', x, 1);
    expect(
      ids(
        withMove(
          cards.filter((c) => c.id !== 'b'),
          move,
        ),
        'x',
      ),
    ).toEqual(['a', 'd', 'c']);
    expect(ids(withMove([card('d', 'y')], move), 'x')).toEqual(['d']);
    expect(withMove([], move)).toEqual([]);
  });
});
