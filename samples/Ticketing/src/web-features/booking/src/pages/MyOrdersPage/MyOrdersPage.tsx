import { useFormat, useTranslation } from '@moderato-dev/i18n';
import { useAuth, useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  StatusBadge,
  EmptyState,
  Link,
  PageHeader,
  Pagination,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { findMyOrders } from '../../queries.js';
import type * as Model from '@ticketing/api/reservations';
import { currency } from '@ticketing/shared';
import { orderStateKind } from '../../lib/orderStateKind.js';
import { myOrdersRoute as route } from '../../routes.js';

type Item = Model.OrderListItem;

export function MyOrdersPage() {
  const { t } = useTranslation('booking');
  const { money } = useFormat();
  const { user } = useAuth();
  const list = useListSearch(route);
  // The list endpoint answers for the whole tenant: the buyer asks for their own customer id.
  const { data } = useQuery({
    ...findMyOrders(user.id, list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    {
      id: 'order',
      header: t('orders.column.order'),
      isRowHeader: true,
      cell: (o) => (
        <Link to={`/booking/orders/${o.orderId}`} testId={`order-${o.orderId}`}>
          {t('orders.link', { amount: money(o.totalInCents, currency), tickets: o.tickets })}
        </Link>
      ),
    },
    {
      id: 'performance',
      header: t('orders.column.performance'),
      cell: (o) => o.performanceTitle,
    },
    {
      id: 'placed',
      header: t('orders.column.placed'),
      cell: (o) => t('orders.placed', { when: new Date(o.placedAt) }),
    },
    {
      id: 'state',
      header: t('orders.column.state'),
      cell: (o) => (
        <StatusBadge kind={orderStateKind[o.state]}>{t(`state.${o.state}`)}</StatusBadge>
      ),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('orders.title')} description={t('orders.description')} />
      <Table
        {...list.table}
        caption={t('orders.caption')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(o) => o.orderId}
        isLoading={list.isLoading(data)}
        emptyState={
          <EmptyState
            title={t('orders.empty.title')}
            description={t('orders.empty.description')}
            testId="no-orders"
          />
        }
      />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
