import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

const nameMaxLength = 256;

export const roleSchema = (t: Translation<'identity'>['t']) =>
  z.object({
    name: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('role.nameRequired')),
        z.maxLength(nameMaxLength, t('role.nameTooLong', { max: nameMaxLength })),
      ),
    description: z.string().check(z.trim()),
    permissions: z.array(z.string()),
  });

export const copySchema = (t: Translation<'identity'>['t']) =>
  z.object({ name: roleSchema(t).shape.name });
