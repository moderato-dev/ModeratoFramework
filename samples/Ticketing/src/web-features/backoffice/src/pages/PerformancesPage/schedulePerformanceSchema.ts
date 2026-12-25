import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

const titleMaxLength = 128;

export const schedulePerformanceSchema = (t: Translation<'backoffice'>['t']) => {
  const moment = z
    .string(t('performance.momentRequired'))
    .check(z.minLength(1, t('performance.momentRequired')));
  return z
    .object({
      hallId: z
        .string(t('performance.hallRequired'))
        .check(z.minLength(1, t('performance.hallRequired'))),
      title: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('performance.titleRequired')),
          z.maxLength(titleMaxLength, t('form.tooLong', { max: titleMaxLength })),
        ),
      startsAt: moment,
      endsAt: moment,
    })
    .check(
      z.refine((p) => p.endsAt > p.startsAt, {
        error: t('performance.endBeforeStart'),
        path: ['endsAt'],
      }),
    );
};
