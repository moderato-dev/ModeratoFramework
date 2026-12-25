/** Texts of `Board`. */
export interface BoardMessages {
  /** In a cell without cards. */
  empty: string;
  cards: (count: number) => string;
  /** Name of the button and the menu that move a card. */
  move: (card: string) => string;
  moveUp: string;
  moveDown: string;
  toColumn: string;
  toRow: string;
  /** Announced after a move; `place` = column, or column and row. */
  moved: (card: string, place: string, position: number, count: number) => string;
  /** Announced when the app refused a move after the drop. */
  movedBack: (card: string, place: string) => string;
}

export const defaultBoardMessages: BoardMessages = {
  empty: 'No cards',
  cards: (count) => (count === 1 ? '1 card' : `${count} cards`),
  move: (card) => `Move ${card}`,
  moveUp: 'Move up',
  moveDown: 'Move down',
  toColumn: 'To column',
  toRow: 'To row',
  moved: (card, place, position, count) =>
    `${card} is now in ${place}, place ${position} of ${count}`,
  movedBack: (card, place) => `${card} was not moved and is back in ${place}`,
};
