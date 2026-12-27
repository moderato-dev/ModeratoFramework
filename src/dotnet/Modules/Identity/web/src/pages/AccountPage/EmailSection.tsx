import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { canSave, FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Alert, Button, Card, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { z } from 'zod/mini';
import { changeEmail, type ChangeEmailRequest } from '../../api/generated/identity/index.js';

/** Asks a mail to the new address; the address changes when the user confirms it there. */
export function EmailSection() {
  const { t } = useTranslation('identity');
  const change = useApiMutation((values: ChangeEmailRequest, init) => changeEmail(values, init));
  const schema = z.object({
    newEmail: z.string().check(z.trim(), z.regex(/^[^@\s]+@[^@\s]+$/, t('account.emailWrong'))),
    currentPassword: z.string().check(z.minLength(1, t('account.currentRequired'))),
  });
  const form = useSchemaForm({
    schema,
    defaultValues: { newEmail: '', currentPassword: '' },
    error: change.error,
    onSubmit: (values) => {
      change.mutate(values, {
        onSuccess: () => {
          form.api.reset();
        },
      });
    },
  });
  return (
    <Card title={t('account.changeEmail')}>
      {change.isSuccess && (
        <Alert tone="success" testId="email-link-sent">
          {t('account.linkSent', { email: change.variables.newEmail })}
        </Alert>
      )}
      <form.api.Subscribe selector={(s) => s}>
        {() => (
          <SchemaForm
            of={form}
            title={t('account.changeEmail')}
            problemsTitle={t('account.problem')}
            testId="email"
            summaryTestId="email-summary"
          >
            <Text>{t('account.changeEmailHelp')}</Text>
            <FormField
              of={form}
              as={TextField}
              name="newEmail"
              label={t('account.newEmail')}
              type="email"
              autoComplete="email"
              testId="email-new"
            />
            <FormField
              of={form}
              as={TextField}
              name="currentPassword"
              label={t('account.currentPassword')}
              type="password"
              autoComplete="current-password"
              testId="email-password"
            />
            <Button type="submit" testId="email-save" isDisabled={!canSave(form.api)}>
              {t('account.sendLink')}
            </Button>
          </SchemaForm>
        )}
      </form.api.Subscribe>
    </Card>
  );
}
