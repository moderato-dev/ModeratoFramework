import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';
import type { ZoneSize } from './zonesOf.js';

type T = Translation<'backoffice'>['t'];

const hallNameMaxLength = 128;
const zoneNameMaxLength = 100;
export const rowsMax = 26; // rows are labelled A–Z
export const seatsPerRowMax = 50;
const hallCapacityMax = 500;

export const zoneSchema = (t: T) => {
  const rows = t('hall.rowsRequired');
  const seats = t('hall.seatsRequired');
  return z.object({
    name: z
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
  });
};

const sum = (zones: readonly ZoneSize[], of: (zone: ZoneSize) => number) =>
  zones.reduce((total, zone) => total + of(zone), 0);

const isRepeated = (zones: readonly ZoneSize[], index: number) =>
  zones.findIndex((z) => z.name.toLowerCase() === zones[index]?.name.toLowerCase()) < index;

export const createHallSchema = (t: T) =>
  z.object({
    name: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('hall.nameRequired')),
        z.maxLength(hallNameMaxLength, t('form.tooLong', { max: hallNameMaxLength })),
      ),
    zones: z.array(zoneSchema(t)).check((ctx) => {
      const zones = ctx.value;
      const last = zones.length - 1;
      const refuse = (index: number, field: keyof ZoneSize, message: string) => {
        ctx.issues.push({ code: 'custom', message, path: [index, field], input: zones });
      };
      zones.forEach((_, index) => {
        if (isRepeated(zones, index)) {
          refuse(index, 'name', t('hall.zone.duplicate'));
        }
      });
      if (sum(zones, (zone) => zone.rows) > rowsMax) {
        refuse(last, 'rows', t('hall.tooManyRows'));
      }
      if (sum(zones, (zone) => zone.rows * zone.seatsPerRow) > hallCapacityMax) {
        refuse(last, 'seatsPerRow', t('hall.tooBig'));
      }
    }),
  });
