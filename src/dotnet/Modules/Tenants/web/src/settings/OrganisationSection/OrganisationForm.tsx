import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormField, usePermission, SettingsForm } from '@moderato-dev/shell';
import { TextField } from '@moderato-dev/ui-contracts/components';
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
  const schema = useMemo(() => organisationSchema(t), [t]);

  return (
    <SettingsForm
      title={t('settings.title')}
      schema={schema}
      values={{
        name: profile.name,
        contactName: profile.contactName ?? '',
        contactEmail: profile.contactEmail ?? '',
      }}
      origins={{}}
      save={save}
      isReadOnly={!canEdit}
      testId="organisation"
    >
      {(form) => (
        <>
          <FormField
            of={form}
            as={TextField}
            name="name"
            label={t('settings.name')}
            isReadOnly={!canEdit}
            testId="organisation-name"
          />
          <FormField
            of={form}
            as={TextField}
            name="contactName"
            label={t('settings.contactName')}
            isReadOnly={!canEdit}
            testId="organisation-contact-name"
          />
          <FormField
            of={form}
            as={TextField}
            name="contactEmail"
            label={t('settings.contactEmail')}
            type="email"
            autoComplete="email"
            isReadOnly={!canEdit}
            testId="organisation-contact-email"
          />
        </>
      )}
    </SettingsForm>
  );
}
