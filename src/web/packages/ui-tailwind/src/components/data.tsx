import { useUiEnvironment, type DescriptionListProps, type TableProps } from '@moderato-dev/ui-contracts';
import type { ReactElement } from 'react';
import {
  Cell,
  CheckboxButton,
  CheckboxField,
  Column,
  Row,
  Table as AriaTable,
  TableBody,
  TableHeader,
  type Selection,
} from 'react-aria-components';
import styles from './data.module.css';
import { Spinner } from './feedback.js';
import { cx } from './shared.js';

function SelectionBox() {
  return (
    <CheckboxField slot="selection">
      <CheckboxButton className={styles['table__checkbox']}>
        {({ isSelected, isIndeterminate }) => (
          <span aria-hidden="true">{isIndeterminate ? '–' : isSelected ? '✓' : ''}</span>
        )}
      </CheckboxButton>
    </CheckboxField>
  );
}

/**
 * React Aria Table: grid keyboard navigation, `aria-sort`, row selection with checkboxes, row actions.
 * Sorting and paging are controlled (server-side; state in the URL).
 */
export function Table<T>({
  caption,
  columns,
  rows,
  getRowId,
  sort,
  onSortChange,
  selectionMode = 'none',
  selectedIds,
  onSelectionChange,
  onRowAction,
  isLoading,
  emptyState,
  testId,
}: TableProps<T>): ReactElement {
  const { messages } = useUiEnvironment();
  const items = rows.map((row) => ({ id: getRowId(row), row }));
  const onSelection = (keys: Selection): void => {
    onSelectionChange?.(keys === 'all' ? new Set(items.map((i) => i.id)) : new Set([...keys].map(String)));
  };
  return (
    <AriaTable
      aria-label={caption}
      className={styles.table}
      data-testid={testId}
      aria-busy={isLoading ? true : undefined}
      selectionMode={selectionMode}
      {...(selectionMode === 'none' ? {} : { selectionBehavior: 'toggle' as const })}
      {...(selectedIds ? { selectedKeys: new Set(selectedIds) } : {})}
      {...(onSelectionChange ? { onSelectionChange: onSelection } : {})}
      {...(sort ? { sortDescriptor: { column: sort.column, direction: sort.direction } } : {})}
      {...(onSortChange
        ? {
            onSortChange: (d) => {
              onSortChange({ column: String(d.column), direction: d.direction });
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
        {columns.map((column) => (
          <Column
            key={column.id}
            id={column.id}
            isRowHeader={column.isRowHeader ?? false}
            allowsSorting={column.isSortable ?? false}
            className={cx(styles['table__column'], column.align === 'end' && styles['table__column--end'])}
          >
            {({ allowsSorting, sortDirection }) => (
              <>
                {column.header}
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
        renderEmptyState={() => (
          <div className={styles['table__empty']}>
            {isLoading ? <Spinner label={messages.table.loading} /> : emptyState}
          </div>
        )}
      >
        {(item) => (
          <Row id={item.id} className={cx(styles['table__row'], onRowAction && styles['table__row--action'])}>
            {selectionMode === 'multiple' ? (
              <Cell className={styles['table__cell']}>
                <SelectionBox />
              </Cell>
            ) : null}
            {columns.map((column) => (
              <Cell
                key={column.id}
                className={cx(styles['table__cell'], column.align === 'end' && styles['table__cell--end'])}
              >
                {column.cell(item.row)}
              </Cell>
            ))}
          </Row>
        )}
      </TableBody>
    </AriaTable>
  );
}

/** Native `<dl>`. */
export function DescriptionList({ items, testId }: DescriptionListProps) {
  return (
    <dl className={styles['description-list']} data-testid={testId}>
      {items.map((item) => (
        <div key={item.term} style={{ display: 'contents' }}>
          <dt className={styles['description-list__term']}>{item.term}</dt>
          <dd>{item.description}</dd>
        </div>
      ))}
    </dl>
  );
}
