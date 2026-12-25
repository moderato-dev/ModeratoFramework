import type { BoardCard, BoardColumn, BoardMove, BoardRow } from '../../index.js';
import { Alert, Board, StatusBadge } from '../../components.js';
import { Controlled } from '../../story-helpers.js';
import type { ReactElement } from 'react';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Data/Board' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const columns: BoardColumn[] = [
  { id: 'todo', label: 'To do' },
  { id: 'doing', label: 'Doing' },
  { id: 'done', label: 'Done' },
];
const cards: BoardCard[] = [
  { id: 'seats', label: 'Choose seats on a map', columnId: 'todo', rowId: 'first' },
  { id: 'voucher', label: 'Pay with a voucher', columnId: 'todo', rowId: 'second' },
  {
    id: 'mail',
    label: 'Mail the tickets',
    columnId: 'doing',
    rowId: 'first',
    detail: <StatusBadge kind="draft">Draft</StatusBadge>,
  },
  { id: 'login', label: 'Sign in', columnId: 'done', rowId: 'first', detail: 'An Peeters' },
];
const releases: BoardRow[] = [
  { id: 'first', label: 'First release', detail: 'May' },
  { id: 'second', label: 'Second release' },
];

/** Stores a move as an app would: takes the card out and puts it before its new neighbour. */
function withMove(all: readonly BoardCard[], move: BoardMove): BoardCard[] {
  const card = all.find(({ id }) => id === move.cardId);
  const others = all.filter(({ id }) => id !== move.cardId);
  const next = others.findIndex(({ id }) => id === move.nextCardId);
  if (card) {
    const { rowId } = move;
    others.splice(next < 0 ? others.length : next, 0, {
      ...card,
      columnId: move.columnId,
      ...(rowId === null ? {} : { rowId }),
    });
  }
  return others;
}

function Saved({
  initial = cards,
  children,
}: {
  initial?: readonly BoardCard[];
  children: (cards: readonly BoardCard[], save: (move: BoardMove) => Promise<void>) => ReactElement;
}) {
  return (
    <Controlled initial={initial}>
      {(current, setCurrent) =>
        children(current, (move) => {
          setCurrent(withMove(current, move));
          return Promise.resolve();
        })
      }
    </Controlled>
  );
}

export const Columns: Story = {
  render: () => (
    <Saved>
      {(saved, save) => <Board aria-label="Work" columns={columns} cards={saved} onMove={save} />}
    </Saved>
  ),
};

export const ColumnsAndRows: Story = {
  render: () => (
    <Saved>
      {(saved, save) => (
        <Board aria-label="Work" columns={columns} rows={releases} cards={saved} onMove={save} />
      )}
    </Saved>
  ),
};

export const FoldedRow: Story = {
  render: () => (
    <Saved>
      {(saved, save) => (
        <Board
          aria-label="Work"
          columns={columns}
          rows={releases}
          defaultFoldedRowIds={new Set(['first'])}
          cards={saved}
          onMove={save}
        />
      )}
    </Saved>
  ),
};

export const RefusedPlace: Story = {
  render: () => (
    <Saved>
      {(saved, save) => (
        <Board
          aria-label="Work: nothing goes back to To do"
          columns={columns}
          cards={saved}
          canMove={(move) => move.columnId !== 'todo'}
          onMove={save}
        />
      )}
    </Saved>
  ),
};

export const RefusedByServer: Story = {
  render: () => (
    <Board
      aria-label="Work"
      columns={columns}
      cards={cards}
      onMove={() => Promise.reject(new Error('refused'))}
      problem={<Alert tone="danger">A finished card cannot be opened again.</Alert>}
    />
  ),
};

export const ReadOnly: Story = {
  render: () => (
    <Board aria-label="Work" columns={columns} cards={cards} onOpenCard={() => undefined} />
  ),
};

const longColumns: BoardColumn[] = [
  { id: 'todo', label: 'Waiting for an answer of the customer or the supplier', detail: 'max 3' },
  { id: 'done', label: 'Done' },
];
const longCards: BoardCard[] = [
  {
    id: 'long',
    label:
      'Refund a gift ticket after the performance moved to another hall, another day or another city',
    columnId: 'todo',
  },
  { id: 'word', label: 'Donaudampfschifffahrtsgesellschaftskapitän', columnId: 'todo' },
];

export const LongText: Story = {
  render: () => (
    <Saved initial={longCards}>
      {(saved, save) => (
        <Board aria-label="Work" columns={longColumns} cards={saved} onMove={save} />
      )}
    </Saved>
  ),
};

const manyColumns = Array.from({ length: 6 }, (_, column) => ({
  id: `c${String(column)}`,
  label: `Activity ${String(column + 1)}`,
}));
const manyCards: BoardCard[] = Array.from({ length: 500 }, (_, card) => ({
  id: String(card),
  label: `Story ${String(card + 1)}`,
  columnId: `c${String(card % 6)}`,
  rowId: card % 4 === 0 ? 'second' : 'first',
}));

export const ManyCards: Story = {
  render: () => (
    <Saved initial={manyCards}>
      {(saved, save) => (
        <Board
          aria-label="Story map"
          columns={manyColumns}
          rows={releases}
          cards={saved}
          onMove={save}
        />
      )}
    </Saved>
  ),
};
