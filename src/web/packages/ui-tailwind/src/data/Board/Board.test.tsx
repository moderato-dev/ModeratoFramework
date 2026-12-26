import type { BoardCard, BoardMove, BoardProps } from '@moderato-dev/ui-contracts';
import { Alert, Board } from '@moderato-dev/ui-contracts/components';
import { act, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';
import { withMove } from './board-cards.js';

const columns = [
  { id: 'todo', label: 'To do' },
  { id: 'doing', label: 'Doing' },
];
const rows = [
  { id: 'r1', label: 'Release 1' },
  { id: 'r2', label: 'Release 2' },
];
const cards: BoardCard[] = [
  { id: 'a', label: 'Seats', columnId: 'todo', rowId: 'r1' },
  { id: 'b', label: 'Voucher', columnId: 'todo', rowId: 'r1' },
  { id: 'c', label: 'Mail', columnId: 'doing', rowId: 'r1' },
];

function BoardHarness({ onMove, ...props }: Partial<BoardProps>) {
  const [current, setCurrent] = useState<readonly BoardCard[]>(cards);
  return (
    <Board
      aria-label="Work"
      columns={columns}
      testId="board"
      {...props}
      cards={current}
      onMove={async (move) => {
        await onMove?.(move);
        setCurrent((all) => withMove(all, move));
      }}
    />
  );
}

const moves = () => vi.fn<(move: BoardMove) => Promise<void>>(() => Promise.resolve());
const deferred = () => {
  let resolve!: () => void;
  let reject!: (error: Error) => void;
  const promise = new Promise<void>((onResolve, onReject) => {
    resolve = onResolve;
    reject = onReject;
  });
  return { promise, resolve, reject };
};
const cell = (id: string) => screen.getByTestId(`board-cell-${id}`);
const cardsIn = (id: string) =>
  within(cell(id))
    .queryAllByTestId(/^board-[abc]$/)
    .map((card) => card.dataset['testid']?.replace('board-', ''));
const status = () => within(screen.getByRole('group', { name: 'Work' })).getByRole('status');
const chooseMove = async (card: string, choice: string) => {
  await userEvent.click(screen.getByTestId(`board-${card}-menu`));
  await userEvent.click(await screen.findByTestId(`board-move-${choice}`));
};

describe('Board', () => {
  it('names each cell by its column, and by its row when there are rows', () => {
    const { unmount } = renderUi(<BoardHarness />);
    expect(screen.getByRole('grid', { name: 'To do' })).toBe(cell('todo'));
    expect(cardsIn('todo')).toEqual(['a', 'b']);
    unmount();
    renderUi(<BoardHarness rows={rows} />);
    expect(screen.getByRole('grid', { name: 'To do, Release 1' })).toBe(cell('todo-r1'));
    expect(cell('doing-r2')).toHaveTextContent('No cards');
  });

  it('opens a card with a click and with Enter', async () => {
    const onOpenCard = vi.fn();
    renderUi(<BoardHarness onOpenCard={onOpenCard} />);
    await userEvent.click(screen.getByTestId('board-b'));
    expect(onOpenCard).toHaveBeenLastCalledWith('b');
    await userEvent.keyboard('{ArrowUp}{Enter}');
    expect(onOpenCard).toHaveBeenLastCalledWith('a');
  });

  it('has nothing to move cards with when it is read only', () => {
    renderUi(<Board aria-label="Work" columns={columns} cards={cards} testId="board" />);
    expect(screen.getByTestId('board-a')).toBeInTheDocument();
    expect(screen.queryAllByRole('button')).toEqual([]);
  });

  it('follows onMove when it appears or disappears after the first render', async () => {
    const onMove = moves();
    function LatePermission() {
      const [canMove, setCanMove] = useState(false);
      return (
        <>
          <input
            type="checkbox"
            onChange={() => {
              setCanMove(!canMove);
            }}
          />
          <Board
            aria-label="Work"
            columns={columns}
            cards={cards}
            testId="board"
            {...(canMove ? { onMove } : {})}
          />
        </>
      );
    }
    renderUi(<LatePermission />);
    await userEvent.click(screen.getByRole('checkbox'));
    expect(screen.getByTestId('board-a-menu')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('checkbox'));
    expect(screen.queryAllByRole('button')).toEqual([]);
    expect(cardsIn('todo')).toEqual(['a', 'b']);
  });

  describe('through the menu', () => {
    it('moves a card to another column, reports the neighbours, tells it and keeps the focus on it', async () => {
      const onMove = moves();
      renderUi(<BoardHarness onMove={onMove} />);
      await chooseMove('a', 'column-doing');
      expect(onMove).toHaveBeenCalledExactlyOnceWith({
        cardId: 'a',
        columnId: 'doing',
        rowId: null,
        previousCardId: 'c',
        nextCardId: null,
      });
      expect(cardsIn('doing')).toEqual(['c', 'a']);
      expect(status()).toHaveTextContent('Seats is now in Doing, place 2 of 2');
      await waitFor(() => {
        expect(screen.getByTestId('board-a')).toHaveFocus();
      });
    });

    it('moves a card to another row, and to another place in its cell', async () => {
      renderUi(<BoardHarness rows={rows} />);
      await chooseMove('b', 'up');
      expect(cardsIn('todo-r1')).toEqual(['b', 'a']);
      await chooseMove('b', 'row-r2');
      expect(cardsIn('todo-r2')).toEqual(['b']);
      expect(status()).toHaveTextContent('Voucher is now in To do, Release 2, place 1 of 1');
    });

    it('does not offer what changes nothing or what the app refuses', async () => {
      renderUi(<BoardHarness canMove={(move) => move.columnId !== 'doing'} />);
      await userEvent.click(screen.getByTestId('board-a-menu'));
      expect(await screen.findByTestId('board-move-up')).toHaveAttribute('aria-disabled', 'true');
      expect(screen.getByTestId('board-move-down')).not.toHaveAttribute('aria-disabled');
      expect(screen.getByTestId('board-move-column-doing')).toHaveAttribute(
        'aria-disabled',
        'true',
      );
    });

    it('focuses the button of a folded row the card went to', async () => {
      renderUi(<BoardHarness rows={rows} defaultFoldedRowIds={new Set(['r2'])} />);
      await chooseMove('a', 'row-r2');
      await waitFor(() => {
        expect(screen.getByTestId('board-row-r2')).toHaveFocus();
      });
      expect(screen.queryByTestId('board-a')).not.toBeInTheDocument();
    });

    it('keeps the focus when something else takes it a moment later', async () => {
      renderUi(<BoardHarness rows={rows} defaultFoldedRowIds={new Set(['r2'])} />);
      await chooseMove('a', 'row-r2');
      await waitFor(() => {
        expect(screen.getByTestId('board-row-r2')).toHaveFocus();
      });

      act(() => {
        screen.getByTestId('board-b').focus();
      });

      await waitFor(() => {
        expect(screen.getByTestId('board-row-r2')).toHaveFocus();
      });
    });

    it('lets the user go on at once', async () => {
      renderUi(<BoardHarness rows={rows} defaultFoldedRowIds={new Set(['r2'])} />);
      await chooseMove('a', 'row-r2');
      await waitFor(() => {
        expect(screen.getByTestId('board-row-r2')).toHaveFocus();
      });

      await userEvent.click(screen.getByTestId('board-row-r2'));
      act(() => {
        screen.getByTestId('board-b').focus();
      });

      await new Promise((resolve) => setTimeout(resolve, 200));
      expect(screen.getByTestId('board-b')).toHaveFocus();
    });
  });

  describe('by keyboard', () => {
    const pickUp = async (card: string) => {
      act(() => {
        screen.getByTestId(`board-${card}`).focus();
      });
      await userEvent.keyboard('{ArrowRight}');
      expect(screen.getByTestId(`board-${card}-drag`)).toHaveFocus();
      await userEvent.keyboard('{Enter}');
    };

    it('picks a card up, goes to another column with Tab and drops it there', async () => {
      const onMove = moves();
      renderUi(<BoardHarness onMove={onMove} />);
      await pickUp('a');
      await userEvent.tab();
      expect(document.activeElement).toHaveAccessibleName(/Doing/);
      await userEvent.keyboard('{ArrowDown}');
      expect(document.activeElement).toHaveAccessibleName('Insert before Mail');
      await userEvent.keyboard('{Enter}');
      expect(onMove).toHaveBeenCalledExactlyOnceWith({
        cardId: 'a',
        columnId: 'doing',
        rowId: null,
        previousCardId: null,
        nextCardId: 'c',
      });
      expect(cardsIn('doing')).toEqual(['a', 'c']);
      expect(status()).toHaveTextContent('Seats is now in Doing, place 1 of 2');
      await waitFor(() => {
        expect(screen.getByTestId('board-a')).toHaveFocus();
      });
    });

    it('moves a card within its cell', async () => {
      renderUi(<BoardHarness />);
      await pickUp('a');
      await userEvent.keyboard('{End}{Enter}');
      expect(cardsIn('todo')).toEqual(['b', 'a']);
    });

    it('skips a column the app refuses, and Escape cancels', async () => {
      const onMove = moves();
      renderUi(<BoardHarness onMove={onMove} canMove={(move) => move.columnId !== 'doing'} />);
      await pickUp('a');
      await userEvent.tab();
      expect(cell('doing')).not.toContainElement(document.activeElement as HTMLElement);
      await userEvent.keyboard('{Escape}');
      expect(onMove).not.toHaveBeenCalled();
      expect(cardsIn('todo')).toEqual(['a', 'b']);
    });
  });

  describe('while the app saves', () => {
    it('shows the card in its new place at once', async () => {
      const save = deferred();
      renderUi(<BoardHarness onMove={() => save.promise} />);
      await chooseMove('a', 'column-doing');
      expect(cardsIn('doing')).toEqual(['c', 'a']);
      await act(async () => {
        save.resolve();
        await save.promise;
      });
      expect(cardsIn('doing')).toEqual(['c', 'a']);
    });

    it('puts a refused card back, tells it, keeps the focus on it and shows the message', async () => {
      const save = deferred();
      renderUi(
        <BoardHarness
          onMove={() => save.promise}
          problem={<Alert tone="danger">Not allowed</Alert>}
        />,
      );
      await chooseMove('a', 'column-doing');
      await waitFor(() => {
        expect(screen.getByTestId('board-a')).toHaveFocus();
      });
      await act(async () => {
        save.reject(new Error('refused'));
        await save.promise.catch(() => undefined);
      });
      expect(cardsIn('todo')).toEqual(['a', 'b']);
      expect(status()).toHaveTextContent('Seats was not moved and is back in To do');
      expect(screen.getByRole('alert')).toHaveTextContent('Not allowed');
      await waitFor(() => {
        expect(screen.getByTestId('board-a')).toHaveFocus();
      });
    });
  });

  describe('a row', () => {
    it('folds and unfolds with its button', async () => {
      const onFoldedChange = vi.fn();
      renderUi(<BoardHarness rows={rows} onFoldedChange={onFoldedChange} />);
      const button = screen.getByTestId('board-row-r1');
      expect(button).toHaveAttribute('aria-expanded', 'true');
      await userEvent.click(button);
      expect(onFoldedChange).toHaveBeenLastCalledWith(new Set(['r1']));
      expect(button).toHaveAttribute('aria-expanded', 'false');
      expect(screen.queryByTestId('board-a')).not.toBeInTheDocument();
      await userEvent.click(button);
      expect(screen.getByTestId('board-a')).toBeInTheDocument();
    });

    it('follows foldedRowIds when it is given', async () => {
      renderUi(<BoardHarness rows={rows} foldedRowIds={new Set(['r1'])} />);
      await userEvent.click(screen.getByTestId('board-row-r1'));
      expect(screen.queryByTestId('board-a')).not.toBeInTheDocument();
    });
  });
});
