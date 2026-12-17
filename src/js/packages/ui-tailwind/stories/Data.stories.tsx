import {
  Badge,
  DescriptionList,
  EmptyState,
  Table,
  type TableColumn,
  type TableSort,
} from '@moderato-dev/ui-contracts';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { fn } from 'storybook/test';

const meta = { title: 'Data' } satisfies Meta;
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
  { id: 'balance', header: 'Balance', cell: (a) => money.format(a.balance), align: 'end', isSortable: true },
  {
    id: 'status',
    header: 'Status',
    cell: (a) => <Badge tone={a.status === 'open' ? 'success' : 'neutral'}>{a.status}</Badge>,
  },
];

function SortableTable({ selection }: { selection?: boolean }) {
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
      {...(selection
        ? { selectionMode: 'multiple' as const, selectedIds, onSelectionChange: setSelectedIds }
        : { onRowAction: fn() })}
    />
  );
}

export const Sortable: Story = { render: () => <SortableTable /> };
export const WithSelection: Story = { render: () => <SortableTable selection /> };
export const Loading: Story = {
  render: () => <Table caption="Accounts" columns={columns} rows={[]} getRowId={(a) => a.id} isLoading />,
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

export const DescriptionListStory: Story = {
  name: 'DescriptionList',
  render: () => (
    <DescriptionList
      items={[
        { term: 'IBAN', description: 'BE68 5390 0754 7034' },
        { term: 'Holder', description: 'Ada Lovelace' },
        { term: 'Status', description: <Badge tone="success">open</Badge> },
      ]}
    />
  ),
};
