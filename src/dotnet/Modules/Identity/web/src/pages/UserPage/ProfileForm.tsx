import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  canSave,
  fieldConstraints,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(save.error);
  const schema = useMemo(() => profileSchema(t), [t]);
  const form = useForm({
    defaultValues: { displayName: user.displayName },
    ...schemaValidation(schema),
    onSubmit: ({ value, formApi }) => {
      const profile = schema.parse(value);
      save.mutate(profile, {
        onSuccess: () => {
          formApi.reset(profile);
        },
      });
    },
  });
  return (
    <Form
      aria-label={t('user.tab.profile')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={save.error} testId="profile-problem" />
          <FormErrorSummary form={form} title={t('user.tab.profile')} />
        </>
      }
    >
      <Stack gap="md">
        <form.Field name="displayName">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              {...fieldConstraints(schema.shape.displayName)}
              label={t('profile.name')}
              testId="profile-name"
            />
          )}
        </form.Field>
        <Stack direction="row">
          <form.Subscribe selector={(state) => state}>
            {() => (
              <Button
                type="submit"
                isDisabled={!canSave(form)}
                isPending={save.isPending}
                testId="profile-save"
              >
                {t('save')}
              </Button>
            )}
          </form.Subscribe>
        </Stack>
      </Stack>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}
