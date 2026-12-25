import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import { Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { findUserSessions } from '../../queries.js';
import { userRoute } from '../../routes.js';
import { SessionsTable } from '../../components/SessionsTable.js';

export function SignInHistoryPanel({ userId }: { userId: string }) {
  const { t } = useTranslation('identity');
  const list = useListSearch(userRoute);
  const { data } = useQuery({
    ...findUserSessions(userId, list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  return (
    <Stack gap="md">
      <SessionsTable
        testId="sign-in-history"
        caption={t('user.tab.history')}
        emptyText={t('sessions.none')}
        sessions={data?.items ?? []}
        isLoading={list.isLoading(data)}
        showsStatus
      />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
