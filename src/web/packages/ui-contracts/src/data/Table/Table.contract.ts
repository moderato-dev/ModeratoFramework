import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export type SortDirection = 'ascending' | 'descending';

export interface TableSort {
  column: string;
  direction: SortDirection;
}

export interface TableColumn<T> {
  id: string;
  header: string;
  cell: (row: T) => ReactNode;
  isSortable?: boolean;
  /** The column that names the row (screen readers announce it). One per table. */
  isRowHeader?: boolean;
  align?: 'start' | 'end';
}

export interface TableProps<T> extends BaseProps {
  /** Accessible name of the table. */
  caption: string;
  columns: readonly TableColumn<T>[];
  rows: readonly T[];
  getRowId: (row: T) => string;
  /** Server-side sort: controlled, put it in the URL. */
  sort?: TableSort;
  onSortChange?: (sort: TableSort) => void;
  selectionMode?: 'none' | 'single' | 'multiple';
  selectedIds?: ReadonlySet<string>;
  onSelectionChange?: (ids: ReadonlySet<string>) => void;
  onRowAction?: (id: string) => void;
  isLoading?: boolean;
  /** Shown when `rows` is empty and not loading. */
  emptyState?: ReactNode;
}
