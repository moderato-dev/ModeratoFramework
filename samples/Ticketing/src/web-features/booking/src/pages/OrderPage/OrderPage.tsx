import { pollWhile } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { useRouteParams } from '@moderato-dev/shell';
import { StatusBadge, PageHeader, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useSuspenseQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/reservations';
import { getOrderQuery } from '@ticketing/api/reservations';
import { orderPollInterval } from '../../lib/constants.js';
import { orderStateKind } from '../../lib/orderStateKind.js';
import { orderRoute as route } from '../../routes.js';
import { AppliedDiscountSection } from './AppliedDiscountSection.js';
import { BuyerForm } from './BuyerForm.js';
import { CancelOrderDialog } from './CancelOrderDialog.js';
import { DiscountCodeForm } from './DiscountCodeForm.js';
import { OrderLinesTable } from './OrderLinesTable.js';
import { OrderPriceSection } from './OrderPriceSection.js';
import { OrderStatusAlert } from './OrderStatusAlert.js';
import { PaymentStatus } from './PaymentStatus.js';

const awaitingPayment = (order: Model.OrderResponse | undefined) =>
  order?.state === 'AwaitingPayment';

export function OrderPage() {
  const { t } = useTranslation('booking');
  const { orderId } = useRouteParams(route);
  const { data: order } = useSuspenseQuery({
    ...getOrderQuery(orderId),
    refetchInterval: pollWhile(awaitingPayment, orderPollInterval),
  });

  return (
    <Stack gap="lg">
      <PageHeader
        title={t('order.title')}
        actions={
          <StatusBadge kind={orderStateKind[order.state]} testId={`order-status-${order.state}`}>
            {t(`state.${order.state}`)}
          </StatusBadge>
        }
      />
      <OrderStatusAlert order={order} />
      <OrderLinesTable order={order} />
      <OrderPriceSection order={order} />
      {order.state === 'Pending' ? (
        <Stack gap="lg">
          {order.discount?.kind === 'Group' ? (
            <Text testId="group-discount">
              {t('group.applied', { percentage: order.discount.percentage })}
            </Text>
          ) : null}
          {order.discount?.kind === 'Code' ? (
            <AppliedDiscountSection orderId={order.orderId} discount={order.discount} />
          ) : (
            <DiscountCodeForm orderId={order.orderId} />
          )}
          <BuyerForm orderId={order.orderId} />
          <CancelOrderDialog orderId={order.orderId} />
        </Stack>
      ) : null}
      {order.state === 'AwaitingPayment' ? <PaymentStatus orderId={order.orderId} /> : null}
    </Stack>
  );
}
