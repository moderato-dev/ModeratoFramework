import { useId, useLayoutEffect, useMemo, useRef } from 'react';
import type { BoardActions, BoardState } from './board-context.js';

/** What the cells get: stays the same object while cards move, so only the cells with a changed card are drawn. */
export function useBoardState({
  actions,
  isMovable,
  canOpen,
  testId,
}: Pick<BoardState, 'isMovable' | 'canOpen' | 'testId'> & { actions: BoardActions }): BoardState {
  const latest = useRef(actions);
  useLayoutEffect(() => {
    latest.current = actions;
  });
  const draggedCardId = useRef<string>(null);
  const dragType = `moderato-board-${useId()}`;
  return useMemo(
    () => ({ latest, draggedCardId, dragType, isMovable, canOpen, testId }),
    [dragType, isMovable, canOpen, testId],
  );
}
