import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, useListSearch } from '@moderato-dev/shell';
import { Link, PageHeader, Pagination, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { findUsers, getUserAccess } from '../../queries.js';
import { usersRoute as route } from '../../routes.js';
import { RefusedUsersAlert } from '../../components/RefusedUsersAlert.js';
import { SelectedUsersActions } from './SelectedUsersActions.js';
import { useSwitchUsers } from '../../lib/useSwitchUsers.js';
import { UsersFilterFields } from './UsersFilterFields.js';
import { UsersTable } from './UsersTable.js';

export function UsersPage() {
  const { t } = useTranslation('identity');
  const list = useListSearch(route);
  const { data } = useQuery({ ...findUsers(list.query), placeholderData: keepPreviousData });
  const { data: access } = useQuery(getUserAccess());
  const [selectedIds, setSelectedIds] = useState<ReadonlySet<string>>(new Set());
  const change = useSwitchUsers(() => {
    setSelectedIds(new Set());
  });

  const users = data?.items ?? [];
  // Never a user on another page or outside the filters: the administrator does not see them.
  const selected = users.filter((user) => selectedIds.has(user.appUserId));
  const pages = list.pagination(data);

  return (
    <Stack gap="lg">
      <PageHeader
        title={t('title')}
        description={t('description')}
        actions={
          access?.canInvite ? (
            <Link to="/users/invitations" testId="invitations">
              {t('invitations.title')}
            </Link>
          ) : null
        }
      />
      <FormProblem error={change.error} testId="user-problem" />
      <RefusedUsersAlert refused={change.refused} />
      {data ? (
        <Text tone="muted" testId="user-count">
          {t('count', { count: data.totalItems })}
        </Text>
      ) : null}
      <SelectedUsersActions selected={selected} change={change} />
      <UsersTable
        {...list.table}
        users={users}
        isLoading={list.isLoading(data)}
        selected={selected}
        onSelectionChange={setSelectedIds}
        change={change}
        filters={
          <UsersFilterFields
            filters={list.filters}
            onChange={(patch) => {
              list.setFilters({ ...patch });
            }}
          />
        }
      />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
