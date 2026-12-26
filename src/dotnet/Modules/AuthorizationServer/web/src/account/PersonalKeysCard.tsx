import { useTranslation } from '@moderato-dev/i18n';
import { usePage } from '@moderato-dev/shell';
import { Button, Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { listOwnPersonalKeysQuery } from '../api/generated/authorization-server/index.js';
import { PersonalKeyDialog } from '../components/PersonalKeyDialog.js';
import { PersonalKeysTable } from '../components/PersonalKeysTable.js';

/** The personal keys of the user that still work. */
export function PersonalKeysCard() {
  const { t } = useTranslation('authorization-server');
  const { page, setPage, existing } = usePage();
  const [isMaking, setIsMaking] = useState(false);
  const { data: loaded } = useQuery({
    ...listOwnPersonalKeysQuery({ Page: page, PageSize: 10 }),
    placeholderData: keepPreviousData,
  });
  const data = existing(loaded);
  return (
    <Card title={t('keys.title')} testId="own-personal-keys">
      <Stack gap="md">
        <Button
          variant="secondary"
          testId="new-personal-key"
          onPress={() => {
            setIsMaking(true);
          }}
        >
          {t('keys.new')}
        </Button>
        <PersonalKeysTable reach="own" keys={data?.items ?? []} isLoading={!data} />
        {data && data.totalPages > 1 ? (
          <Pagination {...data} testId="keys-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
      {isMaking ? (
        <PersonalKeyDialog
          onClose={() => {
            setIsMaking(false);
          }}
        />
      ) : null}
    </Card>
  );
}
