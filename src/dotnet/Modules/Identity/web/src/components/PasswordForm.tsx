import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';
import { z } from 'zod/mini';

interface PasswordFormProps {
  title: string;
  /** What happens after it. */
  text: string;
  submitLabel: string;
  /** Of the request that `onSubmit` sent. */
  error: Error | null;
  isPending: boolean;
  onSubmit: (currentPassword: string) => void;
  /** More fields, above the password. */
  children?: ReactNode;
}

/** Asks the password again, before a change of how the user signs in. */
export function PasswordForm({
  title,
  text,
  submitLabel,
  error,
  isPending,
  onSubmit,
  children,
}: PasswordFormProps) {
  const { t } = useTranslation('identity');
  const schema = z.object({
    currentPassword: z.string().check(z.minLength(1, t('account.currentRequired'))),
  });
  const form = useSchemaForm({
    schema,
    defaultValues: { currentPassword: '' },
    error: error,
    onSubmit: (values) => {
      onSubmit(values.currentPassword);
    },
  });
  return (
    <SchemaForm of={form} title={title} testId="confirm-password">
      <Text>{text}</Text>
      {children}
      <FormField
        of={form}
        as={TextField}
        name="currentPassword"
        type="password"
        autoComplete="current-password"
        label={t('account.currentPassword')}
        testId="confirm-password"
      />
      <Stack direction="row">
        <Button
          type="submit"
          variant="primary"
          isPending={isPending}
          testId="confirm-password-submit"
        >
          {submitLabel}
        </Button>
      </Stack>
    </SchemaForm>
  );
}
