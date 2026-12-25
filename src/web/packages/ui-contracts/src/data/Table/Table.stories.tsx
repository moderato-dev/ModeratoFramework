import type { TableColumn, TableProps, TableSort } from '../../index.js';
import { EmptyState, Select, StatusBadge, Table, TextField } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { fn } from 'storybook/test';

const meta = { title: 'Data/Table' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

interface Account {
  id: string;
  name: string;
  iban: string;
  balance: number;
  status: 'open' | 'closed';
}

const accounts: Account[] = [
  { id: 'a1', name: 'Daily', iban: 'BE68 5390 0754 7034', balance: 1250.5, status: 'open' },
  { id: 'a2', name: 'Savings', iban: 'BE71 0961 2345 6769', balance: 18000, status: 'open' },
  { id: 'a3', name: 'Old account', iban: 'BE43 0689 9999 9501', balance: 0, status: 'closed' },
];

const money = new Intl.NumberFormat('en', { style: 'currency', currency: 'EUR' });
const columns: TableColumn<Account>[] = [
  { id: 'name', header: 'Name', cell: (a) => a.name, isRowHeader: true, isSortable: true },
  { id: 'iban', header: 'IBAN', cell: (a) => a.iban },
  {
    id: 'balance',
    header: 'Balance',
    cell: (a) => money.format(a.balance),
    align: 'end',
    isSortable: true,
  },
  {
    id: 'status',
    header: 'Status',
    cell: (a) => (
      <StatusBadge kind={a.status === 'open' ? 'active' : 'inactive'}>{a.status}</StatusBadge>
    ),
  },
];

export const Basic: Story = {
  render: () => (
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
  ),
};

function SortableTable(props: Pick<TableProps<Account>, 'selectionMode' | 'onRowAction'>) {
  const [sort, setSort] = useState<TableSort>({ column: 'name', direction: 'ascending' });
  const [selectedIds, setSelectedIds] = useState<ReadonlySet<string>>(new Set());
  const rows = [...accounts].sort((a, b) => {
    const order = sort.column === 'balance' ? a.balance - b.balance : a.name.localeCompare(b.name);
    return sort.direction === 'ascending' ? order : -order;
  });
  return (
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
  );
}

export const Sortable: Story = { render: () => <SortableTable onRowAction={fn()} /> };
export const WithSelection: Story = { render: () => <SortableTable selectionMode="multiple" /> };
export const Phone: Story = {
  render: () => (
    <div style={{ width: '20rem' }}>
      <SortableTable selectionMode="multiple" />
    </div>
  ),
};
export const Loading: Story = {
  render: () => (
    <Table caption="Accounts" columns={columns} rows={[]} getRowId={(a) => a.id} isLoading />
  ),
};
export const Empty: Story = {
  render: () => (
    <Table
      caption="Accounts"
      columns={columns}
      rows={[]}
      getRowId={(a) => a.id}
      emptyState={<EmptyState title="No accounts yet" description="Open your first account." />}
    />
  ),
};

const statuses = [
  { value: 'open', label: 'Open' },
  { value: 'closed', label: 'Closed' },
];

function FilteredTable({ initialName = '' }: { initialName?: string }) {
  const [name, setName] = useState(initialName);
  const [status, setStatus] = useState<string | null>(null);
  const rows = accounts.filter(
    (a) => a.name.toLowerCase().includes(name.toLowerCase()) && (!status || a.status === status),
  );
  const isFiltered = name !== '' || status !== null;
  return (
    <Table
      caption="Accounts"
      columns={columns}
      rows={rows}
      getRowId={(a) => a.id}
      filters={
        <>
          <TextField name="name" type="search" label="Name" value={name} onChange={setName} />
          <Select
            name="status"
            label="Status"
            placeholder="All"
            options={statuses}
            value={status}
            onChange={setStatus}
          />
        </>
      }
      onClearFilters={
        isFiltered
          ? () => {
              setName('');
              setStatus(null);
            }
          : undefined
      }
      emptyState={<EmptyState title="No accounts yet" />}
    />
  );
}

export const WithFilters: Story = { render: () => <FilteredTable /> };
export const FiltersActive: Story = { render: () => <FilteredTable initialName="sav" /> };
export const NothingMatches: Story = { render: () => <FilteredTable initialName="pension" /> };
