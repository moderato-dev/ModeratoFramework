import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

const nameMaxLength = 128;
const emailMaxLength = 256;
const looksLikeAnEmail = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

export const organisationSchema = (t: Translation<'tenants'>['t']) =>
  z.object({
    name: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('settings.nameRequired')),
        z.maxLength(nameMaxLength, t('settings.nameTooLong', { max: nameMaxLength })),
      ),
    contactName: z
      .string()
      .check(
        z.trim(),
        z.maxLength(nameMaxLength, t('settings.nameTooLong', { max: nameMaxLength })),
      ),
    contactEmail: z.string().check(
      z.trim(),
      z.maxLength(emailMaxLength, t('settings.nameTooLong', { max: emailMaxLength })),
      z.refine((value) => value === '' || looksLikeAnEmail.test(value), t('settings.emailInvalid')),
    ),
  });
