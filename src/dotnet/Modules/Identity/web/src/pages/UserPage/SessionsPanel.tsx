import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, useListSearch } from '@moderato-dev/shell';
import { Button, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import {
  endUserSession,
  endUserSessions,
  identityQueries,
} from '../../api/generated/identity/index.js';
import { findUserSessions } from '../../queries.js';
import { userRoute } from '../../routes.js';
import { SessionsTable } from '../../components/SessionsTable.js';

interface SessionsPanelProps {
  userId: string;
  canEnd: boolean;
}

export function SessionsPanel({ userId, canEnd }: SessionsPanelProps) {
  const { t } = useTranslation('identity');
  const list = useListSearch(userRoute);
  const { data } = useQuery({
    ...findUserSessions(userId, { ...list.query, isOpen: true }),
    placeholderData: keepPreviousData,
  });
  const end = useApiMutation(
    ({ sessionId }: { sessionId?: string }, init) =>
      sessionId === undefined
        ? endUserSessions(userId, init)
        : endUserSession(userId, sessionId, init),
    { invalidates: [identityQueries.all()] },
  );
  const pages = list.pagination(data);
  return (
    <Stack gap="md">
      <FormProblem error={end.error} testId="sessions-problem" />
      {canEnd && data && data.items.length > 0 ? (
        <Stack direction="row">
          <Button
            testId="end-sessions"
            isPending={end.isPending}
            onPress={() => {
              end.mutate({});
            }}
          >
            {t('sessions.endAll')}
          </Button>
        </Stack>
      ) : null}
      <SessionsTable
        testId="sessions"
        caption={t('user.tab.sessions')}
        emptyText={t('sessions.empty')}
        sessions={data?.items ?? []}
        isLoading={list.isLoading(data)}
        {...(canEnd
          ? {
              isEnding: end.isPending,
              onEnd: (sessionId: string) => {
                end.mutate({ sessionId });
              },
            }
          : {})}
      />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
