import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';
import { discountCodeMaxLength, discountCodePattern } from '@ticketing/shared';

export const percentageMax = 100;

export const createCodeSchema = (t: Translation<'backoffice'>['t']) => {
  const date = z.string(t('code.dateRequired')).check(z.minLength(1, t('code.dateRequired')));
  const percentage = t('code.percentageRequired');
  return z
    .object({
      code: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('code.codeRequired')),
          z.maxLength(discountCodeMaxLength, t('form.tooLong', { max: discountCodeMaxLength })),
          z.regex(discountCodePattern, t('code.codeInvalid')),
        ),
      percentage: z
        .number(percentage)
        .check(z.int(percentage), z.minimum(1, percentage), z.maximum(percentageMax, percentage)),
      performanceId: z.nullable(z.string()),
      validFrom: date,
      validUntil: date,
      maxRedemptions: z
        .number(t('code.maxRequired'))
        .check(z.int(t('code.maxRequired')), z.minimum(1, t('code.maxRequired'))),
    })
    .check(
      z.refine((code) => code.validUntil >= code.validFrom, {
        error: t('code.untilBeforeFrom'),
        path: ['validUntil'],
      }),
    );
};
