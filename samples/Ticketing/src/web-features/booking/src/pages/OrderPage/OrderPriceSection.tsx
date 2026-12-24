import { useFormat, useTranslation } from '@moderato-dev/i18n';
import { DescriptionList, Text } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/reservations';

export function OrderPriceSection({ order }: { order: Model.OrderResponse }) {
  const { t } = useTranslation('booking');
  const { money } = useFormat();
  const amount = (cents: number) => money(cents, order.currency);
  const { discount } = order;
  const discountItem = discount
    ? {
        term:
          discount.kind === 'Group'
            ? t('order.groupDiscount', { percentage: discount.percentage })
            : t('order.discount', { code: discount.code ?? '' }),
        description: t('order.discountAmount', { amount: amount(discount.amountInCents) }),
      }
    : undefined;

  return (
    <DescriptionList
      testId="order-prices"
      items={[
        { term: t('order.priceLevel'), description: t(`priceLevel.${order.priceLevel}`) },
        { term: t('order.subtotal'), description: amount(order.subtotalInCents) },
        ...(discountItem ? [discountItem] : []),
        {
          term: t('order.total'),
          description: <Text weight="bold">{amount(order.totalInCents)}</Text>,
        },
      ]}
    />
  );
}
