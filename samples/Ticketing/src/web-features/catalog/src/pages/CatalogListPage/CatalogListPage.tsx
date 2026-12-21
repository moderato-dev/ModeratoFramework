import { useTranslation } from '@moderato-dev/i18n';
import {
  Badge,
  EmptyState,
  Link,
  PageHeader,
  Stack,
  Table,
  Text,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { useQuery } from '@tanstack/react-query';
import { findPerformances } from '../../queries.js';

export function CatalogListPage() {
  const { t } = useTranslation('catalog');
  const { data, isPending } = useQuery({
    ...findPerformances,
    select: (page) => page.items.filter((p) => p.state === 'OnSale'),
  });
  const rows = data ?? [];
  const columns: TableColumn<(typeof rows)[number]>[] = [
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
      cell: (p) => <Badge tone="success">{t(`state.${p.state}`)}</Badge>,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      <Table
        caption={t('title')}
        columns={columns}
        rows={rows}
        getRowId={(p) => p.performanceId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('empty.title')} description={t('empty.description')} />}
      />
    </Stack>
  );
}
