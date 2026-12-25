import { useTranslation } from '@moderato-dev/i18n';
import { Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { listOwnConnectionsQuery } from '../api/generated/authorization-server/index.js';
import { ConnectionsTable } from '../components/ConnectionsTable.js';

/** The applications the user gave access to their account. */
export function ConnectedApplicationsCard() {
  const { t } = useTranslation('authorization-server');
  const [page, setPage] = useState(1);
  const { data } = useQuery({
    ...listOwnConnectionsQuery({ Page: page, PageSize: 10 }),
    placeholderData: keepPreviousData,
  });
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
