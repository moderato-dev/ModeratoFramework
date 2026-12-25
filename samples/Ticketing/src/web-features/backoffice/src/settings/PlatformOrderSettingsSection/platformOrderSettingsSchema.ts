import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

export const seatsMax = 50; // of the app: no platform or organisation goes above it

export const platformOrderSettingsSchema = (t: Translation<'backoffice'>['t']) => {
  const seats = t('settings.orders.seatsBetween', { max: seatsMax });
  const seatsField = z
    .number(seats)
    .check(z.int(seats), z.minimum(1, seats), z.maximum(seatsMax, seats));
  return z
    .object({
      maxSeatsPerOrder: seatsField,
      highestMaxSeatsPerOrder: z.nullable(seatsField),
      isLocked: z.boolean(),
    })
    .check(
      z.refine(
        ({ maxSeatsPerOrder, highestMaxSeatsPerOrder }) =>
          highestMaxSeatsPerOrder === null || maxSeatsPerOrder <= highestMaxSeatsPerOrder,
        { error: t('settings.orders.defaultAboveLimit'), path: ['maxSeatsPerOrder'] },
      ),
    );
};
