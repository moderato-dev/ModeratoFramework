import type { BoardMove } from '@moderato-dev/ui-contracts';
import { useDragAndDrop, type DropTarget } from 'react-aria-components';
import { moveBeside, moveTo, type BoardPlace } from './board-cards.js';
import { useBoard } from './board-context.js';
import { dropLine } from './DropLine.js';

/** React Aria drag and drop of one cell: mouse, touch, keyboard and screen reader. */
export function useBoardDrag(place: BoardPlace) {
  const { dragType, draggedCardId, latest } = useBoard();
  const moveOf = (target: DropTarget): BoardMove | null => {
    const cardId = draggedCardId.current;
    if (cardId === null) {
      return null;
    }
    const { cards } = latest.current;
    return target.type === 'root'
      ? moveTo(cards, cardId, place, cards.length)
      : moveBeside(cards, cardId, place, {
          cardId: String(target.key),
          isAfter: target.dropPosition === 'after',
        });
  };
  const drop = (target: DropTarget): void => {
    const move = moveOf(target);
    if (move) {
      latest.current.moveCard(move);
    }
  };
  return useDragAndDrop({
    getItems: (keys) =>
      [...keys].map((key) => {
        draggedCardId.current = String(key);
        return { [dragType]: String(key) };
      }),
    onDragEnd: () => {
      draggedCardId.current = null;
    },
    acceptedDragTypes: [dragType],
    getDropOperation: (target) => {
      const move = moveOf(target);
      return move && latest.current.mayMove(move) ? 'move' : 'cancel';
    },
    onInsert: ({ target }) => {
      drop(target);
    },
    onReorder: ({ target }) => {
      drop(target);
    },
    onRootDrop: () => {
      drop({ type: 'root' });
    },
    renderDropIndicator: dropLine,
  }).dragAndDropHooks;
}
