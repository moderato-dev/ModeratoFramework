import { useTranslation } from '@moderato-dev/i18n';
import { usePermission } from '@moderato-dev/shell';
import { Alert, Link, PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { rolesPermissions } from '../../lib/rolesPermissions.js';
import { findRoles } from '../../queries.js';
import { RolesTable } from './RolesTable.js';

export function RolesPage() {
  const { t } = useTranslation('identity');
  const { data } = useQuery(findRoles());
  const canCreate = usePermission(rolesPermissions.create);
  if (!data) {
    return null;
  }
  return (
    <Stack gap="lg">
      <PageHeader
        title={t('roles.title')}
        description={t('roles.description')}
        actions={
          canCreate && data.hasOwnRoles ? (
            <Link to="/roles/new" testId="new-role">
              {t('role.new')}
            </Link>
          ) : null
        }
      />
      {data.hasOwnRoles ? null : (
        <Alert tone="info" live="off" testId="roles-fixed-only">
          {t('roles.fixedOnly')}
        </Alert>
      )}
      <RolesTable roles={data.roles} hasOwnRoles={data.hasOwnRoles} />
    </Stack>
  );
}
