import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, usePage } from '@moderato-dev/shell';
import { Button, Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import {
  endOwnSession,
  endOwnSessions,
  identityQueries,
} from '../../api/generated/identity/index.js';
import { SessionsTable } from '../../components/SessionsTable.js';
import { listOwnSessions } from '../../queries.js';

/** Where the user is signed in: end one, all others, or all of them. */
export function SessionsSection() {
  const { t } = useTranslation('identity');
  const { page, setPage, existing } = usePage();
  const { data: loaded } = useQuery({
    ...listOwnSessions({ page, isOpen: true }),
    placeholderData: keepPreviousData,
  });
  const data = existing(loaded);
  const invalidates = [identityQueries.all()];
  const endOne = useApiMutation(
    ({ sessionId }: { sessionId: string }, init) => endOwnSession(sessionId, init),
    { invalidates },
  );
  const endOthers = useApiMutation(
    (_: Record<string, never>, init) => endOwnSessions({ keepCurrent: true }, init),
    { invalidates },
  );
  const endAll = useApiMutation((_: Record<string, never>, init) => endOwnSessions({}, init), {
    invalidates,
    onSuccess: () => {
      window.location.assign('/');
    },
  });
  const isEnding = endOne.isPending || endOthers.isPending || endAll.isPending;
  return (
    <Card
      title={t('account.sessions')}
      actions={
        <Stack direction="row" gap="sm">
          {data && data.totalItems > 1 ? (
            <Button
              variant="secondary"
              testId="sessions-end-others"
              isPending={endOthers.isPending}
              isDisabled={isEnding}
              onPress={() => {
                endOthers.mutate({});
              }}
            >
              {t('account.signOutOthers')}
            </Button>
          ) : null}
          <Button
            variant="secondary"
            testId="sessions-end-all"
            isPending={endAll.isPending}
            isDisabled={isEnding}
            onPress={() => {
              endAll.mutate({});
            }}
          >
            {t('account.signOutEverywhere')}
          </Button>
        </Stack>
      }
    >
      <Stack gap="md">
        <FormProblem
          error={endOne.error ?? endOthers.error ?? endAll.error}
          testId="sessions-problem"
        />
        <SessionsTable
          testId="sessions"
          caption={t('account.sessions')}
          emptyText={t('sessions.empty')}
          sessions={data?.items ?? []}
          isLoading={!data}
          isEnding={isEnding}
          onEnd={(sessionId) => {
            endOne.mutate({ sessionId });
          }}
        />
        {data && data.totalPages > 1 ? (
          <Pagination {...data} testId="sessions-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
    </Card>
  );
}
