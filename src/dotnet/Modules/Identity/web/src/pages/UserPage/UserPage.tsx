import { useTranslation } from '@moderato-dev/i18n';
import { userLabel } from '../../lib/userLabel.js';
import { FormProblem, useListSearch, useRouteParams } from '@moderato-dev/shell';
import { PageHeader, Stack, Tabs } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { RefusedUsersAlert } from '../../components/RefusedUsersAlert.js';
import { SwitchUserButton } from '../../components/SwitchUserButton.js';
import { UserStatusBadge } from '../../components/UserStatusBadge.js';
import { useSwitchUsers } from '../../lib/useSwitchUsers.js';
import { userTabs } from '../../lib/userTabs.js';
import { getUser, getUserAccess } from '../../queries.js';
import { userRoute as route } from '../../routes.js';
import { UserTabPanel } from './UserTabPanel.js';

export function UserPage() {
  const { t } = useTranslation('identity');
  const { userId } = useRouteParams(route);
  const navigate = useNavigate();
  const { query } = useListSearch(route);
  const { data: user } = useQuery(getUser(userId));
  const { data: access } = useQuery(getUserAccess());
  const change = useSwitchUsers();
  if (!user || !access) {
    return null;
  }
  const canSee = {
    profile: true,
    'sign-in-methods': true,
    roles: access.canReadRoles,
    sessions: access.canReadSessions,
    history: access.canReadSessions,
  };
  const tabs = userTabs.filter((tab) => canSee[tab]);
  const selected = tabs.find((tab) => tab === query.tab) ?? 'profile';

  return (
    <Stack gap="lg" key={userId}>
      <PageHeader
        title={userLabel(user)}
        breadcrumbs={[{ label: t('title'), to: '/users' }, { label: userLabel(user) }]}
        actions={
          <Stack direction="row" align="center">
            <UserStatusBadge isEnabled={user.isEnabled} />
            {user.isOwnAccount ? null : <SwitchUserButton user={user} change={change} />}
          </Stack>
        }
      />
      <FormProblem error={change.error} testId="user-problem" />
      <RefusedUsersAlert refused={change.refused} />
      <Tabs
        testId="user-tabs"
        aria-label={t('user.tabs')}
        selectedId={selected}
        onSelectionChange={(tab) => {
          void navigate({ to: '.', search: { tab: tab === 'profile' ? undefined : tab } } as never);
        }}
        tabs={tabs.map((tab) => ({
          id: tab,
          label: t(`user.tab.${tab}`),
          content: <UserTabPanel tab={tab} user={user} access={access} />,
        }))}
      />
    </Stack>
  );
}
