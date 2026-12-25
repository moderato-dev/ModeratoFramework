import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, usePermission } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Button,
  EmptyState,
  Stack,
  StatusBadge,
  Table,
} from '@moderato-dev/ui-contracts/components';
import type { UserListItem } from '../../api/generated/tenants/index.js';
import {
  disableTenantUser,
  enableTenantUser,
  tenantsQueries,
} from '../../api/generated/tenants/index.js';
import { tenantsPermissions } from '../../lib/tenantsPermissions.js';

export function TenantUsersTable({
  tenantId,
  users,
  isLoading,
}: {
  tenantId: string;
  users: readonly UserListItem[];
  isLoading: boolean;
}) {
  const { t } = useTranslation('tenants');
  const canDisable = usePermission(tenantsPermissions.usersDisable);
  const canEnable = usePermission(tenantsPermissions.usersEnable);
  const change = useApiMutation(
    ({ appUserId, isEnabled }: UserListItem, init) =>
      (isEnabled ? disableTenantUser : enableTenantUser)(tenantId, appUserId, init),
    { invalidates: [tenantsQueries.all()] },
  );
  const columns: TableColumn<UserListItem>[] = [
    {
      id: 'name',
      header: t('users.column.name'),
      isRowHeader: true,
      cell: (user) => user.displayName,
    },
    {
      id: 'status',
      header: t('users.column.status'),
      cell: (user) => (
        <StatusBadge kind={user.isEnabled ? 'active' : 'inactive'}>
          {user.isEnabled ? t('users.enabled') : t('users.disabled')}
        </StatusBadge>
      ),
    },
    {
      id: 'action',
      header: t('users.column.action'),
      cell: (user) =>
        (user.isEnabled ? canDisable : canEnable) ? (
          <Button
            size="sm"
            variant="secondary"
            testId={`${user.isEnabled ? 'block' : 'unblock'}-${user.appUserId}`}
            aria-label={t(user.isEnabled ? 'users.disableNamed' : 'users.enableNamed', {
              name: user.displayName,
            })}
            onPress={() => {
              change.mutate(user);
            }}
          >
            {user.isEnabled ? t('users.disable') : t('users.enable')}
          </Button>
        ) : null,
    },
  ];
  return (
    <Stack>
      <FormProblem error={change.error} testId="user-problem" />
      <Table
        testId="users"
        caption={t('users.title')}
        columns={columns}
        rows={users}
        getRowId={(user) => user.appUserId}
        isLoading={isLoading}
        emptyState={<EmptyState title={t('users.empty')} />}
      />
    </Stack>
  );
}
