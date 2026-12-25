import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

export const orderSettingsSchema = (t: Translation<'backoffice'>['t'], highest: number) => {
  const seats = t('settings.orders.seatsBetween', { max: highest });
  return z.object({
    maxSeatsPerOrder: z
      .number(seats)
      .check(z.int(seats), z.minimum(1, seats), z.maximum(highest, seats)),
  });
};
