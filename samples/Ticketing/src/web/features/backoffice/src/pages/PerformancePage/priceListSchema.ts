import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

export const priceMax = 10_000; // euros; PerformanceConstants.MaxPriceInCents

export const priceListSchema = (t: Translation<'backoffice'>['t']) => {
  const price = t('prices.priceInvalid');
  return z.object({
    prices: z.array(
      z.nullable(z.number(price).check(z.minimum(0, price), z.maximum(priceMax, price))),
    ),
  });
};
