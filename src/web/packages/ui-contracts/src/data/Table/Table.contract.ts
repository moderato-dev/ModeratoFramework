import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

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

/**
 * Many records of one kind in rows and columns, with filters, sorting, selection and a row action. One record: `DescriptionList`.
 * @keyboard Arrow keys move through rows and cells; Space selects a row; Enter runs the row action, or sorts on a column header.
 * @a11y The filters are a named group before the grid; clearing them moves the focus to the first field. A grid named by `caption`; `aria-sort` on the sorted column; `aria-busy` while loading.
 * @behaviour Shows `rows` in the given order: sorting, filtering and paging happen on the server, with `Pagination` below the table.
 * @behaviour No rows while a filter is active: a "nothing matches" text instead of `emptyState`.
 * @behaviour Wider than its place, e.g. on a phone: the table scrolls sideways, the page does not.
 * @behaviour Loading without rows shows a spinner; loading with rows keeps them visible.
 */
export interface TableProps<T> extends BaseProps {
  /** Accessible name of the table. */
  caption: string;
  /** The columns, from start to end. */
  columns: readonly TableColumn<T>[];
  /** The rows of this page, already sorted. */
  rows: readonly T[];
  /** The stable id of a row; selection and row action use it. */
  getRowId: (row: T) => string;
  /** The current sort: controlled, keep it in the URL. */
  sort?: TableSort;
  /** The user chose another column or order: load the rows again. */
  onSortChange?: (sort: TableSort) => void;
  /** Fields above the table that narrow its rows: controlled, keep their values in the URL. */
  filters?: ReactNode;
  /** The user cleared all filters. Pass it only while a filter is active: with `filters` it shows the button. */
  onClearFilters?: (() => void) | undefined;
  /** How many rows the user can select; `multiple` adds checkboxes. @defaultValue `'none'` */
  selectionMode?: 'none' | 'single' | 'multiple';
  /** Ids of the selected rows: controlled. */
  selectedIds?: ReadonlySet<string>;
  /** The user changed the selection; gets all selected ids. */
  onSelectionChange?: (ids: ReadonlySet<string>) => void;
  /** The user opened a row (click or Enter); gets its id. */
  onRowAction?: (id: string) => void;
  /** The rows are being loaded. @defaultValue `false` */
  isLoading?: boolean;
  /** Shown when `rows` is empty, not loading and not filtered: an `EmptyState`. */
  emptyState?: ReactNode;
}
