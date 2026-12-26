import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  canSave,
  fieldConstraints,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
  usePermission,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import {
  changeOwnTenantProfileMutation,
  tenantsQueries,
  type TenantProfileResponse,
} from '../../api/generated/tenants/index.js';
import { tenantsPermissions } from '../../lib/tenantsPermissions.js';
import { organisationSchema } from './organisationSchema.js';

export function OrganisationForm({ profile }: { profile: TenantProfileResponse }) {
  const { t } = useTranslation('tenants');
  const canEdit = usePermission(tenantsPermissions.profileEdit);
  const save = useApiMutation(changeOwnTenantProfileMutation(ifMatch(profile)), {
    invalidates: [tenantsQueries.all()],
  });
  const serverErrors = useFieldErrors(save.error);
  const schema = useMemo(() => organisationSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      name: profile.name,
      contactName: profile.contactName ?? '',
      contactEmail: profile.contactEmail ?? '',
    },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      // The saved profile is loaded again before `onSuccess`: it is the new original value.
      save.mutate(schema.parse(value), {
        onSuccess: () => {
          form.reset();
        },
      });
    },
  });

  return (
    <Form
      aria-label={t('settings.title')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={save.error} testId="organisation-problem" />
          <FormErrorSummary form={form} title={t('settings.title')} />
        </>
      }
    >
      <Stack gap="md">
        <form.Field name="name">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              {...fieldConstraints(schema.shape.name)}
              label={t('settings.name')}
              isReadOnly={!canEdit}
              testId="organisation-name"
            />
          )}
        </form.Field>
        <form.Field name="contactName">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              {...fieldConstraints(schema.shape.contactName)}
              label={t('settings.contactName')}
              isReadOnly={!canEdit}
              testId="organisation-contact-name"
            />
          )}
        </form.Field>
        <form.Field name="contactEmail">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              {...fieldConstraints(schema.shape.contactEmail)}
              label={t('settings.contactEmail')}
              type="email"
              autoComplete="email"
              isReadOnly={!canEdit}
              testId="organisation-contact-email"
            />
          )}
        </form.Field>
        {canEdit ? (
          <Stack direction="row">
            <form.Subscribe selector={(state) => state}>
              {() => (
                <Button
                  type="submit"
                  isDisabled={!canSave(form)}
                  isPending={save.isPending}
                  testId="organisation-save"
                >
                  {t('settings.save')}
                </Button>
              )}
            </form.Subscribe>
          </Stack>
        ) : null}
      </Stack>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}
