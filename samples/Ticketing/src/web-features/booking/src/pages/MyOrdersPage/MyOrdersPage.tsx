import { useFormat, useTranslation } from '@moderato-dev/i18n';
import { useAuth, useRouteSearch } from '@moderato-dev/shell';
import {
  Badge,
  EmptyState,
  Link,
  PageHeader,
  Pagination,
  Stack,
  Table,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { findMyOrders } from '../../queries.js';
import type * as Model from '@ticketing/api/model';
import { currency } from '../../lib/constants.js';
import { orderStateTone } from '../../lib/orderStateTone.js';
import { myOrdersRoute as route } from '../../routes.js';

type Item = Model.OrderListItem;

export function MyOrdersPage() {
  const { t } = useTranslation('booking');
  const { money } = useFormat();
  const { user } = useAuth();
  const { page } = useRouteSearch(route);
  const navigate = useNavigate();
  // The list endpoint answers for the whole tenant: the buyer asks for their own customer id.
  const { data, isPending } = useQuery({
    ...findMyOrders(user.id, page),
    placeholderData: keepPreviousData,
  });
  const columns: TableColumn<Item>[] = [
    {
      id: 'order',
      header: t('orders.column.order'),
      isRowHeader: true,
      cell: (o) => (
        <Link to={`/booking/orders/${o.orderId}`}>
          {t('orders.link', { amount: money(o.totalInCents, currency), tickets: o.tickets })}
        </Link>
      ),
    },
    {
      id: 'placed',
      header: t('orders.column.placed'),
      cell: (o) => t('orders.placed', { when: new Date(o.placedAt) }),
    },
    {
      id: 'state',
      header: t('orders.column.state'),
      cell: (o) => <Badge tone={orderStateTone[o.state]}>{t(`state.${o.state}`)}</Badge>,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('orders.title')} description={t('orders.description')} />
      <Table
        caption={t('orders.caption')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(o) => o.orderId}
        isLoading={isPending}
        emptyState={
          <EmptyState title={t('orders.empty.title')} description={t('orders.empty.description')} />
        }
      />
      {data && data.totalPages !== undefined && data.totalPages > 1 ? (
        <Pagination
          page={data.page}
          pageSize={data.pageSize}
          totalItems={data.totalItems}
          totalPages={data.totalPages}
          onPageChange={(next) => void navigate({ to: route.fullPath, search: { page: next } })}
        />
      ) : null}
    </Stack>
  );
}
