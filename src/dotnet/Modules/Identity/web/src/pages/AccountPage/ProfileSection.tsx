import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  FormErrorSummary,
  FormProblem,
  UnsavedChangesGuard,
  bindField,
  canSave,
  schemaValidation,
  userQueryKey,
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
import {
  identityQueries,
  saveOwnProfile,
  type OwnAccountResponse,
} from '../../api/generated/identity/index.js';
import { CustomFields } from './CustomFields.js';
import { nameLength, profileSchema } from './profileSchema.js';

/** Name, e-mail (read-only, with its verified mark), language, time zone and the fields of the app. */
export function ProfileSection({ account }: { account: OwnAccountResponse }) {
  const { t } = useTranslation('identity');
  const save = useApiMutation(
    (
      values: {
        name: string;
        language: string | null;
        timeZone: string;
        fields: Record<string, string>;
      },
      init,
    ) =>
      saveOwnProfile(
        {
          name: values.name,
          language: values.language,
          timeZone: values.timeZone || null,
          fields: values.fields,
        },
        { ...ifMatch(account), ...init },
      ),
    // The user of `/bff/user` (language, name) follows the save.
    { invalidates: [identityQueries.all(), userQueryKey] },
  );
  const form = useForm({
    defaultValues: {
      name: account.name,
      language: account.language ?? null,
      timeZone: account.timeZone ?? '',
      fields: Object.fromEntries(account.fields.map((field) => [field.key, field.value ?? ''])),
    },
    ...schemaValidation(profileSchema(t)),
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
                  {...bindField<string>(field)}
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
                  options={account.languages.map((value) => ({ value, label: value }))}
                  {...bindField<string | null>(field)}
                />
              )}
            </form.Field>
            <form.Field name="timeZone">
              {(field) => (
                <TextField
                  label={t('account.timeZone')}
                  placeholder="Europe/Brussels"
                  {...bindField<string>(field)}
                />
              )}
            </form.Field>
            <form.Field name="fields">
              {(field) => (
                <CustomFields
                  fields={account.fields}
                  {...bindField<Record<string, string>>(field)}
                />
              )}
            </form.Field>
            <Button type="submit" testId="profile-save" isDisabled={!canSave(form)}>
              {t('account.save')}
            </Button>
          </Form>
        )}
      </form.Subscribe>
    </Card>
  );
}
