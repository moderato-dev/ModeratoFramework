import { useTranslation } from '@moderato-dev/i18n';
import { usePage } from '@moderato-dev/shell';
import { Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { SessionsTable } from '../../components/SessionsTable.js';
import { listOwnSessions } from '../../queries.js';

/** The own sign-ins that have ended. */
export function SignInHistorySection() {
  const { t } = useTranslation('identity');
  const { page, setPage, existing } = usePage();
  const { data: loaded } = useQuery({
    ...listOwnSessions({ page, isOpen: false }),
    placeholderData: keepPreviousData,
  });
  const data = existing(loaded);
  return (
    <Card title={t('account.endedSessions')}>
      <Stack gap="md">
        <SessionsTable
          testId="ended-sessions"
          caption={t('account.endedSessions')}
          emptyText={t('sessions.none')}
          sessions={data?.items ?? []}
          isLoading={!data}
        />
        {data && data.totalPages > 1 ? (
          <Pagination {...data} testId="ended-sessions-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
    </Card>
  );
}
