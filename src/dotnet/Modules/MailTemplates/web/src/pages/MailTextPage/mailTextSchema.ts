import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

export const maxSubject = 200;
export const maxBody = 20_000;

/** The server checks the fields and the Markdown: it knows the mail. */
export const mailTextSchema = (t: Translation<'mail-templates'>['t']) => {
  const text = (max: number) =>
    z.string().check(z.trim(), z.minLength(1, t('required')), z.maxLength(max));
  return z.object({ subject: text(maxSubject), body: text(maxBody) });
};
