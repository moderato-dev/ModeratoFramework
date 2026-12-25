import type { BoardCard, BoardMove } from '@moderato-dev/ui-contracts';

/** A place on the board where cards lie under each other. `rowId` is `null` on a board without rows. */
export interface BoardPlace {
  columnId: string;
  rowId: string | null;
}

export const isInPlace = (card: BoardCard, place: BoardPlace): boolean =>
  card.columnId === place.columnId && (place.rowId === null || card.rowId === place.rowId);

/** The move that puts a card at `index` among the other cards of a place. */
export function moveTo(
  cards: readonly BoardCard[],
  cardId: string,
  place: BoardPlace,
  index: number,
): BoardMove {
  const others = cards.filter((card) => card.id !== cardId && isInPlace(card, place));
  const at = Math.min(index, others.length);
  return {
    cardId,
    columnId: place.columnId,
    rowId: place.rowId,
    previousCardId: others[at - 1]?.id ?? null,
    nextCardId: others[at]?.id ?? null,
  };
}

/** The move of a drop beside another card. Beside itself: where it already is. */
export function moveBeside(
  cards: readonly BoardCard[],
  cardId: string,
  place: BoardPlace,
  beside: { cardId: string; isAfter: boolean },
): BoardMove {
  const inPlace = cards.filter((card) => isInPlace(card, place));
  const target = inPlace.findIndex((card) => card.id === beside.cardId);
  const own = inPlace.findIndex((card) => card.id === cardId);
  const index = target + (beside.isAfter && beside.cardId !== cardId ? 1 : 0);
  return moveTo(cards, cardId, place, own >= 0 && own < index ? index - 1 : index);
}

/** The cards after a move, also when a neighbour left in the meantime. */
export function withMove(cards: readonly BoardCard[], move: BoardMove): readonly BoardCard[] {
  const card = cards.find(({ id }) => id === move.cardId);
  if (!card) {
    return cards;
  }
  const others = cards.filter((other) => other !== card);
  const indexOf = (id: string | null): number =>
    others.findIndex((other) => other.id === id && isInPlace(other, move));
  const next = indexOf(move.nextCardId);
  const previous = indexOf(move.previousCardId);
  const index = next >= 0 ? next : previous >= 0 ? previous + 1 : others.length;
  const moved: BoardCard = {
    ...card,
    columnId: move.columnId,
    ...(move.rowId === null ? {} : { rowId: move.rowId }),
  };
  return others.toSpliced(index, 0, moved);
}

/** Whether the card is already there. */
export function isSamePlace(cards: readonly BoardCard[], move: BoardMove): boolean {
  const card = cards.find(({ id }) => id === move.cardId);
  if (!card || !isInPlace(card, move)) {
    return false;
  }
  const inPlace = cards.filter((other) => isInPlace(other, move));
  return (inPlace[inPlace.indexOf(card) - 1]?.id ?? null) === move.previousCardId;
}
