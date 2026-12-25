import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Table, TextField } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

interface Account {
  id: string;
  name: string;
  balance: number;
}

const rows: Account[] = [
  { id: 'a1', name: 'Daily', balance: 10 },
  { id: 'a2', name: 'Savings', balance: 20 },
];

const columns: TableColumn<Account>[] = [
  { id: 'name', header: 'Name', cell: (a) => a.name, isRowHeader: true, isSortable: true },
  { id: 'balance', header: 'Balance', cell: (a) => String(a.balance), align: 'end' },
];

describe('Table', () => {
  it('is a grid named by its caption with a row header per row', () => {
    renderUi(<Table caption="Accounts" columns={columns} rows={rows} getRowId={(a) => a.id} />);
    const table = screen.getByRole('grid', { name: 'Accounts' });
    expect(
      within(table)
        .getAllByRole('rowheader')
        .map((c) => c.textContent),
    ).toEqual(['Daily', 'Savings']);
  });

  it('shows a column and checkboxes that come after the rows, once a right is known', async () => {
    function Accounts() {
      const [canClose, setCanClose] = useState(false);
      return (
        <>
          <button
            data-testid="right"
            onClick={() => {
              setCanClose(true);
            }}
          />
          <Table
            caption="Accounts"
            columns={
              canClose
                ? [...columns, { id: 'action', header: 'Action', cell: () => 'Close' }]
                : columns
            }
            rows={rows}
            getRowId={(a) => a.id}
            selectionMode={canClose ? 'multiple' : 'none'}
          />
        </>
      );
    }
    renderUi(<Accounts />);

    await userEvent.click(screen.getByTestId('right'));

    expect(screen.getAllByRole('row')[1]).toHaveTextContent('Daily10Close');
    expect(screen.getAllByRole('checkbox')).toHaveLength(3);
  });

  it('renders a row whose id is the same as the id of a column', () => {
    renderUi(
      <Table
        caption="Accounts"
        columns={columns}
        rows={[{ id: 'name', name: 'Daily', balance: 10 }]}
        getRowId={(a) => a.id}
      />,
    );
    expect(screen.getByRole('rowheader')).toHaveTextContent('Daily');
  });

  it('exposes the sort order and asks for the other direction', async () => {
    const onSortChange = vi.fn();
    renderUi(
      <Table
        caption="Accounts"
        columns={columns}
        rows={rows}
        getRowId={(a) => a.id}
        sort={{ column: 'name', direction: 'ascending' }}
        onSortChange={onSortChange}
      />,
    );
    const header = screen.getByRole('columnheader', { name: /Name/ });
    expect(header).toHaveAttribute('aria-sort', 'ascending');
    await userEvent.click(header);
    expect(onSortChange).toHaveBeenCalledWith({ column: 'name', direction: 'descending' });
  });

  it('sorts on the server: keeps the row order and shows a descending sort', () => {
    renderUi(
      <Table
        caption="Accounts"
        columns={columns}
        rows={rows}
        getRowId={(a) => a.id}
        sort={{ column: 'name', direction: 'descending' }}
        onSortChange={vi.fn()}
      />,
    );
    expect(screen.getByRole('columnheader', { name: /Name/ })).toHaveAttribute(
      'aria-sort',
      'descending',
    );
    expect(screen.getAllByRole('rowheader').map((c) => c.textContent)).toEqual([
      'Daily',
      'Savings',
    ]);
  });

  it('asks for an ascending sort on a column not sorted yet, and ignores a column that cannot sort', async () => {
    const onSortChange = vi.fn();
    renderUi(
      <Table
        caption="Accounts"
        columns={[
          ...columns.slice(0, 1),
          { ...columns[1]!, id: 'type', header: 'Type' },
          { id: 'opened', header: 'Opened', cell: () => '2026', isSortable: true },
        ]}
        rows={rows}
        getRowId={(a) => a.id}
        sort={{ column: 'name', direction: 'ascending' }}
        onSortChange={onSortChange}
      />,
    );
    await userEvent.click(screen.getByRole('columnheader', { name: 'Type' }));
    expect(onSortChange).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole('columnheader', { name: 'Opened' }));
    expect(onSortChange).toHaveBeenCalledWith({ column: 'opened', direction: 'ascending' });
  });

  it('reports a row action', async () => {
    const onRowAction = vi.fn();
    renderUi(
      <Table
        caption="Accounts"
        columns={columns}
        rows={rows}
        getRowId={(a) => a.id}
        onRowAction={onRowAction}
      />,
    );
    await userEvent.click(screen.getByRole('rowheader', { name: 'Savings' }));
    expect(onRowAction).toHaveBeenCalledWith('a2');
  });

  it('selects rows with checkboxes', async () => {
    const onSelectionChange = vi.fn();
    renderUi(
      <Table
        caption="Accounts"
        columns={columns}
        rows={rows}
        getRowId={(a) => a.id}
        selectionMode="multiple"
        selectedIds={new Set()}
        onSelectionChange={onSelectionChange}
      />,
    );
    const savings = screen.getByRole('row', { name: /Savings/ });
    await userEvent.click(within(savings).getByRole('checkbox'));
    expect(onSelectionChange).toHaveBeenCalledWith(new Set(['a2']));
  });

  it('shows the empty state, or a spinner while loading', () => {
    const { rerender } = renderUi(
      <Table
        caption="Accounts"
        columns={columns}
        rows={[]}
        getRowId={(a) => a.id}
        emptyState="No accounts"
      />,
    );
    expect(screen.getByText('No accounts')).toBeInTheDocument();
    rerender(<></>);
    renderUi(
      <Table
        caption="Loading accounts"
        columns={columns}
        rows={[]}
        getRowId={(a) => a.id}
        isLoading
      />,
    );
    expect(screen.getByRole('status')).toHaveTextContent('Loading…');
  });

  describe('with filters', () => {
    function FilteredAccounts({ onClear }: { onClear?: () => void }) {
      const [name, setName] = useState('x');
      return (
        <Table
          caption="Accounts"
          columns={columns}
          rows={name === '' ? rows : []}
          getRowId={(a) => a.id}
          filters={<TextField name="name" label="Name" value={name} onChange={setName} />}
          onClearFilters={
            name === ''
              ? undefined
              : () => {
                  setName('');
                  onClear?.();
                }
          }
          emptyState="No accounts yet"
          testId="accounts"
        />
      );
    }

    it('shows them in a named group before the grid', () => {
      renderUi(<FilteredAccounts />);
      const group = screen.getByRole('group', { name: 'Filters' });
      expect(within(group).getByRole('textbox', { name: 'Name' })).toBeInTheDocument();
      expect(
        group.compareDocumentPosition(screen.getByRole('grid')) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
    });

    it('says that nothing matches instead of that the list is empty', () => {
      renderUi(<FilteredAccounts />);
      expect(screen.getByRole('grid')).toHaveTextContent('Nothing matches these filters.');
      expect(screen.queryByText('No accounts yet')).not.toBeInTheDocument();
    });

    it('clears them with the keyboard and moves the focus to the first field', async () => {
      const onClear = vi.fn();
      renderUi(<FilteredAccounts onClear={onClear} />);
      await userEvent.tab();
      await userEvent.tab();
      expect(screen.getByTestId('accounts-clear-filters')).toHaveFocus();
      await userEvent.keyboard('{Enter}');
      expect(onClear).toHaveBeenCalledOnce();
      expect(screen.getAllByRole('rowheader')).toHaveLength(2);
      expect(screen.queryByTestId('accounts-clear-filters')).not.toBeInTheDocument();
      expect(screen.getByRole('textbox', { name: 'Name' })).toHaveFocus();
    });
  });
});
