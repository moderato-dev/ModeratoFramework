import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import {
  Button,
  Card,
  EmptyState,
  StatusBadge,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import {
  endOwnSession,
  endOwnSessions,
  identityQueries,
  type UserSessionItem,
} from '../../api/generated/identity/index.js';
import { deviceOf } from '../../lib/deviceOf.js';
import { listOwnSessions } from '../../queries.js';

/** Where the user is signed in: end one, or sign out everywhere. */
export function SessionsSection() {
  const { t } = useTranslation('identity');
  const { data } = useQuery(listOwnSessions());
  const invalidates = [identityQueries.all()];
  const endOne = useApiMutation(
    ({ sessionId }: { sessionId: string }, init) => endOwnSession(sessionId, init),
    { invalidates },
  );
  const endAll = useApiMutation((_: Record<string, never>, init) => endOwnSessions(init), {
    invalidates,
    onSuccess: () => {
      window.location.assign('/');
    },
  });
  const sessions = data?.items ?? [];
  return (
    <Card
      title={t('account.sessions')}
      actions={
        <Button
          variant="secondary"
          testId="sessions-end-all"
          onPress={() => {
            endAll.mutate({});
          }}
        >
          {t('account.signOutEverywhere')}
        </Button>
      }
    >
      <FormProblem error={endOne.error ?? endAll.error} testId="sessions-problem" />
      <Table<UserSessionItem>
        testId="sessions"
        caption={t('account.sessions')}
        columns={[
          {
            id: 'signedInAt',
            header: t('account.signedInAt'),
            isRowHeader: true,
            cell: (item) => t('at', { at: new Date(item.signedInAt) }),
          },
          {
            id: 'device',
            header: t('account.device'),
            cell: (item) => deviceOf(item.userAgent ?? ''),
          },
          {
            id: 'status',
            header: t('column.status'),
            cell: (item) => (
              <StatusBadge kind={item.isOpen ? 'active' : 'inactive'}>
                {item.isOpen ? t('account.open') : t('account.ended')}
              </StatusBadge>
            ),
          },
          {
            id: 'action',
            header: t('column.action'),
            cell: (item) =>
              item.isOpen ? (
                <Button
                  variant="secondary"
                  onPress={() => {
                    endOne.mutate({ sessionId: item.userSessionId });
                  }}
                >
                  {t('account.end')}
                </Button>
              ) : null,
          },
        ]}
        rows={sessions}
        getRowId={(item) => item.userSessionId}
        selectionMode="none"
        emptyState={<EmptyState title={t('account.noSessions')} />}
      />
    </Card>
  );
}
