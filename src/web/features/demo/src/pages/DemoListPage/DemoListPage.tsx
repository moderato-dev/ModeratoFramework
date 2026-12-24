import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Link,
  PageHeader,
  Pagination,
  Stack,
  Table,
  Text,
  TextField,
  EmptyState,
} from '@moderato-dev/ui-contracts/components';
import { useListSearch } from '@moderato-dev/shell';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { listDemo } from '../../api/index.js';
import { demoListRoute as route } from '../../routes.js';

interface Item {
  id: string;
  name: string;
}

export function DemoListPage() {
  const { t } = useTranslation('demo');
  const list = useListSearch(route);
  const { data } = useQuery({
    ...listDemo(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    {
      id: 'name',
      header: t('column.name'),
      isRowHeader: true,
      cell: (item) => (
        <Link to={`/demo/${item.id}`} testId={`demo-${item.id}`}>
          {item.name}
        </Link>
      ),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      {data ? (
        <Text tone="muted" testId="item-count">
          {t('count', { count: data.totalItems })}
        </Text>
      ) : null}
      <Table
        {...list.table}
        caption={t('title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(item) => item.id}
        filters={
          <TextField
            name="q"
            type="search"
            testId="demo-search"
            label={t('search')}
            value={list.filters.q}
            onChange={(q) => {
              list.setFilters({ q });
            }}
          />
        }
        isLoading={list.isLoading(data)}
        emptyState={<EmptyState title={t('empty.title')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
