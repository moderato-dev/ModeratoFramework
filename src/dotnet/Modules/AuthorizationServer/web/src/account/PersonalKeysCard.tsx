import { useTranslation } from '@moderato-dev/i18n';
import { Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { listOwnPersonalKeysQuery } from '../api/generated/authorization-server/index.js';
import { PersonalKeysTable } from '../components/PersonalKeysTable.js';

/** The personal keys of the user that still work. */
export function PersonalKeysCard() {
  const { t } = useTranslation('authorization-server');
  const [page, setPage] = useState(1);
  const { data } = useQuery({
    ...listOwnPersonalKeysQuery({ Page: page, PageSize: 10 }),
    placeholderData: keepPreviousData,
  });
  return (
    <Card title={t('keys.title')} testId="own-personal-keys">
      <Stack gap="md">
        <PersonalKeysTable reach="own" keys={data?.items ?? []} isLoading={!data} />
        {data && data.totalPages > 1 ? (
          <Pagination {...data} testId="keys-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
    </Card>
  );
}
