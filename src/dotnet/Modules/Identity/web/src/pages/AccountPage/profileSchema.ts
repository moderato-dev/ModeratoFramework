import { z } from 'zod/mini';

export const nameLength = 200;

export const profileSchema = (t: (key: 'account.nameRequired') => string) =>
  z.object({
    name: z
      .string()
      .check(z.trim(), z.minLength(1, t('account.nameRequired')), z.maxLength(nameLength)),
    language: z.nullable(z.string()),
    timeZone: z.string(),
    fields: z.record(z.string(), z.string()),
  });
