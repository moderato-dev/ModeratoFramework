import { useTranslation } from '@moderato-dev/i18n';
import { bindField, FormProblem, schemaValidation, useFieldErrors } from '@moderato-dev/shell';
import { Button, Form, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(error);
  const schema = z.object({
    currentPassword: z.string().check(z.minLength(1, t('account.currentRequired'))),
  });
  const form = useForm({
    defaultValues: { currentPassword: '' },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      onSubmit(value.currentPassword);
    },
  });
  return (
    <Form
      aria-label={title}
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={error} testId="confirm-password-problem" />}
    >
      <Text>{text}</Text>
      {children}
      <form.Field name="currentPassword">
        {(field) => (
          <TextField
            {...bindField<string>(field, serverErrors)}
            isRequired
            type="password"
            autoComplete="current-password"
            label={t('account.currentPassword')}
            testId="confirm-password"
          />
        )}
      </form.Field>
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
    </Form>
  );
}
