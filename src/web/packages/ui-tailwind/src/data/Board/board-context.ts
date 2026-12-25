import type { BoardCard, BoardMove } from '@moderato-dev/ui-contracts';
import { createContext, use, type RefObject } from 'react';

/** What a cell can ask of the board. */
export interface BoardActions {
  cards: readonly BoardCard[];
  mayMove: (move: BoardMove) => boolean;
  moveCard: (move: BoardMove) => void;
  openCard: (cardId: string) => void;
  openMenu: (cardId: string, button: Element) => void;
}

/** Changes seldom: with hundreds of cards, a change here draws them all again. */
export interface BoardState {
  /** The actions of the last render, for event handlers. */
  latest: RefObject<BoardActions>;
  /** The card that is dragged now: the browser hides the data until the drop. */
  draggedCardId: RefObject<string | null>;
  /** Type of the drag data: a card stays on its own board. */
  dragType: string;
  isMovable: boolean;
  canOpen: boolean;
  testId: string | undefined;
}

export const BoardContext = createContext<BoardState | null>(null);

export function useBoard(): BoardState {
  const board = use(BoardContext);
  if (!board) {
    throw new Error('Only inside a Board.');
  }
  return board;
}
