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
import { Alert, Button, Card, Form, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { z } from 'zod/mini';
import { changeEmail, type ChangeEmailRequest } from '../../api/generated/identity/index.js';

/** Asks a mail to the new address; the address changes when the user confirms it there. */
export function EmailSection() {
  const { t } = useTranslation('identity');
  const change = useApiMutation((values: ChangeEmailRequest, init) => changeEmail(values, init));
  const serverErrors = useFieldErrors(change.error);
  const schema = z.object({
    newEmail: z.string().check(z.trim(), z.regex(/^[^@\s]+@[^@\s]+$/, t('account.emailWrong'))),
    currentPassword: z.string().check(z.minLength(1, t('account.currentRequired'))),
  });
  const form = useForm({
    defaultValues: { newEmail: '', currentPassword: '' },
    ...schemaValidation(schema),
    onSubmit: ({ value, formApi }) => {
      change.mutate(
        { ...value, newEmail: value.newEmail.trim() },
        {
          onSuccess: () => {
            formApi.reset();
          },
        },
      );
    },
  });
  return (
    <Card title={t('account.changeEmail')}>
      <FormProblem error={change.error} testId="email-problem" />
      {change.isSuccess && (
        <Alert tone="success" testId="email-link-sent">
          {t('account.linkSent', { email: change.variables.newEmail })}
        </Alert>
      )}
      <form.Subscribe selector={(s) => s}>
        {() => (
          <Form
            aria-label={t('account.changeEmail')}
            onSubmit={() => void form.handleSubmit()}
            summary={
              <FormErrorSummary form={form} title={t('account.problem')} testId="email-summary" />
            }
          >
            <Text>{t('account.changeEmailHelp')}</Text>
            <form.Field name="newEmail">
              {(field) => (
                <TextField
                  label={t('account.newEmail')}
                  type="email"
                  autoComplete="email"
                  isRequired
                  testId="email-new"
                  {...bindField<string>(field, serverErrors)}
                />
              )}
            </form.Field>
            <form.Field name="currentPassword">
              {(field) => (
                <TextField
                  label={t('account.currentPassword')}
                  type="password"
                  autoComplete="current-password"
                  isRequired
                  testId="email-password"
                  {...bindField<string>(field, serverErrors)}
                />
              )}
            </form.Field>
            <Button type="submit" testId="email-save" isDisabled={!canSave(form)}>
              {t('account.sendLink')}
            </Button>
          </Form>
        )}
      </form.Subscribe>
    </Card>
  );
}
