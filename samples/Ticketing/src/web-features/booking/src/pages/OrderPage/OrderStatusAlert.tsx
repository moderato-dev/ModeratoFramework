import { useTranslation } from '@moderato-dev/i18n';
import { Alert } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';

/** What the order's state means for the buyer: hold time, paid, cancelled… */
export function OrderStatusAlert({ order }: { order: Model.OrderResponse }) {
  const { t } = useTranslation('booking');
  switch (order.state) {
    case 'Paid':
    case 'Refunded':
      return (
        <Alert tone="success" title={t(`status.${order.state}.title`)}>
          {t(`status.${order.state}.body`)}
        </Alert>
      );
    case 'Cancelled':
    case 'Expired':
      return (
        <Alert tone="warning" title={t(`status.${order.state}.title`)}>
          {t(`status.${order.state}.body`)}
        </Alert>
      );
    case 'AwaitingPayment':
      return <Alert tone="info" title={t('status.AwaitingPayment.title')}>{null}</Alert>;
    case 'Pending':
      return (
        <Alert tone="info" title={t('order.holdTitle')}>
          {t('order.holdUntil', { when: new Date(order.expiresAt) })}
        </Alert>
      );
  }
}
