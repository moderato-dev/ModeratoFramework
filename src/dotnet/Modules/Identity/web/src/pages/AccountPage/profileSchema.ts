import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';
import type { OwnProfileField } from '../../api/generated/identity/index.js';

export const nameLength = 200;

type Translate = Translation<'identity'>['t'];

const customSchema = (t: Translate, { label, isRequired, maxLength }: OwnProfileField) =>
  z
    .string()
    .check(
      z.trim(),
      z.minLength(isRequired ? 1 : 0, t('account.fieldRequired', { label })),
      z.maxLength(maxLength, t('account.tooLong', { max: maxLength })),
    );

export const profileSchema = (t: Translate, fields: readonly OwnProfileField[]) =>
  z.object({
    name: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('account.nameRequired')),
        z.maxLength(nameLength, t('account.tooLong', { max: nameLength })),
      ),
    language: z.nullable(z.string()),
    timeZone: z.string(),
    fields: z.object(
      Object.fromEntries(fields.map((field) => [field.key, customSchema(t, field)])),
    ),
  });
