import { useUiEnvironment, type BoardCard } from '@moderato-dev/ui-contracts';
import { memo } from 'react';
import { GridList } from 'react-aria-components';
import { cx } from '../../shared/shared.js';
import styles from '../data.module.css';
import { useBoard } from './board-context.js';
import { BoardItem } from './BoardItem.js';
import { useBoardDrag } from './useBoardDrag.js';

interface BoardCellProps {
  /** "Doing, First release". */
  label: string;
  columnId: string;
  rowId: string | null;
  cards: readonly BoardCard[];
  /** Another column follows. */
  hasLine: boolean;
}

const isSameCell = (before: BoardCellProps, after: BoardCellProps): boolean =>
  before.label === after.label &&
  before.columnId === after.columnId &&
  before.rowId === after.rowId &&
  before.hasLine === after.hasLine &&
  before.cards.length === after.cards.length &&
  before.cards.every((card, index) => card === after.cards[index]);

/** Drawn again only when one of its own cards changed. */
export const BoardCell = memo(function BoardCell({
  label,
  columnId,
  rowId,
  cards,
  hasLine,
}: BoardCellProps) {
  const { messages } = useUiEnvironment();
  const { isMovable, canOpen, latest, testId } = useBoard();
  const dragAndDropHooks = useBoardDrag({ columnId, rowId });
  const cellId = rowId === null ? columnId : `${columnId}-${rowId}`;
  return (
    <GridList
      // React Aria calls its drag hooks only when they are given: a new list when that changes.
      key={String(isMovable)}
      aria-label={label}
      className={cx(styles['board__cell'], hasLine && styles['board__cell--line'])}
      data-testid={testId && `${testId}-cell-${cellId}`}
      items={cards}
      selectionMode="none"
      {...(isMovable ? { dragAndDropHooks } : {})}
      {...(canOpen
        ? {
            onAction: (key) => {
              latest.current.openCard(String(key));
            },
          }
        : {})}
      renderEmptyState={() => <p className={styles['board__empty']}>{messages.board.empty}</p>}
    >
      {(card) => <BoardItem card={card} />}
    </GridList>
  );
}, isSameCell);
