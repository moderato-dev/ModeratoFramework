import { useUiEnvironment, type TableProps } from '@moderato-dev/ui-contracts';
import type { ReactElement } from 'react';
import {
  Cell,
  Column,
  Row,
  Table as AriaTable,
  TableBody,
  TableHeader,
  type Selection,
} from 'react-aria-components';
import styles from '../data.module.css';
import { cx } from '../../shared/shared.js';
import { SelectionBox } from './SelectionBox.js';
import { TableEmpty } from './TableEmpty.js';
import { TableFilters } from './TableFilters.js';
import { columnIdOf, columnKey, sortDescriptorOf, useTableEngine } from './table-engine.js';

/**
 * React Aria Table: grid keyboard navigation, `aria-sort`, row selection with checkboxes, row actions.
 * Sorting and paging are controlled (server-side; state in the URL). The state runs through TanStack Table
 * (ADR-0056); its types stay inside the adapter.
 */
export function Table<T>({
  caption,
  columns,
  rows,
  getRowId,
  sort,
  onSortChange,
  filters,
  onClearFilters,
  selectionMode = 'none',
  selectedIds,
  onSelectionChange,
  onRowAction,
  isLoading,
  emptyState,
  testId,
}: TableProps<T>): ReactElement {
  const { messages } = useUiEnvironment();
  const table = useTableEngine(columns, rows, getRowId, sort, onSortChange);
  const items = table.getRowModel().rows;
  const headers = table.getHeaderGroups()[0]?.headers ?? [];
  const byId = new Map(columns.map((column) => [column.id, column]));
  const onSelection = (keys: Selection): void => {
    onSelectionChange?.(
      keys === 'all' ? new Set(items.map((i) => i.id)) : new Set([...keys].map(String)),
    );
  };
  const noRows = filters && onClearFilters ? messages.table.noMatches : emptyState;
  const grid = (
    <div className={styles['table-scroll']}>
      <AriaTable
        aria-label={caption}
        className={styles.table}
        data-testid={testId}
        aria-busy={isLoading ? true : undefined}
        selectionMode={selectionMode}
        {...(selectionMode === 'none' ? {} : { selectionBehavior: 'toggle' as const })}
        {...(selectedIds ? { selectedKeys: new Set(selectedIds) } : {})}
        {...(onSelectionChange ? { onSelectionChange: onSelection } : {})}
        {...sortDescriptorOf(table.state.sorting)}
        {...(onSortChange
          ? {
              onSortChange: (d) => {
                table.setSorting([
                  { id: columnIdOf(String(d.column)), desc: d.direction === 'descending' },
                ]);
              },
            }
          : {})}
        {...(onRowAction
          ? {
              onRowAction: (key) => {
                onRowAction(String(key));
              },
            }
          : {})}
      >
        <TableHeader>
          {selectionMode === 'multiple' ? (
            <Column className={styles['table__column']} width={48}>
              <SelectionBox />
            </Column>
          ) : null}
          {headers.map((header) => (
            <Column
              key={header.id}
              id={columnKey(header.id)}
              isRowHeader={byId.get(header.id)?.isRowHeader ?? false}
              allowsSorting={header.column.getCanSort()}
              className={cx(
                styles['table__column'],
                byId.get(header.id)?.align === 'end' && styles['table__column--end'],
              )}
            >
              {({ allowsSorting, sortDirection }) => (
                <>
                  <table.FlexRender header={header} />
                  {allowsSorting && sortDirection ? (
                    <span className={styles['table__sort']} aria-hidden="true">
                      {sortDirection === 'ascending' ? '▲' : '▼'}
                    </span>
                  ) : null}
                </>
              )}
            </Column>
          ))}
        </TableHeader>
        <TableBody
          items={isLoading && items.length === 0 ? [] : items}
          // React Aria keeps a drawn row per item: other columns or checkboxes draw it again.
          dependencies={[columns, selectionMode]}
          renderEmptyState={() => <TableEmpty isLoading={isLoading}>{noRows}</TableEmpty>}
        >
          {(item) => (
            <Row
              id={item.id}
              className={cx(styles['table__row'], onRowAction && styles['table__row--action'])}
            >
              {selectionMode === 'multiple' ? (
                <Cell className={styles['table__cell']}>
                  <SelectionBox />
                </Cell>
              ) : null}
              {item.getAllCells().map((cell) => (
                <Cell
                  key={cell.id}
                  className={cx(
                    styles['table__cell'],
                    byId.get(cell.column.id)?.align === 'end' && styles['table__cell--end'],
                  )}
                >
                  <table.FlexRender cell={cell} />
                </Cell>
              ))}
            </Row>
          )}
        </TableBody>
      </AriaTable>
    </div>
  );
  return filters ? (
    <div>
      <TableFilters onClear={onClearFilters} testId={testId}>
        {filters}
      </TableFilters>
      {grid}
    </div>
  ) : (
    grid
  );
}
