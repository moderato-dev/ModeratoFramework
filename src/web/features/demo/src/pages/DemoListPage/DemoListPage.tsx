import { useTranslation } from '@moderato-dev/i18n';
import {
  Link,
  PageHeader,
  Pagination,
  Stack,
  Table,
  Text,
  TextField,
  EmptyState,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { useRouteSearch } from '@moderato-dev/shell';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { listDemo } from '../../api/index.js';
import { demoListRoute as route } from '../../routes.js';

interface Item {
  id: string;
  name: string;
}

export function DemoListPage() {
  const { t } = useTranslation('demo');
  const search = useRouteSearch(route);
  const navigate = useNavigate();
  const { data, isPending } = useQuery({ ...listDemo(search), placeholderData: keepPreviousData });
  const columns: TableColumn<Item>[] = [
    {
      id: 'name',
      header: t('column.name'),
      isRowHeader: true,
      cell: (item) => <Link to={`/demo/${item.id}`}>{item.name}</Link>,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      <TextField
        name="q"
        type="search"
        label={t('search')}
        value={search.q}
        onChange={(q) => void navigate({ to: route.fullPath, search: { ...search, q, page: 1 } })}
      />
      {data ? <Text tone="muted">{t('count', { count: data.totalItems })}</Text> : null}
      <Table
        caption={t('title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(item) => item.id}
        isLoading={isPending}
        emptyState={<EmptyState title={t('empty.title')} />}
      />
      {data && data.totalPages > 1 ? (
        <Pagination
          page={data.page}
          pageSize={data.pageSize}
          totalItems={data.totalItems}
          totalPages={data.totalPages}
          onPageChange={(page) =>
            void navigate({ to: route.fullPath, search: { ...search, page } })
          }
        />
      ) : null}
    </Stack>
  );
}
