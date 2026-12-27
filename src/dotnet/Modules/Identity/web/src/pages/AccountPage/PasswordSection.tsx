import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { canSave, FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Card, TextField } from '@moderato-dev/ui-contracts/components';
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
  const schema = z.object({
    currentPassword: z.string().check(z.minLength(1, t('account.currentRequired'))),
    newPassword: z
      .string()
      .check(z.minLength(rules.minLength, t('account.passwordShort', { count: rules.minLength }))),
  });
  const form = useSchemaForm({
    schema,
    defaultValues: { currentPassword: '', newPassword: '' },
    error: change.error,
    onSubmit: change.mutate,
  });
  return (
    <Card title={t('account.password')}>
      <form.api.Subscribe selector={(s) => s}>
        {() => (
          <SchemaForm
            of={form}
            title={t('account.password')}
            problemsTitle={t('account.problem')}
            testId="password"
            summaryTestId="password-summary"
          >
            <FormField
              of={form}
              as={TextField}
              name="currentPassword"
              label={t('account.currentPassword')}
              type="password"
              autoComplete="current-password"
              testId="password-current"
            />
            <FormField
              of={form}
              as={TextField}
              name="newPassword"
              label={t('account.newPassword')}
              type="password"
              autoComplete="new-password"
              testId="password-new"
              description={t('account.passwordHint', { count: rules.minLength })}
            />
            <Button type="submit" testId="password-save" isDisabled={!canSave(form.api)}>
              {t('account.changePassword')}
            </Button>
          </SchemaForm>
        )}
      </form.api.Subscribe>
    </Card>
  );
}
