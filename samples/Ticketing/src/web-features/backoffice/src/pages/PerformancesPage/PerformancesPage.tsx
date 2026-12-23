import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Badge,
  EmptyState,
  Link,
  PageHeader,
  Pagination,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/model';
import { findPerformances } from '../../queries.js';
import { performanceStateTone } from '../../lib/performanceStateTone.js';
import { performancesRoute as route } from '../../routes.js';
import { SchedulePerformanceForm } from './SchedulePerformanceForm.js';

type Item = Model.PerformanceListItem;

export function PerformancesPage() {
  const { t } = useTranslation('backoffice');
  const list = useListSearch(route);
  const { data, isPending } = useQuery({
    ...findPerformances(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    {
      id: 'title',
      header: t('performances.column.title'),
      isRowHeader: true,
      cell: (p) => <Link to={`/backoffice/performances/${p.performanceId}`}>{p.title}</Link>,
    },
    {
      id: 'starts',
      header: t('performances.column.starts'),
      cell: (p) => t('performance.starts', { when: new Date(p.startsAt) }),
    },
    {
      id: 'state',
      header: t('performances.column.state'),
      cell: (p) => (
        <Badge tone={performanceStateTone[p.state]} testId={`performance-status-${p.state}`}>
          {t(`state.${p.state}`)}
        </Badge>
      ),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('performances.title')} description={t('performances.description')} />
      <Table
        {...list.table}
        caption={t('performances.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.performanceId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('performances.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      <SchedulePerformanceForm />
    </Stack>
  );
}
