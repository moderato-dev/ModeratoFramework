import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  EmptyState,
  PageHeader,
  Pagination,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/model';
import { listHalls } from '../../queries.js';
import { hallsRoute as route } from '../../routes.js';
import { CreateHallForm } from './CreateHallForm.js';

type Hall = Model.HallListItem;

export function HallsPage() {
  const { t } = useTranslation('backoffice');
  const list = useListSearch(route);
  const { data, isPending } = useQuery({
    ...listHalls(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Hall>[] = [
    { id: 'name', header: t('halls.column.name'), isRowHeader: true, cell: (h) => h.name },
    {
      id: 'capacity',
      header: t('halls.column.capacity'),
      align: 'end',
      cell: (h) => String(h.capacity),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('halls.title')} description={t('halls.description')} />
      <Table
        {...list.table}
        caption={t('halls.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(h) => h.hallId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('halls.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      <CreateHallForm />
    </Stack>
  );
}
