# Table

<!-- Generated from src/web/packages/ui-contracts/src/data/Table/Table.contract.ts: node scripts/component-docs.mjs -->

Many records of one kind in rows and columns, with filters, sorting, selection and a row action. One record: `DescriptionList`.

```tsx
import { Table } from '@moderato-dev/ui-contracts/components';

<Table
  caption="Accounts"
  columns={[
    { id: 'name', header: 'Name', cell: (account) => account.name, isRowHeader: true },
    { id: 'iban', header: 'IBAN', cell: (account) => account.iban },
  ]}
  rows={accounts}
  getRowId={(account) => account.id}
  emptyState={<EmptyState title="No accounts yet" />}
/>

<Table
  caption="Accounts"
  columns={columns}
  rows={rows}
  getRowId={(a) => a.id}
  sort={sort}
  onSortChange={setSort}
  selectedIds={selectedIds}
  onSelectionChange={setSelectedIds}
  {...props}
/>
```

## Behaviour

- Keyboard: Arrow keys move through rows and cells; Space selects a row; Enter runs the row action, or sorts on a column header.
- Accessibility: The filters are a named group before the grid; clearing them moves the focus to the first field. A grid named by `caption`; `aria-sort` on the sorted column; `aria-busy` while loading.
- Shows `rows` in the given order: sorting, filtering and paging happen on the server, with `Pagination` below the table.
- No rows while a filter is active: a "nothing matches" text instead of `emptyState`.
- Wider than its place, e.g. on a phone: the table scrolls sideways, the page does not.
- Loading without rows shows a spinner; loading with rows keeps them visible.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`caption` (required)|`string`||Accessible name of the table.|
|`columns` (required)|`readonly TableColumn<T>[]`||The columns, from start to end.|
|`rows` (required)|`readonly T[]`||The rows of this page, already sorted.|
|`getRowId` (required)|`(row: T) => string`||The stable id of a row; selection and row action use it.|
|`sort`|`TableSort`||The current sort: controlled, keep it in the URL.|
|`filters`|`ReactNode`||Fields above the table that narrow its rows: controlled, keep their values in the URL.|
|`selectionMode`|`'none' \| 'single' \| 'multiple'`|`'none'`|How many rows the user can select; `multiple` adds checkboxes.|
|`selectedIds`|`ReadonlySet<string>`||Ids of the selected rows: controlled.|
|`isLoading`|`boolean`|`false`|The rows are being loaded.|
|`emptyState`|`ReactNode`||Shown when `rows` is empty, not loading and not filtered: an `EmptyState`.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onSortChange`|`(sort: TableSort) => void`||The user chose another column or order: load the rows again.|
|`onClearFilters`|`(() => void) \| undefined`||The user cleared all filters. Pass it only while a filter is active: with `filters` it shows the button.|
|`onSelectionChange`|`(ids: ReadonlySet<string>) => void`||The user changed the selection; gets all selected ids.|
|`onRowAction`|`(id: string) => void`||The user opened a row (click or Enter); gets its id.|

## Types

```ts
/** Order of a sorted column. */
export type SortDirection = 'ascending' | 'descending';

/** The sorted column and its order. */
export interface TableSort {
  /** `id` of the column. */
  column: string;
  /** Lowest or highest value first. */
  direction: SortDirection;
}

/** One column of a table. */
export interface TableColumn<T> {
  /** Unique in the table; `TableSort.column` refers to it. */
  id: string;
  /** Text above the column. */
  header: string;
  /** Content of the cell for one row. */
  cell: (row: T) => ReactNode;
  /** The user can sort on this column. @defaultValue `false` */
  isSortable?: boolean;
  /** The column that names the row (screen readers announce it). One per table. @defaultValue `false` */
  isRowHeader?: boolean;
  /** `end` for numbers and amounts. @defaultValue `'start'` */
  align?: 'start' | 'end';
}
```
