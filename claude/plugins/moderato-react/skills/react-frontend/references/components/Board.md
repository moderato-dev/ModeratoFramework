# Board

<!-- Generated from src/web/packages/ui-contracts/src/data/Board/Board.contract.ts: node scripts/component-docs.mjs -->

Cards in columns, and in rows when given, that move by dragging, by keyboard or through a menu: work by state, a story map. Cards that never move: `Table`, or a `Grid` of `Card`s.

```tsx
import { Board } from '@moderato-dev/ui-contracts/components';

<Board aria-label="Work" columns={columns} cards={saved} onMove={save} />

<Board aria-label="Work" columns={columns} rows={releases} cards={saved} onMove={save} />
```

## Behaviour

- Keyboard: Tab goes from cell to cell, Up and Down from card to card, Enter opens a card. Right reaches its drag button: Enter picks it up, Tab chooses the cell, Up and Down the place, Enter drops it, Escape cancels.
- Keyboard: The menu of a card moves it up, down, to another column or to another row, on a phone too.
- Accessibility: Every cell is a `grid` named by its column and row. While dragging each place is read out; afterwards a status tells where the card landed.
- A moved card is in its new place at once. It stays there until the promise of `onMove` settles: then `cards` counts again, so resolve when `cards` has the new place. Rejected: it goes back.
- Scrolls inside itself in both directions; the names of the columns and of the row stay visible.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`aria-label` (required)|`string`||Accessible name of the board.|
|`columns` (required)|`readonly BoardColumn[]`||The columns, in the order shown.|
|`rows`|`readonly BoardRow[]`||The rows, in the order shown. Without it the board has columns only.|
|`cards` (required)|`readonly BoardCard[]`||All cards; within a cell in the order of this list. A card of an unknown column or row is not shown. Keep the same objects between renders: only cells with a changed card are drawn again.|
|`canMove`|`(move: BoardMove) => boolean`||The app's rule, asked before a drop and for each menu item; `false` refuses that place. Must be fast and without side effects.|
|`problem`|`ReactNode`||Message of a refused move, above the cards: `<FormProblem error={move.error} />`.|
|`foldedRowIds`|`ReadonlySet<string>`||Ids of the folded rows: controlled. Without it the board keeps them itself.|
|`defaultFoldedRowIds`|`ReadonlySet<string>`||Rows that are folded at the start, when `foldedRowIds` is not given.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onMove`|`(move: BoardMove) => Promise<unknown>`||The user moved a card. Return the promise of the save (`mutateAsync`). Without it cards do not move.|
|`onOpenCard`|`(cardId: string) => void`||The user opened a card; gets its `id`. Without it a card does not open.|
|`onFoldedChange`|`(ids: ReadonlySet<string>) => void`||The user folded or unfolded a row; gets the ids of all folded rows.|

## Types

```ts
/** A column of the board: a state of the work, an activity, a person. */
export interface BoardColumn {
  /** Unique among the columns; the `columnId` of its cards. */
  id: string;
  /** The translated name; read out with every place in the column. */
  label: string;
  /** Short extra content beside the name: a limit, a `StatusBadge`. The number of cards is already there. Nothing interactive. */
  detail?: ReactNode;
}

/** A row across all columns: a release, a person, an epic. It folds. */
export interface BoardRow {
  /** Unique among the rows; the `rowId` of its cards. */
  id: string;
  /** The translated name; read out with every place in the row. */
  label: string;
  /** Short extra content beside the name. The number of cards is already there. Nothing interactive. */
  detail?: ReactNode;
}

/** One card. */
export interface BoardCard {
  /** Unique on the board. */
  id: string;
  /** The translated title; typing letters jumps to it. */
  label: string;
  /** The column it is in. */
  columnId: string;
  /** The row it is in; needed when the board has `rows`. */
  rowId?: string;
  /** Extra content under the title: a `StatusBadge`, a name. Nothing interactive. */
  detail?: ReactNode;
}

/** The new place of a card: a cell and its neighbours there. Enough to store an order without renumbering the other cards. */
export interface BoardMove {
  /** The card that moves. */
  cardId: string;
  /** The column it goes to. */
  columnId: string;
  /** The row it goes to; `null` on a board without `rows`. */
  rowId: string | null;
  /** The card right above the new place; `null` at the top. */
  previousCardId: string | null;
  /** The card right below the new place; `null` at the bottom. */
  nextCardId: string | null;
}
```
