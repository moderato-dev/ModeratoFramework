import { useTranslation } from '@moderato-dev/i18n';
import { usePermission, useRouteParams } from '@moderato-dev/shell';
import { Alert, PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { rolesPermissions } from '../../lib/rolesPermissions.js';
import { findPermissions, findRoles, getRole } from '../../queries.js';
import { roleRoute as route } from '../../routes.js';
import { RoleForm } from './RoleForm.js';

export function RolePage() {
  const { t } = useTranslation('identity');
  const { role: key } = useRouteParams(route);
  const { data: role } = useQuery(getRole(key));
  const { data } = useQuery(findPermissions());
  const { data: roles } = useQuery(findRoles());
  const canEdit = usePermission(rolesPermissions.edit);
  const canCopy = usePermission(rolesPermissions.copy);
  if (!role || !data || !roles) {
    return null;
  }
  return (
    <Stack gap="lg" key={`${role.role}:${role.version}`}>
      <PageHeader
        title={role.name}
        breadcrumbs={[{ label: t('roles.title'), to: '/roles' }, { label: role.name }]}
      />
      {role.isStatic ? (
        <Alert tone="info" live="off" testId="role-fixed">
          {t('role.fixed')}
        </Alert>
      ) : null}
      <RoleForm
        role={role}
        permissions={data.permissions}
        canSaveRole={canEdit}
        canCopy={canCopy && roles.hasOwnRoles}
      />
    </Stack>
  );
}
