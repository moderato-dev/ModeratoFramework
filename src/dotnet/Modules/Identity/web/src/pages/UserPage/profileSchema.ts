import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

const displayNameMaxLength = 256;

export const profileSchema = (t: Translation<'identity'>['t']) =>
  z.object({
    displayName: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('profile.nameRequired')),
        z.maxLength(displayNameMaxLength, t('profile.nameTooLong', { max: displayNameMaxLength })),
      ),
  });
