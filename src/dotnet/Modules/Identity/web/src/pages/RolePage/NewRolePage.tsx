import { useTranslation } from '@moderato-dev/i18n';
import { PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { findPermissions } from '../../queries.js';
import { RoleForm } from './RoleForm.js';

export function NewRolePage() {
  const { t } = useTranslation('identity');
  const { data } = useQuery(findPermissions());
  if (!data) {
    return null;
  }
  return (
    <Stack gap="lg">
      <PageHeader
        title={t('role.new')}
        breadcrumbs={[{ label: t('roles.title'), to: '/roles' }, { label: t('role.new') }]}
      />
      <RoleForm permissions={data.permissions} canSaveRole canCopy={false} />
    </Stack>
  );
}
