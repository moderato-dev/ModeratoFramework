import { Table, type TableColumn } from '@moderato-dev/ui-contracts';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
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
});
