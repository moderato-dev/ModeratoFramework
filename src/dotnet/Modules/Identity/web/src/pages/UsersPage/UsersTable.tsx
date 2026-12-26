import { useTranslation } from '@moderato-dev/i18n';
import { userLabel } from '../../lib/userLabel.js';
import type { TableColumn, TableProps } from '@moderato-dev/ui-contracts';
import { EmptyState, Link, Table } from '@moderato-dev/ui-contracts/components';
import type { UserListItem } from '../../api/generated/identity/index.js';
import { SwitchUserButton } from '../../components/SwitchUserButton.js';
import { UserStatusBadge } from '../../components/UserStatusBadge.js';
import type { SwitchUsersState } from '../../lib/useSwitchUsers.js';

interface UsersTableProps extends Pick<
  TableProps<UserListItem>,
  'filters' | 'isLoading' | 'onClearFilters' | 'onSelectionChange' | 'onSortChange' | 'sort'
> {
  users: readonly UserListItem[];
  selected: readonly UserListItem[];
  change: SwitchUsersState;
}

export function UsersTable({ users, selected, change, ...table }: UsersTableProps) {
  const { t } = useTranslation('identity');
  const canSwitch = change.canBlock || change.canUnblock;
  const columns: TableColumn<UserListItem>[] = [
    {
      id: 'Name',
      header: t('column.name'),
      isRowHeader: true,
      isSortable: true,
      cell: (user) => <Link to={`/users/${user.appUserId}`}>{userLabel(user)}</Link>,
    },
    {
      id: 'status',
      header: t('column.status'),
      cell: (user) => <UserStatusBadge isEnabled={user.isEnabled} />,
    },
    {
      id: 'LastSignIn',
      header: t('column.lastSignIn'),
      isSortable: true,
      cell: (user) =>
        user.lastSignInAt ? t('at', { at: new Date(user.lastSignInAt) }) : t('lastSignIn.Never'),
    },
  ];
  if (canSwitch) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (user) => <SwitchUserButton user={user} change={change} />,
    });
  }
  return (
    <Table
      {...table}
      testId="users"
      caption={t('title')}
      columns={columns}
      rows={users}
      getRowId={(user) => user.appUserId}
      selectionMode={canSwitch ? 'multiple' : 'none'}
      selectedIds={new Set(selected.map((user) => user.appUserId))}
      emptyState={<EmptyState title={t('empty')} />}
    />
  );
}
