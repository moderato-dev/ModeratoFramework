import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

export const venueNameMaxLength = 128;

export const venueSchema = (t: Translation<'backoffice'>['t']) =>
  z.object({
    name: z
      .string(t('venue.nameRequired'))
      .check(z.trim(), z.minLength(1, t('venue.nameRequired')), z.maxLength(venueNameMaxLength)),
  });
