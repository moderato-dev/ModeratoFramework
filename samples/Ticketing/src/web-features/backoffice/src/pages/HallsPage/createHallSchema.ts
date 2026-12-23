import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

const hallNameMaxLength = 128;
const zoneNameMaxLength = 100;
export const rowsMax = 26; // rows are labelled A–Z
export const seatsPerRowMax = 50;
const hallCapacityMax = 500;

export const createHallSchema = (t: Translation<'backoffice'>['t']) => {
  const rows = t('hall.rowsRequired');
  const seats = t('hall.seatsRequired');
  return z
    .object({
      name: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('hall.nameRequired')),
          z.maxLength(hallNameMaxLength, t('form.tooLong', { max: hallNameMaxLength })),
        ),
      zone: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('hall.zoneRequired')),
          z.maxLength(zoneNameMaxLength, t('form.tooLong', { max: zoneNameMaxLength })),
        ),
      rows: z.number(rows).check(z.int(rows), z.minimum(1, rows), z.maximum(rowsMax, rows)),
      seatsPerRow: z
        .number(seats)
        .check(z.int(seats), z.minimum(1, seats), z.maximum(seatsPerRowMax, seats)),
    })
    .check(
      z.refine((hall) => hall.rows * hall.seatsPerRow <= hallCapacityMax, {
        error: t('hall.tooBig'),
        path: ['seatsPerRow'],
      }),
    );
};
