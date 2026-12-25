import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  FormErrorSummary,
  FormProblem,
  bindField,
  canSave,
  schemaValidation,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Card, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { z } from 'zod/mini';
import { changeOwnPassword, type OwnPasswordRules } from '../../api/generated/identity/index.js';

/** The new password; the server ends every session after it, so the user signs in again. */
export function PasswordSection({ rules }: { rules: OwnPasswordRules }) {
  const { t } = useTranslation('identity');
  const change = useApiMutation(
    (values: { currentPassword: string; newPassword: string }, init) =>
      changeOwnPassword(values, init),
    {
      onSuccess: () => {
        window.location.assign('/');
      },
    },
  );
  const serverErrors = useFieldErrors(change.error);
  const schema = z.object({
    currentPassword: z.string().check(z.minLength(1, t('account.currentRequired'))),
    newPassword: z
      .string()
      .check(z.minLength(rules.minLength, t('account.passwordShort', { count: rules.minLength }))),
  });
  const form = useForm({
    defaultValues: { currentPassword: '', newPassword: '' },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      change.mutate(value);
    },
  });
  return (
    <Card title={t('account.password')}>
      <FormProblem error={change.error} testId="password-problem" />
      <form.Subscribe selector={(s) => s}>
        {() => (
          <Form
            aria-label={t('account.password')}
            onSubmit={() => void form.handleSubmit()}
            summary={
              <FormErrorSummary
                form={form}
                title={t('account.problem')}
                testId="password-summary"
              />
            }
          >
            <form.Field name="currentPassword">
              {(field) => (
                <TextField
                  label={t('account.currentPassword')}
                  type="password"
                  autoComplete="current-password"
                  isRequired
                  testId="password-current"
                  {...bindField<string>(field, serverErrors)}
                />
              )}
            </form.Field>
            <form.Field name="newPassword">
              {(field) => (
                <TextField
                  label={t('account.newPassword')}
                  type="password"
                  autoComplete="new-password"
                  isRequired
                  testId="password-new"
                  description={t('account.passwordHint', { count: rules.minLength })}
                  {...bindField<string>(field, serverErrors)}
                />
              )}
            </form.Field>
            <Button type="submit" testId="password-save" isDisabled={!canSave(form)}>
              {t('account.changePassword')}
            </Button>
          </Form>
        )}
      </form.Subscribe>
    </Card>
  );
}
