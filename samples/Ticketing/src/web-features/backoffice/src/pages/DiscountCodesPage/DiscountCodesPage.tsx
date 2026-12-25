import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  StatusBadge,
  Button,
  EmptyState,
  PageHeader,
  Pagination,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/reservations';
import { deactivateDiscountCode, reservationsQueries } from '@ticketing/api/reservations';
import { findDiscountCodes } from '../../queries.js';
import { discountCodesRoute as route } from '../../routes.js';
import { CreateDiscountCodeForm } from './CreateDiscountCodeForm.js';

type Item = Model.DiscountCodeListItem;

export function DiscountCodesPage() {
  const { t } = useTranslation('backoffice');
  const list = useListSearch(route);
  const { data } = useQuery({
    ...findDiscountCodes(list.query),
    placeholderData: keepPreviousData,
  });
  const deactivate = useApiMutation(
    (v: { discountCodeId: string }, init) => deactivateDiscountCode(v.discountCodeId, init),
    { invalidates: [reservationsQueries.all()] },
  );
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    { id: 'code', header: t('codes.column.code'), isRowHeader: true, cell: (c) => c.code },
    {
      id: 'percentage',
      header: t('codes.column.percentage'),
      cell: (c) => t('codes.percentage', { percentage: c.percentage }),
    },
    {
      id: 'performance',
      header: t('codes.column.performance'),
      cell: (c) => (c.performanceId ? c.performanceTitle : t('codes.everyPerformance')),
    },
    {
      id: 'redemptions',
      header: t('codes.column.redemptions'),
      cell: (c) => t('codes.redemptions', { used: c.redemptions, max: c.maxRedemptions }),
    },
    {
      id: 'validUntil',
      header: t('codes.column.validUntil'),
      cell: (c) => t('codes.validUntil', { when: new Date(c.validUntil) }),
    },
    {
      id: 'state',
      header: t('codes.column.state'),
      cell: (c) => (
        <StatusBadge kind={c.isActive ? 'active' : 'inactive'}>
          {c.isActive ? t('codes.active') : t('codes.inactive')}
        </StatusBadge>
      ),
    },
    {
      id: 'actions',
      header: '',
      cell: (c) =>
        c.isActive ? (
          <Button
            size="sm"
            variant="secondary"
            aria-label={t('codes.deactivate', { code: c.code })}
            testId={`deactivate-${c.code}`}
            onPress={() => {
              deactivate.mutate({ discountCodeId: c.discountCodeId });
            }}
          >
            {t('codes.deactivateShort')}
          </Button>
        ) : null,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('codes.title')} description={t('codes.description')} />
      <FormProblem error={deactivate.error} />
      <Table
        {...list.table}
        caption={t('codes.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(c) => c.discountCodeId}
        isLoading={list.isLoading(data)}
        emptyState={<EmptyState title={t('codes.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      <CreateDiscountCodeForm />
    </Stack>
  );
}
