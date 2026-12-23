import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

const titleMaxLength = 128;
const timeLength = 5; // hh:mm
const timePattern = /^([01]\d|2[0-3]):[0-5]\d$/;

export const schedulePerformanceSchema = (t: Translation<'backoffice'>['t']) => {
  const time = z
    .string()
    .check(
      z.trim(),
      z.minLength(1, t('performance.timeRequired')),
      z.maxLength(timeLength, t('performance.timeInvalid')),
      z.regex(timePattern, t('performance.timeInvalid')),
    );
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
      date: z
        .string(t('performance.dateRequired'))
        .check(z.minLength(1, t('performance.dateRequired'))),
      startTime: time,
      endTime: time,
    })
    .check(
      z.refine((p) => p.endTime > p.startTime, {
        error: t('performance.endBeforeStart'),
        path: ['endTime'],
      }),
    );
};
