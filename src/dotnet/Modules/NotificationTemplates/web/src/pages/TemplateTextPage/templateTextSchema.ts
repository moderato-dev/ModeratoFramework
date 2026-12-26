import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';

export const maxTitle = 200;
export const maxBody = 2000;

/** The server checks the fields and the Markdown: it knows the notification. */
export const templateTextSchema = (t: Translation<'notification-templates'>['t']) => {
  const text = (max: number) =>
    z.string().check(z.trim(), z.minLength(1, t('required')), z.maxLength(max));
  return z.object({ title: text(maxTitle), body: text(maxBody) });
};
