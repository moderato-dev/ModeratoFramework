import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  StatusBadge,
  EmptyState,
  Link,
  PageHeader,
  Pagination,
  Stack,
  Table,
  Text,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/catalog';
import { findPerformancesOnSale } from '../../queries.js';
import { catalogListRoute as route } from '../../routes.js';

export function CatalogListPage() {
  const { t } = useTranslation('catalog');
  const list = useListSearch(route);
  const { data } = useQuery({
    ...findPerformancesOnSale(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Model.PerformanceListItem>[] = [
    {
      id: 'title',
      header: t('column.title'),
      isRowHeader: true,
      cell: (p) => <Link to={`/catalog/${p.performanceId}`}>{p.title}</Link>,
    },
    {
      id: 'starts',
      header: t('column.starts'),
      cell: (p) => <Text>{t('starts', { when: new Date(p.startsAt) })}</Text>,
    },
    {
      id: 'state',
      header: t('column.state'),
      cell: (p) => <StatusBadge kind="active">{t(`state.${p.state}`)}</StatusBadge>,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      <Table
        {...list.table}
        caption={t('title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.performanceId}
        isLoading={list.isLoading(data)}
        emptyState={
          <EmptyState
            title={t('empty.title')}
            description={t('empty.description')}
            testId="nothing-on-sale"
          />
        }
      />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
