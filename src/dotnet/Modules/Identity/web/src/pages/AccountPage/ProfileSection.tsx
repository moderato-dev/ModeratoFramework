import { useTranslation } from '@moderato-dev/i18n';
import {
  canSave,
  FormField,
  SchemaForm,
  UnsavedChangesGuard,
  useSchemaForm,
} from '@moderato-dev/shell';
import { Alert, Button, Card, Select, TextField } from '@moderato-dev/ui-contracts/components';
import type { OwnAccountResponse } from '../../api/generated/identity/index.js';
import { languageName } from '../../lib/languageName.js';
import { profileSchema } from './profileSchema.js';
import { useSaveProfile, type ProfileValues } from './useSaveProfile.js';

/** Name, e-mail (read-only, with its verified mark), language, time zone and the fields of the app. */
export function ProfileSection({ account }: { account: OwnAccountResponse }) {
  const { t } = useTranslation('identity');
  const save = useSaveProfile(account);
  const form = useSchemaForm({
    schema: profileSchema(t, account.fields),
    defaultValues: {
      name: account.name,
      language: account.language ?? null,
      timeZone: account.timeZone ?? '',
      fields: Object.fromEntries(account.fields.map((field) => [field.key, field.value ?? ''])),
    } satisfies ProfileValues,
    error: save.error,
    onSubmit: (values) => {
      save.mutate(values, {
        onSuccess: () => {
          form.api.reset(values);
        },
      });
    },
  });
  return (
    <Card title={t('account.profile')}>
      <UnsavedChangesGuard form={form.api} />
      <form.api.Subscribe selector={(s) => s.isDefaultValue}>
        {(isUnchanged) =>
          save.isSuccess && isUnchanged ? (
            <Alert tone="success" testId="profile-saved">
              {t('account.saved')}
            </Alert>
          ) : null
        }
      </form.api.Subscribe>
      <form.api.Subscribe selector={(s) => s}>
        {() => (
          <SchemaForm
            of={form}
            title={t('account.profile')}
            problemsTitle={t('account.problem')}
            testId="profile"
          >
            <FormField
              of={form}
              as={TextField}
              name="name"
              label={t('account.name')}
              testId="profile-name"
              isReadOnly={account.isNameReadOnly}
              description={account.isNameReadOnly ? t('account.fromProvider') : undefined}
            />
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
            <FormField
              of={form}
              as={Select}
              name="language"
              label={t('account.language')}
              options={account.languages.map((value) => ({
                value,
                label: languageName(value),
              }))}
            />
            <FormField
              of={form}
              as={TextField}
              name="timeZone"
              label={t('account.timeZone')}
              placeholder="Europe/Brussels"
            />
            {account.fields.map((custom) => (
              <FormField
                of={form}
                as={TextField}
                key={custom.key}
                name={`fields.${custom.key}`}
                label={custom.label}
                testId={`profile-${custom.key}`}
              />
            ))}
            <Button type="submit" testId="profile-save" isDisabled={!canSave(form.api)}>
              {t('account.save')}
            </Button>
          </SchemaForm>
        )}
      </form.api.Subscribe>
    </Card>
  );
}
