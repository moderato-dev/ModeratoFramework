import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  canSave,
  FormField,
  SchemaForm,
  UnsavedChangesGuard,
  useSchemaForm,
} from '@moderato-dev/shell';
import { Button, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import {
  editUserMutation,
  identityQueries,
  type UserResponse,
} from '../../api/generated/identity/index.js';
import { profileSchema } from './profileSchema.js';

export function ProfileForm({ user }: { user: UserResponse }) {
  const { t } = useTranslation('identity');
  const save = useApiMutation(editUserMutation(user.appUserId), {
    invalidates: [identityQueries.all()],
  });
  const schema = useMemo(() => profileSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: { displayName: user.displayName },
    error: save.error,
    onSubmit: (profile) => {
      save.mutate(profile, {
        onSuccess: () => {
          form.api.reset(profile);
        },
      });
    },
  });
  return (
    <SchemaForm
      of={form}
      title={t('user.tab.profile')}
      problemsTitle={t('user.tab.profile')}
      testId="profile"
    >
      <FormField
        of={form}
        as={TextField}
        name="displayName"
        label={t('profile.name')}
        testId="profile-name"
      />
      <Stack direction="row">
        <form.api.Subscribe selector={(state) => state}>
          {() => (
            <Button
              type="submit"
              isDisabled={!canSave(form.api)}
              isPending={save.isPending}
              testId="profile-save"
            >
              {t('save')}
            </Button>
          )}
        </form.api.Subscribe>
      </Stack>

      <UnsavedChangesGuard form={form.api} />
    </SchemaForm>
  );
}
