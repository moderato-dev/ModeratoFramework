import { useTranslation } from '@moderato-dev/i18n';
import { Alert } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/reservations';

export function OrderStatusAlert({ order }: { order: Model.OrderResponse }) {
  const { t } = useTranslation('booking');
  switch (order.state) {
    case 'Paid':
    case 'Refunded':
      return (
        <Alert tone="success" testId="order-alert" title={t(`status.${order.state}.title`)}>
          {t(`status.${order.state}.body`)}
        </Alert>
      );
    case 'Cancelled':
    case 'Expired':
      return (
        <Alert tone="warning" testId="order-alert" title={t(`status.${order.state}.title`)}>
          {t(`status.${order.state}.body`)}
        </Alert>
      );
    case 'AwaitingPayment':
      return (
        <Alert tone="info" testId="order-alert" title={t('status.AwaitingPayment.title')}>
          {null}
        </Alert>
      );
    case 'Pending':
      return (
        <Alert tone="info" testId="order-alert" title={t('order.holdTitle')}>
          {t('order.holdUntil', { when: new Date(order.expiresAt) })}
        </Alert>
      );
  }
}
