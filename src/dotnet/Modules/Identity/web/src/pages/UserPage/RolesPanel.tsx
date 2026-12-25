import { useTranslation } from '@moderato-dev/i18n';
import { Card, Spinner, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getUserPermissions } from '../../queries.js';
import { ExternalRolesAlert } from './ExternalRolesAlert.js';
import { GiveRoleForm } from './GiveRoleForm.js';
import { GivenRolesTable } from './GivenRolesTable.js';
import { PermissionsTable } from './PermissionsTable.js';

export function RolesPanel({ userId }: { userId: string }) {
  const { t } = useTranslation('identity');
  const { data } = useQuery(getUserPermissions(userId));
  if (!data) {
    return <Spinner label={t('user.tab.roles')} />;
  }
  return (
    <Stack gap="lg">
      {data.hasExternalRoles ? <ExternalRolesAlert roles={data} /> : null}
      <GivenRolesTable userId={userId} roles={data.roles} />
      {data.assignableRoles.length > 0 ? (
        <Card title={t('give.title')} headingLevel={2}>
          <GiveRoleForm userId={userId} roles={data.assignableRoles} />
        </Card>
      ) : null}
      <PermissionsTable permissions={data.permissions} />
    </Stack>
  );
}
