import type { BoardCard, BoardProps } from '@moderato-dev/ui-contracts';
import { Fragment, useState, type CSSProperties } from 'react';
import { VisuallyHidden } from '../../shared/VisuallyHidden.js';
import styles from '../data.module.css';
import { isInPlace, type BoardPlace } from './board-cards.js';
import { BoardContext } from './board-context.js';
import { BoardCell } from './BoardCell.js';
import { BoardColumnHeader } from './BoardColumnHeader.js';
import { BoardMoveMenu } from './BoardMoveMenu.js';
import { BoardRowHeader } from './BoardRowHeader.js';
import { useBoardMoves } from './useBoardMoves.js';
import { useBoardState } from './useBoardState.js';
import { useCardFocus } from './useCardFocus.js';
import { useFoldedRows } from './useFoldedRows.js';

/** One CSS grid; every cell is a React Aria GridList, which brings drag and drop for mouse, touch and keyboard. */
export function Board({
  columns,
  rows,
  cards: savedCards,
  onMove,
  canMove,
  problem,
  onOpenCard,
  foldedRowIds,
  defaultFoldedRowIds,
  onFoldedChange,
  testId,
  ...aria
}: BoardProps) {
  const { foldedIds, toggle } = useFoldedRows(foldedRowIds, defaultFoldedRowIds, onFoldedChange);
  const [menu, setMenu] = useState<{ cardId: string; button: Element }>();
  const { boardRef, setRequest } = useCardFocus();

  const nameOf = ({ columnId, rowId }: BoardPlace): string =>
    [columns.find(({ id }) => id === columnId), rows?.find(({ id }) => id === rowId)]
      .flatMap((part) => part?.label ?? [])
      .join(', ');
  const { cards, moveCard, announcement } = useBoardMoves({
    cards: savedCards,
    onMove,
    nameOf,
    focusCard: setRequest,
  });
  const shown = cards.filter(
    (card) =>
      columns.some(({ id }) => id === card.columnId) &&
      (!rows || rows.some(({ id }) => id === card.rowId)),
  );
  const mayMove = canMove ?? (() => true);
  const state = useBoardState({
    actions: {
      cards,
      mayMove,
      moveCard,
      openCard: (cardId) => onOpenCard?.(cardId),
      openMenu: (cardId, button) => {
        setRequest(undefined);
        setMenu({ cardId, button });
      },
    },
    isMovable: onMove !== undefined,
    canOpen: onOpenCard !== undefined,
    testId,
  });
  const menuCard = menu && shown.find(({ id }) => id === menu.cardId);
  const cellsOf = (inRow: readonly BoardCard[], rowId: string | null) =>
    columns.map(({ id: columnId }, index) => (
      <BoardCell
        key={columnId}
        label={nameOf({ columnId, rowId })}
        columnId={columnId}
        rowId={rowId}
        hasLine={index < columns.length - 1}
        cards={inRow.filter((card) => isInPlace(card, { columnId, rowId }))}
      />
    ));

  return (
    <BoardContext value={state}>
      <div role="group" aria-label={aria['aria-label']} className={styles['board-frame']}>
        {problem}
        <div
          ref={boardRef}
          className={styles.board}
          style={{ '--board-columns': columns.length } as CSSProperties}
          data-testid={testId}
        >
          {columns.map((column) => (
            <BoardColumnHeader
              key={column.id}
              column={column}
              count={shown.filter(({ columnId }) => columnId === column.id).length}
            />
          ))}
          {rows
            ? rows.map((row) => {
                const inRow = shown.filter(({ rowId }) => rowId === row.id);
                const isFolded = foldedIds.has(row.id);
                return (
                  <Fragment key={row.id}>
                    <BoardRowHeader
                      row={row}
                      count={inRow.length}
                      isFolded={isFolded}
                      onToggle={() => {
                        toggle(row.id);
                      }}
                      testId={testId && `${testId}-row-${row.id}`}
                    />
                    {isFolded ? null : cellsOf(inRow, row.id)}
                  </Fragment>
                );
              })
            : cellsOf(shown, null)}
        </div>
        <VisuallyHidden>
          <span role="status">{announcement}</span>
        </VisuallyHidden>
        {menu && menuCard ? (
          <BoardMoveMenu
            card={menuCard}
            cards={cards}
            button={menu.button}
            columns={columns}
            rows={rows}
            mayMove={mayMove}
            onMove={(move) => {
              moveCard(move);
              setRequest({ cardId: move.cardId, rowId: move.rowId });
            }}
            onClose={() => {
              setMenu(undefined);
            }}
            testId={testId}
          />
        ) : null}
      </div>
    </BoardContext>
  );
}
