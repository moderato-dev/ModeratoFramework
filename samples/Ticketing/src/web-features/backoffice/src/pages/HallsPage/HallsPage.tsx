import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch, useSidePanel } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  EmptyState,
  PageHeader,
  Pagination,
  Stack,
  Table,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/catalog';
import { listHalls } from '../../queries.js';
import { hallsRoute as route } from '../../routes.js';
import { CreateHallForm } from './CreateHallForm.js';
import { HallPanel } from './HallPanel.js';

type Hall = Model.HallListItem;

export function HallsPage() {
  const { t } = useTranslation('backoffice');
  const list = useListSearch(route);
  const hall = useSidePanel('hall');
  const { data } = useQuery({
    ...listHalls(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Hall>[] = [
    {
      id: 'Name',
      header: t('halls.column.name'),
      isRowHeader: true,
      isSortable: true,
      cell: (h) => h.name,
    },
    {
      id: 'Capacity',
      header: t('halls.column.capacity'),
      align: 'end',
      isSortable: true,
      cell: (h) => String(h.capacity),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('halls.title')} description={t('halls.description')} />
      <HallPanel
        hall={hall}
        main={
          <Table
            {...list.table}
            caption={t('halls.title')}
            columns={columns}
            rows={data?.items ?? []}
            getRowId={(h) => h.hallId}
            onRowAction={hall.open}
            testId="halls"
            filters={
              <TextField
                name="q"
                type="search"
                label={t('halls.search')}
                value={list.filters.q}
                onChange={(q) => {
                  list.setFilters({ q });
                }}
                testId="halls-search"
              />
            }
            isLoading={list.isLoading(data)}
            emptyState={<EmptyState title={t('halls.empty')} />}
          />
        }
      />
      {pages ? <Pagination {...pages} /> : null}
      <CreateHallForm />
    </Stack>
  );
}
