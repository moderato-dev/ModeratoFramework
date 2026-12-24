import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  StatusBadge,
  EmptyState,
  Link,
  PageHeader,
  Pagination,
  Select,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import * as Model from '@ticketing/api/catalog';
import { findPerformances } from '../../queries.js';
import { performanceStateKind } from '../../lib/performanceStateKind.js';
import { performancesRoute as route } from '../../routes.js';
import { SchedulePerformanceForm } from './SchedulePerformanceForm.js';

type Item = Model.PerformanceListItem;

export function PerformancesPage() {
  const { t } = useTranslation('backoffice');
  const list = useListSearch(route);
  const { data } = useQuery({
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
        <StatusBadge kind={performanceStateKind[p.state]} testId={`performance-status-${p.state}`}>
          {t(`state.${p.state}`)}
        </StatusBadge>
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
        testId="performances"
        filters={
          <Select
            name="state"
            label={t('performances.column.state')}
            placeholder={t('performances.filter.all')}
            options={Object.values(Model.PerformanceState).map((state) => ({
              value: state,
              label: t(`state.${state}`),
            }))}
            value={list.filters.state ?? null}
            onChange={(state) => {
              list.setFilters({
                state: state ?? undefined,
              });
            }}
            testId="performances-state"
          />
        }
        isLoading={list.isLoading(data)}
        emptyState={<EmptyState title={t('performances.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      <SchedulePerformanceForm />
    </Stack>
  );
}
