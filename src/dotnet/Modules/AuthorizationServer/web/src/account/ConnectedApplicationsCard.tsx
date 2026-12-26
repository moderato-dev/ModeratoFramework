import { useTranslation } from '@moderato-dev/i18n';
import { usePage } from '@moderato-dev/shell';
import { Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { listOwnConnectionsQuery } from '../api/generated/authorization-server/index.js';
import { ConnectionsTable } from '../components/ConnectionsTable.js';

/** The applications the user gave access to their account. */
export function ConnectedApplicationsCard() {
  const { t } = useTranslation('authorization-server');
  const { page, setPage, existing } = usePage();
  const { data: loaded } = useQuery({
    ...listOwnConnectionsQuery({ Page: page, PageSize: 10 }),
    placeholderData: keepPreviousData,
  });
  const data = existing(loaded);
  return (
    <Card title={t('account.connections')} testId="connected-applications">
      <Stack gap="md">
        <ConnectionsTable reach="own" connections={data?.items ?? []} isLoading={!data} />
        {data && data.totalPages > 1 ? (
          <Pagination {...data} testId="connections-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
    </Card>
  );
}
