import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Link, Spinner } from '@moderato-dev/ui-contracts';
import { useQuery } from '@tanstack/react-query';
import { getPaymentForOrderQuery } from '@ticketing/api/payments';
import { paymentPollInterval } from '../../lib/constants.js';

/** The payment step: preparing, the link to the PSP, or why it failed. */
export function PaymentStatus({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  // Until the outbox created the payment, the API answers 404: keep looking.
  const { data: payment } = useQuery({
    ...getPaymentForOrderQuery(orderId),
    refetchInterval: paymentPollInterval,
    throwOnError: false,
    retry: false,
  });
  if (payment?.state === 'Failed') {
    return <Alert tone="danger">{t('payment.failed', { reason: payment.failureReason ?? '' })}</Alert>;
  }
  if (payment?.redirectUrl) {
    return (
      <Link to={payment.redirectUrl} isExternal variant="standalone" testId="pay-link">
        {t('payment.pay')}
      </Link>
    );
  }
  return <Spinner label={t('payment.preparing')} />;
}
