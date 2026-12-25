import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, usePermission } from '@moderato-dev/shell';
import type { TableColumn, TableProps } from '@moderato-dev/ui-contracts';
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

interface TenantUsersTableProps extends Pick<
  TableProps<UserListItem>,
  'filters' | 'isLoading' | 'onClearFilters' | 'onSortChange' | 'sort'
> {
  tenantId: string;
  users: readonly UserListItem[];
}

export function TenantUsersTable({ tenantId, users, ...table }: TenantUsersTableProps) {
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
      id: 'Name',
      header: t('users.column.name'),
      isRowHeader: true,
      isSortable: true,
      cell: (user) => user.displayName,
    },
    {
      id: 'status',
      header: t('users.column.status'),
      cell: (user) => (
        <StatusBadge kind={user.isEnabled ? 'active' : 'inactive'}>
          {user.isEnabled ? t('users.active') : t('users.blocked')}
        </StatusBadge>
      ),
    },
    {
      id: 'LastSignIn',
      header: t('users.column.lastSignIn'),
      isSortable: true,
      cell: (user) =>
        user.lastSignInAt ? t('users.at', { at: new Date(user.lastSignInAt) }) : t('users.never'),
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
        {...table}
        testId="users"
        caption={t('users.title')}
        columns={columns}
        rows={users}
        getRowId={(user) => user.appUserId}
        emptyState={<EmptyState title={t('users.empty')} />}
      />
    </Stack>
  );
}
