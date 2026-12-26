import { useTranslation } from '@moderato-dev/i18n';
import {
  FormErrorSummary,
  FormProblem,
  UnsavedChangesGuard,
  bindField,
  canSave,
  schemaValidation,
  useFieldErrors,
} from '@moderato-dev/shell';
import {
  Alert,
  Button,
  Card,
  Form,
  Select,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import type { OwnAccountResponse } from '../../api/generated/identity/index.js';
import { languageName } from '../../lib/languageName.js';
import { CustomField } from './CustomField.js';
import { nameLength, profileSchema } from './profileSchema.js';
import { useSaveProfile, type ProfileValues } from './useSaveProfile.js';

/** Name, e-mail (read-only, with its verified mark), language, time zone and the fields of the app. */
export function ProfileSection({ account }: { account: OwnAccountResponse }) {
  const { t } = useTranslation('identity');
  const save = useSaveProfile(account);
  const serverErrors = useFieldErrors(save.error);
  const form = useForm({
    defaultValues: {
      name: account.name,
      language: account.language ?? null,
      timeZone: account.timeZone ?? '',
      fields: Object.fromEntries(account.fields.map((field) => [field.key, field.value ?? ''])),
    } satisfies ProfileValues,
    ...schemaValidation(profileSchema(t, account.fields)),
    onSubmit: ({ value, formApi }) => {
      save.mutate(value, {
        onSuccess: () => {
          formApi.reset(value);
        },
      });
    },
  });
  return (
    <Card title={t('account.profile')}>
      <UnsavedChangesGuard form={form} />
      <FormProblem error={save.error} testId="profile-problem" />
      <form.Subscribe selector={(s) => s.isDefaultValue}>
        {(isUnchanged) =>
          save.isSuccess && isUnchanged ? (
            <Alert tone="success" testId="profile-saved">
              {t('account.saved')}
            </Alert>
          ) : null
        }
      </form.Subscribe>
      <form.Subscribe selector={(s) => s}>
        {() => (
          <Form
            aria-label={t('account.profile')}
            onSubmit={() => void form.handleSubmit()}
            summary={<FormErrorSummary form={form} title={t('account.problem')} />}
          >
            <form.Field name="name">
              {(field) => (
                <TextField
                  label={t('account.name')}
                  isRequired
                  testId="profile-name"
                  maxLength={nameLength}
                  isReadOnly={account.isNameReadOnly}
                  description={account.isNameReadOnly ? t('account.fromProvider') : undefined}
                  {...bindField<string>(field, serverErrors)}
                />
              )}
            </form.Field>
            <TextField
              name="email"
              testId="profile-email"
              label={t('account.email')}
              value={account.email ?? ''}
              onChange={() => undefined}
              isReadOnly
              description={
                account.isEmailVerified ? t('account.verified') : t('account.notVerified')
              }
            />
            <form.Field name="language">
              {(field) => (
                <Select
                  label={t('account.language')}
                  options={account.languages.map((value) => ({
                    value,
                    label: languageName(value),
                  }))}
                  {...bindField<string | null>(field, serverErrors)}
                />
              )}
            </form.Field>
            <form.Field name="timeZone">
              {(field) => (
                <TextField
                  label={t('account.timeZone')}
                  placeholder="Europe/Brussels"
                  {...bindField<string>(field, serverErrors)}
                />
              )}
            </form.Field>
            {account.fields.map((custom) => (
              <form.Field key={custom.key} name={`fields.${custom.key}`}>
                {(field) => (
                  <CustomField custom={custom} field={field} serverErrors={serverErrors} />
                )}
              </form.Field>
            ))}
            <Button type="submit" testId="profile-save" isDisabled={!canSave(form)}>
              {t('account.save')}
            </Button>
          </Form>
        )}
      </form.Subscribe>
    </Card>
  );
}
