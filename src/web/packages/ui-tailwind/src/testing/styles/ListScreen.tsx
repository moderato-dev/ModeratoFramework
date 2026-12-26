import type { StatusKind, TableColumn } from '@moderato-dev/ui-contracts';
import {
  Alert,
  Button,
  PageHeader,
  Pagination,
  Stack,
  StatusBadge,
  Table,
} from '@moderato-dev/ui-contracts/components';

interface Performance {
  id: string;
  title: string;
  hall: string;
  startsAt: string;
  sold: number;
  status: StatusKind;
}

/* eslint-disable @typescript-eslint/no-magic-numbers -- sample rows for the style test */
const performances: Performance[] = [
  ['Hamlet', 'Main hall', '3 May, 20:00', 412, 'active'],
  ['The Magic Flute', 'Main hall', '5 May, 19:30', 688, 'done'],
  ['Jazz at noon', 'Studio', '6 May, 12:30', 57, 'draft'],
  ['Swan Lake', 'Main hall', '9 May, 20:00', 301, 'waiting'],
  ['Open mic', 'Foyer', '10 May, 21:00', 0, 'failed'],
  ['Requiem', 'Chapel', '12 May, 20:00', 140, 'inactive'],
].map(([title, hall, startsAt, sold, status]) => ({
  id: title,
  title,
  hall,
  startsAt,
  sold,
  status,
})) as Performance[];
/* eslint-enable @typescript-eslint/no-magic-numbers */

const columns: TableColumn<Performance>[] = [
  { id: 'title', header: 'Title', cell: (row) => row.title, isRowHeader: true, isSortable: true },
  { id: 'hall', header: 'Hall', cell: (row) => row.hall },
  { id: 'startsAt', header: 'Starts', cell: (row) => row.startsAt, isSortable: true },
  { id: 'sold', header: 'Sold', cell: (row) => row.sold, align: 'end' },
  {
    id: 'status',
    header: 'Status',
    cell: (row) => <StatusBadge kind={row.status}>{row.status}</StatusBadge>,
  },
];

const nothing = () => undefined;

/** A list as in the back office: message, table with statuses and a selected row, pages. */
export function ListScreen() {
  return (
    <Stack gap="lg">
      <PageHeader
        title="Performances"
        description="Everything that is on sale, or will be."
        actions={
          <>
            <Button>Export</Button>
            <Button variant="primary">Schedule performance</Button>
          </>
        }
      />
      <Alert tone="info" title="Sale opens on Monday">
        Two performances have no price list yet.
      </Alert>
      <Table
        caption="Performances"
        columns={columns}
        rows={performances}
        getRowId={(row) => row.id}
        sort={{ column: 'startsAt', direction: 'ascending' }}
        onSortChange={nothing}
        selectionMode="multiple"
        selectedIds={new Set(['Swan Lake'])}
        onSelectionChange={nothing}
      />
      <Pagination page={2} pageSize={6} totalItems={27} totalPages={5} onPageChange={nothing} />
    </Stack>
  );
}
