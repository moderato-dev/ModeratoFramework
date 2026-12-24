import type { TableColumn, TableSort } from '@moderato-dev/ui-contracts';
import {
  functionalUpdate,
  rowSortingFeature,
  tableFeatures,
  useTable,
  type ColumnDef,
  type RowData,
  type SortingState,
} from '@tanstack/react-table';
import { useMemo } from 'react';

const features = tableFeatures({ rowSortingFeature });

const sortingOf = (sort: TableSort | undefined): SortingState =>
  sort ? [{ id: sort.column, desc: sort.direction === 'descending' }] : [];

// React Aria keeps rows and columns in one collection: a column key must never equal a row id.
const columnPrefix = 'column:';
export const columnKey = (id: string): string => `${columnPrefix}${id}`;
export const columnIdOf = (key: string): string => key.slice(columnPrefix.length);

/** React Aria's `sortDescriptor` from the TanStack sorting state. */
export const sortDescriptorOf = ([first]: SortingState) =>
  first
    ? {
        sortDescriptor: {
          column: columnKey(first.id),
          direction: first.desc ? ('descending' as const) : ('ascending' as const),
        },
      }
    : {};

/**
 * TanStack Table (headless) holds the table state: columns, rows and sorting. Sorting is manual
 * (server-side): a sort change goes to `onSortChange`, the rows stay in the server's order.
 */
export function useTableEngine<T>(
  columns: readonly TableColumn<T>[],
  rows: readonly T[],
  getRowId: (row: T) => string,
  sort: TableSort | undefined,
  onSortChange: ((sort: TableSort) => void) | undefined,
) {
  const defs = useMemo(
    () =>
      columns.map((column): ColumnDef<typeof features, RowData> => ({
        id: column.id,
        header: column.header,
        // The server sorts (manual): the value only makes the column sortable.
        accessorFn: () => null,
        enableSorting: column.isSortable ?? false,
        cell: ({ row }) => column.cell(row.original as T),
      })),
    [columns],
  );
  const sorting = sortingOf(sort);
  return useTable({
    features,
    columns: defs,
    data: rows as readonly RowData[],
    getRowId: (row) => getRowId(row as T),
    manualSorting: true,
    enableSortingRemoval: false,
    state: { sorting },
    onSortingChange: (updater) => {
      const [first] = functionalUpdate(updater, sorting);
      if (first) {
        onSortChange?.({ column: first.id, direction: first.desc ? 'descending' : 'ascending' });
      }
    },
  });
}
